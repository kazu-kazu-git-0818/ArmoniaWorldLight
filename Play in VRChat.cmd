@echo off
setlocal
if not "%~1"=="" goto arguments
call "%~dp0Tools\SelectVenue.cmd"
if errorlevel 1 exit /b 1
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Tools\PlayLocal.ps1" -Venue "%PRISM_VENUE%"
goto done
:arguments
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Tools\PlayLocal.ps1" %*
:done
if errorlevel 1 (pause & exit /b 1)
exit /b 0
