# iMirror — Development Plan

> **Revision:** 3 (2026-12-10) · Read [`ARCHITECTURE.md`](ARCHITECTURE.md) first.
> **Tools:** Antigravity, Codex, Claude Code. Rules for all of them are in [`../AGENTS.md`](../AGENTS.md).
> **Status legend:** `[ ]` todo · `[~]` in progress · `[x]` done · `[!]` blocked

---

## 1. Overview

| Phase | Goal | Output | Rough effort (3–6 h/day) | Tag |
|---|---|---|---|---|
| **F0 — Spike** | Prove the risky assumptions before building anything | `docs/spike-results.md`, recorded logs, decisions D-004/5/6/10 confirmed | 3–4 days | — |
| **F1 — Foundation** | Solution, CI, Core logic with tests, engine lifecycle, windows without video | App starts, finds the engine, shows the idle phone window with bezel and hover bar | 5–7 days | `v0.1.0` |
| **F2 — Live mirroring** | Embed the real stream, rotation, presets, recovery | iPhone mirrors at target fps inside the custom window | 6–8 days | `v0.2.0` |
| **F3 — Polish & ship** | Tray, screenshot, mute, settings, packaging, README | Portable zip release with license notices and a demo GIF | 4–5 days | `v1.0.0` |

**Critical path:** F0.1 → F0.4 → F1.6 → F2.1 → F2.2 → F2.3. Everything else can run in parallel around it.

## 2. Who does what

Starting assignment. Swap roles after a few tasks if one tool clearly does better.

| Tool | Best fit here | Why |
|---|---|---|
| **You (Chesen)** | iPhone actions during test sessions, confirming all visual/GUI results, final review and merge of every PR | Agents can't see the screen (AGENTS.md rule 7), so a human confirms every visual result and owns every merge. |
| **Claude Code** (local, Windows) | Author of the F0 test scripts and analyst of the spike logs; Win32 / window-model tasks: Native/, WindowEmbedder, ChromeSync, DPI, watchdog | Needs to build *and run* things on Windows from your terminal and iterate on native behavior. |
| **Antigravity** (local, Windows) | XAML and visual work: IdleView, ChromeWindow visuals, hover bar animation, tray menu | Iterative visual tuning. |
| **Codex** | iMirror.Core + tests, CI workflow, scripts, docs | Core targets `net10.0`, so it builds and tests on Linux, including in a cloud sandbox. |

### Workflow rules

1. **One task = one branch = one PR.** Branch name: `feat/F1.3-log-parser`, `fix/F2.2-dpi-offset`.
2. **Run agents in parallel only in separate git worktrees**, and only on tasks marked *parallel-safe* below (they touch different files).
3. **Author ≠ reviewer.** If Claude Code wrote it, Codex or Antigravity reviews the PR (and vice versa) before you look at it.
4. **Explain-back before merge.** You write 2–4 sentences in the PR description, in your own words, explaining what the change does and why. If you can't, don't merge yet; ask the agent to explain, then try again.
5. **Commits:** Conventional Commits, in English. Example: `git commit -m "feat(core): parse client connect and disconnect lines"`.
6. **Update this file:** the task's checkbox is ticked in the same PR that completes it.
7. **Spec conflicts:** an agent must not silently change a decision in `ARCHITECTURE.md`. It stops and asks, or opens a separate `docs:` PR proposing the change.

### Prompt template (paste into any of the three tools)

```text
Read AGENTS.md, docs/ARCHITECTURE.md and docs/PLAN.md.
Implement task <ID> from docs/PLAN.md, and only that task.
Work on branch <branch-name>.
Before writing code, list the files you will create or change and any open question.
Meet every "Done when" item, run `dotnet build` and `dotnet test`, then summarize
what you did, what you could not verify (e.g. needs a real iPhone), and how to test it manually.
```

Review prompt:

```text
Review the diff of branch <branch-name> against main for task <ID>.
Check it against AGENTS.md rules and the task's "Done when" list.
Report: bugs, Win32/DPI mistakes, threading issues, license problems, missing tests.
Do not rewrite the code; list findings with file and line.
```

