# slutty

A voice-driven Windows desktop companion that listens, watches the active window, asks an AI worker for guidance, and points at UI targets on screen.

![screenshot](docs/screenshot.png)

> **Warning**: This project is in alpha stage. Many features are not yet implemented and the UX is still rough. Expect bugs and breaking changes.

## Features

- Voice-activated push-to-talk (`Ctrl + Alt`)
- Real-time microphone recording and playback
- AI-powered transcription (AssemblyAI with Windows Speech fallback)
- Active window capture and analysis
- Click-through overlay companion with pointer visualization
- Conversation memory across turns
- Tutor mode with idle-triggered observations
- Multi-monitor-aware point mapping
- JSON-based local settings persistence

## Requirements

- Windows 10 or 11
- .NET 9 SDK
- Visual Studio 2022 (recommended)

## Installation

```powershell
dotnet build .\slutty.sln
```

## Quick Start

Run from the repository root:

```bat
run.bat
```

Or with the .NET CLI:

```powershell
dotnet run --project .\src\Slutty.App\Slutty.App.csproj
```

## Worker API

The app communicates with an AI worker exposing these endpoints:

| Endpoint | Method | Description |
| -------- | ------ |-------------|
| `/chat` | POST | Send a chat message |
| `/tts` | POST | Text-to-speech |
| `/transcribe-token` | POST | Get transcription |

For local development, run the worker and set `Worker Base Url` to:

```
http://localhost:8787
```

## Configuration

Settings are stored in a local JSON file. Key options include:

- Model selection
- Hotkey customization
- Overlay appearance
- Transcript provider selection

## License

MIT License - [GitHub](https://github.com/mexyusef/slutty)