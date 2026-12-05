# IBOX Linux terminal — 2.3.8

## Install and enable live control

On Debian/Ubuntu x64:

```bash
sudo apt install ./ibox_2.3.8_amd64.deb
jackivpn gui
```

Portable:

```bash
mkdir -p "$HOME/Apps/ibox-2.3.8"
tar -xzf ibox-2.3.8-linux-x64.tar.gz -C "$HOME/Apps/ibox-2.3.8"
"$HOME/Apps/ibox-2.3.8/opt/jackivpn/jackivpn" gui
```

For the portable copy replace `jackivpn` below with its full executable path. Keep the app running, open **Settings → General → AI agents**, enable **Allow agent control**, then enable **Allow changes** for writes. Run the app and terminal as the same Linux user, without sudo. The control channel is local to that user, not a network management port.

## Animated interactive shell

```bash
jackivpn shell
jackivpn shell --no-animation
jackivpn shell --no-animation --no-color
IBOX_NO_ANIMATION=1 jackivpn shell
NO_COLOR=1 jackivpn shell
```

The terminal has a large IBOX wordmark, blue prompt and an animated waiting indicator while a request is outstanding. It does not invent progress percentages. `--no-color` removes color; use `--no-animation` to also remove motion. Redirection automatically suppresses the banner, prompts and animation. On a machine without a graphical display, launching `jackivpn` without arguments from an interactive terminal opens this shell.

Enter commands without the `jackivpn ctl` prefix:

```text
ibox › status
ibox › servers NL
ibox › connect "Netherlands premium"
ibox › disconnect
ibox › help
ibox › exit
```

`exit`, `quit` and Ctrl+D leave the shell without disconnecting the app's VPN. Ctrl+C stops the shell process; use `disconnect` to stop the VPN. `clear` clears a color-enabled terminal. No command history is written to disk. Single/double quotes support names with spaces and config URLs. This is not Bash: no variable expansion, command substitution, pipelines, wildcards or system-command execution. Commands must fit on one line.

## Live commands

Use these inside the shell or after `jackivpn ctl`. Add `--json` to request JSON on success.

| Command | Behavior |
| --- | --- |
| `status` | Connection, server, mode, latency |
| `overview` | JSON snapshot including usage today, traffic mode, network and company VPN |
| `servers [FILTER]` | Server IDs, names, protocols and health; optional name filter |
| `connect --smart` | Smart selection and connection |
| `connect "NAME OR ID"` | Connect/switch to a specific server |
| `connect` | Connect using the current selection |
| `disconnect` / `cancel` | Disconnect or cancel a connection attempt |
| `mode tun` / `mode proxy` | Mode for the next connection; does not change the current connection |
| `traffic normal\|eco\|gaming\|streaming\|work` | Traffic policy; normal still allows the app's automatic policies |
| `dualvpn on` / `dualvpn off` | Enable/disable the company VPN previously configured in Routing |
| `subscriptions` | Subscription IDs, names, enabled state, counts and last update |
| `subscription add "URL" ["NAME"]` | Add and fetch a subscription |
| `subscription refresh "ID"` | Refresh one subscription |
| `subscription remove "ID" --yes` | Delete subscription and its servers; explicit `--yes` required |
| `import "CONFIG-LINK"` | Import config text/link; returns imported/skipped counts |
| `rules` | Ordered routing rules; first match wins |
| `rule add NAME direct\|proxy\|block [OPTIONS]` | Add a rule; at least one condition required |
| `rule remove ID` | Delete a rule by ID |
| `dns` | DNS configuration and current resolver |
| `dns smart` / `dns system` | Smart resolver or network DNS |
| `dns manual ADDRESS [--doh HOST]` | Custom DNS, optionally with a DoH hostname |
| `speedtest` | Download/upload/ping through the VPN |
| `help` | Built-in reference |

Library commands were added for Linux in this version. Subscription listing never returns secret URLs or config credentials. Requests must fit within the local channel's 64 KiB line limit; use standalone file import for larger files. Reopen the relevant app page if its list needs refreshing after a CLI change.

