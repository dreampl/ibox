# Android review harness

This file-command bridge is compiled only when **all three** conditions hold: `IboxReviewQa=true`, `Configuration=Debug`, and `ApplicationId=com.jacki.vpn.review`. It is excluded from normal Debug and all Release builds. It operates in a separate app sandbox. Never use its synthetic profiles as working VPN servers.

Build with the normal Android SDK and `-p:IboxReviewQa=true -p:ApplicationId=com.jacki.vpn.review -p:EmbedAssembliesIntoApk=true -p:JackiAbiRid=android-arm64`. Install the resulting review APK alongside IBOX, then launch it. Use an x86_64 build for an x86 emulator. No custom targets are required.

Run `python scripts/mobile_review.py --adb <adb-path> --serial <device-serial> --output <local-evidence-folder> --action startup-state`. The bridge accepts commands for two hours after launch; restarting the review app resets that window. Commands and results remain in the review app's private files. Host writes are atomic. `scripts/mobile-review-cases.py` captures theme/language/tab evidence using synthetic data.

`vpn-permission` displays Android's normal permission dialog. Accepting it allows `service-cycle` to exercise five real service/TUN lifecycles, limited to Android Settings; it does **not** establish an internet VPN. `network-probe` independently checks a public HTTPS endpoint and returns only its country code and status, never the public IP. A working server and routing of this review app are required to use that probe as evidence of actual VPN data flow.

Review commands can change review settings and import fixtures, but must not mutate the user's production accounts or configurations. Do not publish screenshots containing real account details. End tests with VPN off and restore temporary device settings. Do not distribute an instrumented APK as a release.
