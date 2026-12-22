# iMirror — Architecture

> **Status:** v1 design, revision 3 (2026-12-10). Supersedes the v0 draft.
> **Owner:** Chesen ([@chesendev](https://github.com/chesendev))
> **Companion docs:** [`PLAN.md`](PLAN.md) (tasks and phases), [`../AGENTS.md`](../AGENTS.md) (rules for coding agents)

---

## 1. Goal

iMirror is a lightweight Windows 11 desktop app that mirrors an iPhone screen wirelessly over AirPlay. It aims for the look and lightness of macOS's built-in iPhone Mirroring app: a floating, frameless, phone-shaped window with a thin titanium bezel.

- **Primary device:** iPhone 15 Pro Max (19.5:9). Other iPhone resolutions and portrait/landscape rotation must work too.
- **Repo:** `chesendev/iMirror`, MIT license, open-source portfolio project.

## 2. Scope

| v1 (in scope) | v1 non-goals (deliberately out) | v1.1+ (stretch) |
|---|---|---|
| Wireless AirPlay mirroring (video + audio) from Control Center → Screen Mirroring; no app on the iPhone | Controlling the iPhone with PC mouse/keyboard (closed Apple protocol) | Screen **recording** (moved out of v1; see D-008) |
| Hardware-decoded stream, target 60 fps | USB/wired mirroring | Free resize by dragging the edges |
| Frameless phone-shaped window, titanium bezel, soft shadow | Multiple simultaneous iPhones | Keyboard shortcuts |
| Hover bar: close, minimize, pin, drag area, status, screenshot, mute, size presets | macOS/Linux support | Real blur (acrylic) behind the hover bar |
| Idle screen with connection instructions | Writing our own AirPlay/FairPlay stack | Start with Windows |
| System tray: show/hide, pin, quit | | `-h265` / 4K experiments |
| Settings persisted between runs | | Installer (MSIX or Inno Setup) |
| Portable zip release with license notices | | |

## 3. Non-functional targets

All of these are **measured** (method in `PLAN.md`, F0.2), not assumed. If F0 shows a target is unrealistic, change it here with a note. Don't quietly lower it.

| Metric | Target | How it's measured |
|---|---|---|
| Frame rate | 60 fps sustained during motion | UxPlay `-FPSdata` output |
| Glass-to-glass latency | No noticeable latency compared to running `uxplay.exe` standalone, judged by Chesen | Side-by-side visual check by Chesen (no stopwatch measurement; see `spike-results.md` F0.1) |
| Video decoding | Hardware (D3D11/D3D12 decoder element) | `GST_DEBUG` output shows which decoder was picked |
| App memory (iMirror.App only, engine excluded) | ≤ 150 MB working set while streaming | Task Manager / `dotnet-counters` |
| App CPU, idle | < 1% | Task Manager |
| Cold start → visible to iPhone | < 2 s | Stopwatch |

## 4. Decision log

| ID | Decision | Why | Status |
|---|---|---|---|
| D-001 | App layer in **C# / WPF** | The hot path (AirPlay, decode, render) runs in UxPlay + GStreamer + GPU. The app is a thin shell (windows, Win32, state), so a lower-level language gains nothing visible. WPF's `HwndHost`/Win32 interop is mature; WinUI 3 is weaker at hosting foreign HWNDs. | Accepted |
| D-002 | **.NET 10 LTS** (`net10.0-windows`) | .NET 8 support ended on 2026-11-10. | Accepted |
| D-003 | UxPlay runs **out-of-process** as `uxplay.exe` | Keeps the GPL-3.0 engine as a separate program (no linking), so our code stays MIT. Also isolates engine crashes. | Accepted |
| D-004 | **Two-window model:** non-layered `HostWindow` holds the video; layered `ChromeWindow` overlay draws the bezel, shadow and hover bar | WPF airspace: WPF content cannot be drawn over an embedded foreign HWND, so anything above the video needs its own top-level window. The video host stays non-layered because that is the simpler mode and needs no transparency. See §9. *Changed because F0.4 showed that the embedded video also renders in a layered window; the earlier reason was wrong, the design is unchanged.* | Accepted (F0.4) |
| D-005 | Rounded corners: `SetWindowRgn` on the **HostWindow** (not on the video child); its jagged edge is hidden under the anti-aliased bezel ring drawn by `ChromeWindow` | A window region clips all child windows, and the overlay ring covers the aliasing. | Accepted (tune in F2) |
| D-006 | UxPlay version: **1.74 from `master`, pinned to full SHA `248d3c270addc999dca151b765c7ba4868627d46`** (no `v1.74` tag exists). Fallback: **v1.73.7** + Bonjour SDK. | 1.74 includes its own mDNS, so no Bonjour dependency. It is labeled experimental, but in F0.1 it built cleanly in MSYS2 UCRT64 and mirrored an iPhone 15 Pro Max, rotation included ([`spike-results.md`](spike-results.md) F0.1). v1.73.7 is the latest stable tag but needs the Bonjour SDK/service. | Accepted (F0.1) |
| D-007 | P/Invoke via **Microsoft.Windows.CsWin32** source generator | Generated, correct signatures and `SafeHandle`s; fewer hand-written (or agent-hallucinated) declarations. | Accepted |
| D-008 | Screen recording moved to v1.1 | Recording needs a second capture/encode pipeline; it doesn't serve the core v1 promise. | Accepted |
| D-009 | Split into **iMirror.Core** (`net10.0`, no Windows APIs) and **iMirror.App** (`net10.0-windows`) | Pure logic (args, log parsing, state machine, layout math) becomes unit-testable on any OS, including cloud coding agents and Linux CI runners. | Accepted |
| D-010 | Video window detection via **`SetWinEventHook`** (out-of-context, filtered by UxPlay's PID), with `EnumWindows` as a fallback | Catches the window as soon as it's created, which reduces the time it's visible as a stray top-level window. | Accepted (F0.5: the hook fired in both runs, hidden ~6 ms after detection) |
| D-011 | Hover bar background in v1 is a **dark tint, not real blur** | A WPF `BlurEffect` can't see the foreign video HWND (airspace), and DWM backdrops don't apply to layered windows. | Accepted |

## 5. Changes from the v0 draft

| v0 said | Now | Reason |
|---|---|---|
| .NET 8 | .NET 10 LTS | .NET 8 end of support (D-002) |
| Main window `AllowsTransparency="True"` | HostWindow is **non-layered**; only ChromeWindow is layered | The overlay must be a separate window anyway (airspace); the video host needs no transparency (D-004) |
| `DropShadowEffect` on the main window | Shadow is drawn by ChromeWindow | The host is clipped to the video area, so a shadow has to live outside it |
| Acrylic/blur hover bar | Dark tint in v1, blur is stretch | D-011 |
| `SetWindowRgn` on the video HWND | Region on HostWindow; seam hidden under the bezel | D-005 |
| Windows Bonjour service | Not needed: UxPlay 1.74 (pinned SHA) has its own mDNS | D-006 |
| "60 FPS" stated as a fact | 60 fps is a target; UxPlay must be started with `-fps 60` (default max is 30) | §10.2 |
| `DragMove()` in the overlay | Overlay forwards the drag to HostWindow (`WM_NCLBUTTONDOWN` + `HTCAPTION`); overlay follows | Moving the overlay alone would leave the video behind (§9.6) |
| `EnumWindows` polling | WinEvent hook + EnumWindows fallback | D-010 |
| Single project | Core + App + Tests | D-009 |
| Recording in Phase 3 | v1.1 | D-008 |
| No prebuilt engine mentioned | `uxplay.exe` must be **built from source in MSYS2** at the pinned commit (D-006); a build script lives in `scripts/` | UxPlay doesn't publish Windows binaries |

## 6. System overview

```mermaid
flowchart LR
    subgraph Phone["iPhone"]
        CC["Control Center → Screen Mirroring"]
    end

    subgraph Engine["uxplay.exe (GPL-3.0, separate process)"]
        AP["AirPlay server + own mDNS"]
        DEC["GStreamer: HW H.264 decode"]
        SINK["d3d11videosink → video HWND"]
        AUD["wasapisink (audio)"]
        AP --> DEC --> SINK
        AP --> AUD
    end

    subgraph App["iMirror.App (MIT)"]
        PS["UxPlayProcessService<br/>(Job Object)"]
        LP["UxPlayLogParser (Core)"]
        SM["MirrorStateMachine (Core)"]
        VWL["VideoWindowLocator<br/>(WinEvent hook)"]
        EMB["WindowEmbedder<br/>(SetParent + region)"]
        HW["HostWindow<br/>(non-layered)"]
        CW["ChromeWindow<br/>(layered overlay)"]
        VM["MainViewModel"]
    end

    CC -- "AirPlay (Wi-Fi)" --> AP
    PS -- "starts / kills" --> Engine
    Engine -- "stdout / stderr" --> LP --> SM --> VM
    SINK -. "window created" .-> VWL --> EMB --> HW
    VM --> HW
    VM --> CW
    HW <-- "position sync" --> CW
```

## 7. Solution layout

```text
iMirror/
├── AGENTS.md                      # rules for all coding agents
├── CLAUDE.md                      # imports AGENTS.md for Claude Code
├── README.md
├── LICENSE                        # MIT
├── THIRD_PARTY_NOTICES.md         # UxPlay, GStreamer, FFmpeg, NuGet packages
├── iMirror.sln
├── Directory.Build.props          # shared: nullable, warnings-as-errors, LangVersion
├── .github/workflows/ci.yml
├── docs/
│   ├── ARCHITECTURE.md
│   ├── PLAN.md
│   └── spike-results.md           # written in F0
├── scripts/
│   ├── build-engine.sh            # MSYS2 UCRT64: builds uxplay.exe, collects DLLs into engine/
│   └── check-no-binaries.ps1      # CI license guard
├── src/
│   ├── iMirror.Core/              # net10.0 — no Windows references
│   │   ├── Engine/                # UxPlayOptions, UxPlayArgsBuilder, UxPlayLogParser, EngineEvent
│   │   ├── State/                 # MirrorState, MirrorStateMachine
│   │   ├── Layout/                # LayoutCalculator, DpiMath, SizePreset, VideoSize
│   │   └── Settings/              # AppSettings (model only)
│   └── iMirror.App/               # net10.0-windows, WPF
│       ├── App.xaml(.cs)          # generic host, DI, logging
│       ├── app.manifest           # PerMonitorV2 DPI awareness
│       ├── Views/                 # HostWindow, ChromeWindow, IdleView, HoverBar
│       ├── ViewModels/            # MainViewModel, HoverBarViewModel
│       ├── Services/              # EngineLocator, UxPlayProcessService, VideoWindowLocator,
│       │                          # WindowEmbedder, ChromeSync, AudioSessionService,
│       │                          # ScreenshotService, TrayIconService, SettingsStore
│       └── Native/                # NativeMethods.txt (CsWin32), JobObject, WinEventHook, DwmHelper
├── tests/
│   ├── iMirror.Core.Tests/        # xUnit, runs on any OS
│   └── fixtures/logs/             # real UxPlay logs recorded in F0.3
└── engine/                        # GITIGNORED — uxplay.exe + GStreamer runtime
```

## 8. Components

### 8.1 iMirror.Core (pure, testable)

| Type | Responsibility |
|---|---|
| `UxPlayOptions` | Typed options: name, fps, ports, video/audio sink, resolution, debug flag. |
| `UxPlayArgsBuilder` | `UxPlayOptions` → argument list. Pure function. Quotes values correctly. |
| `UxPlayLogParser` | One line in → zero or one `EngineEvent` out (`ServerReady`, `ClientConnected`, `ClientDisconnected`, `VideoSizeChanged(w,h)`, `EngineError(msg)`). Rules come from the recorded fixtures, never from guesses. |
| `MirrorStateMachine` | Takes events and returns the new `MirrorState` (§11). No timers or I/O inside; time is passed in. |
| `LayoutCalculator` | (preset, video size, monitor work area, DPI) → host rect in physical px, corner radius, bezel thickness, chrome rect. |
| `DpiMath` | DIP ↔ physical pixel conversions, rounding rules. |
| `AppSettings` | Size preset, topmost, last position per monitor, mute, server name. |

### 8.2 iMirror.App services

| Service | Responsibility |
|---|---|
| `EngineLocator` | Finds `engine/bin/uxplay.exe`, validates required DLLs and plugins, reads `ENGINE_VERSION.txt`. Missing engine → `EngineMissing` state with a helpful message. |
| `UxPlayProcessService` | Starts and stops the engine with an isolated environment, assigns it to a Job Object, reads stdout/stderr asynchronously line by line, feeds the parser and raises events. Restarts after a crash with backoff. |
| `VideoWindowLocator` | WinEvent hook (`EVENT_OBJECT_CREATE`/`EVENT_OBJECT_SHOW`, filtered by engine PID) with `EnumWindows` fallback. Returns the video HWND. |
| `WindowEmbedder` | Hide → strip styles → `SetParent` → `MoveWindow` to fill the host client area. Detaches cleanly on disconnect. |
| `ChromeSync` | Keeps ChromeWindow aligned with HostWindow (move, resize, DPI change, minimize, topmost). |
| `AudioSessionService` | Mutes/unmutes the engine's audio session (Core Audio `ISimpleAudioVolume`, matched by PID). Reapplies after the session reappears or the output device changes. |
| `ScreenshotService` | Captures the video window to PNG in `Pictures\iMirror\`. |
| `TrayIconService` | Tray icon and menu (Show/Hide, Always on top, Quit). |
| `SettingsStore` | JSON at `%LOCALAPPDATA%\iMirror\settings.json`, written atomically. |

## 9. Window model (the critical part)

### 9.1 Why two windows

1. **Airspace.** WPF can't draw on top of a foreign HWND, and that HWND receives the mouse input in its area. Anything that must appear *over* the video (bezel ring, hover bar) must live in **another top-level window**.
2. **The video host needs no transparency.** It stays **non-layered**, which is the simpler mode. F0.4 showed that the embedded video renders in a layered window too, so this is a choice, not a technical limit.

So: **HostWindow** (non-layered, holds the video) and **ChromeWindow** (layered, transparent, owned by HostWindow, drawn on top).

### 9.2 HostWindow

- `WindowStyle="None"`, `ResizeMode="NoResize"`, `AllowsTransparency="False"`, black background, `ShowInTaskbar="True"`.
- Client area = video area, sized exactly to the stream's aspect ratio (no letterboxing).
- DWM corner rounding explicitly off (`DWMWCP_DONOTROUND`), because we use our own region.
- Window region: rounded rectangle (D-005). `CreateRoundRectRgn` takes the ellipse **diameter** and treats right/bottom as exclusive (pass `w + 1`, `h + 1`). After a successful `SetWindowRgn` **the system owns the region; don't delete it.**
- When there's no video, it shows `IdleView` (WPF content: dark gradient, iPhone glyph, "Control Center → Screen Mirroring → iMirror").

### 9.3 ChromeWindow

- `AllowsTransparency="True"`, `WindowStyle="None"`, `ShowInTaskbar="False"`, `Owner = HostWindow`.
- Extended styles: `WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`, plus `WS_EX_TRANSPARENT` while the hover bar is hidden, so it's fully click-through.
- Bounds = HostWindow bounds + shadow margin (about 24 DIP) on every side.
- Draws: soft shadow, titanium ring (3–4 px, `#2C2C2E → #1C1C1E`), hover bar.

### 9.4 Corner and seam strategy

```text
  outside (desktop)  │ ChromeWindow ring (anti-aliased) │ video (HostWindow)
                     │◄──────── 3–4 px ────────────────►│
                              ▲
                  HostWindow region edge (jagged) lies here,
                  under the ring, so the jaggies are never visible
```

- Outer corner radius ≈ 12.8% of the host width (iPhone 15 Pro Max display ratio, about 55 pt / 430 pt). Tune visually in F2.
- The ring is centered on the region edge: its outer edge is about 1.5 px outside the region, its inner edge about 2 px inside the video.

### 9.5 Hover and click-through

- The video HWND belongs to another process, so we can't rely on WPF mouse events. Instead a `DispatcherTimer` (50 ms) polls `GetCursorPos`.
- Cursor inside the top hover zone (top 48 DIP of the host) → remove `WS_EX_TRANSPARENT` and fade the bar in (150 ms). Cursor outside the bar for 600 ms → fade out and set `WS_EX_TRANSPARENT` again.
- The timer stops while the host is minimized or hidden.

### 9.6 Dragging and position sync

- Mouse down on the bar's drag area → `ReleaseCapture()` + `SendMessage(host, WM_NCLBUTTONDOWN, HTCAPTION, 0)`. Windows runs its own move loop on the **HostWindow**.
- HostWindow's `HwndSource` hook handles `WM_WINDOWPOSCHANGED` and immediately calls `SetWindowPos(chrome, …, SWP_NOACTIVATE | SWP_NOZORDER)`.
- If a one-frame lag is visible, F2.4 evaluates the alternative: Chrome owns the move loop and moves the host in `WM_MOVING`.

### 9.7 DPI rules

- `app.manifest` declares **PerMonitorV2**.
- **All Win32 geometry is in physical pixels.** Convert with `DpiMath` using `VisualTreeHelper.GetDpi(hostWindow)`. Never mix DIPs into Win32 calls.
- On `Window.DpiChanged` (moving to another monitor), recompute layout, region and chrome bounds.
- Test at 100%, 125%, 150% and 175% scaling, and across two monitors with different scaling.

### 9.8 Z-order, minimize, topmost

- An owned window always stays above its owner, so ChromeWindow follows HostWindow automatically, and owned windows hide when the owner minimizes.
- "Always on top" sets `Topmost` on **both** windows.
- Close button = hide to tray (the engine keeps advertising). Quit only from the tray menu. If the phone connects while hidden, the window shows itself.

## 10. Engine integration

### 10.1 `engine/` layout (gitignored)

```text
engine/
├── bin/                  # uxplay.exe + every runtime DLL it needs (collected with ntldd)
├── lib/gstreamer-1.0/    # only the plugins we use
├── LICENSES/             # GPL-3.0 (UxPlay), LGPL (GStreamer), FFmpeg, others
└── ENGINE_VERSION.txt    # UxPlay tag, MSYS2 package versions, build date, source URLs
```

### 10.2 Launch command

| Argument | Purpose |
|---|---|
| `-n iMirror -nh` | Name shown on the iPhone; `-nh` drops the `@hostname` suffix. |
| `-fps 60` | Raise the default 30 fps maximum. |
| `-p` | Fixed legacy ports (TCP 7000/7001/7100, UDP 6000/6001/7011). Random ports fail behind a firewall. |
| `-vs "d3d11videosink <props>"` | Direct3D 11 sink. Props: `fullscreen-toggle-mode=none force-aspect-ratio=true` (F0.5: Alt+Enter does nothing, resize letterboxes). |
| `-as wasapisink` | Windows audio sink. |
| *(no `-s`)* | Keep the default 1920x1080. `-s 1290x2796@60` made landscape smaller and stuttered (F0.3). |
| `-FPSdata`, `-d` | Diagnostics only (F0 and debug builds). Never in release builds unless the user enables verbose logging. |

Default single-client behavior is kept (no `-nohold`): a second iPhone can't take over an active session.

### 10.3 Environment isolation

Start the engine with a **clean, explicit environment** so a system-wide GStreamer install can't interfere:

- `PATH` = `engine\bin` + system dirs only.
- `GST_PLUGIN_PATH_1_0` = `engine\lib\gstreamer-1.0`; `GST_PLUGIN_SYSTEM_PATH_1_0` = empty.
- `GST_REGISTRY_1_0` = `%LOCALAPPDATA%\iMirror\gst-registry.bin`.
- `GST_DEBUG` = `h264parse:4`, `GST_DEBUG_NO_COLOR` = `1`. Rotation is only visible in this GStreamer line (F0.3).
- `UseShellExecute = false`, `CreateNoWindow = true`, stdout/stderr redirected, `WorkingDirectory = engine\bin`.

### 10.4 Lifecycle and Job Object

- One Job Object per app run with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`. Assign the process right after start. (There's a tiny window before assignment; acceptable because UxPlay doesn't spawn children. If that changes, switch to `CreateProcess` with `CREATE_SUSPENDED`.)
- Normal stop: detach the video HWND → kill the engine → dispose the job.
- Crash: `Recovering` state, restart with backoff (1 s, 2 s, 4 s, 8 s, 16 s); after 5 failures go to `Error` with a "Retry" action.

### 10.5 Log parsing

- stdout/stderr are read on background tasks and lines are passed to `UxPlayLogParser`. Events are marshalled to the UI thread **only** at the view-model boundary.
- **The log format isn't an API.** The parser is built from fixtures recorded in F0.3 against the pinned engine version. Upgrading UxPlay means re-recording the fixtures.
- Unknown lines are ignored (logged at Trace level), never thrown on.

### 10.6 Video window detection

1. On `ClientConnected`, arm the WinEvent hook for the engine PID (plus the `EnumWindows` fallback every 100 ms, 5 s timeout).
2. Match on PID + window class (`GSTD3D11`, F0.5) + visible top-level.
3. Immediately `ShowWindow(SW_HIDE)` → strip `WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX`, add `WS_CHILD` → `SetParent(video, host)` → `MoveWindow` to fill the client area → `ShowWindow(SW_SHOW)`.

### 10.7 Watchdog (cross-process `SetParent` risk)

Parenting a window from another process attaches the two threads' input queues, so a hung engine can freeze our UI. Mitigation:

- Every 1 s, `SendMessageTimeout(video, WM_NULL, …, SMTO_ABORTIFHUNG, 500 ms)`.
- The check runs on a pool thread, because the UI thread may be the one that is stuck.
- Two consecutive failures → kill the engine, go to `Recovering`. There is no `SetParent(video, NULL)` first: on a hung window that call can block, and killing the process destroys the window anyway.

## 11. State machine

```mermaid
stateDiagram-v2
    [*] --> EngineMissing: engine not found
    [*] --> Starting: engine found
    EngineMissing --> Starting: user retries after installing engine
    Starting --> Advertising: ServerReady
    Starting --> Recovering: process exited
    Advertising --> Connected: ClientConnected
    Connected --> Streaming: video HWND embedded
    Connected --> Advertising: ClientDisconnected / embed timeout
    Streaming --> Streaming: VideoSizeChanged (rotate → relayout)
    Streaming --> Advertising: ClientDisconnected
    Advertising --> Recovering: process exited
    Streaming --> Recovering: process exited / watchdog
    Recovering --> Starting: backoff elapsed
    Recovering --> Error: 5 failures
    Error --> Starting: user retries
    Advertising --> Stopped: quit
    Streaming --> Stopped: quit
    Stopped --> [*]
```

## 12. Audio, screenshots, tray, settings

- **Mute:** Core Audio session of the engine PID (`NAudio.Wasapi`). The session only exists after audio starts, so the desired mute state is stored and applied when the session appears.
- **Screenshot:** `PrintWindow(video, PW_RENDERFULLCONTENT)` on the video window. It only returns the part shown on screen, at the size on screen, so the video window visits an off-screen window of the stream size for about 0.1 s and comes back. A white flash in ChromeWindow covers that moment. If the full size cannot be read, the size on screen is used; an all-black image is an error. *Changed from capturing in place: measured with a real `d3d11videosink` window (F3.3).* The output is the rectangular video frame, without the bezel. File: `Pictures\iMirror\iMirror_yyyyMMdd_HHmmss.png`, with a tray notification.
- **Size presets:** Small/Medium/Large = 50% / 70% / 90% of the monitor work area height (portrait) or width (landscape). Computed by `LayoutCalculator`.
- **Tray:** `H.NotifyIcon.Wpf`. Menu: Show/Hide, Always on top ✓, Mute ✓, Open screenshots folder, Quit.
- **Settings:** written on change (debounced 500 ms), atomically (write temp file → replace).

## 13. Licensing and distribution

- Our code: MIT. **No UxPlay/GStreamer/FFmpeg source or binaries in the repo.** CI fails if any `*.exe`/`*.dll` is tracked.
- `scripts/build-engine.sh` (our own script, MIT) reproduces the engine from the pinned UxPlay commit (D-006) in MSYS2 UCRT64.
- **Release zip includes the engine, so GPL/LGPL obligations apply to the release:** ship `engine/LICENSES/`, `THIRD_PARTY_NOTICES.md`, `ENGINE_VERSION.txt` with exact source URLs and commit SHAs, and keep the build script public. UxPlay is only ever executed as a separate program.
- Avoid NuGet packages with non-permissive or commercial licenses (e.g. FluentAssertions v8+). Use xUnit asserts or Shouldly.

## 14. Risks and open questions (answered in F0)

| # | Question / risk | Answered by |
|---|---|---|
| Q1 | Is UxPlay 1.74 stable enough on Windows, or do we pin 1.73.7 + Bonjour? | **Answered (F0.1, F0.2):** 1.74 is pinned (D-006); no crashes in either session. |
| Q2 | Do we really get ~60 fps, and does `-vsync no` look smoother than the default `-vsync`? | **Answered (F0.2):** yes, 55–60 fps during motion with ~0 drops; default `-vsync` judged perfectly smooth, `-vsync no` not needed. |
| Q3 | Which log lines mark connect, disconnect and resolution change? Is `-d` needed to see them? If no resolution line exists, what's the fallback? | **Answered (F0.3):** connect, disconnect and initial size are logged by UxPlay without `-d`; rotation only via `GST_DEBUG=h264parse:4` (fallback). See `spike-results.md`. |
| Q4 | Does the embedded HWND render inside a non-layered WPF window, and fail inside a layered one, as expected? | **Answered (F0.4):** it renders in **both**. The reason in D-004 was corrected; the design is unchanged. |
| Q5 | Video window class name; does it appear before connection; how long is it visible before we can hide it; how does it behave on resize? | **Answered (F0.5):** `GSTD3D11`; appears ~1.7 s after the connection request; hidden ~6 ms after detection, no flash seen; letterboxes on resize. |
| Q6 | Which `d3d11videosink` properties are accepted through `-vs` (fullscreen toggle, aspect ratio)? | **Answered (F0.5):** `fullscreen-toggle-mode=none` and `force-aspect-ratio=true` are accepted and behave as expected. |
| Q7 | Does the engine get its own audio session in the Volume Mixer? | **Answered (F0.6):** yes, as `uxplay.exe`; muting it silences the phone audio. |
| Q8 | Which decoder element is picked (must be hardware)? | **Answered (F0.2):** `d3d12h264dec` (hardware). |
| R1 | Cross-process input queue attachment → UI freeze | Watchdog §10.7 |
| R2 | Log format changes between UxPlay versions | Pinned version + fixtures |
| R3 | Windows Firewall blocks discovery | Fixed ports + program firewall rule + README troubleshooting |
