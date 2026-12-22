# iMirror — Phase 0 Spike Results

> Recorded observations and measurements from Phase 0 (`docs/PLAN.md`).
> Companion docs: [`ARCHITECTURE.md`](ARCHITECTURE.md), [`PLAN.md`](PLAN.md).

---

## F0.1 — Build the UxPlay Engine

**Date:** 2026-12-10
**Device tested:** iPhone 15 Pro Max (`iPhone16,2`, iOS 27.2.1, `AirPlay/1005.13.1`)
**Host OS:** Windows 11 (x86_64), MSYS2 UCRT64 (`C:\msys64`)

### 1. UxPlay Version & Upstream Release Notes

- **Built version:** UxPlay **1.74 (Experimental)** from `master` (no `v1.74` git tag exists yet on `FDH2/UxPlay`).
- **Pinned commit:** `248d3c270addc999dca151b765c7ba4868627d46` (2026-12-10)
- **Source URL:** `https://github.com/FDH2/UxPlay/tree/248d3c270addc999dca151b765c7ba4868627d46`
- **Service discovery:** Built-in minimal `mDNSResponder` (`lib/mdnsd`), compiled by default without Apple Bonjour SDK or Bonjour service.
- **Doc note (for D-006 update after F0):** The latest tagged stable release on `FDH2/UxPlay` is **`v1.73.7`** (2026-09-04) (the docs said `v1.73.6`; corrected after F0.1). `v1.73.7` was not built because 1.74 built and mirrored cleanly without Bonjour.

### 2. MSYS2 UCRT64 Package Versions

Installed/upgraded via `pacman -Syu` (two passes: core update + full system upgrade) followed by UxPlay build/runtime dependencies:

| Package | Version |
|---|---|
| `mingw-w64-ucrt-x86_64-gcc` | `16.2.0-7` |
| `mingw-w64-ucrt-x86_64-cmake` | `4.5.1-2` |
| `mingw-w64-ucrt-x86_64-ninja` | `1.13.2-1` |
| `mingw-w64-ucrt-x86_64-openssl` | `4.1.1-2` |
| `mingw-w64-ucrt-x86_64-libplist` | `2.7.0-4` |
| `mingw-w64-ucrt-x86_64-gstreamer` | `1.28.9-1` |
| `mingw-w64-ucrt-x86_64-gst-plugins-base` | `1.28.9-1` |
| `mingw-w64-ucrt-x86_64-gst-plugins-good` | `1.28.9-1` |
| `mingw-w64-ucrt-x86_64-gst-plugins-bad` | `1.28.9-3` |
| `mingw-w64-ucrt-x86_64-gst-plugins-bad-libs` | `1.28.9-3` |
| `mingw-w64-ucrt-x86_64-gst-libav` | `1.28.9-1` |
| `mingw-w64-ucrt-x86_64-ffmpeg` | `9.1-2` |
| `mingw-w64-ucrt-x86_64-ntldd` | `r73.g0c64024-2` |

### 3. Standalone `engine/` Layout & Size

Assembled per `ARCHITECTURE.md` §10.1 (automated in [`scripts/build-engine.sh`](../scripts/build-engine.sh)):

- `engine/bin/`: **136 files** (`uxplay.exe` + 135 transitive UCRT64 runtime DLLs).
- `engine/lib/gstreamer-1.0/`: **18 curated plugins** (`coreelements`, `app`, `typefindfunctions`, `playback`, `videoparsersbad`, `videoconvertscale`, `videofilter`, `d3d11`, `d3d12`, `autodetect`, `audioconvert`, `audioresample`, `volume`, `level`, `wasapi`, `wasapi2`, `directsound`, `libav`).
- `engine/LICENSES/`: **79 entries** (UxPlay GPL-3.0, `llhttp` MIT, `LGPL-2.1-COPYING.txt`, `GPL-3.0-LICENSE.txt`, per-package license folders from MSYS2, and `PACKAGES.txt` manifest with versions/SPDX licenses/URLs).
- `engine/ENGINE_VERSION.txt`: full 40-char commit SHA, source URL, build date, CMake flags, and package versions.
- **Total size:** ~183 MB on disk (`libgstlibav.dll` → MSYS2 `ffmpeg` accounts for 127 of the 135 runtime DLLs; worth keeping in mind for F3.7 packaging).

