# UxPlay 1.74 log fixtures (`248d3c2`)

Real stdout + stderr from `uxplay.exe` built at UxPlay commit `248d3c270addc999dca151b765c7ba4868627d46`, recorded in F0.1/F0.2 on Windows 11 with an iPhone 15 Pro Max (iOS 27.2.1).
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

No other changes, except where a file notes otherwise below.

## Files

| File | Args / environment | What happens | How it ends |
|---|---|---|---|
| `start-idle.txt` | `-n iMirror -nh -p -fps 60 -FPSdata -vd d3d11h264dec -vc d3d11convert -vs d3d11videosink -as wasapisink`, `GST_DEBUG=2,decodebin*:4,h264parse:4` | Engine starts and advertises; no client | Killed by the spike script (no shutdown lines) |
| `connect-rotate-engine-killed.txt` | `-n iMirror -nh -p -fps 60 -FPSdata -vs d3d11videosink -as wasapisink`, `GST_DEBUG=2,decodebin*:4,h264parse:4` | Connect → ~2 min of scrolling and video → one rotation portrait → landscape | Engine killed while streaming (no shutdown lines). **`-FPSdata` plist dumps removed**, since the release profile never passes `-FPSdata` |
| `connect-window-closed.txt` | `-n iMirror -nh -p -fps 60 -vs d3d11videosink -as wasapisink`, no `GST_DEBUG` (= release profile) | Connect → streaming (a rotation happened but is **not** visible in the log) | Video window closed with its X button → pipeline error → `Connection closed` → engine stopped from the console (`Stopping RAOP Server...`) |
| `debug/connect.txt` | Same as above plus `-d` | Connect → streaming with full debug output | Cut off: the process was killed by the agent's sandbox. No shutdown lines |

The phone name was garbled (`MehdiÔÇÖs`) in the two F0.1 captures by the PowerShell console code page. It is normalized to the UTF-8 placeholder.

## Not recorded yet

`disconnect-from-phone`, `rotate-back`, `phone-locks`, `wifi-drop`, `second-device-attempt`. The phone-initiated disconnect is planned for the F0.4 prototype session; the rest are optional (see `docs/spike-results.md`, F0.3).
