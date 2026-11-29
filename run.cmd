@echo off
setlocal enabledelayedexpansion

rem Builds Revelei and revelei-cli (Debug) and starts them, to try them by hand.
rem
rem   .\run.cmd                  a menu of manual test scenarios, each on a test image
rem   .\run.cmd [app options]    starts the app straight away with those options, e.g.
rem                              .\run.cmd --open photo.jpg --provider cpu
rem   .\run.cmd cli [arguments]  runs revelei-cli with those arguments, e.g.
rem                              .\run.cmd cli models --available
rem
rem The generation scenarios run on the stand-in engine (--engine fake) and a stand-in model staged
rem under %TEMP%\revelei-manual, so they work on any desk. Scenario 28 uses the real models and the
rem engine in REVELEI_SD_ENGINE (a stable-diffusion.cpp build folder). CLI output lands in
rem artifacts\manual (git-ignored).
rem
rem Call it as .\run.cmd: with NoDefaultCurrentDirectoryInExePath set, a bare "run.cmd" finds
rem another run.cmd on the PATH (nvm ships one) before this one.
rem
rem The models export-and-quantize.py left in .cache\models are used unless --models is given;
rem without that folder the app falls back to %LOCALAPPDATA%\Revelei\models. The real test
rem images come with scripts\download_models.py (.cache\weights\test-images); the fixtures are
rem committed (tests\fixtures\images). App options: docs\COMMAND-LINE.md.

pushd "%~dp0"

echo Building Revelei (Debug)
dotnet build src\Revelei.App\Revelei.App.csproj --configuration Debug --nologo -v quiet -nodeReuse:false
if errorlevel 1 (
    echo.
    echo BUILD FAILED - the app was not started.
    popd
    exit /b 1
)

echo Building revelei-cli (Debug)
dotnet build src\Revelei.Cli\Revelei.Cli.csproj --configuration Debug --nologo -v quiet -nodeReuse:false
if errorlevel 1 (
    echo.
    echo BUILD FAILED - nothing was started.
    popd
    exit /b 1
)

set "EXE=%CD%\src\Revelei.App\bin\Debug\net10.0-windows10.0.19041.0\win-x64\Revelei.exe"
set "CLI=%CD%\src\Revelei.Cli\bin\Debug\net10.0-windows10.0.19041.0\win-x64\revelei-cli.exe"
set "BENCH=%CD%\tools\Revelei.Bench\bin\Debug\net10.0-windows10.0.19041.0\win-x64\Revelei.Bench.exe"
set "STAGE=%TEMP%\revelei-manual\models"
set "OUT=%CD%\artifacts\manual"
set "REAL=.cache\weights\test-images"
set "FIX=tests\fixtures\images"
set "OWN_MODELS="
if exist ".cache\models" set "OWN_MODELS=.cache\models"

if /i "%~1"=="cli" goto :cli_direct
if not "%~1"=="" goto :direct

set "PROVIDER=auto"
set "QUALITY=standard"
set "EXPORT=off"

