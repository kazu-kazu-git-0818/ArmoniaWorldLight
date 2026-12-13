@echo off
setlocal
set "PRISM_EDITOR=C:\Program Files\Unity 2022.3.22f1\Editor\Unity.exe"
if not exist "%PRISM_EDITOR%" set "PRISM_EDITOR=C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe"
if not exist "%PRISM_EDITOR%" (
  echo Open this project folder with Unity Hub using Unity 2022.3.22f1.
  pause
  exit /b 1
)
set "PRISM_VENUE=%~1"
if not defined PRISM_VENUE call "%~dp0Tools\SelectVenue.cmd"
if not defined PRISM_VENUE exit /b 1
for %%V in (ExpoHall WideHall ClubLivehouse) do if /i "%PRISM_VENUE%"=="%%V" goto open
echo Unknown venue.
exit /b 1
:open
if exist "%~dp0Temp\UnityLockfile" (
  start "" "%PRISM_EDITOR%" -openfile "%~dp0Assets\PrismLive\Scenes\%PRISM_VENUE%.unity"
) else (
  start "" "%PRISM_EDITOR%" -projectPath "%~dp0." -prism-venue %PRISM_VENUE% -executeMethod PrismAudienceRehearsal.OpenFromLauncher
)
