@echo off
setlocal
set "root=%~dp0"
set "editor=%UNITY_EDITOR%"
if not defined editor set "editor=%ProgramFiles%\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe"
if not exist "%editor%" set "editor=%ProgramFiles%\Unity 2022.3.22f1\Editor\Unity.exe"
if not exist "%editor%" (
    echo Unity 2022.3.22f1 not found. Set UNITY_EDITOR to the full path of Unity.exe.
    exit /b 1
)
for %%P in (com.vrchat.worlds com.vrchat.base com.vrchat.core.vpm-resolver com.acchosen.vr-stage-lighting com.llealloo.audiolink red.sim.lightvolumes) do (
    if not exist "%root%Packages\%%P\package.json" (
        echo Please restore %%P in VCC or ALCOM first. See docs\BUILD.md.
        exit /b 1
    )
)
if not exist "%root%Assets\HoshinoLabs\iwaSync3\Prefabs\iwaSync3-Speaker.prefab" (
    echo Install iwaSync3 v3.8.0 first. See docs\BUILD.md.
    exit /b 1
)
if not exist "%root%QA" mkdir "%root%QA"
echo [1/2] Importing Unity assets and SDK utility scripts...
start "" /wait "%editor%" -batchmode -force-d3d11 -quit -projectPath "%root%." -buildTarget Win64 -logFile "%root%QA\world-import.log"
if errorlevel 1 (
    echo Import failed. See QA\world-import.log.
    exit /b 1
)
echo [2/2] Compiling Udon and building the three local PC worlds...
start "" /wait "%editor%" -batchmode -force-d3d11 -projectPath "%root%." -buildTarget Win64 -executeMethod PrismVenueWorlds.BuildSweepWorlds -logFile "%root%QA\world-build.log"
if errorlevel 1 (
    echo Build failed. See QA\world-build.log and Library\VenueBuild\failed.txt.
    exit /b 1
)
echo Local worlds are ready in Build\Worlds. See QA\Worlds for the reports.
exit /b 0
