# UxPlay 1.74 log fixtures (`248d3c2`)

Real stdout + stderr from `uxplay.exe` built at UxPlay commit `248d3c270addc999dca151b765c7ba4868627d46`, recorded in F0.1, F0.2 and F0.3 on Windows 11 with an iPhone 15 Pro Max (iOS 27.2.1).
`UxPlayLogParser` rules must come from these files (AGENTS.md rule 4). If you upgrade the engine, re-record them.

## Redaction

Personal data is replaced with consistent placeholders: same value, same placeholder in every file.

| Real value | Placeholder |
|---|---|
| Phone name | `Test User’s iPhone` (typographic apostrophe kept, as iOS sends it) |
| MAC addresses / `deviceID` | `02:00:00:00:00:0N` (`…01` = this PC, `…02` = the phone's deviceID, `…03` = the phone's Wi-Fi MAC) |
| Local IPv4 addresses | `192.0.2.N` (`.1` = this PC, `.2` = the phone) |
| UUIDs | `00000000-0000-4000-8000-00000000000N` |
| `DACP-ID` | `000000000000000N` |
| Windows user name | `user` |
| Pairing public key `pk` (plist `<data>`) | 32 bytes of `0x01`, base64, original line wrapping kept |
| Session IV `eiv` (plist `<data>`) | 16 bytes of `0x02`, base64 |
| `streamConnectionID` | `1111111111111111111` (same 19-digit length, same value in the plist and the SETUP log line) |

No other changes, except where a file notes otherwise below. `ekey` is left as recorded: it is encrypted for that one session.
`pwsh ./scripts/check-fixture-redaction.ps1` (or Windows PowerShell 5.1) fails if any fixture holds a value outside this table; it prints locations only, never values.

## Files

| File | Args / environment | What happens | How it ends |
|---|---|---|---|
| `start-idle.txt` | `-n iMirror -nh -p -fps 60 -FPSdata -vd d3d11h264dec -vc d3d11convert -vs d3d11videosink -as wasapisink`, `GST_DEBUG=2,decodebin*:4,h264parse:4` | Engine starts and advertises; no client | Killed by the spike script (no shutdown lines) |
| `connect-rotate-engine-killed.txt` | `-n iMirror -nh -p -fps 60 -FPSdata -vs d3d11videosink -as wasapisink`, `GST_DEBUG=2,decodebin*:4,h264parse:4` | Connect → ~2 min of scrolling and video → one rotation portrait → landscape | Engine killed while streaming (no shutdown lines). **`-FPSdata` plist dumps removed**, since the release profile never passes `-FPSdata` |
| `connect-window-closed.txt` | `-n iMirror -nh -p -fps 60 -vs d3d11videosink -as wasapisink`, no `GST_DEBUG` (= release profile) | Connect → streaming (a rotation happened but is **not** visible in the log) | Video window closed with its X button → pipeline error → `Connection closed` → engine stopped from the console (`Stopping RAOP Server...`) |
| `debug/connect.txt` | Same as above plus `-d` | Connect → streaming with full debug output | Cut off: the process was killed by the agent's sandbox. No shutdown lines |
| `connect-rotate-disconnect-from-phone.txt` | `-n iMirror -nh -p -fps 60 -vs d3d11videosink -s 1290x2796@60 -as wasapisink`, `GST_DEBUG=h264parse:4`. Note: the release profile keeps the default `-s` (Chesen, 2026-12-11), so the 1290x2796 / 1290x596 sizes here are not what the app will see by default. The log lines are the same | Connect (portrait 1290x2796) → rotations landscape 1290x596 ↔ portrait → **Stop Mirroring on the phone** | Ends right after the disconnect lines; engine still running |
| `session-disconnect-reconnect-lock.txt` | Same as above | The file above, then reconnect → phone locked ~17 s and unlocked → reconnect step left waiting → the connection closes on its own after ~3 min | Engine killed (no shutdown lines) |

The phone name's apostrophe was garbled (`ÔÇÖ`) in the two F0.1 captures by the PowerShell console code page. It is normalized to the UTF-8 placeholder.

## Not recorded yet

`wifi-drop` and `second-device-attempt` (skipped in the session), and a `-d` variant of the F0.3 session. Optional; see `docs/spike-results.md`, F0.3.
