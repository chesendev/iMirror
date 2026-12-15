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

I set the product direction and decide what ships. **ChesenOS** coordinates the work between Codex, Claude Code and Gemini through Antigravity. Each task has one owner, a reviewer and a clear definition of done.

### How the team divides a feature

Take the floating controls. When should they appear? What happens if someone moves the pointer away while navigating with the keyboard? These questions become small, independent tasks.

| Role | Responsibility |
| --- | --- |
| ChesenOS | Track dependencies, assign work and preserve decisions across sessions. |
| Codex | Coordinate integration, connect components and turn edge cases into regression tests. |
| Claude Code | Develop core logic and examine interactions between components. |
| Gemini via Antigravity | Explore interface behavior, accessibility and alternative implementations. |

Roles rotate. For the [control bar](https://github.com/chesendev/iMirror/pull/13), Gemini drafted the visibility rules and Claude reviewed them. For the [video window filter](https://github.com/chesendev/iMirror/pull/14), Claude drafted the logic and Gemini examined how it could select the wrong window.

### How work moves forward

Independent tasks use separate Git worktrees. Each reviewer looks for a specific failure, explains how to reproduce it and sends the finding back to the author. If the two disagree, the project requirements and reproducible evidence guide the decision.

When work pauses, the next agent inherits the branch, decisions, open questions and remaining checks. Tasks that need hands-on testing go into a shared queue so unrelated development can continue. I review the proposed changes before merging them.

[Follow the work in progress](https://github.com/chesendev/iMirror/pulls)
