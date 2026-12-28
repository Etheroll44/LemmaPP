@echo off
setlocal
cd /d "%~dp0" || exit /b 1
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "AVALONIA_TELEMETRY_OPTOUT=1"

if /i "%~1"=="hot" (
    dotnet watch --project src\LemmaPlusPlus.Desktop
) else (
    dotnet watch --project src\LemmaPlusPlus.Desktop --no-hot-reload
)
