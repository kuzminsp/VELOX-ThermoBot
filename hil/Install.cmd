@echo off
setlocal
cd /d "%~dp0"
set "DST=%LOCALAPPDATA%\VeloxHIL\App15"
if not exist "VeloxHIL.exe" goto fail
if not exist "%DST%" mkdir "%DST%"
for %%I in (VeloxHIL.exe Series.exe Evolution.exe Test_COM4.cmd Founder_COM4.cmd Evolution_COM4.cmd Evolution_PC.cmd Lineage.html README_RU.txt LICENSE-MIT.txt) do (
 copy /Y "%%I" "%DST%\" >nul || goto fail
)
xcopy firmware "%DST%\firmware\" /E /Y /I >nul || goto fail
xcopy Genesis-02 "%DST%\Genesis-02\" /E /Y /I >nul || goto fail
xcopy PC_demo "%DST%\PC_demo\" /E /Y /I >nul || goto fail
powershell.exe -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut([IO.Path]::Combine([Environment]::GetFolderPath('Desktop'),'VELOX ThermoBot.lnk')); $s.TargetPath=[IO.Path]::Combine($env:DST,'VeloxHIL.exe'); $s.WorkingDirectory=$env:DST; $s.Save()"
if errorlevel 1 echo Shortcut unavailable. Use %DST%\VeloxHIL.exe
start "" "%DST%\VeloxHIL.exe"
exit /b 0
:fail
echo Close VeloxHIL and extract the entire ZIP before installing.
pause
exit /b 1
