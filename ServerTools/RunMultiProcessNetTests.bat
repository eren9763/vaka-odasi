@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set ROOT=%~dp0..
set BIN=%~dp0bin
if not exist "%BIN%" mkdir "%BIN%"

"%CSC%" /nologo /target:exe /out:"%BIN%\VakaOdasiDedicatedServer.exe" /r:System.Web.Extensions.dll ^
  "%ROOT%\Assets\_Game\Scripts\Networking\PasswordSecurity.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\NetworkProtocol.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\AuthoritativeRoomServerEngine.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\RoomNetworkRouter.cs" ^
  "%~dp0DedicatedRoomServer\DedicatedServerHost.cs"
if errorlevel 1 exit /b 1

"%CSC%" /nologo /utf8output /target:exe /out:"%BIN%\VakaOdasiNetTestSuite.exe" /r:System.Web.Extensions.dll ^
  "%ROOT%\Assets\_Game\Scripts\Networking\PasswordSecurity.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\NetworkProtocol.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\AuthoritativeRoomServerEngine.cs" ^
  "%ROOT%\Assets\_Game\Scripts\Networking\RoomNetworkRouter.cs" ^
  "%~dp0MultiProcessNetTest\MultiProcessNetTestSuite.cs"
if errorlevel 1 exit /b 1

"%BIN%\VakaOdasiNetTestSuite.exe"
