# Mobile UI review, 2026-12-04

The accepted home reference uses an ice-white background, a blue contour power button, a normal session timer, a compact selected-server card and a floating rounded four-item navigation bar. Dark mode uses the same structure. Earlier earth-horizon and dot-matrix proposals were superseded.

The later Jacki Life reference was inspected from G:/amesterdam/jacki-life/server/static/app.css and its mobile UI, rendered locally with synthetic preview data. Its neutral canvas, white solid cards, larger radii and raised central quick-action button inform the IBOX surfaces and navigation. IBOX retains the approved blue connection control. No personal health records or account files were used.

## Implementation

- Replaced the home composition and navigation control. Home has no scroll container; a shorter layout is selected for small viewports.
- Kept account access, the original music mini app, country selection, smart connection and server details available. Hold the selected-server card for full details.
- Applied shared light/dark colors to surfaces, text, actions and drawers. Settings now has Appearance, Connection, Tools and Account sections.
- Restyled server selection, account subscription cards, rules, automations, family/device controls and the optional phone notification bridge.
- Bundled Vazirmatn Regular and SemiBold v33.003 for Persian and Latin text. Its SIL OFL license is included under Resources/Raw/licenses. Existing font aliases remain compatible with the views.
- Main views stay mounted and measured. Native Invisible retains layout for inactive pages without applying input changes recursively to every row.
- Retained music uses the original WebView document. Playback keeps it alive; a paused hidden document expires after one minute. Explicit close releases it immediately. Unknown playback state is retained rather than risking interruption.

## Validation

- Shared unit suite: 859 passed, zero failures.
- Android API 35 x86_64 emulator: light and dark home, theme drawer, main navigation, server list with a long fixture name, subscription empty state, settings categories and onboarding welcome/swipe were exercised.
- Nine consecutive warm navigation calls completed without recreating the four main views. Measurements cover the UI state change, not frame presentation or physical-device performance.
- Offline audio fixture: leaving and reopening retained the same document and playback; pause while hidden allowed idle cleanup. The fixture and command harness are debug-review-only and are not included in the normal build.
- Windows and Linux compilation of the earlier shared motion/account changes passed without warnings or errors.

Review screenshots are stored locally under C:/IBOX-artifacts/mobile-ui-2.3.11. These are actual emulator captures, separate from the generated design proposals.

## Review limits

This is an implementation review, not a public release. No physical Android device was attached. The emulator's example server profiles are deliberately unreachable; they cannot validate a live VPN connection. Real Telegram authentication and signed-in family operations require the user's account. Client protocol-return support does not by itself deploy a server-side browser redirect.