:menu
cls
echo  Revelei - manual test scenarios
echo  ==================================
echo.
echo  Real models (scripts\download_models.py and export-and-quantize.py)
echo    1  Upscale           0014.jpg, a small noisy photo (179 x 179)
echo    2  Restore faces     Blake_Lively.jpg, two faces side by side
echo    3  Aligned face      Adele_crop.png, a 512 crop already aligned
echo    4  Remove background example_input.jpg, two giraffes against the sky
echo    5  Remove noise      building.png, a real noisy photo (SCUNet)
echo.
echo  Repository fixtures
echo    6  EXIF orientation  rotated-exif6.jpg, must open upright (8 x 16)
echo    7  Transparency      alpha-lossless.webp, a warning when exporting JPEG
echo    8  Colour profile    p3-swatch.png, Display P3 converted to sRGB
echo    9  Broken profile    broken-profile.png, must open without converting
echo   10  Camera details    exif-camera.jpg, "Keep camera details"
echo.
echo  Other
echo   11  Tiny models (offline): rotated-exif6.jpg on cases\fixtures\models
echo   12  No models: the panel says which model is missing
echo   13  Missing file: the first screen says it did not open
echo   14  Invalid argument: the app refuses and exits with code 2
echo   15  Empty screen, no image
echo.
echo  Image generation in the app
echo   16  Fresh install: Models lists the generation models, Create recommends one
echo   17  Create on the stand-in engine and a staged stand-in model
echo.
echo  revelei-cli
echo   20  models --available: every model and quantisation with its verdict here
echo   21  models download ^<name^>: a real download into %%LOCALAPPDATA%%\Revelei\models
echo   22  models token: keep a Hugging Face token for gated models (typed, not shown in argv)
echo   23  generate --upscale 2 on the stand-in, and a 2560x1440 --size upscaled to it
echo   24  reframe with no prompt: refused, then --no-caption
echo   25  reframe seam presets: PB96's, the defaults, and --harmonise, side by side
echo   26  reframe --via edit: refused on a model that takes no reference image
echo   27  Video memory: reframe retries a workspace failure; generate gives the figures
echo   28  Reframe your own image with the real models and REVELEI_SD_ENGINE
echo   29  Reframe benchmark on the stand-in: opens the HTML report
echo.
echo  Options:  P provider [!PROVIDER!]   Q quality [!QUALITY!]   E export when done [!EXPORT!]
echo            S stop
echo.
set "PICK="
set /p "PICK=Choose: "
if not defined PICK goto :menu

set "IMG="
set "MODELS=!OWN_MODELS!"
set "EXTRA="
if /i "!PICK!"=="S" goto :done
if /i "!PICK!"=="P" goto :provider
if /i "!PICK!"=="Q" goto :quality
if /i "!PICK!"=="E" goto :export
if "!PICK!"=="1" set "IMG=%REAL%\0014.jpg"
if "!PICK!"=="2" set "IMG=%REAL%\Blake_Lively.jpg"
if "!PICK!"=="3" set "IMG=%REAL%\Adele_crop.png"
if "!PICK!"=="4" set "IMG=%REAL%\example_input.jpg"
if "!PICK!"=="5" set "IMG=%REAL%\building.png"
if "!PICK!"=="6" set "IMG=%FIX%\rotated-exif6.jpg"
if "!PICK!"=="7" set "IMG=%FIX%\alpha-lossless.webp"
if "!PICK!"=="8" set "IMG=%FIX%\p3-swatch.png"
if "!PICK!"=="9" set "IMG=%FIX%\broken-profile.png"
if "!PICK!"=="10" set "IMG=%FIX%\exif-camera.jpg"
if "!PICK!"=="11" set "IMG=%FIX%\rotated-exif6.jpg"
if "!PICK!"=="11" set "MODELS=cases\fixtures\models"
if "!PICK!"=="12" set "IMG=%FIX%\rotated-exif6.jpg"
if "!PICK!"=="12" set "MODELS=%FIX%"
if "!PICK!"=="13" set "IMG=%FIX%\missing.png"
if "!PICK!"=="14" set "EXTRA=--provider gpu"
if "!PICK!"=="15" goto :launch
if "!PICK!"=="16" goto :fresh
if "!PICK!"=="17" goto :create
if "!PICK!"=="20" goto :cli_available
if "!PICK!"=="21" goto :cli_download
if "!PICK!"=="22" goto :cli_token
if "!PICK!"=="23" goto :cli_upscale
if "!PICK!"=="24" goto :cli_noprompt
if "!PICK!"=="25" goto :cli_seams
if "!PICK!"=="26" goto :cli_edit
if "!PICK!"=="27" goto :cli_memory
if "!PICK!"=="28" goto :cli_own
if "!PICK!"=="29" goto :bench

if defined EXTRA goto :launch
if not defined IMG goto :unknown
rem Scenario 13 opens a file that is not there on purpose; any other missing image needs the downloads.
if "!PICK!"=="13" goto :launch
if not exist "!IMG!" goto :absent
goto :launch

:unknown
echo  Unknown option: !PICK!
pause
goto :menu

