# AGENTS.md — rules for coding agents working on iMirror

Read this file, `docs/ARCHITECTURE.md`, `docs/PLAN.md` and `docs/HANDOFF.md` before any change. `docs/HANDOFF.md` says who owns each task now, lists F0 findings not yet in the architecture, and has the working agreements with Chesen.
These rules apply to every agent (Claude Code, Codex, Antigravity) and override generic habits.

## What this project is

iMirror: a Windows 11 app that mirrors an iPhone over AirPlay in a frameless, phone-shaped window (macOS iPhone Mirroring look). The AirPlay engine is **UxPlay (`uxplay.exe`, GPL-3.0)**, run as a separate process. Our code is **MIT**.

## Hard rules (never break)

1. **License boundary.** Never commit `*.exe`, `*.dll`, or anything under `engine/`. Never copy UxPlay/GStreamer/FFmpeg source into this repo. Never load UxPlay or GStreamer in-process (no P/Invoke into their DLLs). UxPlay is only ever started as a separate process.
2. **One task at a time.** Implement only the task ID you were given from `docs/PLAN.md`. Don't refactor unrelated code. If another change is needed, say so instead of doing it.
3. **Don't silently change decisions.** If a task conflicts with `docs/ARCHITECTURE.md` (decisions D-xxx), stop and explain the conflict. Don't "fix" the architecture inside a feature PR.
4. **No guessed log formats.** `UxPlayLogParser` rules must come from files in `tests/fixtures/logs/`. If a needed fixture is missing, stop and ask.
5. **Don't touch the window model casually.** `HostWindow` must stay non-layered (`AllowsTransparency="False"`). Only `ChromeWindow` is layered. Don't add `DropShadowEffect`, `BlurEffect` or `AllowsTransparency` to `HostWindow`.
6. **English only** in code, comments, commit messages, and commands.
7. **Agents cannot see the screen, and some agents run on an isolated desktop.** Never claim GUI behavior works; give the user a runnable script and ask them to confirm.

## Stack

- .NET 10 (`net10.0` for Core, `net10.0-windows` + WPF for App), C# latest, nullable enabled, warnings as errors.
- Allowed NuGet packages: `CommunityToolkit.Mvvm`, `Microsoft.Extensions.Hosting`, `Microsoft.Windows.CsWin32`, `H.NotifyIcon.Wpf`, `NAudio.Wasapi`, `Serilog.Extensions.Hosting`, `Serilog.Sinks.File`, `xunit` (+ runner), `Shouldly`. Anything else: ask first and give the license.
- **Forbidden:** Electron, WebView2, WinUI 3, WinForms UI (WinForms types for interop only if unavoidable), FluentAssertions v8+ (commercial license).

## Architecture boundaries

- `src/iMirror.Core` (**no Windows references, no WPF, no P/Invoke**): args builder, log parser, state machine, layout/DPI math, settings model. Pure, deterministic, fully unit-tested. Time and I/O are passed in, never read inside.
- `src/iMirror.App`: WPF views, view models, services, `Native/`. Services are registered in DI (`App.xaml.cs`), never `new`-ed inside view models.
- `Native/`: P/Invoke comes only from **CsWin32** via `NativeMethods.txt`. Don't hand-write `DllImport`s unless CsWin32 can't generate the API; if you must, explain why in a comment.
- MVVM: no code-behind logic except purely visual concerns (animations, window message hooks that forward to services).

## Win32 / WPF rules

- **All Win32 geometry is in physical pixels.** Convert DIP ↔ physical only through `DpiMath` with the window's current DPI (`VisualTreeHelper.GetDpi`). Never pass DIPs to `MoveWindow`, `SetWindowPos`, `CreateRoundRectRgn`.
- `CreateRoundRectRgn` takes the ellipse **diameter**, and right/bottom are exclusive. After a successful `SetWindowRgn`, the system owns the region: **don't delete it**.
- Keep delegates passed to native callbacks (WinEvent hooks, `EnumWindows`) referenced for their whole lifetime.
- Use `SafeHandle`s (CsWin32 provides them). Dispose job objects and hooks deterministically.
- Never block the UI thread on process I/O. Read stdout/stderr on background tasks; marshal to the dispatcher only in view models.
- Cross-process `SetParent` can freeze our UI if the engine hangs; use `SendMessageTimeout` with `SMTO_ABORTIFHUNG` when talking to the video HWND.
- Any change to window styles, regions or DPI handling must be manually checked at 100% and 150% scaling. Say in your summary whether you could do this.

## Code style

- File-scoped namespaces, `sealed` by default, `record` for immutable data, `async` methods end in `Async` and take a `CancellationToken`.
- No `static` mutable state. No `async void` except event handlers.
- Log with `ILogger<T>` and structured messages (`"Engine exited with code {ExitCode}"`), never string concatenation.
- Public types and non-obvious Win32 code get a short XML doc comment explaining *why*, not *what*.

## Commands

```bash
dotnet build
dotnet test
dotnet format --verify-no-changes
pwsh ./scripts/check-no-binaries.ps1
```

Core and its tests build and run on Linux. The App needs Windows to run; it compiles on Linux thanks to `EnableWindowsTargeting=true`.

## Git

- Branch per task: `feat/<task-id>-<short-name>` or `fix/<task-id>-<short-name>`.
- Conventional Commits, English: `git commit -m "feat(app): embed video window into host window"`.
- Small, focused commits. Tick the task's checkbox in `docs/PLAN.md` in the same PR.
- Never force-push to `main`. Never commit secrets or local paths.

## When you finish a task, report

1. Files created/changed.
2. How each "Done when" item was verified, and which ones you **could not** verify (e.g. needs a real iPhone, needs a 150% DPI monitor).
3. Manual test steps for the human.
4. Anything in the spec that looked wrong or ambiguous.

## When to stop and ask

- The spec is ambiguous or conflicts with what you observe.
- You need a new NuGet package, a new decision, or a change outside the task's files.
- A test needs real hardware or a fixture that doesn't exist.
- You're about to work around a Win32 problem with sleeps, retries or magic offsets.
