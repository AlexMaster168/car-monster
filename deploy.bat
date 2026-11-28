@echo off
rem Builds a Windows x64 player into Builds\Windows and zips it to Builds\CarMonster-Windows.zip.
rem Close the project in the Unity Editor first (batchmode cannot open a project that is already open).
rem   deploy.bat                  - build + zip
rem   deploy.bat nozip            - build only
rem   deploy.bat release v0.4.0   - build + zip + GitHub release v0.4.0 with the zip attached
rem                                 (needs GitHub CLI "gh" logged in; notes from Docs\release-notes.md;
rem                                  push your commits first - the release is tagged on origin/main)
setlocal
cd /d "%~dp0"

set "MODE=%~1"
set "RELEASE_TAG="
if /i "%MODE%"=="release" (
    set "RELEASE_TAG=%~2"
    if "%~2"=="" (
        echo [Car Monster] Usage: deploy.bat release v0.4.0
        exit /b 1
    )
    where gh >nul 2>&1 || (
        echo [Car Monster] GitHub CLI not found. Install it from https://cli.github.com and run "gh auth login".
        exit /b 1
    )
    if not exist "Docs\release-notes.md" (
        echo [Car Monster] Docs\release-notes.md not found - write the release description there.
        exit /b 1
    )
)

for /f "tokens=2" %%v in ('findstr /b /c:"m_EditorVersion:" "ProjectSettings\ProjectVersion.txt"') do set "UNITY_VERSION=%%v"
if not defined UNITY_EXE set "UNITY_EXE=%ProgramFiles%\Unity\Hub\Editor\%UNITY_VERSION%\Editor\Unity.exe"

if not exist "%UNITY_EXE%" (
    echo [Car Monster] Unity %UNITY_VERSION% not found: "%UNITY_EXE%"
    exit /b 1
)

if not exist Logs mkdir Logs
echo [Car Monster] Building Windows x64 with Unity %UNITY_VERSION%... log: Logs\build.log
start "" /wait "%UNITY_EXE%" -batchmode -quit -projectPath "%CD%" -executeMethod CarMonster.EditorTools.CarMonsterBatch.BuildWindows -logFile "%CD%\Logs\build.log"
if errorlevel 1 (
    echo [Car Monster] BUILD FAILED. See Logs\build.log
    exit /b 1
)
if not exist "Builds\Windows\CarMonster.exe" (
    echo [Car Monster] CarMonster.exe was not produced. See Logs\build.log
    exit /b 1
)

if /i "%MODE%"=="nozip" goto done
echo [Car Monster] Packing Builds\CarMonster-Windows.zip...
powershell -NoProfile -Command "Compress-Archive -Path 'Builds\Windows\*' -DestinationPath 'Builds\CarMonster-Windows.zip' -Force"
if errorlevel 1 (
    echo [Car Monster] Failed to create the zip archive.
    exit /b 1
)

if not defined RELEASE_TAG goto done
set "ASSET=Builds\CarMonster-%RELEASE_TAG%-Windows.zip"
copy /y "Builds\CarMonster-Windows.zip" "%ASSET%" >nul
gh release view "%RELEASE_TAG%" >nul 2>&1
if errorlevel 1 goto create_release
echo [Car Monster] Release %RELEASE_TAG% already exists - replacing the build and the description...
gh release upload "%RELEASE_TAG%" "%ASSET%" --clobber || goto release_failed
gh release edit "%RELEASE_TAG%" --notes-file "Docs\release-notes.md" || goto release_failed
goto release_done

:create_release
echo [Car Monster] Creating GitHub release %RELEASE_TAG%...
gh release create "%RELEASE_TAG%" "%ASSET%" --target main --title "Car Monster %RELEASE_TAG%" --notes-file "Docs\release-notes.md" || goto release_failed

:release_done
echo [Car Monster] Release published:
gh release view "%RELEASE_TAG%" --json url --jq .url
goto done

:release_failed
echo [Car Monster] GitHub release failed. Check "gh auth status".
exit /b 1

:done
echo [Car Monster] Done: Builds\Windows\CarMonster.exe
endlocal