:absent
echo.
echo  !IMG! does not exist. Run these first:
echo    .venv\Scripts\python scripts\download_models.py
echo    .venv\Scripts\python scripts\export-and-quantize.py
pause
goto :menu

:launch
rem Scenario 14 passes its own bad --provider, so the toggles are left out for it.
set "ARGS=--provider !PROVIDER! --quality !QUALITY!"
if defined EXTRA set "ARGS=!EXTRA!"
if defined MODELS set ARGS=!ARGS! --models "!MODELS!"
if defined IMG set ARGS=!ARGS! --open "!IMG!"
rem --export never overwrites, so each run gets a fresh name under artifacts\manual (git-ignored).
if /i "!EXPORT!"=="on" if defined IMG if not exist "artifacts\manual" mkdir "artifacts\manual"
if /i "!EXPORT!"=="on" if defined IMG set ARGS=!ARGS! --export "artifacts\manual\result-!RANDOM!!RANDOM!.png"
echo.
echo  Starting: Revelei.exe !ARGS!
start "Revelei" "%EXE%" !ARGS!
timeout /t 2 >nul 2>&1
goto :menu

:provider
if /i "!PROVIDER!"=="auto" (set "PROVIDER=dml") else if /i "!PROVIDER!"=="dml" (set "PROVIDER=cpu") else (set "PROVIDER=auto")
goto :menu

:quality
if /i "!QUALITY!"=="standard" (set "QUALITY=high") else (set "QUALITY=standard")
goto :menu

:export
if /i "!EXPORT!"=="off" (set "EXPORT=on") else (set "EXPORT=off")
goto :menu

rem ---- Image generation in the app ------------------------------------------------------------

:fresh
rem PB104: an empty models folder, as on a fresh install; the embedded catalog still lists the models.
if exist "%TEMP%\revelei-manual\empty" rmdir /s /q "%TEMP%\revelei-manual\empty"
mkdir "%TEMP%\revelei-manual\empty"
echo.
echo  Open Models: Z-Image Turbo, FLUX.2 klein 4B and Qwen-Image are listed with their verdicts.
echo  Open Create: it recommends the model this PC runs best. Nothing is downloaded unless you ask.
start "Revelei" "%EXE%" --models "%TEMP%\revelei-manual\empty" --provider !PROVIDER!
timeout /t 2 >nul 2>&1
goto :menu

:create
call :stage
echo.
echo  Create offers stand-in-diffusion; Generate draws a gradient on the stand-in engine.
start "Revelei" "%EXE%" --models "%STAGE%" --engine fake --generated "%OUT%\generated" --provider !PROVIDER!
timeout /t 2 >nul 2>&1
goto :menu

rem ---- revelei-cli ---------------------------------------------------------------------------

:cli_available
echo.
echo  ^> revelei-cli models --available
"%CLI%" models --available
echo  exit !errorlevel!
pause
goto :menu

:cli_download
echo.
echo  This downloads gigabytes from Hugging Face into %LOCALAPPDATA%\Revelei\models.
set "NAME="
set /p "NAME=Model (e.g. z-image-turbo, blank to go back): "
if not defined NAME goto :menu
set "QUANT="
set /p "QUANT=Quantisation (blank for the one this PC runs best): "
set "QARG="
if defined QUANT set "QARG=--quantisation !QUANT!"
echo  ^> revelei-cli models download !NAME! !QARG! --json
"%CLI%" models download !NAME! !QARG! --json
echo  exit !errorlevel!
pause
goto :menu

:cli_token
echo.
echo  Paste a Hugging Face read token and press Enter; it goes to the Windows credential store.
echo  .\run.cmd cli models token --clear removes it.
"%CLI%" models token
echo  exit !errorlevel!
pause
goto :menu

