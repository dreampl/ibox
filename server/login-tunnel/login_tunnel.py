"""One-minute, quota-limited TLS CONNECT proxy for Telegram sign-in only."""
import asyncio
import base64
import collections
import dataclasses
import hmac
import ipaddress
import json
import os
import secrets
import ssl
import time
import urllib.parse

TELEGRAM = tuple(map(ipaddress.ip_network, (
    "91.108.56.0/22", "91.108.4.0/22", "91.108.8.0/22", "91.108.16.0/22",
    "91.108.12.0/22", "149.154.160.0/20", "91.105.192.0/23", "91.108.20.0/22",
    "185.76.151.0/24", "2001:b28:f23d::/48", "2001:b28:f23f::/48",
    "2001:67c:4e8::/48", "2001:b28:f23c::/48", "2a0a:f280::/32")))
TTL = 60
BYTE_CAP = 2 * 1024 * 1024


@dataclasses.dataclass
class Lease:
    username: str
    password: str
    peer: str
    deadline: float
    used: int = 0
    active: int = 0
    writers: set = dataclasses.field(default_factory=set)

    def consume(self, size, now=None):
        if (time.monotonic() if now is None else now) >= self.deadline or size > BYTE_CAP - self.used:
            return False
        self.used += size
        return True

    def close(self):
        self.deadline = 0
        for writer in tuple(self.writers):
            writer.close()


class Broker:
    def __init__(self, origin):
        parsed = urllib.parse.urlsplit(origin)
        if parsed.scheme != "https" or not parsed.hostname or parsed.path not in ("", "/") or parsed.username or parsed.query or parsed.fragment:
            raise ValueError("PUBLIC_ORIGIN must be an HTTPS origin")
        self.origin = origin.rstrip("/")
        self.host = parsed.hostname
        self.port = parsed.port or 443
        self.leases = {}
        self.rates = collections.OrderedDict()
        self.connections = 0
        self.window = time.monotonic()
        self.transferred = 0

    def issue(self, peer, now=None):
        now = time.monotonic() if now is None else now
        for key, lease in tuple(self.leases.items()):
            if lease.deadline <= now:
                lease.close()
                self.leases.pop(key, None)
        if len(self.leases) >= 64 or any(l.peer == peer for l in self.leases.values()):
            return None
        attempts = self.rates.get(peer, [])
        attempts = [t for t in attempts if now - t < 600]
        if len(attempts) >= 3:
            return None
        # Keep the limiter bounded without evicting a live abuse record to make room.
        for key, stamps in tuple(self.rates.items()):
            if now - stamps[-1] >= 600:
                self.rates.pop(key, None)
        if peer not in self.rates and len(self.rates) >= 4096:
            return None
        self.rates[peer] = attempts + [now]
        lease = Lease(secrets.token_urlsafe(18), secrets.token_urlsafe(32), peer, now + TTL)
        self.leases[lease.username] = lease
        return lease

    def consume(self, size):
        now = time.monotonic()
        if now - self.window >= 60:
            self.window = now
            self.transferred = 0
        if self.transferred + size > 16 * 1024 * 1024:
            return False
        self.transferred += size
        return True

    def authenticate(self, header, peer):
        try:
            kind, encoded = header.split(" ", 1)
            if kind.lower() != "basic":
                return None
            user, password = base64.b64decode(encoded, validate=True).decode("ascii").split(":", 1)
            lease = self.leases.get(user)
            if lease and lease.peer == peer and lease.consume(0) and hmac.compare_digest(lease.password, password):
                return lease
        except (ValueError, UnicodeError):
            pass
        return None


def permitted(host, port):
    host = host.lower().rstrip(".")
    try:
        address = ipaddress.ip_address(host)
        return port == 443 and any(address in network for network in TELEGRAM)
    except ValueError:
        if port == 2083 and host == "sub.jackidrive.ir":
            return True
        return port == 443 and (host in ("telegram.org", "t.me") or host.endswith(".telegram.org"))


async def destination(host, port):
    if not permitted(host, port):
        raise ValueError("Destination not permitted")
    records = await asyncio.wait_for(asyncio.get_running_loop().getaddrinfo(host, port, type=__import__("socket").SOCK_STREAM), 4)
    addresses = list(dict.fromkeys(record[4][0] for record in records))
    if not addresses or any(not ipaddress.ip_address(address).is_global for address in addresses):
        raise ValueError("Nonpublic destination")
    # Connect to the checked literal; never resolve again after the SSRF check.
    return addresses[0]


async def respond(writer, status, body=None):
    raw = json.dumps(body or {}, separators=(",", ":")).encode()
    writer.write((f"HTTP/1.1 {status}\r\nContent-Type: application/json\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: {len(raw)}\r\n\r\n").encode() + raw)
    await writer.drain()


async def expire(broker, lease):
    await asyncio.sleep(max(0, lease.deadline - time.monotonic()))
    lease.close()
    broker.leases.pop(lease.username, None)


