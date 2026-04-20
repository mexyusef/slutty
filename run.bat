@echo off
setlocal

cd /d "%~dp0"

echo Starting slutty...
dotnet run --project ".\src\Slutty.App\Slutty.App.csproj"
if errorlevel 1 (
    echo.
    echo slutty exited with an error.
    pause
)

endlocal