### 4. Verification Results

Verified from a plain PowerShell window (outside MSYS2) with the isolated environment from `ARCHITECTURE.md` §10.3:

- `PATH` = `engine\bin;C:\Windows\System32;C:\Windows;C:\Windows\System32\Wbem`
- `GST_PLUGIN_PATH_1_0` = `engine\lib\gstreamer-1.0`
- `GST_PLUGIN_SYSTEM_PATH_1_0` = empty
- `GST_REGISTRY_1_0` = `%LOCALAPPDATA%\iMirror\gst-registry.bin`
- Command: `.\uxplay.exe -n iMirror -nh -p -fps 60 -vs d3d11videosink -as wasapisink`

Results:
- Started cleanly with zero missing DLL or GStreamer plugin errors.
- `gst-inspect-1.0` against the isolated plugin directory confirmed all required elements (`d3d11videosink`, `h264parse`, `d3d11h264dec`, `avdec_h264`, `decodebin`, `wasapisink`, `avdec_aac`, `avdec_alac`).
- `"iMirror"` appeared in the iPhone's Control Center → Screen Mirroring list without Bonjour.
- On the user's interactive desktop (`WinSta0\Default`), the video window opened cleanly and live mirroring worked, including portrait ↔ landscape rotation.
- **Latency (subjective, Chesen):** no noticeable latency between the phone and the mirror window. Not measured with a stopwatch; that measurement was dropped and the §3 target is now subjective.

### 5. Problems Hit & How They Were Solved

1. **No `v1.74` tag on GitHub:** Checked `git ls-remote` / `gh release list`; `1.74` is on `master` while the latest tag is `v1.73.7`. Pinned `master` by full 40-char commit SHA (`248d3c270addc999dca151b765c7ba4868627d46`) and recorded the exact `https://github.com/FDH2/UxPlay/tree/<sha>` URL in `ENGINE_VERSION.txt` for GPL compliance.
2. **Non-portable `-march=native` default:** UxPlay's CMake enables `-march=native` by default, which can crash on CPUs with fewer ISA extensions than the build host. Rebuilt with `-DNO_MARCH_NATIVE=ON` and made it the default in `scripts/build-engine.sh`.
3. **DLL collection with `ntldd -R`:**
   - Running `ntldd -R` only on `uxplay.exe` misses DLLs dynamically loaded by GStreamer plugins (e.g., `libgstlibav.dll` → FFmpeg). Solved by running `ntldd -R` on `uxplay.exe` **and** every plugin in `engine/lib/gstreamer-1.0/*.dll`.
   - Passing multiple binaries to a single `ntldd -R` invocation missed dependencies, and Windows CRLF (`\r`) broke `cygpath`/`[[ -f ]]` checks. Solved by looping `ntldd -R` per file and piping through `tr -d '\r'`.
