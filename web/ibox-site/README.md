# IBOX website

Live: **https://ibox.jackidrive.ir**. Source belongs to `dreampl/ibox`, under `web/ibox-site`.

## Experience

Persian by default, with an English switch and correct RTL/LTR layout. GSAP 3.14.2, ScrollTrigger and ScrollSmoother are vendored locally. The landing page opens with a short vector loading sequence and has a dotted globe, an interactive connection preview, three scroll-linked product scenes, IBAR/music/family sections, selectable Windows/Linux/Android previews, a workplace-routing section, platform downloads, release notes and an FAQ. The scroll story has been shortened to reduce empty scrolling. Preview connection metrics are sample data, clearly labeled. Reduced-motion preferences show the complete story without pinned animation; phones retain native scrolling.

The design uses the supplied Velarc and HomeWebSite sites as references for large typography, generous spacing and a scroll-led feature story. It does not copy their content or assets.

## Downloads and identity

- The catalog reads `/var/www/ibox-dl/ibox/releases.json`, maintained by the existing GitHub mirror. No release version is hardcoded in the UI. The frontend refreshes every 30 seconds while visible and on return to the tab. A changed mirror catalog invalidates the server cache immediately.
- If that catalog is unavailable, the gateway queries the public `dreampl/ibox` GitHub Releases API. Only recognized IBOX MSI/APK/DEB/tar.gz names are offered. IBAR has its own linked website.
- `POST /api/auth/start` creates a verifier on the server, starts the relay’s Telegram OIDC flow, and falls back to the existing bot handshake when OIDC is unconfigured. Users may explicitly choose the bot.
- `POST /api/auth/poll` trades an approved challenge for a website session. The verifier and upstream bearer token never reach JavaScript. No Telegram bot secret is copied into this project.
- Cookie: `__Host-ibox_web`, `Secure`, `HttpOnly`, `SameSite=Lax`, 12-hour expiry. Session keys are stored as SHA-256 hashes in memory. Restarting the gateway requires users to sign in again.
- `POST /api/download/ticket` requires a valid session and a catalogued, mirrored installer. It generates a random, 30-minute, session-bound `/get/<token>` link. A different signed-in user cannot use the link.
- `/get/<token>` verifies the cookie owner and upstream session, then uses nginx `X-Accel-Redirect` to an `internal` file location. Files remain resumable.
- nginx sends a private `post_action` callback after delivery with status, body bytes and range. A full successful GET consumes the ticket; HEAD and interrupted downloads do not. Completed single-byte ranges are merged, and the ticket is consumed once the entire file has been sent. Multipart range responses do not consume the ticket until a complete supported transfer is recorded or the ticket expires.
- “Completed” means nginx finished sending the file, not proof that a client saved it to disk. Clients may request another ticket while still signed in. Tickets are temporary and disappear after 30 minutes or a gateway restart.
- Catalog fallback can show GitHub versions, but ticketed downloads wait for the file to be present on the relay. The website does not redirect ticketed downloads to a public GitHub asset, because it could not detect completion or invalidate that external URL.
- Cross-origin POSTs, oversized bodies, traversal paths, unknown files, forged/expired/revoked sessions and rapid login attempts are rejected.
- Signing in confirms control of a Telegram account. It is not a legal KYC check.

**Boundary:** authentication gates downloads through this website. Existing public GitHub release assets and the app’s existing public update feed remain accessible through their original addresses. Making those globally private would require a separate repository/update-distribution change and is not done by this website.

## Run locally

Python 3.10+ standard library, no package installation or frontend build required:

```powershell
$env:IBOX_WEB_ORIGIN='http://127.0.0.1:8796'
python web/ibox-site/server.py
```

Set `IBOX_MIRROR` to a local release mirror directory for relay catalog/release-note previews. Without it, the GitHub catalog fallback is exercised. Local Telegram authentication requires the relay upstream; the standalone preview does not fake an authenticated account.

```powershell
cd web/ibox-site
python -m unittest -v test_server.py
```

