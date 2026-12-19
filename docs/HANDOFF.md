# iMirror — Agent Handoff (Claude Code → Codex + Antigravity)

> **Date:** 2026-12-13 · Written by Claude Code before handing the rest of the project to **Codex** and **Antigravity**.
> Read order for every agent: `AGENTS.md` → `docs/ARCHITECTURE.md` → `docs/PLAN.md` → **this file** → `docs/spike-results.md`.
> Where this file and `PLAN.md` disagree on **who** does a task, this file wins. Where they disagree on **what** a task is, `PLAN.md` wins.

---

## 1. Where the project stands

| Item | State |
|---|---|
| F0.1 engine build | Done, merged (PR #3). `engine/` exists **only on Chesen's PC** (gitignored, ~183 MB). |
| F0.2 baseline, F0.3 log fixtures | Done in PR #5 (`docs/f0-spike-results`). **Must be reviewed and merged first.** |
| F0.4 embed prototype, F0.5 video window, F0.6 audio | **Not started.** Next on the critical path. |
| F0 exit gate | Open: Q4–Q7 unanswered; ARCHITECTURE §10.2/§10.3 still need the F0 findings (§3 below). |
| F1–F3 | Not started. No `src/` folder yet. |

Merge order: **PR #5 → this handoff PR → F0.4 …**

## 2. Who does what now

Claude Code is no longer available. Every task that `PLAN.md` gives to Claude Code moves to **Codex**. Antigravity keeps its visual tasks and becomes the default reviewer of Codex's PRs (author ≠ reviewer, PLAN §2 rule 3).

**Codex local vs cloud.** Tasks that need `engine/`, the gitignored `spike/` folder, or Windows must run in **Codex on Chesen's PC, in this repo folder** (CLI / IDE / desktop app), not in a cloud sandbox. Core-only tasks can run anywhere.

| Task | Author | Where | Reviewer |
|---|---|---|---|
| F0.4 + F0.5 + F0.6 (one prototype, one phone session) | Codex | **local** | Antigravity |
| F0 exit gate (docs PR) | Codex | any | Antigravity |
| F1.1 skeleton | Codex | any | Antigravity |
| F1.2 CI, F1.3 args, F1.4 parser, F1.5 state + layout | Codex | any (parallel worktrees) | Antigravity |
| F1.6 native layer, F1.7 engine service | Codex | **local** | Antigravity |
| F1.8 HostWindow + ChromeWindow | Antigravity (XAML/visuals) **then** Codex (Win32: region, styles, click-through, drag, sync) | local | the other one |
| F2.1, F2.2, F2.3, F2.4, F2.6, F2.7 | Codex | **local** | Antigravity |
| F2.5 presets + topmost | Antigravity | local | Codex |
| F2.8 perf check | Chesen (Codex writes the measuring script) | local | — |
| F3.1 tray | Antigravity | local | Codex |
| F3.2 mute, F3.3 screenshot, F3.5 firewall/first run | Codex | **local** | Antigravity |
| F3.4 settings | Codex (model/store) then Antigravity (wiring) | any / local | the other one |
| F3.6 engine script, F3.7 packaging | Codex | local (needs MSYS2) | Antigravity |
| F3.8 README + demo | Chesen + any agent | — | — |

## 3. Facts learned in F0 that are not yet in ARCHITECTURE.md

These come from `docs/spike-results.md`. Use them; the F0 exit-gate PR moves them into ARCHITECTURE.

1. **Release launch args** (§10.2):
   `-n iMirror -nh -p -fps 60 -vs "d3d11videosink fullscreen-toggle-mode=none force-aspect-ratio=true" -as wasapisink`
   - **No `-s`** (default 1920x1080). Decided by Chesen: `-s 1290x2796@60` made landscape 1290x596 and stuttered. Don't add `-s` back.
   - Both `-vs` properties are accepted by the engine (a bogus property makes `gst_parse_launch failed`). Their *visual* effect is still to be confirmed in F0.5.
   - No `-d`, no `-FPSdata` in release.
2. **Extra engine environment variable** (§10.3): `GST_DEBUG=h264parse:4`. Without it, rotation is invisible in the log.
3. **Stream sizes with default `-s`:** portrait **498x1080**, landscape **1920x886**.
4. **Log parser traps** (F1.4):
   - Rotation is only the GStreamer stderr line `… h264parse … resolution changed WxH`. The element name changes per connection (`<h264parse0>`, `<h264parse2>`): match `resolution changed (\d+)x(\d+)`, not the element name or column positions.
   - UxPlay's `*** codec is h264: geometry is (w,h)=…` appears **once** per connection (initial size).
   - `*** ERROR: *** invalid ntp_time < gst_audio_pipeline_base_time` is printed dozens of times on audio start and is **not** an error. Never map the generic `*** ERROR:` prefix to `EngineError`.
   - `ClientDisconnected` = `raop_rtp_mirror->running is no longer true` followed by `Connection closed on socket <n>`. Allow intervening lines, including `client may be offline` warnings that also appear mid-session. A warning alone does not indicate a disconnect or engine failure. Same pair for Stop Mirroring on the phone, closing the video window, and a ~3 min timeout.
   - `GStreamer error (video): d3d11videosink_h264 Output window was closed` → `EngineError`.
   - In `connect-window-closed.txt`, `Begin streaming to GStreamer video pipeline` repeats during teardown after the video error. Do not infer a restart from this line alone.
   - Phone lock prints **nothing**; the session stays connected.
   - The full event → line table is in `spike-results.md`, F0.3, "Q3".
5. **Decoder:** `d3d12h264dec` (hardware) on the AMD iGPU of a hybrid-GPU laptop. Fine; don't force the dGPU.
6. **Closing the video window kills the stream.** Once embedded the user can't reach its X button, but the embedder must never send `WM_CLOSE` to it.
7. **Fixtures** are in `tests/fixtures/logs/1.74-248d3c2/` (redacted; see its README). Missing and optional: `wifi-drop`, `second-device-attempt`.

## 4. How to work with Chesen (working agreements)

These were agreed during F0 and apply to every agent.

1. **Chesen does not hand-write code or test scripts.** The agent writes them. Chesen runs them in **their own PowerShell window** and only does the iPhone actions.
2. **Agents can't see the screen**, and processes started by an agent may run on an isolated desktop where no window appears (this happened in F0.1). Any script that opens a window or the video must be **run by Chesen**. Never claim a visual result from logs; ask Chesen and record their answer.
3. **Never kill a running `uxplay.exe`** you didn't start. Before any engine test, check for one; if it exists, stop and ask (it may be Chesen's live session).
4. **Phone/test steps for Chesen: short numbered steps, in Turkish.** Everything else (code, comments, commits, docs, script output) stays in English.
5. **Key-press prompts in scripts must say "click the PowerShell window first"** — a key pressed while the video window has focus doesn't reach the script.
6. **Smallest test that answers the question.** Batch everything that needs the phone into **one session of about 10 minutes**. No multi-run matrices: Chesen stopped one in F0.2 because it took too long. Do non-phone work without asking.
7. **Keep replies short.** Chesen reviews and merges every PR and writes the 2–4 sentence explain-back (PLAN §2 rule 4); give a plain summary they can base it on.
8. Spike scripts go in the gitignored `spike/` folder. Reuse `spike/EngineRun.ps1` (starts the engine with the §10.3 environment and timestamps every line into `spike/logs/`). Logs stay in `spike/logs/`; only redacted fixtures get committed.
9. Redact personal data before committing any log (phone name, MACs, IPs, UUIDs, Windows user name): see the fixture README for the placeholders.

