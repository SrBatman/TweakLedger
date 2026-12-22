@echo off
REM ============================================================
REM  TweakLedger - compilacion con el compilador C# incluido en
REM  Windows (.NET Framework 4.8). No requiere instalar nada.
REM
REM  FIRMA (opcional). Por defecto el ejecutable sale SIN FIRMAR.
REM  Para firmarlo, define antes de llamar a build.bat:
REM
REM    TWEAKLEDGER_SIGN_SHA1       Huella (40 caracteres hexadecimales) de un
REM                               certificado de firma de codigo instalado en
REM                               este equipo o en una llave conectada.
REM    TWEAKLEDGER_SIGN_TIMESTAMP  Opcional. Servidor de sello de tiempo
REM                               RFC 3161. Por defecto, el de DigiCert.
REM    TWEAKLEDGER_SIGNTOOL        Opcional. Ruta de signtool.exe, si no esta
REM                               en el PATH ni en el SDK de Windows.
REM
REM  Firmar necesita signtool.exe (SDK de Windows o Visual Studio) y
REM  conexion a Internet para el sello de tiempo. Si se pide firmar y no
REM  se puede, este archivo termina con error: nunca da por firmado un
REM  ejecutable que no lo esta. Ver CONTRIBUTING.md, "Signing a release".
REM ============================================================
setlocal EnableExtensions
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo No se encontro csc.exe de .NET Framework 4.x en %CSC%
  exit /b 1
)
if not exist "src\Lang\*.po" (
  echo Faltan los textos de los idiomas: no hay ningun archivo .po en src\Lang
  exit /b 1
)

REM --- Firma: lo necesario se comprueba ANTES de compilar, para no sustituir
REM     el ejecutable por uno que luego no se pueda firmar.
set "SIGN_SHA1="
set "SIGNTOOL="
if not defined TWEAKLEDGER_SIGN_SHA1 goto compile

set "SIGN_SHA1=%TWEAKLEDGER_SIGN_SHA1: =%"
if not defined SIGN_SHA1 goto bad_sha1
REM Solo caracteres hexadecimales: si queda algun otro, el bucle encuentra texto y lo marca.
set "SIGN_BAD="
for /f "eol=0 delims=0123456789abcdefABCDEF" %%C in ("%SIGN_SHA1%") do set "SIGN_BAD=1"
if defined SIGN_BAD goto bad_sha1
if "%SIGN_SHA1:~39,1%"=="" goto bad_sha1
if not "%SIGN_SHA1:~40,1%"=="" goto bad_sha1

set "SIGN_TSA=http://timestamp.digicert.com"
if defined TWEAKLEDGER_SIGN_TIMESTAMP set "SIGN_TSA=%TWEAKLEDGER_SIGN_TIMESTAMP%"

if defined TWEAKLEDGER_SIGNTOOL set "SIGNTOOL=%TWEAKLEDGER_SIGNTOOL%"
if defined TWEAKLEDGER_SIGNTOOL goto check_signtool
for /f "delims=" %%F in ('where signtool.exe 2^>nul') do if not defined SIGNTOOL set "SIGNTOOL=%%F"
if defined SIGNTOOL goto check_signtool
REM El SDK de Windows guarda una copia por version: se queda con la ultima.
for /d %%D in ("%ProgramFiles(x86)%\Windows Kits\10\bin\10.*") do if exist "%%D\x64\signtool.exe" set "SIGNTOOL=%%D\x64\signtool.exe"

:check_signtool
if not defined SIGNTOOL goto no_signtool
if not exist "%SIGNTOOL%" goto no_signtool

:compile
if not exist bin mkdir bin
REM Los textos de cada idioma van dentro del ejecutable: uno por archivo de src\Lang.
set "TEXTS="
for %%F in (src\Lang\*.po) do call set "TEXTS=%%TEXTS%% /resource:src\Lang\%%~nxF,Lang.%%~nxF"
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /codepage:65001 ^
  /out:bin\TweakLedger.exe /win32manifest:app.manifest ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:System.Management.dll /r:System.ServiceProcess.dll /r:System.Web.Extensions.dll ^
  %TEXTS% /recurse:src\*.cs
