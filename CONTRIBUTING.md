# Contributing

Thanks for contributing to `slutty`.

## Ground rules

- Keep the project Windows-native.
- Prefer small, reviewable changes over broad rewrites.

## Development setup

1. Install the .NET 9 SDK.
2. Build the app:

```powershell
dotnet build .\slutty.sln
```

3. Run the app:

```powershell
dotnet run --project .\src\Slutty.App\Slutty.App.csproj
```

## Pull requests

- Describe the user-visible outcome.
- Mention any worker-contract changes explicitly.
- Include manual test notes for:
  - startup
  - push-to-talk
  - capture
  - overlay behavior
  - worker-backed analysis if touched

## Style

- Use clear names and keep abstractions narrow.
- Prefer ASCII unless a file already requires Unicode.
- Keep comments short and only where they save real reading time.
