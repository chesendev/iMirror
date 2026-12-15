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

I build tools I want to use myself, with help from AI agents and automation. iMirror is one of them.
