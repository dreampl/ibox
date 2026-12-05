import asyncio
import base64
import ipaddress
import json
import unittest
from unittest.mock import patch
from login_tunnel import Broker, BYTE_CAP, TTL, destination, handle, permitted


class PolicyTests(unittest.TestCase):
    def test_expiry_and_quota_are_server_enforced(self):
        lease = Broker("https://login.example.test:2133").issue("192.0.2.1", now=100)
        self.assertTrue(lease.consume(BYTE_CAP, now=159))
        self.assertFalse(lease.consume(1, now=159))
        self.assertFalse(lease.consume(0, now=160))

    def test_rate_limit_cannot_be_bypassed_by_expiring_the_lease(self):
        broker = Broker("https://login.example.test")
        for now in (100, 161, 222):
            self.assertIsNotNone(broker.issue("192.0.2.1", now=now))
        self.assertIsNone(broker.issue("192.0.2.1", now=283))
        self.assertIsNotNone(broker.issue("192.0.2.1", now=701))

    def test_credentials_are_bound_to_peer_and_revocation(self):
        broker = Broker("https://login.example.test")
        lease = broker.issue("192.0.2.1")
        auth = "Basic " + base64.b64encode((lease.username + ":" + lease.password).encode()).decode()
        self.assertIs(broker.authenticate(auth, "192.0.2.1"), lease)
        self.assertIsNone(broker.authenticate(auth, "192.0.2.2"))
        lease.close()
        self.assertIsNone(broker.authenticate(auth, "192.0.2.1"))

    def test_only_login_destinations_and_ports_are_allowed(self):
        for host, port in (("oauth.telegram.org", 443), ("149.154.167.50", 443), ("sub.jackidrive.ir", 2083)):
            self.assertTrue(permitted(host, port))
        for host, port in (("eviltelegram.org", 443), ("telegram.org.evil.test", 443), ("127.0.0.1", 443), ("169.254.169.254", 80), ("telegram.org", 22), ("youtube.com", 443)):
            self.assertFalse(permitted(host, port))

    def test_global_transfer_budget_is_bounded(self):
        broker = Broker("https://login.example.test")
        self.assertTrue(broker.consume(16 * 1024 * 1024))
        self.assertFalse(broker.consume(1))


class NetworkTests(unittest.IsolatedAsyncioTestCase):
    async def test_dns_rebinding_to_private_address_is_rejected(self):
        loop = asyncio.get_running_loop()
        with patch.object(loop, "getaddrinfo", return_value=[(2, 1, 6, "", ("127.0.0.1", 443))]):
            with self.assertRaises(ValueError):
                await destination("oauth.telegram.org", 443)

    async def asyncSetUp(self):
        self.broker = Broker("https://login.example.test")
        self.server = await asyncio.start_server(lambda r, w: handle(self.broker, r, w), "127.0.0.1", 0, limit=8192)
        self.port = self.server.sockets[0].getsockname()[1]

    async def asyncTearDown(self):
        self.server.close()
        await self.server.wait_closed()
        for lease in self.broker.leases.values():
            lease.close()

    async def request(self, raw):
        reader, writer = await asyncio.open_connection("127.0.0.1", self.port)
        writer.write(raw); await writer.drain()
        response = await asyncio.wait_for(reader.read(), 2)
        writer.close(); await writer.wait_closed()
        return response

    async def test_manifest_and_anonymous_request_have_short_lived_lease(self):
        response = await self.request(b"POST /lease HTTP/1.1\r\nHost: login.example.test\r\nContent-Length: 0\r\n\r\n")
        self.assertIn(b"200 OK", response)
        payload = json.loads(response.split(b"\r\n\r\n", 1)[1])
        self.assertEqual(payload["ttl_seconds"], TTL)
        self.assertEqual(payload["byte_cap"], BYTE_CAP)
        second = await self.request(b"POST /lease HTTP/1.1\r\nHost: login.example.test\r\n\r\n")
        self.assertIn(b"429", second)

    async def test_no_unauthenticated_or_duplicate_header_proxying(self):
        response = await self.request(b"CONNECT oauth.telegram.org:443 HTTP/1.1\r\nHost: oauth.telegram.org\r\n\r\n")
        self.assertIn(b"407", response)
        response = await self.request(b"POST /lease HTTP/1.1\r\nContent-Length: 0\r\nContent-Length: 1\r\n\r\n")
        self.assertEqual(response, b"")

    async def test_cross_origin_lease_requests_are_rejected(self):
        response=await self.request(b"POST /lease HTTP/1.1\r\nOrigin: https://evil.example.test\r\n\r\n")
        self.assertIn(b"403",response)
        self.assertEqual(len(self.broker.leases),0)

    async def test_stream_limit_reserves_slots_before_dns_awaits(self):
        lease=self.broker.issue("127.0.0.1")
        auth=base64.b64encode((lease.username+":"+lease.password).encode())
        request=b"CONNECT oauth.telegram.org:443 HTTP/1.1\r\nProxy-Authorization: Basic "+auth+b"\r\n\r\n"
        release=asyncio.Event()
        async def delayed(*args):
            await release.wait()
            raise ValueError("test end")
        with patch("login_tunnel.destination",side_effect=delayed):
            tasks=[asyncio.create_task(self.request(request)) for _ in range(4)]
            for _ in range(100):
                if lease.active==4: break
                await asyncio.sleep(.005)
            self.assertEqual(lease.active,4)
            self.assertIn(b"403",await self.request(request))
            release.set()
            await asyncio.gather(*tasks)
        self.assertEqual(lease.active,0)

    async def test_connection_limit_is_not_decremented_by_rejected_clients(self):
        self.broker.connections = 128
        try:
            await self.request(b"GET /manifest HTTP/1.1\r\n\r\n")
        except ConnectionError:
            pass
        self.assertEqual(self.broker.connections, 128)


if __name__ == "__main__":
    unittest.main()