## 5. Ready-to-paste prompts

Each block is a whole prompt. Paste it as is; replace nothing unless it says so.
After an author finishes, paste the **review prompt** (§5.last) into the other tool.

### 5.1 Codex (local) — F0.4 + F0.5 + F0.6

```text
Read AGENTS.md, docs/ARCHITECTURE.md, docs/PLAN.md, docs/HANDOFF.md and docs/spike-results.md.
Do tasks F0.4, F0.5 and F0.6 from docs/PLAN.md together, following HANDOFF.md §4.
Work on branch docs/f0-embed-results (create it from main).

1. Write a throwaway WPF prototype in spike/EmbedPrototype (gitignored, never committed;
   net10.0-windows, hand-written P/Invoke is fine here because it is throwaway).
   It starts engine/bin/uxplay.exe with the environment and release args from HANDOFF.md §3
   (reuse the logic of spike/EngineRun.ps1), reads stdout/stderr on background threads into
   spike/logs/f04-<mode>.txt with ms timestamps, waits for the connect line, finds the video
   window with EnumWindows + PID, logs its class name, styles, ex-styles, size and the time it
   appeared (relative to engine start and to the connect line), then hides it, strips styles,
   SetParent into the WPF window and MoveWindow to fill the client area (physical pixels).
   A command-line flag switches AllowsTransparency=True / False (Q4).
   Also try one resize of the host window so Chesen can say stretch vs letterbox (Q5).
2. Write spike/f04-session.ps1 that builds and runs the prototype in both modes, one after
   the other, and asks Chesen a few y/n questions per mode (video visible? flash before
   embedding? stretch or letterbox after resize?). Key prompts must say
   "click the PowerShell window first". Save answers into spike/logs/.
3. Write spike/SESSION-2.md: numbered steps in Turkish for ONE ~10 minute phone session that
   covers both modes AND the F0.6 Volume Mixer check (is there a separate uxplay.exe entry,
   what is its name, does muting it silence the PC?).
4. Before running anything: check whether uxplay.exe is already running; if so, stop and ask.
   Do not run the GUI yourself; tell me exactly which command to run in my own PowerShell.
5. After I run the session and report, analyze spike/logs/, fill in the F0.4, F0.5 and F0.6
   sections of docs/spike-results.md, update Q4–Q7 in ARCHITECTURE.md §14, tick F0.4–F0.6
   in PLAN.md, and open a PR. If Q4 contradicts D-004, stop and explain before writing docs.
Report per AGENTS.md "When you finish a task".
```

