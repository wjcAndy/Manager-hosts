@echo off
setlocal
set PROJECT=%~dp0HostsManager.WinForms\HostsManager.Profiles.csproj
set OUT=%~dp0dist-profiles
set DOTNET=C:\Program Files (x86)\dotnet\dotnet.exe
if not exist "%DOTNET%" exit /b 1
"%DOTNET%" publish "%PROJECT%" --configuration Release --runtime win-x64 --self-contained true --output "%OUT%" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false
if errorlevel 1 exit /b %errorlevel%
echo Published: %OUT%\HostsManager.exe
endlocal