The twelve tests use an isolated fake upstream and temporary catalog, never real Telegram identities. They cover authentication, proof-verifier handling, pending/one-use flow, cookie flags, download authorization, revocation, logout, expiry, path validation, catalog filtering, origin checks and login rate limiting.

## Production

- Relay: existing main server, `193.151.151.14`.
- Website files: `/opt/ibox-web`.
- Gateway: `ibox-web.service`, user `www-data`, loopback `127.0.0.1:8796`.
- Existing identity service: loopback `127.0.0.1:8090`, unchanged.
- nginx vhost: `/etc/nginx/sites-available/ibox-web`, ports 80/443/2083.
- DNS: dedicated Cloudflare-proxied A record `ibox.jackidrive.ir` pointing to the relay. Existing DNS records were not changed.
- TLS: Let’s Encrypt, `/etc/letsencrypt/live/ibox.jackidrive.ir`; existing certbot renewal timer.

From a staged copy containing `public/`, `server.py`, `deploy/`:

```bash
bash deploy/install.sh
```

The installer backs up replaced files, checks Python/nginx syntax, starts only the website gateway and reloads nginx. It does not restart the VPN cores, bot or dashboard. Deployment backup from the first install: `/root/backup-ibox-web-20261215-095224`.

Disable a newly installed site:

```bash
systemctl disable --now ibox-web
unlink /etc/nginx/sites-enabled/ibox-web
nginx -t && systemctl reload nginx
```

For an update rollback, restore the corresponding backed-up `/opt/ibox-web`, nginx config and service unit, then restart only `ibox-web` and reload nginx after `nginx -t`.

## Assets

- `app-icon.svg`: existing IBOX application identity.
- `world.json`: land dots converted from the app’s public-domain Natural Earth world mask.
- Vazirmatn: bundled locally; SIL Open Font License in `assets/OFL-Vazirmatn.txt`.
- GSAP: unmodified distribution with copyright/license headers; upstream README and license link bundled in `assets/vendor/GSAP-README.md`.
- No analytics, advertising pixels, external font or animation CDN is added by this site. Cloudflare may apply its existing zone-level features.

## Link preview

The initial HTML includes Persian Open Graph title/description, a public absolute PNG URL, image MIME type, 1200 × 630 dimensions and alt text, plus a large-image Twitter card. `public/assets/ibox-share-v1.png` uses the original IBOX vector logo and can be regenerated with `python build_share_image.py` (development-only dependency: PyMuPDF). The production service needs no image-rendering dependency. The image is deliberately public so Telegram can fetch it before a user signs in. Both the public page and PNG returned HTTP 200 with the Telegram crawler user agent during verification on 2026-12-15. Telegram may retain previews for previously shared links in its own cache.

`https://ibox.jackidrive.ir/app/` is a separate, public share URL for users affected by the old root preview cache. Run `python build_share_page.py` after editing homepage HTML to refresh its static copy. The share page has its own `og:url` and retains the root canonical link for search engines. Both routes open the full website. Cache removal for the original root URL must be requested within Telegram (e.g. through `@WebpageBot`); a server deployment cannot invalidate Telegram's stored preview by itself.

## Verification on 2026-12-15

- Twelve gateway tests passed, including immediate catalog cache invalidation after a panel catalog change.
- Python compilation and JavaScript syntax check passed.
- Desktop and 390px mobile layouts inspected in the browser; no page-wide horizontal overflow in the checked mobile layout.
- Live HTTPS page, relay catalog and official Telegram challenge loaded successfully.
- Ticket generation without login: 401; direct internal-file URL: 404.
- `test_nginx_delivery.py` passed using an isolated nginx process and temporary files: complete GET consumed its ticket, HEAD preserved it, reuse returned 410, two partial ranges resumed and consumed the ticket only when coverage was complete. The test uses its own PID/error-log files and loopback port; it must not use the production nginx PID file.
- A real user’s final Telegram approval and resulting download still need a user-controlled account check; no real identity was impersonated during testing.
