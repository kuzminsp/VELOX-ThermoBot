@echo off
cd /d "%~dp0"
Evolution.exe COM4 demo
if errorlevel 1 echo Stopped. See error above.
pause