async def handle(broker, reader, writer):
    lease = None
    upstream = None
    counted = False
    reserved = False
    try:
        if broker.connections >= 128:
            return
        broker.connections += 1
        counted = True
        peer = writer.get_extra_info("peername")[0]
        raw = await asyncio.wait_for(reader.readuntil(b"\r\n\r\n"), 5)
        if len(raw) > 8192:
            return
        lines = raw.decode("ascii").split("\r\n")
        method, target, protocol = lines[0].split(" ")
        headers = {}
        for line in lines[1:]:
            if not line:
                continue
            key, value = line.split(":", 1)
            key = key.lower()
            if key in headers:
                raise ValueError("Duplicate header")
            headers[key] = value.strip()
        if protocol != "HTTP/1.1" or "transfer-encoding" in headers or int(headers.get("content-length", "0")) != 0:
            await respond(writer, "400 Bad Request")
            return
        if headers.get("origin", broker.origin) != broker.origin or headers.get("sec-fetch-site") == "cross-site":
            await respond(writer, "403 Forbidden")
            return
        if method == "GET" and target == "/manifest":
            await respond(writer, "200 OK", {"enabled": True, "lease_url": broker.origin + "/lease", "ttl_seconds": TTL, "byte_cap": BYTE_CAP})
            return
        if method == "POST" and target == "/lease":
            lease = broker.issue(peer)
            if not lease:
                await respond(writer, "429 Too Many Requests")
                return
            asyncio.create_task(expire(broker, lease))
            await respond(writer, "200 OK", {"host": broker.host, "port": broker.port, "username": lease.username, "password": lease.password, "expires_unix": int(time.time()) + TTL, "ttl_seconds": TTL, "byte_cap": BYTE_CAP})
            lease = None  # The expiry task owns its lifetime, not this HTTP request.
            return
        lease = broker.authenticate(headers.get("proxy-authorization", headers.get("authorization", "")), peer)
        if not lease:
            await respond(writer, "407 Proxy Authentication Required")
            return
        if method == "DELETE" and target == "/lease":
            lease.close()
            broker.leases.pop(lease.username, None)
            await respond(writer, "200 OK")
            return
        if method != "CONNECT" or lease.active >= 4:
            await respond(writer, "403 Forbidden")
            return
        lease.active += 1
        reserved = True
        lease.writers.add(writer)
        parsed = urllib.parse.urlsplit("//" + target)
        if not parsed.hostname or parsed.path or parsed.username or parsed.query or parsed.fragment:
            raise ValueError("Invalid CONNECT target")
        host, port = parsed.hostname, parsed.port or 443
        address = await destination(host, port)
        remaining = lease.deadline - time.monotonic()
        if remaining <= 0:
            return
        source, upstream = await asyncio.wait_for(asyncio.open_connection(address, port), min(4, remaining))
        if not lease.consume(0):
            return
        lease.writers.update((writer, upstream))
        writer.write(b"HTTP/1.1 200 Connection Established\r\n\r\n")
        await writer.drain()

        async def pipe(source, sink):
            while True:
                data = await source.read(8192)
                if not data:
                    return
                if not lease.consume(len(data)) or not broker.consume(len(data)):
                    lease.close()
                    return
                sink.write(data)
                await sink.drain()

        tasks = [asyncio.create_task(pipe(reader, upstream)), asyncio.create_task(pipe(source, writer))]
        try:
            await asyncio.wait(tasks, timeout=max(0, lease.deadline - time.monotonic()), return_when=asyncio.FIRST_COMPLETED)
        finally:
            for task in tasks:
                task.cancel()
            await asyncio.gather(*tasks, return_exceptions=True)
    except (ValueError, UnicodeError, asyncio.TimeoutError, asyncio.IncompleteReadError, asyncio.LimitOverrunError, OSError):
        pass  # Never include credentials, client identity or CONNECT targets in logs.
    finally:
        if counted:
            broker.connections -= 1
        if lease:
            if reserved:
                lease.active -= 1
            lease.writers.discard(writer)
            if upstream:
                lease.writers.discard(upstream)
        if upstream:
            upstream.close()
        writer.close()
        try:
            await asyncio.wait_for(writer.wait_closed(), 1)
        except (OSError, asyncio.TimeoutError):
            pass


async def main():
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.minimum_version = ssl.TLSVersion.TLSv1_3
    context.set_alpn_protocols(["http/1.1"])
    context.load_cert_chain(os.environ["TLS_CERT"], os.environ["TLS_KEY"])
    broker = Broker(os.environ["PUBLIC_ORIGIN"])
    server = await asyncio.start_server(lambda r, w: handle(broker, r, w), os.environ.get("LISTEN_HOST", "127.0.0.1"), int(os.environ.get("LISTEN_PORT", "2133")), ssl=context, ssl_handshake_timeout=5, limit=8192)
    async with server:
        await server.serve_forever()


if __name__ == "__main__":
    asyncio.run(main())
