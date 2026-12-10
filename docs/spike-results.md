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

_Pending._

## F0.3 — Log Fixtures

_Pending._

## F0.4 — Embedding Prototype

_Pending._

## F0.5 — Video Window Behavior

_Pending._

## F0.6 — Audio Session

_Pending._
