@echo off
cd /d "%~dp0"
set "VELOX_LINE=1"
set "VELOX_FIXED=0"
Evolution.exe COM4 8 50 40
if errorlevel 1 echo Stopped. See error above.
pause
