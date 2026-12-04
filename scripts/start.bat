@echo off
setlocal
set "APP_DIR=%~dp0..\src\.artifacts\Release"
if exist "%~dp0..\..\.dotnet\dotnet.exe" (
    set "DOTNET_ROOT=%~dp0..\..\.dotnet"
    set "PATH=%DOTNET_ROOT%;%PATH%"
)
if not exist "%APP_DIR%\STranslate.exe" (
    echo STranslate.exe not found in %APP_DIR%
    echo Please build first: dotnet build .\src\STranslate.slnx -c Release
    pause
    exit /b 1
)
start "" /D "%APP_DIR%" "%APP_DIR%\STranslate.exe"
endlocal
