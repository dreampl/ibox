"""IBOX website: local relay authentication, private download delivery, static frontend."""
import hashlib
import http.client
from http.cookies import SimpleCookie
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import mimetypes
import os
from pathlib import Path
import re
import secrets
import threading
import time
from urllib.parse import urlsplit, unquote
import urllib.request

ROOT = Path(__file__).resolve().parent
PUBLIC = ROOT / 'public'
MIRROR = Path(os.environ.get('IBOX_MIRROR', '/var/www/ibox-dl/ibox'))
ORIGIN = os.environ.get('IBOX_WEB_ORIGIN', 'https://ibox.jackidrive.ir')
COOKIE = '__Host-ibox_web' if ORIGIN.startswith('https:') else 'ibox_web'
TTL = 12 * 3600
LOCK = threading.RLock()
SESSIONS = {}
PENDING = {}
ATTEMPTS = {}
TICKETS = {}
CACHE = {'at': 0, 'data': None}
NAME = re.compile(r'^(?:IBOX-[0-9.]+-(?:win-x64\.msi|android-(?:arm64-v8a|armeabi-v7a|x86_64)(?:-enhanced)?\.apk)|ibox[_-][0-9.]+_(?:amd64\.deb)|ibox-[0-9.]+-linux-x64\.tar\.gz)$')
VERSION = re.compile(r'^\d+\.\d+\.\d+$')


def record_delivery(key, status, sent, content_range='', method='GET'):
    with LOCK:
        ticket = TICKETS.get(key)
        if not ticket or method != 'GET' or status not in (200, 206) or sent <= 0:
            return
        size = ticket['size']
        if status == 200:
            if sent >= size:
                TICKETS.pop(key, None)
            return
        match = re.fullmatch(r'bytes (\d+)-(\d+)/(\d+)', content_range)
        if not match:
            return
        start, end, total = map(int, match.groups())
        if total != size or not 0 <= start <= end < size:
            return
        end = min(end, start + sent - 1)
        ranges = sorted(ticket['ranges'] + [(start, end)])
        merged = []
        for start, end in ranges:
            if merged and start <= merged[-1][1] + 1:
                merged[-1] = (merged[-1][0], max(end, merged[-1][1]))
            else:
                merged.append((start, end))
        ticket['ranges'] = merged
        if merged == [(0, size - 1)]:
            TICKETS.pop(key, None)


def upstream(path, body, token=None, ip='127.0.0.1'):
    conn = http.client.HTTPConnection('127.0.0.1', 8090, timeout=28)
    headers = {'Content-Type': 'application/json', 'X-Jacki': '1', 'Host': 'sub.jackidrive.ir:2083',
               'Origin': 'https://sub.jackidrive.ir:2083', 'X-Real-IP': ip}
    if token:
        headers['Authorization'] = 'Bearer ' + token
    try:
        conn.request('POST', '/sub/_jp/api/ibox/' + path, json.dumps(body), headers)
        response = conn.getresponse()
        return response.status, json.loads(response.read(1024 * 1024))
    finally:
        conn.close()