```bash
jackivpn ctl status --json
jackivpn ctl connect --smart
jackivpn ctl subscriptions --json
jackivpn ctl subscription add 'https://provider.example/sub/YOUR_TOKEN' 'My subscription'
jackivpn ctl subscription refresh 'SUBSCRIPTION_ID'
jackivpn ctl subscription remove 'SUBSCRIPTION_ID' --yes
jackivpn ctl import 'vless://YOUR_CONFIG_LINK'
jackivpn ctl rule add 'Claude via VPN' proxy --domain claude.ai,anthropic.com
jackivpn ctl rule add 'Local subnet' direct --ip 192.168.0.0/16
jackivpn ctl dns system
jackivpn ctl traffic gaming
jackivpn ctl disconnect
```

Rule conditions: `--domain a.com,b.com`, `--ip 192.168.0.0/16,10.0.0.0/8`, `--app EXECUTABLE`. Process matching depends on Linux connection mode and core support. Earlier matching rules and the final route still determine routing; adding a rule does not override earlier matches.

For scripts, prefer one-shot commands:

```bash
jackivpn ctl status --json > ibox-status.json
if jackivpn ctl connect --smart; then
    echo 'Connected'
else
    echo 'Connection failed' >&2
fi
```

`ctl` exit codes: **0** success, **1** application/permission/operation failure, **2** invalid command, **3** app unavailable or control off. Errors go to stderr; `--json` does not change error formatting. Interactive shell exit returns the last command's code.

## Standalone commands without the GUI

Close the GUI first before editing its data through standalone commands. Do not run multiple standalone instances concurrently; use `ctl` for changes while the GUI is running.

```bash
jackivpn add 'https://provider.example/sub/YOUR_TOKEN' 'My subscription'
jackivpn import '/home/USER/Downloads/configs.txt'
jackivpn import 'vless://YOUR_CONFIG_LINK'
jackivpn update
jackivpn list
jackivpn connect 1
jackivpn connect --tun
jackivpn connect 1 --no-desktop-proxy
```

`update` refreshes subscriptions, not the installed app. `list` uses numbered servers; these numbers are not IDs accepted by `ctl`. `connect` without a number selects smart mode. The standalone process owns the connection: keep it open and use Ctrl+C to disconnect. Default proxy mode uses `127.0.0.1:10808` and configures the GNOME proxy; `--no-desktop-proxy` skips the GNOME setting. TUN requires the package's network permissions/system authorization. Legacy `remove-subscription N` refers to subscription order, not server numbers; prefer live ID-based deletion to select precisely.

## Updates, account login and MCP

App upgrades and Telegram login use the GUI; this release has no shell command for Telegram login or unattended application installation. The update panel checks the app repository and falls back to GitHub when unavailable; the running DEB/portable copy determines the package type. Closing the panel preserves download state; DEB installation requires OS authorization.

Outside the interactive shell:

```bash
jackivpn mcp
# Equivalent:
jackivpn ctl mcp
```

MCP uses stdin/stdout without the logo or animation. Configure an MCP client with command `jackivpn` and argument `mcp`. `jackivpn ctl hook claude` and `jackivpn ctl hook codex` consume their tools' hook payloads; they must run outside the interactive shell.

## Troubleshooting

- App unavailable: open the app, enable agent control, check both processes belong to the same Linux user.
- Read-only error: enable **Allow changes**.
- Invalid traffic mode: use `normal`, `eco`, `gaming`, `streaming` or `work`.
- Missing subscription: read its exact ID using `subscriptions`.
- Help: `jackivpn --help` and `jackivpn ctl help`.
- Data: `~/.local/share/jackivpn/`; logs: its `logs` directory. Close the app and standalone connection before moving or editing data. These files contain private account data.

Connection, subscription library, imports, routing rules, DNS and traffic policy are exposed here. Telegram accounts, family management, remote devices, Bluetooth and all visual settings remain in the GUI.

[راهنمای کامل فارسی](linux-shell.fa.md)
