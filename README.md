# iMirror

**Your iPhone, floating on Windows 11.**

Keep a live demo beside your slides, follow a mobile tutorial while you work, or share an app without reaching for a cable. iMirror is a lightweight AirPlay receiver in development for Windows 11. The goal is simple. Open **Control Center → Screen Mirroring → iMirror** on your iPhone. No companion app to install.

> **Early prototype** · We’ve tested the underlying receiver with a real iPhone. The custom Windows interface is still in development. There’s no end-user download yet.

## Planned interface

The design takes cues from Apple’s Liquid Glass. A slim titanium rim will frame the picture. Translucent controls will appear on hover and fade when you move away. Soft highlights will give the controls depth without requiring live background blur.

- **Turn your phone.** The window will follow portrait and landscape video while preserving the original proportions.
- **Keep it in sight.** Pin the window above other apps or switch between size presets.
- **Stay in the flow.** Mute the stream or take a screenshot from the floating controls.

These are planned features. Version one focuses on mirroring video and audio. Your iPhone remains the controller.

## Performance targets · awaiting app validation

| Design target | What we’ll check |
| --- | --- |
| 1080p output bounds · 60 fps during motion | Frame pacing, drops and actual stream dimensions in both orientations |
| Responsive playback | Added latency compared with standalone UxPlay |
| A lightweight desktop app | Up to 150 MB for the app while streaming, measured separately from the receiver |
| Quick discovery | Under two seconds from launch to appearing on the phone |

Actual video dimensions depend on the phone’s aspect ratio. The [early receiver experiments](docs/spike-results.md) document what has been tested so far.

## Under the hood

The design uses C# and .NET 10 for the WPF desktop shell. UxPlay runs as a separate process, with GStreamer handling hardware decoding and Direct3D 11 presenting video. The design keeps frame-by-frame pixel copies out of the managed UI.

[Architecture](docs/ARCHITECTURE.md) · [Development roadmap](docs/PLAN.md) · [MIT license for iMirror](LICENSE)

UxPlay is a separate GPL-3.0 project. Its binaries are not included here.

## How I build iMirror

I want to be able to explain every change that ships, even when an AI agent wrote the first draft. For iMirror, that starts with a question I can answer on a real phone.

### What happens when you turn the phone?

The receiver gave us the initial video size when the iPhone connected. Turn the phone sideways and that line never appeared again. A window that listened only for it would stay in portrait.

The clue was in a different stream of messages. GStreamer reported each resolution change, including a repeat of the initial size. We captured real sessions, removed identifying details and used those recordings to [test the parser](https://github.com/chesendev/iMirror/pull/11). It can now ignore the duplicate and report a new size when the picture rotates. Whether the window follows smoothly is a separate question for the Windows desktop.

### Inside the workshop

I use **ChesenOS**, a local Python and SQLite coordinator, to split work across Codex, Claude Code and Gemini through Antigravity. Each task has an owner, a separate reviewer and a Git worktree. A developer can work on the receiver while another works on the controls without editing the same files.

1. **Start with a constraint.** I set the product direction and record decisions in the [architecture](docs/ARCHITECTURE.md). For example, the controls should stay readable over moving video without a costly live blur.
2. **Build a small piece.** Keep decisions such as when to hide a toolbar in plain C#. That lets us exercise the timing without opening a window.
3. **Challenge the draft.** Another agent checks the assumptions and proposes a way to reproduce a failure. The coordinator records the result so a different agent can pick up the work after an interruption.
4. **Check it where it runs.** We develop on a Mac and test portable logic there. I group Windows rendering, sound and real AirPlay checks into short sessions on a Windows 11 laptop with an iPhone. I decide what merges and what ships.

[Open pull requests](https://github.com/chesendev/iMirror/pulls) show work in progress. The [receiver notes](docs/spike-results.md) explain what we observed on hardware.