---

## 3. Phase 0 — Spike (scripted)

Goal: replace guesses with measurements. The code here is throwaway: it lives in the gitignored `spike/` folder and is never committed. The knowledge goes into `docs/spike-results.md`; recorded log fixtures go into `tests/fixtures/logs/`.

How F0 works:
- **Claude Code writes the scripts.** Each F0 task gets a PowerShell script under `spike/` that writes its logs to `spike/logs/`. Chesen runs it, or Claude Code runs it from Chesen's own terminal so windows open on the interactive desktop.
- **Chesen only does the iPhone actions and reports what they see.** Claude Code analyzes `spike/logs/` and writes the results.
- **Every visual/GUI result is confirmed by Chesen.** Never record a window or visual as working based only on logs (AGENTS.md rule 7).
- **Batch test sessions.** As few sessions as possible; each phone action is a numbered step, written in Turkish. Code, comments, commits, scripts and docs stay in English.
- **Time-boxed.** Prefer the simplest path that answers the question.

### F0.1 — Build the engine `[x]`
- Install MSYS2, open the **UCRT64** shell, follow UxPlay's Windows build section.
- Build **1.74** (experimental, own mDNS) and, if needed, **1.73.7** (stable, needs the Bonjour SDK/service).
- **Result:** 1.74 from `master` at `248d3c2` built and mirrored cleanly, so 1.73.7 was not built. Pinned in D-006; see `spike-results.md`.
- Collect `uxplay.exe` + DLLs into `engine/bin` and the needed GStreamer plugins into `engine/lib/gstreamer-1.0`. List the DLLs with `ntldd -R`, run once per file on `uxplay.exe` and on every plugin in `engine/lib/gstreamer-1.0` (plugins load DLLs that `uxplay.exe` doesn't link, e.g. FFmpeg).
- **Done when:** the chosen version starts from a plain PowerShell window (not the MSYS2 shell) using only the `engine/` folder, with the environment from ARCHITECTURE §10.3.

### F0.2 — Measure the baseline `[x]`
- Run: `.\uxplay.exe -n iMirror -nh -p -fps 60 -FPSdata -vs d3d11videosink -as wasapisink`
- Record: actual fps (static screen vs scrolling vs video), CPU/GPU, memory, cold start time.
- Smoothness: compare the default `-vsync` with `-vsync no` (UxPlay docs: `-vsync no` drops no frames). Chesen judges which looks smoother.
- Latency is not measured: Chesen judges it subjectively (ARCHITECTURE §3).
- Decoder: run once with `$env:GST_DEBUG="2,decodebin*:4"` and note which H.264 decoder was picked (`d3d11h264dec`/`d3d12h264dec` = hardware).
- **Done when:** numbers are in `spike-results.md`; Q1, Q2 and Q8 are answered.

### F0.3 — Record log fixtures `[x]`
- For each scenario, save stdout+stderr to `tests/fixtures/logs/<engine-version>/<scenario>.txt`: start-idle, connect, disconnect-from-phone, phone-locks, rotate-portrait-to-landscape, rotate-back, wifi-drop, second-device-attempt.
- Do it once without `-d` and once with `-d`.
- Mark the exact lines that signal each event in `spike-results.md`.
- **Done when:** Q3 is answered, including the fallback if no line reports resolution changes (options: GStreamer caps lines via `GST_DEBUG`, or reading the video window's size before reparenting).

### F0.4 — Embedding prototype `[x]`
- A throwaway ~50-line WPF app: start `uxplay.exe`, wait for connect, find the window with `EnumWindows` + PID, strip styles, `SetParent` into the window, `MoveWindow` to fill it.
- Try it twice: `AllowsTransparency="True"` and `"False"` (switchable by a command-line flag). Chesen runs both and reports what they see.
- **Done when:** Q4 is answered, confirmed by Chesen for both modes. If the result contradicts D-004, stop and revisit the architecture before F1.

### F0.5 — Video window behavior `[x]`
- The F0.4 prototype logs the window class, styles, and when the window appears (on launch vs on connect).
- From those logs: how long it's visible before the prototype hides it. Chesen confirms visually what happens on resize (stretch or letterbox), and which `d3d11videosink` properties `-vs` accepts (`fullscreen-toggle-mode`, `force-aspect-ratio`).
- **Done when:** Q5 and Q6 are answered.

### F0.6 — Audio session `[x]`
- While mirroring a video with sound, Chesen follows Claude Code's checklist in the Windows Volume Mixer to check whether `uxplay.exe` has its own entry and can be muted.
- **Done when:** Q7 is answered.

### F0 exit gate
- [x] `docs/spike-results.md` answers Q1–Q8 with evidence.
- [x] D-006 (UxPlay version) is decided and pinned in `ARCHITECTURE.md`.
- [x] Any decision that F0 contradicted is updated in `ARCHITECTURE.md` (with a short "changed because" note).

**Checkpoint questions — answer in your own words before F1:**
1. Why can't a layered window show a child HWND from another process?
2. What exactly does `KILL_ON_JOB_CLOSE` guarantee that `Process.Exited` + `Kill()` can't?
3. Where in the code will DIP → physical pixel conversion happen, and why only there?

---

## 4. Phase 1 — Foundation → `v0.1.0`

### F1.1 — Solution skeleton `[ ]` · Codex
- `iMirror.sln`, `src/iMirror.Core` (`net10.0`), `src/iMirror.App` (`net10.0-windows`, WPF), `tests/iMirror.Core.Tests` (xUnit).
- `Directory.Build.props`: `Nullable=enable`, `TreatWarningsAsErrors=true`, `ImplicitUsings=enable`, latest LangVersion; App sets `EnableWindowsTargeting=true` so it also compiles on Linux.
- `.gitignore` (VS/Rider/.NET + `engine/`, `*.exe`, `*.dll`, `spike/`), `.editorconfig`, `LICENSE` (MIT), placeholder `README.md`, `THIRD_PARTY_NOTICES.md` stub.
- **Done when:** `dotnet build` and `dotnet test` pass on Windows and Linux; the App launches an empty window on Windows.

### F1.2 — CI + license guard `[ ]` · Codex · *parallel-safe after F1.1*
- `.github/workflows/ci.yml` on `windows-latest`: restore, build, test, `dotnet format --verify-no-changes`.
- `scripts/check-no-binaries.ps1`: fails if `git ls-files` contains `*.exe`, `*.dll`, or anything under `engine/`.
- **Done when:** CI is green on a PR; a test PR that adds a dummy `.dll` fails CI.

### F1.3 — UxPlay args builder `[x]` · Codex · *parallel-safe*
- `UxPlayOptions` record + `UxPlayArgsBuilder` (ARCHITECTURE §10.2). Release vs diagnostic profiles.
- **Done when:** unit tests cover the default profile, diagnostic profile, a name with spaces/UTF-8, and the `-vs` value with properties quoted correctly.

### F1.4 — UxPlay log parser `[x]` · Codex · *parallel-safe* · depends on F0.3
- `EngineEvent` types + `UxPlayLogParser` built **only** from `tests/fixtures/logs/`.
- **Done when:** every fixture file has a test asserting the exact event sequence; unknown lines produce no event; the parser never throws on random input (one fuzz-style test with garbage lines).

### F1.5 — State machine + layout math `[x]` · Codex · *parallel-safe*
- `MirrorStateMachine` exactly as in ARCHITECTURE §11 (pure; time passed in for backoff).
- `LayoutCalculator` + `DpiMath`: presets, portrait/landscape, corner radius ratio, chrome margin, physical px rounding.
- **Done when:** every arrow in the state diagram has a test; layout tests at 100/125/150/175% DPI and on both orientations, with expected rects written out by hand in the test.

### F1.6 — Native layer `[x]` · Claude Code · depends on F1.1
- Add `Microsoft.Windows.CsWin32`, `NativeMethods.txt` with only the APIs we need.
- `JobObject` (create, set `KILL_ON_JOB_CLOSE`, assign, `SafeHandle` disposal), `WinEventHook` wrapper (keeps its delegate alive!), `DwmHelper` (corner preference).
- **Done when:** a small manual test proves that killing iMirror from Task Manager also kills a child `notepad.exe` started through `JobObject`.

### F1.7 — Engine locator + process service `[x]` · Claude Code · depends on F1.3, F1.4, F1.6
- `EngineLocator` (§8.2), `UxPlayProcessService` (§10.3–10.5): isolated env, async line reading, parser, events, restart with backoff.
- Generic host + DI + Serilog file logging (`%LOCALAPPDATA%\iMirror\logs\`), set up in `App.xaml.cs`.
- **Done when:** with the real engine, the log shows `ServerReady` → `ClientConnected` → `ClientDisconnected` when you connect/disconnect the phone (video may still open in its own window; that's fine for F1); killing `uxplay.exe` by hand triggers `Recovering` and a restart.
- **Status 2026-12-23:** done. The log of a real iPhone session shows `ServerReady`, `ClientConnected` and `ClientDisconnected`.

### F1.8 — HostWindow + ChromeWindow without video `[~]` · Antigravity (visuals) + Claude Code (Win32 parts) · depends on F1.5, F1.6
- HostWindow: non-layered, region-clipped phone shape, `IdleView`.
- ChromeWindow: owned, layered, shadow + titanium ring + hover bar (buttons wired to commands, some disabled until F2/F3), click-through toggling, cursor polling, drag forwarding, position sync (§9.3–9.6).
- `MainViewModel` bound to state: status text for `EngineMissing`, `Starting`, `Advertising`, `Error`.
- **Done when:** the idle phone window looks right at 100% and 150% DPI, the ring hides the region edge (zoom into a screenshot), the bar appears/disappears on hover, clicking the shadow area passes through to the desktop, dragging moves both windows together, minimize/restore works.
- **Status 2026-12-23:** the owner confirmed look, hover bar, drag, minimize and click-through at 125% scaling. Open: 100% and 150%.

### F1 exit gate
- [ ] CI green; `dotnet test` covers Core.
- [ ] Manual checklist §7 items M1–M6 pass. M1 and M3–M6 passed at 125% scaling (2026-12-23). M2 is open: the engine needed 1.1–7.8 s to get ready, and the target is 2 s.
- [x] Tag `v0.1.0`.

**Checkpoint questions:**
1. Why does the hover logic poll the cursor instead of using WPF `MouseEnter`?
2. What happens to the `WinEventHook` callback if its delegate gets garbage-collected?
3. Walk through what the state machine does when the engine dies during `Streaming`.

---

## 5. Phase 2 — Live mirroring → `v0.2.0`

### F2.1 — Video window locator `[~]` · Claude Code
- WinEvent hook + `EnumWindows` fallback, matched on PID + class name from F0.5, 5 s timeout (§10.6).
- **Done when:** on connect, the HWND is found in < 200 ms in 10/10 attempts (log the timing).
- **Status 2026-12-23:** works with a real iPhone. Found 1435 ms after the connection, because the engine opens its window that late (F0.5). The 200 ms target can only apply from the moment the window appears. Open: 10 connections with the real engine.

### F2.2 — Embedder `[x]` · Claude Code · depends on F2.1
- Hide → strip styles → `SetParent` → fill client area (physical px) → show. Clean detach on disconnect; the idle view comes back.
- **Done when:** live video shows inside the phone window with no stray top-level window remaining; no visible flash longer than one frame (check with a screen recording); 10 connect/disconnect cycles without leaks (GDI/USER object counts in Task Manager stay flat).
- **Status 2026-12-23:** done. The owner confirmed the video inside the frame; 40 connection cycles with a fake engine showed no leak.

### F2.3 — Rotation and relayout `[~]` · Claude Code · depends on F2.2, F1.4
- On `VideoSizeChanged` (or the fallback chosen in F0.3): recompute layout, resize the host around its center (clamped to the work area), update the region and chrome.
- **Done when:** rotating the phone switches portrait ↔ landscape with no letterboxing and no misaligned ring at 100/125/150%.
- **Status 2026-12-23:** the owner confirmed rotation both ways with a real iPhone at 125% scaling. Open: 100% and 150%.

### F2.4 — Drag / sync polish `[ ]` · Claude Code
- Measure overlay lag while dragging fast. If visible, implement the alternative from ARCHITECTURE §9.6 and keep whichever looks better.
- **Done when:** no visible gap between ring and video while dragging (screen recording at 60 fps, check frame by frame).

### F2.5 — Size presets + topmost `[~]` · Antigravity · *parallel-safe with F2.4*
- One size button in the hover bar cycles Small → Medium → Large; pin toggles `Topmost` on both windows. *Changed from three size buttons: they leave no drag area at the Small size.* Mute and screenshot stay hidden until F3 for the same reason.
- **Done when:** presets resize correctly on a 1080p and a 1440p/4K monitor; pin state survives minimize/restore.
- **Status 2026-12-23:** the owner confirmed sizes and pinning at 125% scaling. Open: a 1440p or 4K monitor.

### F2.6 — Multi-monitor DPI `[ ]` · Claude Code
- Handle `DpiChanged` when dragging between monitors with different scaling.
- **Done when:** M9 in the manual checklist passes.

### F2.7 — Watchdog + recovery `[~]` · Claude Code
- §10.7 watchdog; engine crash while streaming → detach, `Recovering`, restart, idle view, the phone can reconnect.
- **Done when:** killing `uxplay.exe` mid-stream never freezes the UI and the app is ready again within 3 s; suspending `uxplay.exe` (Resource Monitor → Suspend process) triggers the watchdog instead of a frozen UI.
- **Status 2026-12-23:** crash and hang recovery verified with a fake engine. Open: suspending the real `uxplay.exe` during a stream.

### F2.8 — Performance check `[ ]` · You
- Repeat F0.2 measurements through iMirror.
- **Done when:** fps is within the targets in ARCHITECTURE §3 compared to the F0 baseline, and Chesen sees no noticeable latency compared to running `uxplay.exe` standalone; results added to `spike-results.md`.

### F2 exit gate
- [ ] Manual checklist M1–M12 pass.
- [ ] Tag `v0.2.0`.

**Checkpoint questions:**
1. Why is the region set on the HostWindow and not on the video window?
2. What does `SendMessageTimeout` with `SMTO_ABORTIFHUNG` protect us from?
3. Explain the rotation flow from the log line to the new window size.

---

## 6. Phase 3 — Polish & ship → `v1.0.0`

### F3.1 — Tray `[~]` · Antigravity
- `H.NotifyIcon.Wpf`; close button hides to tray; tray menu per ARCHITECTURE §12; auto-show on connect.
- **Done when:** close → app keeps advertising; phone connects → window appears; Quit kills the engine (check Task Manager).
- **Status 2026-12-23:** checked with a fake engine and approved for merge. Open: the tray icon, its menu and Quit on screen, and showing on connect with a real iPhone.

### F3.2 — Mute `[~]` · Claude Code
- `AudioSessionService` per §12.
- **Done when:** mute persists across reconnects and across an output device change (plug/unplug headphones).

### F3.3 — Screenshot `[~]` · Claude Code
- `PrintWindow` at full stream size through an off-screen window (§12).
- **Done when:** screenshots in portrait and landscape match the stream resolution, aren't black, and don't include the bezel or hover bar.

### F3.4 — Settings persistence `[~]` · Codex (model/store) + Antigravity (wiring)
- **Done when:** preset, pin, mute and last position (per monitor) are restored on next launch; a corrupted JSON file falls back to defaults with a log warning.
- **Status 2026-12-23:** checked with a fake engine and approved for merge. Open: a check by the owner, mute (F3.2) and a second monitor.

### F3.5 — Firewall & first run `[ ]` · Claude Code
- First run: if the engine starts but the phone can't see "iMirror", show a hint. Optional "Fix firewall" button that runs (elevated, after asking the user):
  `netsh advfirewall firewall add rule name="iMirror (UxPlay)" dir=in action=allow program="<full path to uxplay.exe>" enable=yes profile=private`
- **Done when:** on a fresh Windows user profile, a non-technical user can connect by following only the on-screen text.

### F3.6 — Engine build script `[ ]` · Codex
- `scripts/build-engine.sh` automates F0.1 for the pinned version: install packages, clone the pinned commit (D-006), build, collect DLLs and plugins, write `ENGINE_VERSION.txt` and `LICENSES/`. A draft already exists from F0.1.
- **Done when:** a clean MSYS2 install + this script produces an `engine/` folder that works with iMirror.
- **Open items (from the PR #3 review):**
  - [ ] `pacman -Qoq` under `set -euo pipefail` can abort the script silently on a path no package owns; handle that case explicitly.
  - [ ] MSYS2 packages are not pinned, so a rebuild can pull a different GStreamer/FFmpeg. Pin them, or document the drift and record versions in `ENGINE_VERSION.txt`.

### F3.7 — Packaging `[ ]` · Codex
- `dotnet publish` framework-dependent `win-x64` (decide self-contained vs framework-dependent by zip size; document why) + `engine/` → `iMirror-v1.0.0-win-x64.zip`.
- `THIRD_PARTY_NOTICES.md` complete (UxPlay GPL-3.0 with source link to the exact commit, GStreamer LGPL, FFmpeg, every NuGet package).
- **Done when:** the zip runs on a clean Windows 11 machine/VM; license files are inside the zip.
- **Open item (from the PR #3 review):**
  - [ ] FFmpeg accounts for 127 of the 135 engine DLLs (~183 MB). Video is hardware-decoded (`d3d12h264dec`), so libav is only needed for AAC-ELD/ALAC audio. Investigate a slimmer audio path (e.g. a minimal FFmpeg build or a different decoder) to shrink the zip.

### F3.8 — README + demo `[ ]` · You + any agent
- README: what it is, GIF, requirements, install, troubleshooting (firewall, same Wi-Fi network, VPN), architecture summary + link, license section explaining the MIT/GPL split.
- Demo GIF: connect → rotate → preset change → screenshot.
- **Done when:** someone who has never seen the project can install and use it from the README alone (ask a friend).

### F3 exit gate / release checklist
- [ ] Manual checklist §7 fully passes on a clean VM.
- [ ] No binaries in git history (`check-no-binaries.ps1` + `git log --stat` spot check).
- [ ] GitHub Release `v1.0.0` with zip, SHA-256 checksum and release notes.
- [ ] LinkedIn/portfolio post drafted.

**Checkpoint questions:**
1. If someone asks "is your app GPL now because it ships uxplay.exe?", what's your answer and why?
2. What would you change first if you rewrote this with in-process rendering in v2?

---

## 7. Manual test checklist

Run on Windows 11 with a real iPhone. Record pass/fail in the PR for the tasks that affect it.

| # | Scenario | Expected |
|---|---|---|
| M1 | Launch without `engine/` | Clear "engine missing" message, no crash |
| M2 | Launch with engine | "iMirror" appears in the iPhone's Screen Mirroring list within 2 s |
| M3 | Hover top edge / leave | Bar fades in / out; buttons respond |
| M4 | Click on shadow area | Click goes to the window behind |
| M5 | Drag window fast | Ring and video stay aligned |
| M6 | Minimize / restore | Both windows hide/show together |
| M7 | Connect phone | Video appears inside the phone frame; no stray window |
| M8 | Rotate phone | Window switches orientation, no black bars |
| M9 | Drag between 100% and 150% monitors | Ring, region and video stay aligned |
| M10 | Disconnect from phone | Idle screen returns; can reconnect |
| M11 | Kill `uxplay.exe` mid-stream | UI stays responsive; ready again within 3 s |
| M12 | Lock phone while mirroring | Handled like disconnect or pause; no crash |
| M13 | Close button → tray → phone connects | Window reappears with video |
| M14 | Quit from tray | No `uxplay.exe` left in Task Manager |
| M15 | Kill iMirror from Task Manager | No `uxplay.exe` left (Job Object) |
| M16 | Screenshot portrait + landscape | Correct PNGs in `Pictures\iMirror` |
| M17 | Mute, reconnect, swap headphones | Still muted |
| M18 | Relaunch app | Preset, pin, mute, position restored |