4. **Missing `/ucrt64/share/licenses/<pkg>` directories for GStreamer/FFmpeg/libplist:** MSYS2 does not install license directories for several core packages (`gstreamer`, `gst-plugins-*`, `ffmpeg`, `libplist`). Solved by discovering all owning packages via `pacman -Qoq`, copying every existing license folder under `/ucrt64/share/licenses/`, including GPL-3.0 and LGPL-2.1 full texts, and generating `LICENSES/PACKAGES.txt` with exact package versions, SPDX license fields, and upstream URLs.
5. **No visible window when launched by the coding agent (isolated desktop):**
   - **Symptom:** During the initial test, the iPhone connected and `uxplay.exe` streamed H.264 frames all the way to `d3d11videosink_h264` in `PLAYING` state, yet no video window appeared on the user's screen.
   - **Root cause:** Processes launched by the coding agent run on an isolated Win32 desktop (`WindowStation=WinSta0`, `Desktop=exebox-<id>`) rather than the interactive user desktop (`WinSta0\Default`), and non-daemon commands clean up child processes on exit.
   - **Resolution & rule for remaining phases:** Running the exact same isolated PowerShell script from a user-opened PowerShell window on `WinSta0\Default` immediately opened the video window and mirrored normally. **All GUI behavior (F0.2–F0.6, F1.8, F2.*) must be verified directly by the user on `WinSta0\Default`.**

### 6. Follow-Up Observations for F0.2 / F0.3 / F0.6

Captured from `spike/logs/connect-debug.txt` and `spike/logs/connect-visible.txt` (kept locally under gitignored `spike/logs/`):

- **Hardware decoder picked (Q8 preview):** `decodebin` automatically selected **`d3d12h264dec`** (hardware D3D12 H.264 decoder).
- **QoS messages (`d3d12h264dec` + `d3d11videosink`):** With `-vs d3d11videosink`, GStreamer logged frequent QoS bus messages on both `d3d12h264dec0` and `d3d11videosink_h264`, suggesting a possible D3D12 → CPU → D3D11 surface copy through `videoconvert`. **F0.2 action:** compare `d3d11h264dec` + `d3d11videosink` vs `d3d12h264dec` + `d3d12videosink` for fps, latency, and GPU/CPU usage.
- **Default source resolution:** Without `-s`, UxPlay negotiated `1920x1080` display bounds and received portrait frames at `(w,h)=(498,1080)` (`*** codec is h264: geometry is (w,h)=(498,1080) (source); (x,y)=(711,0); (w,h)=(498,1080)`). **F0.2 action:** test larger `-s` values (e.g., higher display height) to see if portrait sharpness improves without hurting 60 fps or latency.
- **Audio NTP timestamp errors:** During the visible run, audio (`AAC-ELD 44100/2`) logged repeated `*** ERROR: *** invalid ntp_time < gst_audio_pipeline_base_time` lines and noted Windows kernel timestamps were disabled on adapter `"Wi-Fi"`. **F0.2/F0.6 action:** check audio playback quality/sync and whether enabling `"Software Timestamp" = "RxAll"` affects this.
- **Firewall:** The home Wi-Fi network was on the `Public` network profile; Windows Firewall had existing Inbound Allow rules on `Public` for `engine\bin\uxplay.exe`.

---

## F0.2 — Baseline Measurements

**Date:** 2026-12-10 · **Script:** `spike/f02-matrix.ps1` (gitignored) · **Log:** `spike/logs/f02-A.txt`
**Host:** Windows 11 Pro 10.0.26300, 16 logical CPUs, AMD Radeon 780M (iGPU) + NVIDIA RTX 4060 Laptop GPU, on AC power.

### Scope (reduced on purpose)

The plan was a matrix: three decoder/sink pipelines (A/B/C), three `-s` sizes, and `-vsync no`. Only **run A** was measured. Chesen rated it 5/5 for smoothness and sharpness ("perfect") and chose to stop there instead of measuring the rest (time-boxed project).

- **B** (`d3d11h264dec` + `d3d11convert` + `d3d11videosink`) and **C** (`d3d12h264dec` + `d3d12convert` + `d3d12videosink`): not measured. The B attempt never connected and its rating is discarded.
- **`-s` variants:** not compared in F0.2. After testing `-s 1290x2796@60` in F0.3, Chesen chose to omit `-s` and keep the default 1920x1080 bounds.
- **`-vsync no`:** not measured. Not needed, since the default looked perfectly smooth.

### Run A: `-n iMirror -nh -p -fps 60 -FPSdata -vs d3d11videosink -as wasapisink`

