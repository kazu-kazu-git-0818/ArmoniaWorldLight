@echo off
setlocal
set "studioEditor=C:\Program Files\Unity 2022.3.22f1\Editor\Unity.exe"
if not exist "%studioEditor%" set "studioEditor=%ProgramFiles%\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe"
if not exist "%studioEditor%" (
  echo Unity 2022.3.22f1 Editor could not be located.
  pause
  exit /b 1
)
if not exist "%~dp0QA" mkdir "%~dp0QA"
start "" /wait "%studioEditor%" -batchmode -quit -projectPath "%~dp0ConsoleUnity" -executeMethod StudioBuild.Run -logFile "%~dp0QA\studio-build.log"
exit /b %errorlevel%
