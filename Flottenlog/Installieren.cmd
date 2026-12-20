@echo off
setlocal
set "ZIEL=%LOCALAPPDATA%\Flottenlog"
echo Flottenlog 1.0.10 - Installation fuer dieses Windows-Konto
echo Bitte zuerst Flottenlog auch im Infobereich beenden.
echo Ziel: %ZIEL%
if not exist "%~dp0Flottenlog.exe" goto error
choice /C JN /M "Installieren oder aktualisieren"
if errorlevel 2 exit /b
if not exist "%ZIEL%" mkdir "%ZIEL%"
copy /y "%~dp0Flottenlog.exe" "%ZIEL%\Flottenlog.exe" >nul || goto error
copy /y "%~dp0Anleitung.txt" "%ZIEL%\Anleitung.txt" >nul
powershell.exe -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([IO.Path]::Combine([Environment]::GetFolderPath('Programs'),'Flottenlog.lnk')); $s.TargetPath=Join-Path $env:ZIEL 'Flottenlog.exe'; $s.WorkingDirectory=$env:ZIEL; $s.IconLocation=$s.TargetPath+',0'; $s.Save()" || goto error
choice /C JN /M "Desktop-Verknuepfung fuer Flottenlog anlegen oder aktualisieren"
if errorlevel 2 goto autostart
powershell.exe -NoProfile -Command "$d=[Environment]::GetFolderPath('DesktopDirectory'); if(!$d){exit 1}; $s=(New-Object -ComObject WScript.Shell).CreateShortcut([IO.Path]::Combine($d,'Flottenlog.lnk')); $s.TargetPath=Join-Path $env:ZIEL 'Flottenlog.exe'; $s.WorkingDirectory=$env:ZIEL; $s.IconLocation=$s.TargetPath+',0'; $s.Save()" || goto error
:autostart
choice /C JN /M "Flottenlog bei der Windows-Anmeldung starten"
if errorlevel 2 goto noauto
copy /y "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Flottenlog.lnk" "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Flottenlog.lnk" >nul || goto error
goto ready
:noauto
if exist "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Flottenlog.lnk" del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Flottenlog.lnk"
:ready
start "" "%ZIEL%\Flottenlog.exe"
exit /b
:error
echo Installation unvollstaendig. ZIP vollstaendig entpacken und laufende App beenden.
echo Alternativ Flottenlog.exe direkt aus dem entpackten Ordner starten.
pause
exit /b 1
