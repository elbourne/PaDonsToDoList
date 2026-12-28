@echo off
cd /d "%~dp0"
set "RID=%~1"
if "%RID%"=="" set "RID=win-x64"
dotnet publish PaDonsToDoList.csproj -c Release -r %RID% --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "publish\%RID%"
if errorlevel 1 (
    echo Publish failed.
    pause
    exit /b 1
)
echo Executable: publish\%RID%\PaDonsToDoList.exe
pause
