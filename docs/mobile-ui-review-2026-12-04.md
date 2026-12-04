# Mobile UI review, 2026-12-04

The accepted home reference uses an ice-white background, a blue contour power button, a normal session timer, a compact selected-server card and a floating rounded four-item navigation bar. Dark mode uses the same structure. Earlier earth-horizon and dot-matrix proposals were superseded.

The later Jacki Life reference was inspected from G:/amesterdam/jacki-life/server/static/app.css and its mobile UI, rendered locally with synthetic preview data. Its neutral canvas, white solid cards, larger radii and raised central quick-action button inform the IBOX surfaces and navigation. IBOX retains the approved blue connection control. No personal health records or account files were used.

## Implementation

### Unified section revision

The next review replaces per-page styling with actual MAUI style inheritance. TextBase owns text defaults; Title, Section, Caption, Hint and Value derive from it. ButtonBase owns typography, sizing, focus and disabled states; Primary, Ghost and Pill inherit these. SurfaceBase owns the border vocabulary; Card, InsetCard, HeroCard, input fields and icon tiles derive from it.

SurfaceCard is the reusable themed card control and PageHeading supplies the same title/subtitle structure to the main pages. Setting groups now place their heading inside the shared card and use shared text and icon-tile roles. The server list no longer nests its cards in an unrelated sheet surface. The home has a primary connection panel, a traffic summary and a selected-server card.

The icon renderer converts geometry to a shared 24-unit canvas before scaling, avoiding the clipping seen with native paths smaller than the source geometry. The primary power control uses the same blue family as the other actions.

Measured light-theme contrast on white: body text 16.29:1, secondary text 6.29:1, hint text 5.00:1, primary blue 5.16:1. The light-blue power face uses a dark blue glyph for contrast. These are color calculations, not display-device measurements.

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

## Frameless connection control

The home connection area is transparent. A shared offline land mask is projected onto a large orthographic globe behind the main power control; its soft halo is drawn on the full home canvas. Once connected, the verified exit country determines a 1.9-second shortest-path rotation and a pulsing location marker. Unknown countries and disconnected states have no location marker. The marker is an approximate country location, not the server's exact physical location.

The power control adds a touch ripple, a breathing blue aura, moving face contours and a connection trail. Reduced motion disables decorative loops. The lightweight profile keeps globe rendering limited to country transitions and runs the main button pulse at a lower refresh rate. Both controls stop their timers while the app or home view is inactive. No network map requests or raster assets are needed.

Country focus was exercised with synthetic NL, US, JP and unknown-country inputs through an excluded debug harness; this does not represent a live VPN connection. The normal emulator APK excludes that harness.

Final Android debug build: zero warnings and errors. The frameless light-blue power control was checked at 360×640 dp and the normal emulator viewport. With system animations disabled, the country-focus timer stayed stopped. Animation scales were restored for the review handoff.

## Cinematic connection revision

Power taps start the globe immediately while permission/connection work is pending. The camera accelerates into rotation with an expanding atmosphere, travelling rim light and outgoing wave. A successful connection captures the current camera and takes a 3.4-second smooth arrival to the verified country. Its blue location aura keeps pulsing after arrival. Failed/cancelled attempts return to idle and remove the marker. Country changes never reset the camera abruptly.

Land coordinates are converted to unit vectors once; each rendered frame uses a single rotation basis instead of trigonometry per land dot. Rendering is suspended when home or the app is inactive. Reduced motion uses a static destination.

Validation: seven focused motion tests passed, covering continuity, duplicate busy updates, short-route arrival after long waits, reduced motion, disconnect and missing countries. Android emulator screenshots and a 12-second video exercise a synthetic busy-to-NL sequence, not a live VPN. Background and reduced-motion checks both left the globe timer stopped. Local preview artifacts: C:/IBOX-artifacts/cinematic-2026-12-04.

Signed phone artifact: `C:/IBOX-artifacts/cinematic-2026-12-04/release/2.3.11/IBOX-2.3.11-android-arm64-v8a.apk` (com.jacki.vpn, versionCode 20311, minimum Android 10). APK signature verification passed. SHA-256: `66e2e01063403ba77a40b5ec45cb1117d4fe9f9890c71338e47ac6cb0cd5e08f`. No public release was published.

## Home performance, country selection and account controls

The globe's land is drawn into a reusable 640×640 texture with eight batched native point draws. Projection/rasterization only repeats when the camera or theme color changes, not for a settled location pulse. Thirty overlapping glow circles were replaced with radial paints. The main button's face no longer rebuilds contour paths on every pulse; its aura uses a native, hardware-layered property animation. Its drawing timer runs only during connection work or touch feedback. Repeated state and center notifications no longer invalidate unchanged geometry.

A five-second idle-window sample on the same API35 SwiftShader emulator measured the old home at p50 93 ms / p95 113 ms, an intermediate change at 57 / 77 ms, and the hardware-layer revision at 44 / 69 ms. Janky-frame share in these samples went from 100% to 48.51%. These are short, software-emulated debug-build observations, not a claim of smooth physical-phone performance. Samsung A54 was not connected.

Country choices now appear directly in the server card with flags, selected styling and a full-list drawer when needed. A country connects through the existing country-constrained, relay-first selection. Auto explicitly restores smart connection. The redundant inline picker is hidden while country chips are present. The 360×640 dp home layout and country-selection highlight were checked on the emulator; unreachable fixture configs do not verify a live VPN.

Devices and Nex Family have separate categories. Device cards distinguish online/VPN status, current config, remote connection permissions and account sign-out. Controls explain the effect of disconnecting versus signing out. Family cards separate members, shared usage, per-member cap and permission-gated account creation. Section icons enter briefly; action icons respond to taps without permanent animation loops. Unchanged device snapshots do not rebuild pickers. A synthetic family was rendered through an excluded debug harness; live signed-in family operations were not exercised.

## Temporary Telegram sign-in connection

Server code, unit, configuration example and deployment documentation are in `server/login-tunnel/` and mirrored to `G:/amesterdam/deploy-2026-12-04-ibox-login-tunnel`. Eleven local Python policy/protocol tests passed. The matching HTTP-over-TLS core configuration passed validation with the bundled sing-box binary. Twelve focused country-selection and globe-motion tests passed.

The Android client uses a separately verified core, private loopback credentials, a strict app allow-list and an ownership-checked tunnel teardown. It ends on completion, cancellation or the server-issued deadline. Regular IBOX connections stop the temporary session before taking ownership. Empty app selection cannot fall back to capturing every app. Active Claude holding protection is preserved; users must use the regular VPN when that protection owns the tunnel.

This server component has NOT been deployed or tested through the live relay. The APK leaves it disabled until a verified endpoint is supplied at packaging time. Existing Telegram login remains available in this default build. No live sign-in, public TLS endpoint, real phone or production device-control mutation was tested. No public GitHub release was published.

Updated signed ARM64 APK: `C:/IBOX-artifacts/mobile-fast-control-2026-12-04/release/2.3.11/IBOX-2.3.11-android-arm64-v8a.apk` (58.4 MiB). Signature verification passed. SHA-256: `745ce51fcd15901a1aa329e8680c58ea70e19970c4e13fec3f877ff3125d82c5`. This artifact keeps temporary login tunneling disabled pending server deployment and endpoint verification.
