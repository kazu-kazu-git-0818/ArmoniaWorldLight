@echo off
setlocal
echo.
echo   1    Expo Hall       / Exhibition end stage
echo   2    Wide Hall       / Wide concert stage
echo   3    Club Livehouse  / Club and gallery
echo.
choice /c 123 /n /m "Select venue [1-3]: "
if errorlevel 255 exit /b 1
if errorlevel 3 (endlocal & set "PRISM_VENUE=ClubLivehouse" & exit /b 0)
if errorlevel 2 (endlocal & set "PRISM_VENUE=WideHall" & exit /b 0)
if errorlevel 1 (endlocal & set "PRISM_VENUE=ExpoHall" & exit /b 0)
exit /b 1
