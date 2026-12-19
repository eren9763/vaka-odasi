@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set ROOT=%~dp0..
set BIN=%~dp0bin
if not exist "%BIN%" mkdir "%BIN%"

echo [Vaka Odasi] Bagimsiz Otoriter Sunucu derleniyor...
"%CSC%" /nologo /target:exe /out:"%BIN%\VakaOdasiDedicatedServer.exe" /r:System.Web.Extensions.dll ^
  "%ROOT%\Assets\_Game\Scripts\Networking\PasswordSecurity.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\NetworkProtocol.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\AuthoritativeRoomServerEngine.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\RoomNetworkRouter.cs" ^
  "%~dp0DedicatedRoomServer\DedicatedServerHost.cs"

if errorlevel 1 (
  echo Derleme hatasi!
  pause
  exit /b 1
)

echo [Vaka Odasi] Sunucu baslatiliyor (ws://127.0.0.1:7778)...
"%BIN%\VakaOdasiDedicatedServer.exe" --port 7778 --doc-grace 15 --seat-grace 120