def catalog():
    try:
        stamp = (MIRROR / 'releases.json').stat().st_mtime_ns
    except OSError:
        stamp = None
    with LOCK:
        if CACHE['data'] is not None and CACHE.get('stamp') == stamp and time.time() - CACHE['at'] < 60:
            return CACHE['data']
    try:
        doc = json.loads((MIRROR / 'releases.json').read_text())
        source = 'relay'
    except (OSError, ValueError):
        req = urllib.request.Request('https://api.github.com/repos/dreampl/ibox/releases?per_page=4',
                                     headers={'User-Agent': 'IBOX-Website/1', 'Accept': 'application/vnd.github+json'})
        with urllib.request.urlopen(req, timeout=10) as response:
            releases = json.load(response)
        versions = []
        for release in releases:
            if release.get('draft') or release.get('prerelease'):
                continue
            version = release.get('tag_name', '').lstrip('v')
            if VERSION.fullmatch(version):
                versions.append({'version': version, 'tag': release['tag_name'], 'files': [{'name': a['name'], 'size': a['size'],
                                 'sha256': str(a.get('digest', '')).removeprefix('sha256:')}
                                for a in release.get('assets', [])]})
        doc = {'active': versions[0]['version'] if versions else None, 'versions': versions}
        source = 'github'
    versions = []
    for item in doc.get('versions', []):
        version = item.get('version', '')
        if not VERSION.fullmatch(version):
            continue
        files = [{'name': f['name'], 'size': int(f.get('size', 0)), 'sha256': f.get('sha256'),
                  'version': version}
                 for f in item.get('files', []) if NAME.fullmatch(f.get('name', ''))]
        if files:
            tag = item.get('tag', version)
            tag = tag if tag in (version, 'v' + version) else version
            versions.append({'version': version, 'tag': tag, 'files': files})
    data = {'active': doc.get('active'), 'versions': versions, 'source': source,
            'repository': 'https://github.com/dreampl/ibox'}
    with LOCK:
        CACHE.update(at=time.time(), data=data, stamp=stamp)
    return data


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def cookie(self):
        try:
            cookie = SimpleCookie(self.headers.get('Cookie', ''))
            value = cookie.get(COOKIE)
            return hashlib.sha256(value.value.encode()).hexdigest() if value else ''
        except Exception:
            return ''

    def session(self):
        with LOCK:
            key = self.cookie()
            session = SESSIONS.get(key)
            if session and session['exp'] > time.time():
                return session
            SESSIONS.pop(key, None)
            return None

    def send(self, status, data=None, extra=None):
        body = json.dumps(data or {}, ensure_ascii=False).encode()
        self.send_response(status)
        self.send_header('Content-Type', 'application/json; charset=utf-8')
        self.send_header('Content-Length', str(len(body)))
        self.send_header('Cache-Control', 'no-store')
        self.send_header('X-Content-Type-Options', 'nosniff')
        for key, value in (extra or {}).items():
            self.send_header(key, value)
        self.end_headers()
        if self.command != 'HEAD':
            self.wfile.write(body)

    def cookie_header(self, value, age=TTL):
        return f'{COOKIE}={value}; Path=/; HttpOnly; SameSite=Lax; Max-Age={age}' + ('; Secure' if ORIGIN.startswith('https:') else '')

    def do_POST(self):
        if urlsplit(self.path).path == '/internal/delivery-complete':
            try:
                original_path = self.headers.get('X-Transfer', '')
                match = re.fullmatch(r'/get/([A-Za-z0-9_-]{40,80})', original_path)
                key = hashlib.sha256(match[1].encode()).hexdigest() if match else ''
                record_delivery(key, int(self.headers.get('X-Status', '0')),
                                int(self.headers.get('X-Sent', '0')), self.headers.get('X-Range', ''),
                                self.headers.get('X-Original-Method', ''))
                return self.send(200, {'ok': True})
            except ValueError:
                return self.send(400)
        if self.headers.get('Origin') != ORIGIN or self.headers.get('X-IBOX') != '1':
            return self.send(403, {'error': 'origin'})
        try:
            length = int(self.headers.get('Content-Length', '0'))
            if not 0 <= length <= 4096:
                return self.send(413)
            body = json.loads(self.rfile.read(length) or b'{}')
            if not isinstance(body, dict):
                return self.send(400)
            path = urlsplit(self.path).path
            ip = self.headers.get('X-Real-IP', self.client_address[0])
            now = time.time()
            if path == '/api/download/ticket':
                session = self.session()
                if not session:
                    return self.send(401, {'error': 'telegram_login_required'})
                version, name = str(body.get('version', '')), str(body.get('name', ''))
                release = next((v for v in catalog()['versions'] if v['version'] == version), None)
                if not VERSION.fullmatch(version) or not NAME.fullmatch(name) or not release or not any(f['name'] == name for f in release['files']):
                    return self.send(404)
                file = MIRROR / version / name
                if not file.is_file():
                    return self.send(503, {'error': 'mirror_sync_pending'})
                code, _ = upstream('sessions', {}, token=session['token'], ip=ip)
                if code != 200:
                    return self.send(401 if code == 401 else 503)
                token = secrets.token_urlsafe(32)
                key = hashlib.sha256(token.encode()).hexdigest()
                with LOCK:
                    for expired in [k for k, v in TICKETS.items() if v['exp'] <= now]:
                        TICKETS.pop(expired, None)
                    if len(TICKETS) >= 4096:
                        return self.send(503)
                    TICKETS[key] = {'owner': self.cookie(), 'version': version, 'name': name, 'size': file.stat().st_size,
                                    'exp': now + 1800, 'ranges': []}
                return self.send(200, {'path': '/get/' + token, 'ttl': 1800})
            if path == '/api/auth/start':
                with LOCK:
                    for table in (PENDING, SESSIONS, TICKETS):
                        for key in [k for k, v in table.items() if v['exp'] <= now]:
                            table.pop(key, None)
                    for key in [k for k, v in ATTEMPTS.items() if now - v[0] > 600]:
                        ATTEMPTS.pop(key, None)
                    attempts = ATTEMPTS.setdefault(ip, [])
                    if len(attempts) >= 6 or len(PENDING) >= 256:
                        return self.send(429, {'error': 'wait'})
                    attempts.append(now)
                verifier = secrets.token_urlsafe(48)
                request = {'vh': hashlib.sha256(verifier.encode()).hexdigest(), 'dev': 'IBOX Website'}
                official = body.get('method') != 'bot'
                code, result = upstream('oidc/start' if official else 'login/start', request, ip=ip)
                if code != 200 and official and result.get('fallback'):
                    code, result = upstream('login/start', request, ip=ip)
                if code != 200:
                    return self.send(code, {'error': 'login_unavailable'})
                url = urlsplit(result.get('url', ''))
                if url.scheme != 'https' or url.hostname not in ('oauth.telegram.org', 't.me'):
                    return self.send(502)
                cookie = secrets.token_urlsafe(32)
                with LOCK:
                    PENDING[hashlib.sha256(cookie.encode()).hexdigest()] = {'exp': now + 600,
                        'nonce': result['nonce'], 'verifier': verifier, 'busy': False}
                return self.send(200, {'url': result['url'], 'code': result.get('code', ''), 'ttl': 600},
                                 {'Set-Cookie': self.cookie_header(cookie, 600)})
            if path == '/api/auth/poll':
                key = self.cookie()
                with LOCK:
                    pending = PENDING.get(key)
                    if not pending or pending['exp'] <= now:
                        return self.send(410, {'error': 'expired'})
                    if pending['busy']:
                        return self.send(202, {'state': 'wait'})
                    pending['busy'] = True
                try:
                    code, result = upstream('login/poll', {'nonce': pending['nonce'], 'v': pending['verifier']}, ip=ip)
                    if code != 200:
                        return self.send(code, {'state': result.get('state', 'wait'), 'error': 'login_failed' if code != 202 else None})
                    if not result.get('token') or not result.get('user', {}).get('id'):
                        return self.send(502)
                    user = {k: result['user'].get(k) for k in ('id', 'first_name', 'username')}
                    cookie = secrets.token_urlsafe(32)
                    with LOCK:
                        PENDING.pop(key, None)
                        SESSIONS[hashlib.sha256(cookie.encode()).hexdigest()] = {'exp': now + TTL, 'user': user, 'token': result['token']}
                    return self.send(200, {'user': user}, {'Set-Cookie': self.cookie_header(cookie)})
                finally:
                    with LOCK:
                        pending['busy'] = False
            if path == '/api/auth/logout':
                with LOCK:
                    session = SESSIONS.pop(self.cookie(), None)
                    PENDING.pop(self.cookie(), None)
                if session:
                    upstream('logout', {}, token=session['token'], ip=ip)
                return self.send(200, {'ok': True}, {'Set-Cookie': self.cookie_header('', 0)})
            return self.send(404)
        except (OSError, ValueError, http.client.HTTPException, KeyError):
            return self.send(502, {'error': 'temporarily_unavailable'})

    def do_HEAD(self):
        self.do_GET()

    def do_GET(self):
        path = unquote(urlsplit(self.path).path)
        try:
            if path == '/api/health':
                return self.send(200, {'ok': True})
            if path == '/api/session':
                session = self.session()
                return self.send(200, {'user': session['user'] if session else None})
            if path == '/api/releases':
                return self.send(200, catalog())
            if path == '/api/changelog':
                from urllib.parse import parse_qs
                lang = parse_qs(urlsplit(self.path).query).get('lang', ['fa'])[0]
                lang = lang if lang in ('fa', 'en') else 'en'
                doc = catalog()
                version = doc.get('active') or (doc['versions'][0]['version'] if doc['versions'] else '')
                if not VERSION.fullmatch(version):
                    return self.send(404)
                notes = MIRROR / version / (version + '.' + lang + '.txt')
                if not notes.is_file():
                    return self.send(404)
                return self.send(200, {'text': notes.read_text(encoding='utf-8-sig')[:20000]})
            if path.startswith('/download/'):
                return self.send(401 if not self.session() else 404, {'error': 'download_ticket_required'})
            if path.startswith('/get/'):
                session = self.session()
                if not session:
                    return self.send(401, {'error': 'telegram_login_required'})
                token = path.removeprefix('/get/')
                key = hashlib.sha256(token.encode()).hexdigest()
                with LOCK:
                    ticket = TICKETS.get(key)
                    if not ticket or ticket['exp'] <= time.time():
                        return self.send(410, {'error': 'download_expired'})
                    if ticket['owner'] != self.cookie():
                        return self.send(403)
                    version, name = ticket['version'], ticket['name']
                code, _ = upstream('sessions', {}, token=session['token'], ip=self.headers.get('X-Real-IP', self.client_address[0]))
                if code != 200:
                    if code == 401:
                        with LOCK:
                            SESSIONS.pop(self.cookie(), None)
                    return self.send(401 if code == 401 else 503, {'error': 'session_unavailable'})
                file = MIRROR / version / name
                if file.is_file():
                    return self.send(200, {}, {'X-Accel-Redirect': '/_protected/' + version + '/' + name,
                        'X-IBOX-Transfer': key,
                        'Content-Disposition': 'attachment; filename="' + name + '"'})
                return self.send(503, {'error': 'mirror_sync_pending'})
            if path.startswith('/api/'):
                return self.send(404)
            file = (PUBLIC / (path.lstrip('/') or 'index.html')).resolve()
            if not file.is_relative_to(PUBLIC.resolve()) or not file.is_file():
                return self.send(404)
            data = file.read_bytes()
            self.send_response(200)
            self.send_header('Content-Type', (mimetypes.guess_type(str(file))[0] or 'application/octet-stream') + '; charset=utf-8')
            self.send_header('Content-Length', str(len(data)))
            self.end_headers()
            if self.command != 'HEAD':
                self.wfile.write(data)
        except (OSError, ValueError, http.client.HTTPException):
            return self.send(503, {'error': 'temporarily_unavailable'})


if __name__ == '__main__':
    ThreadingHTTPServer(('127.0.0.1', int(os.environ.get('IBOX_WEB_PORT', '8796'))), Handler).serve_forever()