### 5.2 Codex — F0 exit gate

```text
Read AGENTS.md, docs/ARCHITECTURE.md, docs/PLAN.md, docs/HANDOFF.md and docs/spike-results.md.
Do the "F0 exit gate" from docs/PLAN.md. Docs only, no code. Branch: docs/f0-exit-gate.
- Move the facts in HANDOFF.md §3 into ARCHITECTURE.md: §10.2 release args (no -s, the two
  -vs properties), §10.3 add GST_DEBUG=h264parse:4, and the confirmed results for D-004,
  D-005 and D-010 from spike-results F0.4/F0.5. Mark each changed decision with a short
  "changed because" note. Don't change any decision F0 didn't test.
- Tick the exit-gate boxes in PLAN.md that are now true; leave the rest open and say why.
- Change the "Who does what" table in PLAN.md §2 to match HANDOFF.md §2.
Open a PR and list every decision you touched.
```

### 5.3 Codex — F1.1 (then F1.2–F1.5 in parallel worktrees)

```text
Read AGENTS.md, docs/ARCHITECTURE.md, docs/PLAN.md and docs/HANDOFF.md.
Implement task F1.1 from docs/PLAN.md, and only that task. Branch: feat/F1.1-solution-skeleton.
Before writing code, list the files you will create or change and any open question.
Meet every "Done when" item, run dotnet build and dotnet test, then summarize what you did,
what you could not verify (the App window must be opened by me on Windows), and how to test it.
```

Same prompt for each of these, changing only the ID and branch, one Codex session per worktree, **after F1.1 is merged**:

| ID | Branch | Extra line to add to the prompt |
|---|---|---|
| F1.2 | `feat/F1.2-ci-license-guard` | — |
| F1.3 | `feat/F1.3-args-builder` | `The default (release) profile must produce exactly the args in HANDOFF.md §3 item 1; the diagnostic profile adds -d and -FPSdata.` |
| F1.4 | `feat/F1.4-log-parser` | `Build the rules only from tests/fixtures/logs/1.74-248d3c2/ and respect every trap in HANDOFF.md §3 item 4.` |
| F1.5 | `feat/F1.5-state-layout` | `Use the stream sizes in HANDOFF.md §3 item 3 as the realistic test cases.` |

### 5.4 Codex (local) — F1.6, F1.7

Same prompt as 5.3 with these IDs, one at a time:

| ID | Branch | Extra line |
|---|---|---|
| F1.6 | `feat/F1.6-native-layer` | `Show me a plan before editing Native/. The Task Manager test must be a script I run.` |
| F1.7 | `feat/F1.7-engine-service` | `Use the environment in HANDOFF.md §3 item 2. Never kill a uxplay.exe you didn't start. Give me Turkish phone steps for the connect/disconnect check.` |

### 5.5 Antigravity — F1.8 (visual part)

```text
Read AGENTS.md, docs/ARCHITECTURE.md (especially §9), docs/PLAN.md and docs/HANDOFF.md.
Implement the visual part of task F1.8 only. Branch: feat/F1.8-windows-visual.
Scope: HostWindow XAML (non-layered, AllowsTransparency="False", black, IdleView with the
"Control Center → Screen Mirroring → iMirror" hint), ChromeWindow XAML (layered, shadow
~24 DIP margin, titanium ring 3–4 px #2C2C2E → #1C1C1E, hover bar with close, minimize, pin,
drag area, status, screenshot, mute, presets; buttons bound to commands, unfinished ones
disabled), the 150 ms hover bar fade, and MainViewModel status text for EngineMissing,
Starting, Advertising and Error.
Out of scope (Codex does it next): SetWindowRgn, extended window styles, click-through,
cursor polling, drag forwarding, position sync. Leave clear TODO hooks for them.
Never add DropShadowEffect, BlurEffect or AllowsTransparency to HostWindow.
Run dotnet build and dotnet test. Tell me how to launch it; I'll judge the look at 100% and 150%.
```

### 5.6 Codex (local) — F1.8 (Win32 part)

```text
Read AGENTS.md, docs/ARCHITECTURE.md §9, docs/PLAN.md and docs/HANDOFF.md.
Finish task F1.8 on branch feat/F1.8-windows-win32 (from main after the visual part is merged):
region-clipped HostWindow (§9.2, CreateRoundRectRgn diameter + exclusive right/bottom, don't
delete the region after SetWindowRgn, DWMWCP_DONOTROUND), ChromeWindow ex-styles and
click-through toggling (§9.3, §9.5, 50 ms cursor polling), drag forwarding and position sync
(§9.6), minimize/restore. All geometry through DpiMath in physical pixels.
Show me a plan before editing. Meet every "Done when" item of F1.8 that a script can check;
give me a numbered manual checklist for the visual ones (100% and 150%).
```

### 5.7 Later tasks

For every other task, use the PLAN §2 prompt template with the ID and branch, plus:
- the author and reviewer from §2 of this file;
- for engine/phone tasks: `Follow HANDOFF.md §4. Give me Turkish phone steps; I run the GUI.`

### 5.last Review prompt (paste into the tool that did NOT write the code)

```text
Read AGENTS.md, docs/ARCHITECTURE.md, docs/PLAN.md and docs/HANDOFF.md.
Review the diff of branch <branch> against main for task <ID>.
Check it against the AGENTS.md rules, the task's "Done when" list and HANDOFF.md §3–§4.
Report: bugs, Win32/DPI mistakes, threading issues, license problems, missing tests.
Do not rewrite the code; list findings with file and line, most serious first.
```