Measured over the 117 s between "mirror window visible" and "test done" (scrolling, video playback, one rotation to landscape). Default `-s` (1920x1080).

| Metric | Result | Source |
|---|---|---|
| Decoder | **`d3d12h264dec`** (hardware), picked by `decodebin` | GStreamer element name `d3d12h264dec0` in the log |
| Frames sent by the phone | avg **54.6 fps**, max 61; `encoderCurrentFPS` = 60 throughout | `-FPSdata` (`sentFramesAvg`), 126 one-second reports |
| Drops | `sinkOverflowDropFPS` avg 0.05, `encoderDropFPS` avg 0.04 | `-FPSdata` |
| Decoder QoS drops | 37, all in the first 10 s after connecting, none afterwards | GStreamer WARN `Dropping frame due to QoS` |
| Network | RTT avg 15 ms (6–46), loss ≈ 0 | `-FPSdata` (`rttAvg`, `lossAvg`) |
| Engine CPU | avg **1.2 %** of the whole machine | process CPU time, sampled every ~2 s |
| Engine GPU | ~3–4 % 3D + ~5–7 % video decode, all on the **AMD iGPU** | per-process GPU engine counters |
| Engine memory | ~182 MB idle, ~260 MB streaming, peak 321 MB working set | `WorkingSet64` |
| Time to window | phone connected 4.5 s after engine start; window up within seconds | log timestamps + Chesen |
| Smoothness / sharpness | **5 / 5** ("perfect") | Chesen |
| Latency | no noticeable latency (subjective, see F0.1) | Chesen |

Frame rate dips (40–45 fps in some 10 s windows) match idle moments on the phone. iOS sends fewer frames when the screen doesn't change (`beforeEncoderFPS` drops at the same time), so they don't mean the engine is losing frames.

**Stream geometry:** with the default `-s 1920x1080`, the portrait stream is **498x1080** and the landscape stream is **1920x886** (19.5:9). Each orientation change is logged by GStreamer `h264parse` at INFO level (`resolution changed 1920x886`); UxPlay's own `geometry is …` line appears only once, at connect. See F0.3 / Q3.

### Recommended default launch arguments

```text
-n iMirror -nh -p -fps 60 -vs "d3d11videosink fullscreen-toggle-mode=none force-aspect-ratio=true" -as wasapisink
```

- Pipeline A is kept: hardware decode, ~1 % CPU, judged perfect. B/C might save a GPU copy, but nothing visible needs fixing.
- **Default `-s` (1920x1080), decided by Chesen after F0.3.** `-s 1290x2796@60` was tried in F0.3: portrait was native, but landscape dropped to 1290x596 and Chesen noticed more stutter and latency (see "Resolution trade-off" in F0.3).
- `-vs` properties: `fullscreen-toggle-mode=none` and `force-aspect-ratio=true` are both accepted (tested at engine startup: a bogus property makes `gst_parse_launch failed` appear, these two do not). Window behaviour is still to be confirmed in F0.4/F0.5.
- Default `-vsync` is kept.

### Answers

- **Q1 (1.74 stable?):** Yes. No crashes or errors across the F0.1 and F0.2 sessions; streaming stopped only when the video window was closed by hand (`Output window was closed`).
- **Q2 (~60 fps? `-vsync`):** Yes. The phone encodes at 60 fps and sends 55–60 fps during motion, with essentially no drops. `-vsync no` was not tested: the default already looked perfectly smooth.
- **Q8 (decoder):** `d3d12h264dec`, hardware, on the AMD iGPU.

### Notes for later tasks

- **Closing the video window ends the stream.** Closing the `d3d11videosink` window with its X button stops the video pipeline (`GStreamer error (video): d3d11videosink_h264 Output window was closed`), and the connection closes. Once the window is embedded (F2.2) the user can't reach its X button, but this is a candidate `EngineError` line for F1.4.
- The audio `invalid ntp_time < gst_audio_pipeline_base_time` errors from F0.1 reappeared for ~1 s when audio started, followed by `audioresample` timestamp-discontinuity warnings. Chesen reported no audio problem.
- The iGPU is used by default on this hybrid-GPU laptop. That is fine at these loads; no need to force the dGPU.