if errorlevel 1 (
  echo.
  echo *** ERROR DE COMPILACION ***
  exit /b 1
)

if not defined SIGN_SHA1 goto unsigned

echo.
echo Firmando bin\TweakLedger.exe
echo   certificado: %SIGN_SHA1%
echo   signtool:    "%SIGNTOOL%"
echo   sello:       "%SIGN_TSA%"
call "%SIGNTOOL%" sign /sha1 %SIGN_SHA1% /fd SHA256 /tr "%SIGN_TSA%" /td SHA256 /d "TweakLedger" "bin\TweakLedger.exe"
set "SIGN_RC=%ERRORLEVEL%"
if "%SIGN_RC%"=="0" goto verify
REM signtool devuelve 2 cuando termina con advertencias: el archivo esta firmado y lo decide la comprobacion.
if not "%SIGN_RC%"=="2" goto sign_failed
echo Aviso: signtool termino con advertencias. Se comprueba la firma a continuacion.

:verify
REM /pa: la misma comprobacion que hace Windows al abrir un programa. /tw: sin sello de tiempo no vale.
call "%SIGNTOOL%" verify /pa /tw "bin\TweakLedger.exe"
if errorlevel 1 goto verify_failed
echo.
echo Compilado y FIRMADO: %~dp0bin\TweakLedger.exe
goto done

:unsigned
echo.
echo Compilado: %~dp0bin\TweakLedger.exe
echo Aviso: va SIN FIRMA DIGITAL. En otros equipos, Windows puede avisar o bloquearlo.
echo        Ver README.md, "If Windows blocks it", y CONTRIBUTING.md, "Signing a release".
goto done

:bad_sha1
echo.
echo *** NO SE COMPILO: TWEAKLEDGER_SIGN_SHA1 no es una huella valida ***
echo Tiene que ser la huella SHA-1 del certificado: 40 caracteres hexadecimales.
echo Si la copiaste de la ventana del certificado puede llevar un caracter invisible al principio:
echo copiala desde PowerShell, como explica CONTRIBUTING.md en "Signing a release".
echo Para compilar sin firmar, deja esa variable sin definir.
exit /b 1

:no_signtool
echo.
echo *** NO SE COMPILO: se pidio firmar y no se encontro signtool.exe ***
if defined TWEAKLEDGER_SIGNTOOL echo TWEAKLEDGER_SIGNTOOL apunta a "%TWEAKLEDGER_SIGNTOOL%", que no existe.
echo signtool.exe viene con el SDK de Windows y con Visual Studio. Instalalo, o indica su ruta
echo en la variable TWEAKLEDGER_SIGNTOOL. Para compilar sin firmar, deja TWEAKLEDGER_SIGN_SHA1 sin definir.
exit /b 1

:sign_failed
echo.
echo *** ERROR: bin\TweakLedger.exe se compilo pero NO quedo firmado ***
echo Mira el mensaje de signtool de arriba. Lo habitual: la huella no corresponde a ningun
echo certificado de firma de codigo de este equipo, la llave no esta conectada, o no se pudo
echo contactar con el servidor de sello de tiempo: "%SIGN_TSA%"
exit /b 1

:verify_failed
echo.
echo *** ERROR: la firma de bin\TweakLedger.exe no se dio por valida en este equipo ***
echo Mira el mensaje de signtool de arriba. Lo habitual: el certificado no lo emitio una autoridad
echo certificadora en la que Windows confia, por ejemplo uno hecho por ti mismo, o falta el sello
echo de tiempo. No publiques este ejecutable como firmado.
exit /b 1

:done
endlocal
exit /b 0
