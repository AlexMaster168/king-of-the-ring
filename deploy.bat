@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

rem deploy.bat           - собрать билд и упаковать в dist\KingOfTheRing-<дата>.zip
rem deploy.bat nobuild   - упаковать уже собранный билд без пересборки
rem Заливка на itch.io (по желанию): поставь butler (https://itch.io/docs/butler/),
rem залогинься (butler login) и задай цель, например:
rem     set ITCH_TARGET=твой-ник/king-of-the-ring
rem тогда после упаковки билд уйдёт в канал windows.

if /i not "%~1"=="nobuild" (
    call "%~dp0build.bat" || exit /b 1
)
if not exist "Build\Windows\KingOfTheRing.exe" (
    echo [deploy] Нет билда в Build\Windows. Запусти без nobuild.
    exit /b 1
)

for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyyy-MM-dd_HHmm"') do set "STAMP=%%i"
if not exist dist mkdir dist
set "ZIP=dist\KingOfTheRing-%STAMP%.zip"
echo [deploy] Упаковываю %ZIP%...
rem Свой упаковщик: пути с "/", одна папка KingOfTheRing внутри, без "./" -
rem такой zip нормально открывается Проводником Windows (tar и Compress-Archive - нет)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\pack-zip.ps1" -Source "Build\Windows" -Zip "%ZIP%"
if errorlevel 1 (
    echo [deploy] Не удалось создать архив
    exit /b 1
)
echo [deploy] Архив готов: %ZIP%

if not defined ITCH_TARGET (
    echo [deploy] ITCH_TARGET не задан - на itch.io не заливаю. Архив можно раздавать как есть.
    exit /b 0
)
where butler >nul 2>nul
if errorlevel 1 (
    echo [deploy] butler не найден в PATH - заливка на itch.io пропущена.
    exit /b 1
)
echo [deploy] Заливаю на itch.io: %ITCH_TARGET%:windows
butler push "Build\Windows" "%ITCH_TARGET%:windows" --userversion %STAMP%
if errorlevel 1 (
    echo [deploy] butler push упал
    exit /b 1
)
echo [deploy] Залито на itch.io
exit /b 0
