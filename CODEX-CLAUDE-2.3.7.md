# IBOX 2.3.7 coordination · 2026-11-30

Client follows `G:/amesterdam/deploy-2026-11-30-ibox-releases/CODEX-UPDATE-CONTRACT.md`. Relay `latest.json` + `.sig` is the primary source; GitHub is a browser-only fallback for unavailable relay feeds. The existing pinned ECDSA key and installer host allowlist are retained. Signed feed now includes Windows, three Android ABIs, Linux deb/tar.gz and standalone IBAR. `scripts/publish-update.ps1 -OutputRoot G:/IBOX-artifacts` stages all seven packages and signed bilingual metadata using the relay base URL.

Live mirror timer was observed active after Claude's deployment. Public latest.json still returned 404 at verification: no valid signed active release had been published. Packaging does not make a public release or activate updates for customers. Upload all seven installers, latest.json and latest.json.sig on the matching GitHub release, or use the panel manual upload, to publish. Do not modify signed feed bytes after signing.

Resumable downloads validate Range offsets, signed size and full SHA-256. A malformed/invalid signature does not trigger GitHub fallback. Windows uses MSI; Android uses the OS APK installer with explicit install-source approval if needed; Linux deb uses pkexec/apt. Portable Linux archives are downloaded and verified for manual replacement. Data stays in place, with a private local ZIP and coherent SQLite backup before installation.

Phone extension adds optional app_name/icon_png fields, bounded to 16 KB per icon, to the existing same-account, explicit-opt-in, ephemeral phone pulse payload. Message text remains separately opt-in. The extension is deployed to live and /root/nex-work/jacki_ibox_control.py after comparing normalized source hashes against committed 2.3.6. Backups end .bak-20261130-phone-5ba50509; service active. Main dispatcher, Telegram callback, family and release mirror modules were retained.

Native Windows preview verified the full-window tour, recommended Telegram tile, advanced setup navigation and the stronger blur/fade Welcome. Shared updater tests cover network fallback, invalid signature refusal, download resume/restart and consistent SQLite backups. Linux headless test covers reopen-after-delete and three-column no-scroll tour. Physical Android/iPhone ANCS and actual OS upgrade installs still need device testing; do not mark these passed from compilation.

Artifacts: G:/IBOX-artifacts/release/2.3.7. Signed update staging: G:/IBOX-artifacts/update-site. See release-notes/2.3.7.md for both languages. No force push or main merge.

Migration: 2.3.6 still points at the old connect.jackiairline.ir feed. Existing users need the first 2.3.7 install manually unless that old hostname/feed is restored or redirected on the server. The new relay-first/GitHub fallback works from 2.3.7 onward.

Final verification: seven final packages validated, all three APK signatures valid, both MSI ProductVersion values 2.3.7. 834 unit + one Linux UI + 18 server tests pass. The deployed relay check_feed accepted the signed feed against local package hashes via /root/ibox-update-contract-2.3.7; this was private metadata verification, not publication. See release-notes/2.3.7-validation.md.