:cli_upscale
call :stage
if not exist "%OUT%" mkdir "%OUT%"
echo.
echo  ^> generate --size 256x128 --upscale 2   (PB111: 512x256 out, model_width 256)
"%CLI%" generate --prompt "a red fox" --size 256x128 --upscale 2 --steps 2 --models "%STAGE%" --engine fake --json --out "%OUT%\cli-upscale-2x.png"
echo.
echo  ^> generate --size 2560x1440   (generated at 1280x720, upscaled to 2560x1440)
"%CLI%" generate --prompt "a red fox" --size 2560x1440 --steps 1 --models "%STAGE%" --engine fake --json --out "%OUT%\cli-2560x1440.png"
pause
goto :menu

:cli_noprompt
call :stage
if not exist "%OUT%" mkdir "%OUT%"
echo.
echo  ^> reframe without --prompt   (PB107: refused with exit 2)
"%CLI%" reframe --image "!RIN!" --aspect 16:9 --steps 2 --models "%STAGE%" --engine fake --out "%OUT%\reframe-refused.png"
echo  exit !errorlevel!
echo.
echo  ^> reframe --no-caption   (goes on, the model guesses the margins)
"%CLI%" reframe --image "!RIN!" --aspect 16:9 --no-caption --steps 2 --models "%STAGE%" --engine fake --json --out "%OUT%\reframe-no-caption.png"
echo  exit !errorlevel!
pause
goto :menu

:cli_seams
call :stage
if not exist "%OUT%" mkdir "%OUT%"
set "IN=!RIN!"
set "COMMON=--aspect 16:9 --prompt "a painted field" --steps 2 --seed 42 --models "%STAGE%" --engine fake"
echo.
echo  ^> PB96's seam: 4%% band, edge-clamped init, no colour match, feather
"%CLI%" reframe --image "!IN!" !COMMON! --seam-band 0.04 --seam-init clamp --seam-match off --seam-blend feather --out "%OUT%\reframe-seam-pb96.png"
echo  ^> the defaults (PB108): 12%% band, mirrored init, colour match, membrane
"%CLI%" reframe --image "!IN!" !COMMON! --out "%OUT%\reframe-seam-default.png"
echo  ^> the defaults plus --harmonise 0.25 (PB109)
"%CLI%" reframe --image "!IN!" !COMMON! --harmonise 0.25 --json --out "%OUT%\reframe-seam-harmonise.png"
echo.
echo  Compare reframe-seam-*.png in %OUT%
start "" explorer "%OUT%"
pause
goto :menu

:cli_edit
call :stage
echo.
echo  ^> reframe --via edit   (PB110: the stand-in takes no reference image, so exit 2)
"%CLI%" reframe --image "!RIN!" --aspect 16:9 --via edit --models "%STAGE%" --engine fake --out "%OUT%\reframe-edit.png"
echo  exit !errorlevel!
echo  With FLUX.2 klein installed, scenario 28 can try --via edit for real.
pause
goto :menu

:cli_memory
call :stage
if not exist "%OUT%" mkdir "%OUT%"
echo.
echo  ^> reframe whose text encoder fails its workspace check   (PB112: retried from RAM, model_in_ram true)
"%CLI%" reframe --image "!RIN!" --aspect 16:9 --prompt oom-workspace --steps 2 --models "%STAGE%" --engine fake --json --out "%OUT%\reframe-memory.png"
echo  exit !errorlevel!
echo.
echo  ^> generate that runs out of video memory whatever is tried   (exit 3, with the free video memory)
"%CLI%" generate --prompt oom-vram --steps 2 --models "%STAGE%" --engine fake --out "%OUT%\memory.png"
echo  exit !errorlevel!
pause
goto :menu

