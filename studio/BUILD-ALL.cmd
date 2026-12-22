@echo off
rem cift tikla yeter. dist'e tek exe, release'e klasor cikarir, ikisinin de zip'i olur
rem   /full     uzun testler de calissin (node ister)
rem   /nopause  sonda beklemesin
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0"

set "VER=1.0.0"
set "NAME=4000-Studio-%VER%"
set "APP=src\Studio4000.App\Studio4000.App.csproj"
set "TESTS=tests\Studio4000.Tests\Studio4000.Tests.csproj"
set "WORK=%~dp0obj\build"
set "FULL=0"
set "NOPAUSE=0"
for %%A in (%*) do (
  if /i "%%~A"=="/full" set "FULL=1"
  if /i "%%~A"=="/nopause" set "NOPAUSE=1"
)

echo.
echo  4000 Studio %VER% - derleme
echo  ------------------------------------------------------------
if exist "%WORK%" rmdir /s /q "%WORK%"
mkdir "%WORK%\tmp" || goto :fail
set "TEMP=%WORK%\tmp"
set "TMP=%WORK%\tmp"

echo [1/6] .NET 10 SDK kontrolu
where dotnet >nul 2>&1 || (echo   HATA: dotnet bulunamadi. .NET 10 SDK kurun: https://dotnet.microsoft.com/download & goto :fail)
dotnet --list-sdks | findstr /r /c:"^10\." >nul || (echo   HATA: .NET 10 SDK bulunamadi. & goto :fail)
for /f "tokens=1" %%v in ('dotnet --list-sdks ^| findstr /r /c:"^10\."') do set "SDK=%%v"
echo   SDK !SDK!

echo [2/6] Testler
call :tests
if errorlevel 1 (type "%WORK%\test.log" & echo   HATA: testler basarisiz. & goto :fail)
for /f "delims=" %%l in ('findstr /c:"Toplam:" /c:"Total:" "%WORK%\test.log"') do echo   %%l
if "%FULL%"=="0" echo   ^(uzun testler icin: BUILD-ALL.cmd /full^)
if "%FULL%"=="1" (
  where node >nul 2>&1 || (echo   HATA: /full icin Node.js gerekli. & goto :fail)
  pushd "..\disasm\sim"
  node selftest.js ..\..\YA4000S.HEX > "%WORK%\selftest.log" 2>&1
  set "RC1=!errorlevel!"
  node test_p4000.js > "%WORK%\p4000.log" 2>&1
  set "RC2=!errorlevel!"
  popd
  findstr /b /c:"FAIL" "%WORK%\selftest.log" "%WORK%\p4000.log" >nul && (type "%WORK%\selftest.log" "%WORK%\p4000.log" & echo   HATA: js testleri basarisiz. & goto :fail)
  if not "!RC1!!RC2!"=="00" (echo   HATA: js testleri hata verdi. & goto :fail)
  echo   selftest.js ve test_p4000.js gecti
)

echo [3/6] dist\  tasinabilir tek dosya EXE
if exist dist rmdir /s /q dist
dotnet publish "%APP%" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o "%WORK%\dist" --nologo -v q > "%WORK%\dist.log" 2>&1
if errorlevel 1 (type "%WORK%\dist.log" & echo   HATA: dist derlemesi basarisiz. & goto :fail)
if not exist "%WORK%\dist\4000 Studio.exe" (echo   HATA: tek dosya EXE uretilmedi. & goto :fail)
mkdir dist
copy /y "%WORK%\dist\4000 Studio.exe" "dist\4000 Studio.exe" >nul || goto :fail
mkdir "%WORK%\distzip\4000 Studio" || goto :fail
copy /y "dist\4000 Studio.exe" "%WORK%\distzip\4000 Studio\" >nul
copy /y README.md "%WORK%\distzip\4000 Studio\" >nul
copy /y "..\LICENSE" "%WORK%\distzip\4000 Studio\LICENSE-ASELSAN_4000.txt" >nul
powershell -NoProfile -Command "Compress-Archive -Path '%WORK%\distzip\4000 Studio' -DestinationPath 'dist\%NAME%-portable-win-x64.zip' -Force" || goto :fail
echo   dist\4000 Studio.exe
echo   dist\%NAME%-portable-win-x64.zip

echo [4/6] release\  tam Release paketi
if exist release rmdir /s /q release
dotnet publish "%APP%" -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o "release\%NAME%-win-x64" --nologo -v q > "%WORK%\release.log" 2>&1
if errorlevel 1 (type "%WORK%\release.log" & echo   HATA: release derlemesi basarisiz. & goto :fail)
if not exist "release\%NAME%-win-x64\4000 Studio.exe" (echo   HATA: release EXE uretilmedi. & goto :fail)
copy /y README.md "release\%NAME%-win-x64\" >nul
copy /y "..\LICENSE" "release\%NAME%-win-x64\LICENSE-ASELSAN_4000.txt" >nul
powershell -NoProfile -Command "Compress-Archive -Path 'release\%NAME%-win-x64' -DestinationPath 'release\%NAME%-win-x64.zip' -Force" || goto :fail
echo   release\%NAME%-win-x64\
echo   release\%NAME%-win-x64.zip

echo [5/6] Calistirilabilirlik: ZIP'lerden cikarilan EXE'ler acilis testinde
powershell -NoProfile -Command "Expand-Archive -Path 'dist\%NAME%-portable-win-x64.zip' -DestinationPath '%WORK%\check-dist' -Force; Expand-Archive -Path 'release\%NAME%-win-x64.zip' -DestinationPath '%WORK%\check-release' -Force" || goto :fail
call :smoke "%WORK%\check-dist\4000 Studio\4000 Studio.exe" dist || goto :fail
call :smoke "%WORK%\check-release\%NAME%-win-x64\4000 Studio.exe" release || goto :fail

echo [6/6] Ozet
for %%F in ("dist\4000 Studio.exe" "dist\%NAME%-portable-win-x64.zip" "release\%NAME%-win-x64.zip") do echo   %%~zF bayt  %%~F
echo.
echo  BASARILI: tum adimlar tamamlandi ve paketler dogrulandi.
echo.
if "%NOPAUSE%"=="0" pause
exit /b 0

rem ayri ortamda, yoksa filtredeki unlem kayboluyor
:tests
setlocal DisableDelayedExpansion
set "FILTER=--filter FullyQualifiedName!~EndToEnd"
if "%FULL%"=="1" set "FILTER="
dotnet test "%TESTS%" -c Release --nologo -v q %FILTER% > "%WORK%\test.log" 2>&1
endlocal & exit /b %errorlevel%

rem exe'yi acip kendini denetir
:smoke
set "SLOG=%WORK%\smoke-%~2.log"
set "STUDIO_SMOKE_SIM=1"
set "STUDIO_BACKUP_DIR=%WORK%\backup-%~2"
set "WEBVIEW2_USER_DATA_FOLDER=%WORK%\webview-%~2"
start "" /wait "%~1" --smoke --smoke-log "%SLOG%"
set "RC=!errorlevel!"
set "STUDIO_SMOKE_SIM="
set "STUDIO_BACKUP_DIR="
set "WEBVIEW2_USER_DATA_FOLDER="
if not "!RC!"=="0" (
  echo   HATA: %~2 acilis testi basarisiz ^(cikis kodu !RC!^)
  if exist "%SLOG%" type "%SLOG%"
  exit /b 1
)
findstr /c:"simulator akisi: tamam" /c:"tamam: " "%SLOG%" >nul || (echo   HATA: %~2 yukleyici akisi dogrulanamadi & type "%SLOG%" & exit /b 1)
echo   %~2: acildi, simulator ve yukleyici calisti ^(cikis 0^)
exit /b 0

:fail
echo.
echo  BASARISIZ: derleme tamamlanmadi. Yukaridaki hatayi inceleyin.
echo  Gunlukler: %WORK%
echo.
if "%NOPAUSE%"=="0" pause
exit /b 1