## F0.3 — Log Fixtures

**Status: done (core scenarios).** Chesen ran `spike/f03-fixtures.ps1` once without `-d` (`spike/logs/f03-plain.txt`, with `-n iMirror -nh -p -fps 60 -vs d3d11videosink -s 1290x2796@60 -as wasapisink` and `GST_DEBUG=h264parse:4`); the Wi-Fi drop and second-device steps were skipped. Fixtures were curated from that run plus the F0.1/F0.2 logs, and redacted: see [`tests/fixtures/logs/1.74-248d3c2/README.md`](../tests/fixtures/logs/1.74-248d3c2/README.md) for files, args and placeholders. The redaction script is `spike/curate_fixtures.py` (gitignored).

| Scenario (PLAN.md F0.3) | Plain | `-d` |
|---|---|---|
| start-idle | ✅ `start-idle.txt` | — |
| connect | ✅ `connect-rotate-engine-killed.txt`, `connect-window-closed.txt` | ✅ `debug/connect.txt` |
| rotate-portrait-to-landscape, rotate-back | ✅ `connect-rotate-disconnect-from-phone.txt`, `connect-rotate-engine-killed.txt` (need `GST_DEBUG=h264parse:4`) | — |
| disconnect-from-phone | ✅ `connect-rotate-disconnect-from-phone.txt` | — |
| reconnect, phone-locks | ✅ `session-disconnect-reconnect-lock.txt` | — |
| wifi-drop, second-device-attempt | ❌ skipped (optional) | — |

### Q3: which lines mark the events

| Event | Line (exact text from the fixtures) | Needs `-d`? |
|---|---|---|
| `ServerReady` | `Initialized server socket(s)` | No |
| `ClientConnected` | `connection request from <name> (<model>) with deviceID = <mac>` | No |
| Mirroring started | `raop_rtp_mirror starting mirroring`, then `Begin streaming to GStreamer video pipeline`. The latter repeats after the video window closes (connect-window-closed.txt, lines 585-587). It cannot establish a restart on its own | No |
| Initial `VideoSizeChanged` | `*** codec is h264: geometry is (w,h)=(498,1080) (source); (x,y)=(711,0); (w,h)=(498,1080)`. Printed **once** per connection | No |
| Later `VideoSizeChanged` (rotation) | GStreamer, stderr: `… INFO  h264parse gsth264parse.c:…:gst_h264_parse_update_src_caps:<h264parse0> resolution changed 1920x886`. Also printed for the initial size | No, but needs **`GST_DEBUG=h264parse:4`** |
| `EngineError` (video) | `GStreamer error (video): d3d11videosink_h264 Output window was closed` | No |
| `ClientDisconnected` | `raop_rtp_mirror->running is no longer true`, then `Connection closed on socket <n>`. Intervening lines are possible (session-disconnect-reconnect-lock.txt, lines 289-291). The same pair appears for **Stop Mirroring on the phone**, for closing the video window, and for a connection timeout | No |

