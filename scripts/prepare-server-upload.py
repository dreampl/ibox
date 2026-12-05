"""Assemble built release files into the relay panel's flat upload directory.

Requires Python cryptography. Private signing material is never copied to output.
"""
import argparse
import base64
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import re
import shutil
import zipfile

from cryptography.exceptions import InvalidSignature
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec, utils


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--release', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--base-url', default='https://sub.jackidrive.ir:2083/sub/_dl/ibox')
    parser.add_argument('--key', type=Path, default=Path.home() / '.jackivpn/update-signing-key.pem')
    args = parser.parse_args()
    root = Path(__file__).resolve().parent.parent
    version = re.search(r'<Version>([^<]+)</Version>', (root / 'Directory.Build.props').read_text()).group(1)
    source = args.release.resolve()
    out = args.out.resolve()
    if out == source or source in out.parents or out in source.parents:
        raise ValueError('Use independent release and output directories.')
    if out.exists() and any(out.iterdir()):
        raise ValueError('Output directory must be empty; existing bundles are not overwritten.')
    archive = out.parent / f'IBOX-{version}-server-upload.zip'
    if archive.exists():
        raise FileExistsError(archive)
    base = args.base_url.rstrip('/')
    if base != 'https://sub.jackidrive.ir:2083/sub/_dl/ibox':
        raise ValueError('Base URL must match the deployed relay repository.')
    public_pem = re.search(r'-----BEGIN PUBLIC KEY-----.*?-----END PUBLIC KEY-----',
                          (root / 'src/JackiVpn.Domain/ProductInfo.cs').read_text(), re.S).group(0)
    public = serialization.load_pem_public_key(public_pem.encode())
    private = serialization.load_pem_private_key(args.key.read_bytes(), password=None)
    if private.public_key().public_numbers() != public.public_numbers():
        raise ValueError('Signing key does not match the public key pinned in IBOX.')
    if not isinstance(private, ec.EllipticCurvePrivateKey) or not isinstance(private.curve, ec.SECP256R1):
        raise ValueError('Expected ECDSA P-256 key.')

    def asset(name):
        path = source / name
        if not path.is_file() or not 0 < path.stat().st_size <= 450 * 1024**2:
            raise ValueError(f'Missing or oversized installer: {name}')
        with path.open('rb') as stream:
            digest = hashlib.file_digest(stream, 'sha256').hexdigest()
        return {'url': f'{base}/{version}/{name}', 'sha256': digest, 'size': path.stat().st_size}

    abis = ('arm64-v8a', 'armeabi-v7a', 'x86_64')
    feed = {
        'schemaVersion': 1, 'version': version,
        'published': datetime.now(timezone.utc).isoformat(), 'mandatory': False,
        'notes': {lang: (root / f'release-notes/{version}.{lang}.txt').read_text(encoding='utf-8-sig').strip()
                  for lang in ('en', 'fa')},
        'windows': asset(f'IBOX-{version}-win-x64.msi'),
        'android': {abi: asset(f'IBOX-{version}-android-{abi}.apk') for abi in abis},
        'linux': {'deb': asset(f'ibox_{version}_amd64.deb'),
                  'tar.gz': asset(f'ibox-{version}-linux-x64.tar.gz')},
        'ibar': asset(f'IBAR-{version}-win-x64.msi'),
        'androidEnhanced': {abi: asset(f'IBOX-{version}-android-{abi}-enhanced.apk') for abi in abis},
    }
    installers = [feed['windows'], feed['ibar'], *feed['android'].values(),
                  *feed['linux'].values(), *feed['androidEnhanced'].values()]
    data = json.dumps(feed, ensure_ascii=False, indent=2).encode('utf-8')
    if len(data) > 64 * 1024:
        raise ValueError('Feed exceeds client size limit.')
    der = private.sign(data, ec.ECDSA(hashes.SHA256()))
    r, s = utils.decode_dss_signature(der)
    signature = r.to_bytes(32, 'big') + s.to_bytes(32, 'big')
    public.verify(der, data, ec.ECDSA(hashes.SHA256()))
    try:
        public.verify(der, data + b' ', ec.ECDSA(hashes.SHA256()))
    except InvalidSignature:
        pass
    else:
        raise ValueError('Tampered feed was accepted.')
    out.mkdir(parents=True, exist_ok=True)
    for item in installers:
        name = item['url'].rsplit('/', 1)[1]
        shutil.copy2(source / name, out / name)
        with (out / name).open('rb') as stream:
            if hashlib.file_digest(stream, 'sha256').hexdigest() != item['sha256']:
                raise ValueError(f'Copy integrity failure: {name}')
    for name in ('INSTALL-EN.txt', 'INSTALL-FA.txt', 'THIRD_PARTY_NOTICES.txt'):
        shutil.copy2(source / name, out / name)
    for lang in ('en', 'fa'):
        shutil.copy2(root / f'release-notes/{version}.{lang}.txt', out / f'{version}.{lang}.txt')
    shutil.copy2(root / f'docs/CHANGELOG-{version}.md', out / f'CHANGELOG-{version}.md')
    shutil.copy2(root / f'docs/SERVER-UPLOAD-{version}-FA.md', out / 'UPLOAD-FA.md')
    (out / 'latest.json').write_bytes(data)
    (out / 'latest.json.sig').write_text(base64.b64encode(signature).decode(), encoding='ascii')
    sums = []
    for path in sorted(out.iterdir()):
        with path.open('rb') as stream:
            sums.append(f'{hashlib.file_digest(stream, "sha256").hexdigest()}  {path.name}')
    (out / 'SHA256SUMS.txt').write_text('\n'.join(sums) + '\n', encoding='ascii')
    with zipfile.ZipFile(archive, 'w', compression=zipfile.ZIP_STORED) as bundle:
        for path in sorted(out.iterdir()):
            bundle.write(path, path.name)
    with zipfile.ZipFile(archive) as bundle:
        if bundle.testzip() is not None:
            raise ValueError('ZIP validation failed.')
    with archive.open('rb') as stream:
        archive_hash = hashlib.file_digest(stream, 'sha256').hexdigest()
    archive.with_suffix('.zip.sha256.txt').write_text(f'{archive_hash}  {archive.name}\n', encoding='ascii')
    print(json.dumps({'version': version, 'installers': len(installers), 'signature': 'verified; tamper rejected',
                      'folder': str(out), 'zip': str(archive), 'zipBytes': archive.stat().st_size}, indent=2))


if __name__ == '__main__':
    main()