:cli_own
echo.
if not defined REVELEI_SD_ENGINE (
    echo  Set REVELEI_SD_ENGINE to a stable-diffusion.cpp build folder first, e.g.
    echo    set REVELEI_SD_ENGINE=D:\engines\sd-vulkan
    pause
    goto :menu
)
set "OWN="
set /p "OWN=Image to reframe (full path, blank to go back): "
if not defined OWN goto :menu
set "OWN=!OWN:"=!"
if not exist "!OWN!" (
    echo  !OWN! does not exist.
    pause
    goto :menu
)
set "ASPECT="
set /p "ASPECT=Aspect [16:9]: "
if not defined ASPECT set "ASPECT=16:9"
set "PROMPT="
set /p "PROMPT=Describe the image (style, palette, setting, each edge); blank for --no-caption: "
set "VIA="
set /p "VIA=Through an edit model? (y/N): "
set "UP="
set /p "UP=Upscale (blank, 2 or 4): "
set "XARGS="
if defined PROMPT (set XARGS=--prompt "!PROMPT!") else (set "XARGS=--no-caption")
if /i "!VIA!"=="y" set "XARGS=!XARGS! --via edit"
if defined UP set "XARGS=!XARGS! --upscale !UP!"
if not exist "%OUT%" mkdir "%OUT%"
set "DEST=%OUT%\reframe-own-!RANDOM!.png"
echo  ^> revelei-cli reframe --image "!OWN!" --aspect !ASPECT! !XARGS! --engine "%REVELEI_SD_ENGINE%" --json
"%CLI%" reframe --image "!OWN!" --aspect !ASPECT! !XARGS! --engine "%REVELEI_SD_ENGINE%" --json --out "!DEST!"
if not errorlevel 1 start "" "!DEST!"
pause
goto :menu

:bench
call :stage
echo.
echo Building Revelei.Bench (Debug)
dotnet build tools\Revelei.Bench\Revelei.Bench.csproj --configuration Debug --nologo -v quiet -nodeReuse:false
if errorlevel 1 (
    echo  BUILD FAILED
    pause
    goto :menu
)
set "BIN=%TEMP%\revelei-manual\bench-inputs"
if exist "!BIN!" rmdir /s /q "!BIN!"
mkdir "!BIN!"
copy /y "!RIN!" "!BIN!\input.png" >nul
> "!BIN!\input.txt" echo a painted field
set "BOUT=%OUT%\bench-!RANDOM!"
echo  ^> Revelei.Bench reframe   (PB113: every model, seam preset and prompt, scored)
"%BENCH%" reframe --inputs "!BIN!" --engine fake --models "%STAGE%" --steps 1 --out "!BOUT!"
if exist "!BOUT!\report.html" start "" "!BOUT!\report.html"
pause
goto :menu

rem The UI cases' stand-in generation model and stand-in Real-ESRGAN, copied where the scenarios read them.
:stage
rem The picture the reframe scenarios widen: a 512 crop when the test images were downloaded, else a 32 x 64 fixture.
set "RIN=cases\fixtures\expected\rotated-exif6-x4.png"
if exist "%REAL%\Adele_crop.png" set "RIN=%REAL%\Adele_crop.png"
if exist "%STAGE%\stand-in-diffusion\installed.json" if exist "%STAGE%\realesrgan-x2plus\meta.json" exit /b 0
if not exist "%STAGE%\stand-in-diffusion" mkdir "%STAGE%\stand-in-diffusion"
if not exist "%STAGE%\.shared" mkdir "%STAGE%\.shared"
copy /y "cases\fixtures\generation\stand-in-diffusion\installed.json" "%STAGE%\stand-in-diffusion\" >nul
copy /y "cases\fixtures\generation\shared\*" "%STAGE%\.shared\" >nul
xcopy /e /i /y /q "cases\fixtures\models\realesrgan-x2plus" "%STAGE%\realesrgan-x2plus" >nul
xcopy /e /i /y /q "cases\fixtures\models\realesrgan-x4plus" "%STAGE%\realesrgan-x4plus" >nul
exit /b 0

:cli_direct
shift
set "CLIARGS="
:cli_collect
if "%~1"=="" goto :cli_run
set CLIARGS=!CLIARGS! %1
shift
goto :cli_collect
:cli_run
"%CLI%" !CLIARGS!
set "CODE=!errorlevel!"
popd
endlocal & exit /b %CODE%

:direct
set "MODELS_ARG="
echo %* | findstr /i /c:"--models" >nul
if errorlevel 1 if defined OWN_MODELS set "MODELS_ARG=--models !OWN_MODELS!"
echo Starting %EXE% !MODELS_ARG! %*
start "Revelei" "%EXE%" !MODELS_ARG! %*

:done
popd
endlocal