- **Resolution changes:** UxPlay itself does **not** log rotation; only the GStreamer `h264parse` INFO line does. **Fallback chosen:** the engine environment adds `GST_DEBUG=h264parse:4`. This costs one or two lines per resolution change. The element name **changes per connection** (`<h264parse0>` on the first connection, `<h264parse2>` after a reconnect), so match on `resolution changed WxH`, not on the element name. Reading the video window's size remains a second fallback. This adds one variable to ARCHITECTURE §10.3; it will be proposed in the F0 results PR (Step 7).
- **The `*** ERROR:` prefix alone is inconclusive.** In `session-disconnect-reconnect-lock.txt`, `*** ERROR:   3 seconds since last client feedback request (expected every two seconds); client may be offline` occurs both mid-session and during timeout. The seconds count varies. This warning alone establishes neither a disconnect nor an engine failure. Audio prints `*** ERROR: *** invalid ntp_time < gst_audio_pipeline_base_time` dozens of times when audio starts, and mirroring works fine. The parser must not map the generic `*** ERROR:` prefix to `EngineError`.
- **`-d` isn't needed** for any event above, and it multiplies output (5,963 lines for one short session), so the release profile stays without `-d`.
- `GST_DEBUG` lines go to stderr and start with a GStreamer timestamp, PID and thread id (`0:00:04.625587200  72816  65932 INFO …`). The parser should match on the category and message, not on column positions.
- **Phone lock:** the engine printed nothing while the phone was locked (~17 s) or after it was unlocked, and the session stayed connected. Chesen noted "fps dropped, more stutter and more latency" around that point, with `-s 1290x2796@60`. See the trade-off below.
- **Connection timeout:** after the reconnect step was left waiting, the connection closed on its own after ~3 min, with the same two `ClientDisconnected` lines.

### Resolution trade-off (`-s 1290x2796@60`)

- With `-s 1290x2796@60` the portrait stream is native **1290x2796**, but **landscape is only 1290x596**, because the requested width caps the landscape frame. With the default `-s 1920x1080` the sizes were 498x1080 (portrait) and 1920x886 (landscape).
- Chesen reported lower fps, more stutter and more latency in this session than in F0.2 run A (default `-s`, rated 5/5). Not measured: this run had no `-FPSdata`.
- **Decision (Chesen, 2026-12-11): keep the default `-s` (1920x1080).** Smoothness matters more than sharpness, and `-s 1290x2796` made landscape worse than the default. A larger value (e.g. a square `-s 2796x2796@60`) can be tried later if portrait sharpness becomes an issue.

## F0.4 — Embedding Prototype

**Date:** 2026-12-23. **Status: done.** Chesen ran a throwaway WPF prototype (`spike/f04-session.ps1`, gitignored) at 125% scaling, once per window mode, in portrait.

| Host window | Live video visible inside the host (Chesen) |
|---|---|
| `AllowsTransparency="False"` | Yes |
| `AllowsTransparency="True"` (`WS_EX_LAYERED` confirmed in the log: ex-style `0x000C0000`) | **Yes** |

- **Q4:** the embedded HWND renders in **both** modes. The expected failure in a layered window did not happen, which **contradicts the stated reason for D-004**. The two-window model itself was not tested. It stays, because WPF still cannot draw over the video; the reason in D-004 was corrected in the F0 exit gate.
- `SetParent`, the style changes and `MoveWindow` succeeded in both modes.

## F0.5 — Video Window Behavior

**Status: done.** Same session as F0.4.

- **Class:** `GSTD3D11` in both runs; style `0x16CF0000`, ex-style `0x00000100`, initial size 643x1225 px.
- **When it appears:** only after a client connects, 1767 ms and 1717 ms after the connection request.
- **How long before it is hidden:** about 6 ms from detection (6.2 ms and 5.9 ms). Chesen saw no separate window flash in either run.
- **Detection:** the `EVENT_OBJECT_SHOW` WinEvent hook fired in both runs, 1-2 ms before enumeration recorded the window.
- **Resize (Q5):** letterbox. In a square host the video keeps its proportions with black bars, in both modes.
- **Properties (Q6):** `force-aspect-ratio=true` matches the letterboxing seen. With `fullscreen-toggle-mode=none`, Alt+Enter did not go fullscreen (non-layered run only).

## F0.6 — Audio Session

**Status: done.** Same session as F0.4, non-layered run.

- **Q7:** yes. The Volume Mixer shows a separate `uxplay.exe` entry, and muting only that entry silenced the phone audio on the PC.
