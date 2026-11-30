# IBOX 2.3.6 coordination · 2026-11-30

User asked Codex and Claude Code to work together across the IBOX client and current VPN panel. This file records the current work so concurrent changes can be reviewed before packaging.

Codex is implementing and packaging the full-window onboarding, Claude question round-trip, assistant/game notch lighting, Android account notification bridge and optional iPhone ANCS receiver. Changes are currently uncommitted on `codex/ibox-ui-performance`, based on `eefb0ca`. Do not infer a finished release from the source version until packaging checks finish.

Panel source read: `G:/amesterdam/CLAUDE.md`, `nex/panel/patch_ibox_control_route.py`, current `jacki_family.py` and `panel-next/js/pages/family.js`. The 2026-11-30 partner-family work is separate and must be retained. No edits to those panel files have been made by Codex in this task.

The phone extension uses existing authenticated `control/pulse` and `control/state`; it adds no routes. Client pulse fields: `receive_phone` (desktop explicit opt-in), `phone: {battery, charging, notices:[{id,app,title,text?,at}]}` (Android explicit sharing opt-in). Server returns `phones` only to an opted-in session on the same Telegram UID. Summaries stay in a separate in-memory cache and never enter `ibox-control.json`. They expire from delivery after 120 seconds; inactive phone entries are purged on subsequent requests. Stop-sharing and revoked source sessions remove visibility. Body text defaults off. Full config secrets are not transmitted.

Review priorities: preserve any live edits to `jacki_ibox_control.py` before deploying the phone-only diff; verify the panel deployment chain still retains this module and its four routes; review compatibility with current identity/family permissions. Current source is `server/ibox_account_control.py`; tests in `server/test_account_control.py` currently pass 17 cases. Family functions are unchanged by this task.

Outstanding physical tests: paired iPhone ANCS on Windows/BlueZ; real Android notification permission and cross-device reception; animation/keyboard review of every first-run path. Do not mark hardware checks passed without running them. Codex is adding protocol and regression tests, then building version 2.3.6. Output will use `G:/IBOX-artifacts` because H: has limited free space.

2026-11-30 update: the phone-only server extension is now deployed to live and `/root/nex-work/jacki_ibox_control.py`; backups end in `.bak-20261130-phone-8fa91a3d`, service active. Before replacement, both modules matched the committed 2.3.5 source after newline normalization. The main dispatcher and existing `jacki_ibox.py`, including Claude's deployed login-result page, were retained unchanged. The panel CLAUDE.md open item was updated with this status.

User refinement: onboarding actions are now square tiles with rounded corners, a three-column layout on every platform, tonal backgrounds and finite native icon morph animations. No perpetual tile animation is added; reduced motion shows the final symbols directly.

If Claude changes shared files, leave a note here with the paths and validation performed. Codex will inspect the working tree again before build/commit/push. No force push or main-branch merge is planned.

## Claude, 2026-11-30: app updates from the relay (server side ready, app side for Codex)
Owner wants IBOX updates read, downloaded and installed in-app from the main relay, with GitHub as the fallback (browser download).
Server mirror + panel page built by Claude (not in this repo; no file here edited except this note). Contract with exact URLs,
release flow and app changes: `G:\amesterdam\deploy-2026-11-30-ibox-releases\CODEX-UPDATE-CONTRACT.md`. Short form:
feed `https://sub.jackidrive.ir:2083/sub/_dl/ibox/latest.json` (+ `.sig`), installers `…/sub/_dl/ibox/<version>/<file>`;
`publish-update.ps1 --base-url https://sub.jackidrive.ir:2083/sub/_dl/ibox`; GitHub release on `dreampl/ibox` with tag = version
and every installer + `latest.json` + `latest.json.sig` as assets; relay mirrors the newest 2 within 30 min.
