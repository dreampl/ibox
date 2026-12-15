import hashlib
import http.client
import json
from pathlib import Path
import secrets
import tempfile
import threading
import time
import unittest
from unittest.mock import patch

import server


class GatewayTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.http = server.ThreadingHTTPServer(('127.0.0.1', 0), server.Handler)
        cls.port = cls.http.server_address[1]
        cls.thread = threading.Thread(target=cls.http.serve_forever, daemon=True)
        cls.thread.start()

    @classmethod
    def tearDownClass(cls):
        cls.http.shutdown()
        cls.http.server_close()

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.mirror = Path(self.temp.name)
        self.name = 'IBOX-2.3.10-win-x64.msi'
        (self.mirror / '2.3.10').mkdir()
        (self.mirror / '2.3.10' / self.name).write_bytes(b'installer-fixture')
        self.catalog = {'active': '2.3.10', 'versions': [{'version': '2.3.10', 'files': [
            {'name': self.name, 'size': 17}, {'name': '../../secret.key', 'size': 100},
            {'name': 'IBAR-2.3.10-win-x64.msi', 'size': 3}]}]}
        (self.mirror / 'releases.json').write_text(json.dumps(self.catalog))
        server.MIRROR = self.mirror
        for table in (server.SESSIONS, server.PENDING, server.ATTEMPTS, server.TICKETS):
            table.clear()
        server.CACHE.update(at=0, data=None)
        self.verifier_hash = None
        self.approved = False
        self.revoked = False
        self.token = secrets.token_urlsafe(32)
        self.nonce = secrets.token_urlsafe(18)
        self.mock = patch.object(server, 'upstream', self.upstream)
        self.mock.start()

    def tearDown(self):
        self.mock.stop()
        self.temp.cleanup()

    def upstream(self, path, body, token=None, ip=None):
        if path == 'oidc/start':
            return 503, {'fallback': True}
        if path == 'login/start':
            self.verifier_hash = body['vh']
            return 200, {'url': 'https://t.me/example_bot?start=test', 'nonce': self.nonce, 'code': '1234'}
        if path == 'login/poll':
            self.assertEqual(hashlib.sha256(body['v'].encode()).hexdigest(), self.verifier_hash)
            self.assertEqual(body['nonce'], self.nonce)
            return (200, {'token': self.token, 'user': {'id': 1, 'first_name': 'Fixture'}}) if self.approved else (202, {'state': 'wait'})
        if path == 'sessions':
            return (200, {}) if token == self.token and not self.revoked else (401, {})
        if path == 'logout':
            self.revoked = True
            return 200, {'ok': True}
        raise AssertionError(path)

    def request(self, path, body=None, cookie=None, origin=None, method=None):
        conn = http.client.HTTPConnection('127.0.0.1', self.port, timeout=5)
        headers = {'Origin': origin or server.ORIGIN, 'X-IBOX': '1', 'Content-Type': 'application/json'}
        if cookie:
            headers['Cookie'] = cookie
        conn.request(method or ('POST' if body is not None else 'GET'), path,
                     json.dumps(body) if body is not None else None, headers)
        r = conn.getresponse()
        result = r.status, dict(r.getheaders()), r.read()
        conn.close()
        return result

    def login(self):
        status, headers, body = self.request('/api/auth/start', {})
        self.assertEqual(status, 200)
        self.assertNotIn('verifier', json.loads(body))
        cookie = headers['Set-Cookie'].split(';')[0]
        self.assertIn('HttpOnly', headers['Set-Cookie'])
        self.assertIn('Secure', headers['Set-Cookie'])
        self.assertEqual(self.request('/api/auth/poll', {}, cookie)[0], 202)
        self.approved = True
        status, headers, body = self.request('/api/auth/poll', {}, cookie)
        self.assertEqual(status, 200)
        self.assertNotIn('token', json.loads(body))
        self.assertEqual(self.request('/api/auth/poll', {}, cookie)[0], 410)
        return headers['Set-Cookie'].split(';')[0]

    def test_no_login_no_download_even_head(self):
        path = '/download/2.3.10/' + self.name
        self.assertEqual(self.request(path)[0], 401)
        self.assertEqual(self.request(path, method='HEAD')[0], 401)
        self.assertEqual(self.request(path, cookie=server.COOKIE + '=forged')[0], 401)

    def test_login_download_revocation(self):
        cookie = self.login()
        path = self.ticket(cookie)
        status, headers, _ = self.request(path, cookie=cookie)
        self.assertEqual(status, 200)
        self.assertEqual(headers['X-Accel-Redirect'], '/_protected/2.3.10/' + self.name)
        self.revoked = True
        self.assertEqual(self.request(path, cookie=cookie)[0], 401)

    def ticket(self, cookie):
        status, _, body = self.request('/api/download/ticket', {'version': '2.3.10', 'name': self.name}, cookie)
        self.assertEqual(status, 200)
        return json.loads(body)['path']

    def test_complete_download_consumes_ticket_but_head_does_not(self):
        cookie = self.login()
        path = self.ticket(cookie)
        status, headers, _ = self.request(path, cookie=cookie, method='HEAD')
        self.assertEqual(status, 200)
        key = headers['X-IBOX-Transfer']
        server.record_delivery(key, 200, 17, method='HEAD')
        self.assertEqual(self.request(path, cookie=cookie)[0], 200)
        server.record_delivery(key, 200, 17)
        self.assertEqual(self.request(path, cookie=cookie)[0], 410)

    def test_partial_ranges_resume_then_consume_ticket(self):
        cookie = self.login()
        path = self.ticket(cookie)
        _, headers, _ = self.request(path, cookie=cookie)
        key = headers['X-IBOX-Transfer']
        server.record_delivery(key, 200, 5)
        self.assertIn(key, server.TICKETS)
        server.record_delivery(key, 206, 9, 'bytes 8-16/17')
        self.assertIn(key, server.TICKETS)
        server.record_delivery(key, 206, 8, 'bytes 0-7/17')
        self.assertEqual(self.request(path, cookie=cookie)[0], 410)

    def test_ticket_is_bound_to_owner_and_expires(self):
        cookie = self.login()
        path = self.ticket(cookie)
        other = secrets.token_urlsafe(32)
        other_key = hashlib.sha256(other.encode()).hexdigest()
        server.SESSIONS[other_key] = {'exp': time.time() + 60, 'user': {'id': 2}, 'token': self.token}
        self.assertEqual(self.request(path, cookie=server.COOKIE + '=' + other)[0], 403)
        for ticket in server.TICKETS.values():
            ticket['exp'] = time.time() - 1
        self.assertEqual(self.request(path, cookie=cookie)[0], 410)

    def test_logout_invalidates_cookie(self):
        cookie = self.login()
        self.assertEqual(self.request('/api/auth/logout', {}, cookie)[0], 200)
        self.assertIsNone(json.loads(self.request('/api/session', cookie=cookie)[2])['user'])

    def test_cross_origin_blocked(self):
        self.assertEqual(self.request('/api/auth/start', {}, origin='https://evil.invalid')[0], 403)

    def test_catalog_filters_files(self):
        result = json.loads(self.request('/api/releases')[2])
        self.assertEqual(len(result['versions'][0]['files']), 1)
        self.assertNotIn('url', result['versions'][0]['files'][0])

    def test_catalog_changes_in_panel_invalidate_cached_version(self):
        self.assertEqual(json.loads(self.request('/api/releases')[2])['active'], '2.3.10')
        updated = {'active': '2.3.9', 'versions': [{'version': '2.3.9', 'files': [
            {'name': 'IBOX-2.3.9-win-x64.msi', 'size': 19}]}]}
        (self.mirror / 'releases.json').write_text(json.dumps(updated))
        result = json.loads(self.request('/api/releases')[2])
        self.assertEqual(result['active'], '2.3.9')
        self.assertEqual(result['versions'][0]['files'][0]['version'], '2.3.9')

    def test_unknown_file_and_path_traversal(self):
        cookie = self.login()
        self.assertEqual(self.request('/download/2.3.10/unknown.msi', cookie=cookie)[0], 404)
        self.assertEqual(self.request('/download/2.3.10/../../secret.key', cookie=cookie)[0], 404)
        self.assertEqual(self.request('/../server.py')[0], 404)

    def test_expired_session(self):
        cookie = self.login()
        for session in server.SESSIONS.values():
            session['exp'] = time.time() - 1
        self.assertEqual(self.request('/download/2.3.10/' + self.name, cookie=cookie)[0], 401)

    def test_auth_rate_limit(self):
        for _ in range(6):
            self.assertEqual(self.request('/api/auth/start', {})[0], 200)
        self.assertEqual(self.request('/api/auth/start', {})[0], 429)


if __name__ == '__main__':
    unittest.main()
