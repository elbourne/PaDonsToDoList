@echo off
cd /d "%~dp0"
dotnet build PaDonsToDoList.csproj -c Release
if errorlevel 1 (
    echo Build failed. Check that the .NET 10 SDK is installed.
    pause
    exit /b 1
)
echo Build successful.
echo Run bin\Release\net10.0-windows\PaDonsToDoList.exe
pause
