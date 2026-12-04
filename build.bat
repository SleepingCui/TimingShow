@echo off
setlocal

pushd "%~dp0"
if errorlevel 1 exit /b 1

for /f %%i in ('powershell -NoProfile -Command "[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()"') do set "BUILD_START=%%i"

echo [1/3] Building TimingShow solution
msbuild TimingShow.slnx /m /p:Configuration=Release /p:Platform="Any CPU"
if errorlevel 1 goto :fail

echo [2/3] Packaging UMM, Melon and Components
powershell -NoProfile -ExecutionPolicy Bypass -File "tools\Pack-Packages.ps1"
if errorlevel 1 goto :fail

echo [3/3] Done
powershell -NoProfile -Command "$elapsed = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() - [long]$env:BUILD_START; $duration = [TimeSpan]::FromMilliseconds($elapsed); $hours = $duration.Days * 24 + $duration.Hours; $elapsedText = '{0:00}:{1:00}:{2:00}' -f $hours, $duration.Minutes, $duration.Seconds; Write-Host ('OK - elapsed ' + $elapsedText)"
popd
endlocal & exit /b 0

:fail
set "exitCode=%ERRORLEVEL%"
popd
endlocal & exit /b %exitCode%
