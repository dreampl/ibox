"""Run on Linux with nginx installed; uses an isolated nginx process and temporary fixtures."""
import hashlib
import http.client
import json
import os
from pathlib import Path
import secrets
import socket
import subprocess
import tempfile
import threading
import time

import server


def free_port():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0))
        return sock.getsockname()[1]


with tempfile.TemporaryDirectory(prefix='ibox-delivery-') as temp:
    root = Path(temp)
    os.chmod(root, 0o755)
    mirror = root / 'files'
    (mirror / '2.3.10').mkdir(parents=True)
    name = 'IBOX-2.3.10-win-x64.msi'
    payload = b'IBOX-test-fixture-' * 8192
    (mirror / '2.3.10' / name).write_bytes(payload)
    server.MIRROR = mirror
    server.upstream = lambda *args, **kwargs: (200, {})
    deliveries = []
    original_record = server.record_delivery
    def capture(key, status, sent, content_range='', method='GET'):
        deliveries.append({'known': key in server.TICKETS, 'status': status, 'sent': sent, 'range': content_range, 'method': method})
        original_record(key, status, sent, content_range, method)
    server.record_delivery = capture
    gateway = server.ThreadingHTTPServer(('127.0.0.1', 0), server.Handler)
    threading.Thread(target=gateway.serve_forever, daemon=True).start()
    port = free_port()
    config = '''pid TESTROOT/nginx.pid;
error_log TESTROOT/error.log;
events {}
http {
    access_log off;
    server {
        listen 127.0.0.1:PORT;
        location /get/ { proxy_pass http://127.0.0.1:GATEWAY; }
        location ^~ /_protected/ {
            internal;
            alias MIRROR/;
            default_type application/octet-stream;
            post_action /_delivery_complete;
        }
        location = /_delivery_complete {
            internal;
            proxy_pass http://127.0.0.1:GATEWAY/internal/delivery-complete;
            proxy_method POST;
            proxy_pass_request_body off;
            proxy_set_header Content-Length "";
            proxy_set_header X-Transfer $request_uri;
            proxy_set_header X-Status $status;
            proxy_set_header X-Sent $body_bytes_sent;
            proxy_set_header X-Range $sent_http_content_range;
            proxy_set_header X-Original-Method $request_method;
        }
    }
}
'''.replace('PORT', str(port)).replace('GATEWAY', str(gateway.server_address[1])).replace('MIRROR', str(mirror)).replace('TESTROOT', str(root))
    config_path = root / 'nginx.conf'
    config_path.write_text(config)
    (root / 'logs').mkdir()
    nginx = subprocess.Popen(['nginx', '-p', str(root) + '/', '-c', str(config_path), '-g', 'daemon off; master_process off;'],
                             stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        for _ in range(60):
            try:
                with socket.create_connection(('127.0.0.1', port), timeout=.2):
                    break
            except OSError:
                time.sleep(.05)
        owner = secrets.token_urlsafe(32)
        owner_key = hashlib.sha256(owner.encode()).hexdigest()
        server.SESSIONS[owner_key] = {'exp': time.time() + 60, 'token': secrets.token_urlsafe(32), 'user': {'id': 1}}

        def ticket():
            token = secrets.token_urlsafe(32)
            key = hashlib.sha256(token.encode()).hexdigest()
            server.TICKETS[key] = {'owner': owner_key, 'exp': time.time() + 60, 'size': len(payload),
                                   'name': name, 'version': '2.3.10', 'ranges': []}
            return token, key

        def request(token, method='GET', range_header=None):
            conn = http.client.HTTPConnection('127.0.0.1', port, timeout=5)
            headers = {'Cookie': server.COOKIE + '=' + owner}
            if range_header:
                headers['Range'] = range_header
            conn.request(method, '/get/' + token, headers=headers)
            response = conn.getresponse()
            data = response.read()
            status = response.status
            conn.close()
            return status, data

        token, key = ticket()
        assert request(token, 'HEAD')[0] == 200
        time.sleep(.1)
        assert key in server.TICKETS, 'HEAD consumed ticket'
        assert request(token) == (200, payload)
        for _ in range(30):
            if key not in server.TICKETS:
                break
            time.sleep(.05)
        assert key not in server.TICKETS, 'nginx full-download callback did not consume ticket: ' + json.dumps(deliveries)
        assert request(token)[0] == 410

        token, key = ticket()
        half = len(payload) // 2
        assert request(token, range_header=f'bytes=0-{half-1}') == (206, payload[:half])
        time.sleep(.1)
        assert key in server.TICKETS
        assert request(token, range_header=f'bytes={half}-') == (206, payload[half:])
        for _ in range(30):
            if key not in server.TICKETS:
                break
            time.sleep(.05)
        assert key not in server.TICKETS, 'nginx range callbacks did not complete ticket'
        print(json.dumps({'fullDownload': 'passed', 'headPreservesTicket': 'passed', 'reuseRejected': 'passed',
                          'rangeResume': 'passed', 'completeRangeConsumption': 'passed'}))
    finally:
        nginx.terminate()
        nginx.wait(timeout=5)
        gateway.shutdown()
        gateway.server_close()
