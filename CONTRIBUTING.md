# Cómo contribuir a TweakLedger

Gracias por querer mejorar TweakLedger. Este documento explica cómo compilar, cómo se organiza el código y qué reglas debe cumplir cualquier cambio.

## Compilar y probar

No hace falta instalar nada: el proyecto se compila con el compilador de C# que trae Windows.

```bat
build.bat
```

Genera `bin\TweakLedger.exe`, sin firma digital: para probar un cambio no hace falta. Cómo se firma una versión que se va a publicar está más abajo, en [Firmar una versión](#firmar-una-versión). Antes de enviar un cambio, ejecuta las comprobaciones de solo lectura:

```bat
bin\TweakLedger.exe --selftest resultado.txt
bin\TweakLedger.exe --analyze informe.txt
bin\TweakLedger.exe --screenshots capturas
bin\TweakLedger.exe --gpu-report graficos.txt
bin\TweakLedger.exe --games-report juegos.txt
```

Si usas TweakLedger en ese mismo equipo, añade `--datos carpeta` a cualquiera de ellas: usará esa carpeta en lugar de `C:\Program Files\TweakLedger\Datos` y no tocará tu diario ni tus ajustes. La ventana no admite esa opción, a propósito: lo que aplicara no quedaría en el diario de verdad.

- `--selftest` debe terminar en `RESULTADO: TODO OK`. No cambia Windows: usa una clave del registro temporal, archivos en la carpeta temporal y entradas de prueba en el diario, y lo borra todo al acabar. Como escribe en el diario, no se ejecuta si hay una ventana de TweakLedger abierta (también oculta junto al reloj): ciérrala antes o usa `--datos`. Pásala como administrador, que es como Windows lo abre: con los permisos normales se salta dos comprobaciones de la carpeta de datos y la captura real de 3 segundos de la medición de FPS.
- `--analyze` escribe el diagnóstico del equipo, la lectura de la página Equipo y el estado de cada ajuste.
- `--screenshots` guarda una captura de cada pantalla sin aplicar nada. Revisa que tu cambio se ve bien y que el registro no muestra avisos.
- `--gpu-report` escribe las gráficas, sus drivers y lo que cada driver responde sobre los ajustes que TweakLedger maneja. No cambia nada.
- `--games-report` escribe los juegos detectados, sus archivos de ajustes y el estado de cada perfil. No cambia nada.

La autoprueba va por secciones: diario del registro, traslado de los datos de FrameForge, protección frente a otras cuentas y programas, archivos INI, driver AMD simulado, medidor de FPS, juegos, Game Boost automático, Equipo y lecturas del sistema. Las reglas se prueban con datos inventados, para que pasen igual en cualquier equipo; las lecturas reales solo comprueban que responden y dejan líneas `INFO` con lo que encontraron.

## Limitaciones del lenguaje

El compilador de Windows es de C# 5 sobre .NET Framework 4.8, así que no se puede usar:

- Interpolación de cadenas (`$"..."`), `?.`, `nameof`, miembros con cuerpo de expresión, `out var`, inicializadores de propiedades automáticas.
- Paquetes NuGet ni DLL de terceros. Todo lo que no esté en .NET Framework se hace con P/Invoke.

## Estructura

| Carpeta | Contenido |
|---|---|
| `src\Core` | Registro, diario de respaldo, carpeta de datos y traslado de los de cuando el programa se llamaba FrameForge (`LegacyData.cs`), permisos (`ProtectedFolder.cs`, `SafeFile.cs`, `UserRights.cs`, `Unelevated.cs`, `OwnExe.cs`, `InstalledCopy.cs`), servicios, tareas, energía, pantallas, red, NVAPI (NVIDIA), ADLX (AMD), el lector de eventos de la medición y las lecturas de discos, sensores y firmware (`DeviceProbe.cs`). |
| `src\Tweaks` | Catálogo de ajustes, qué se acepta de un diario ajeno (`JournalGuard.cs`), detección de hardware, análisis, limpieza, arranque, apps, Game Boost y su modo automático (`BoostAuto.cs`), perfiles de juego (`GameDefs.cs`, `GameProfiles.cs`, `GameEngine.cs`, `GameConfig.cs`), reglas de la página Equipo (`Equipment.cs`, `BiosGuide.cs`), herramientas y preferencias. |
| `src\UI` | Interfaz: controles propios dibujados por el programa y una clase por página. |
| `src\Cli*.cs` | Modos de línea de comandos y la autoprueba. Las secciones largas tienen su archivo: `Cli.Games.cs`, `Cli.GameExtras.cs`, `Cli.Boost.cs`, `Cli.Equipment.cs`, `Cli.Legacy.cs` y `Cli.Security.cs`. |
| `src\AssemblyInfo.cs` | El nombre, la versión y la licencia que Windows muestra del ejecutable. Salen de `AppInfo` (`src\Core\Util.cs`). |
| `docs\design` | Especificaciones de diseño de la interfaz. |

## Reglas para un ajuste nuevo

Un ajuste solo entra si cumple todo esto:

1. **Es reversible.** Cada escritura pasa por `Ctx` (`SetDword`, `SetService`, `SetTask`...), que guarda el valor original en el diario antes de cambiarlo. Nunca escribas en el registro directamente.
2. **Se puede comprobar.** Tiene un `Check` que lee el estado real del equipo, sin suponer que lo aplicó TweakLedger.
3. **Dice cuándo no aplica.** Si depende de una versión de Windows, de un fabricante o de un driver, declara `Unavailable` con el motivo en una frase.
4. **Tiene respaldo.** Enlaza en el pull request la documentación del fabricante o una medición reproducible. "Lo recomienda un vídeo" no cuenta.
5. **No toca la seguridad ni los anti-cheats.** Quedan fuera VBS, HVCI, Secure Boot, TPM, Defender, UAC, las mitigaciones de CPU, `testsigning`, `nointegritychecks`, y cualquier cosa sobre los procesos de un juego o de su anti-cheat.
6. **Dice la verdad sobre su efecto.** El texto explica qué hace, qué se pierde y cuánto se gana de verdad. Si el beneficio no está demostrado, va en Experimentales.
7. **Nunca descarga ni ejecuta herramientas de terceros.**

La lista de mitos que ya se descartaron está en el README, sección "Lo que TweakLedger no hace a propósito". Antes de proponer uno, revisa si ya está ahí.

### Dónde va cada cosa

- El ajuste se declara en `src\Tweaks\Catalog.cs` con un identificador estable en minúsculas (`mi-ajuste`). No cambies un identificador ya publicado: el diario de los usuarios lo usa para revertir.
- El título y la frase de beneficio que ve el usuario van en `src\UI\Meta.cs`.
- Si es una preferencia de comodidad y no de rendimiento, va en `src\Tweaks\Preferences.cs`.

## Reglas para trabajar con permisos de administrador

TweakLedger corre como administrador en equipos donde hay otros programas y, a veces, otras cuentas. Nada de lo que ellos puedan escribir debe decidir qué hace con esos permisos:

1. **Archivos y carpetas del usuario** (ajustes de juegos, temporales, la Papelera): con `UserRights.Read`, `Write` o `Run`, que trabajan con los permisos normales de su cuenta.
2. **Carpetas donde escribe cualquiera**: con `SafeFile`, que abre el archivo, comprueba dónde está de verdad y lee o borra ese mismo. Mirar una ruta y usarla después no basta: entre medias puede pasar a ser un enlace a otro sitio. Para recorrer una carpeta, ábrela una vez y sigue desde ella (`Children`, `ChildFolder`, `ChildForDeleting`), no con `Directory` ni `DirectoryInfo`: así no se vuelve a pasar por la ruta y se llega también a lo que .NET no sabe abrir, como las rutas de más de 260 caracteres.
3. **Lo que TweakLedger guarda para usarlo después como administrador** va en su carpeta de datos, dentro de Archivos de programa, donde una cuenta normal no puede crear ni cambiar nada (`ProtectedFolder`). En ProgramData cualquiera puede dejar preparada una carpeta con el nombre que quiera: de ahí solo se lee, y pasando por el filtro del punto 8.
4. **Los programas de Windows se abren con `Shell.Run` o `Shell.Start` y por su ruta completa** (`Shell.Sys`), nunca por su nombre ni con `Process.Start`: así reciben un entorno fijo en vez de las variables de la cuenta, que cualquier programa suyo puede cambiar, y una carpeta temporal propia. Si esa carpeta no se puede preparar no se abren: la de Windows y la de la cuenta no sirven.
5. **Lo que no necesita permisos de administrador se abre sin ellos** (`Unelevated`): los paneles de Windows, las carpetas y todo lo que diga una parte del registro o una carpeta que el usuario puede cambiar, como el desinstalador de un juego.
6. **Ninguna ruta que se use como administrador sale de una variable de entorno**, y los procesos auxiliares reciben lo que necesitan en su orden. Para volver a abrir el propio programa se usa `OwnExe.ToRun`, que solo da su ruta si el archivo está comprobado. Las variables las elige quien abre el programa, y puede repetirlas: Windows usa la primera de las que tienen el mismo nombre y .NET la última. Por eso al arrancar se escribe la lista entera de una vez (`OwnExe.FixVariables`), con una sola de cada nombre y las que dicen dónde está Windows con su valor de verdad; corregirlas una a una no sirve.
7. **Con un objeto que viene de un proceso sin permisos de administrador**, como el Explorador, no se usan los envoltorios COM de .NET: solo llamadas directas a las funciones que hacen falta (ver `Unelevated`).
8. **Un ajuste que escriba algo nuevo tiene que estar en `JournalGuard`.** Si TweakLedger tiene que traer un diario de una carpeta en la que podían escribir otros, solo acepta lo que ese filtro reconoce: ese ajuste, ese cambio, ese sitio y un dato que pudo estar allí. Con `RegTweak`, o rellenando `Tweak.Sets`, ya lo está; si escribe de otra forma, añádelo allí con su comprobación en `src\Cli.Security.cs`.
9. **Una tarea programada no se actualiza: se quita y se crea** (`Tasks.Delete` y `Tasks.Create`). Actualizada, seguiría siendo de quien la creó, con los permisos que tuviera sobre ella. La propia que ya está como la dejaría esta versión (`BoostAuto.IsCurrent`) no se toca: así no hay un rato sin ella cada vez que se abre una versión nueva. Una tarea solo se da por propia si pide el nivel más alto de permisos y su cuenta es de administrador (`BoostAuto.IsOwn`): una cuenta normal puede registrar una con el mismo nombre y escribir lo que quiera en sus demás datos. Por eso la cuenta se busca en la definición tal como la devuelve el Programador de tareas, y solo se descodifica el valor encontrado (`BoostAuto.UserOf`). Y `Tasks.Delete` solo da por quitada la que el Programador de tareas dice que no existe: cualquier otro error se cuenta como error.

## Reglas para el perfil de un juego

Los juegos están en `src\Tweaks\GameDefs.cs`. Para añadir uno o cambiar un perfil:

1. **Solo opciones del menú del juego**, con valores que ese menú admite. Si algo no se puede poner desde el menú, no entra.
2. **Solo claves que ya existen.** `GameConfig` cambia el valor de una clave que ya está en el archivo y deja lo demás intacto. No añadas claves ni secciones.
3. **Con el juego cerrado.** Declara todos sus procesos: sirven para avisar de que está abierto y también para el perfil de NVIDIA, la prioridad y Game Boost automático.
4. **Si el juego no admite que se edite su archivo, no se edita.** Deja el perfil vacío y da el motivo en una frase (ajustes guardados en la cuenta, normas del juego, anti-cheat). Enlaza la fuente en el pull request.
5. **Lo que va a gustos no se toca.** El campo de visión, el antialiasing o las texturas van en la guía del menú, que se muestra siempre.
6. **`Untested` sigue activo hasta que alguien lo confirme** en una instalación real: aplicar, abrir el juego, mirar el menú, revertir y volver a mirar. Mientras tanto, el ajuste lo avisa en su descripción.
7. **Añade su caso a la autoprueba** (`src\Cli.Games.cs`): un archivo inventado con el formato del juego, aplicar, comprobar y revertir.

## Reglas para la página Equipo

- **Solo lee.** Nada de escribir en la BIOS, en el firmware de un disco ni en un sensor. La única acción es reiniciar para entrar en la BIOS, y pide confirmación.
- **Si el equipo no lo dice, TweakLedger no opina.** Una placa que no nombra sus ranuras, un disco que no entrega sus datos o un driver que no publica su temperatura se muestran como tales, nunca como una suposición.
- **Las reglas son funciones puras** (`RamLayout`, `RebarRules`, `DiskRules` y `ThermalRules`, en `src\Tweaks\Equipment.cs`): reciben datos y devuelven un veredicto, sin leer nada del equipo. Por eso se prueban con datos inventados en `src\Cli.Equipment.cs`. Un caso nuevo llega con su comprobación.
- **«En riesgo» es solo lo que el disco o Windows declaran como fallo.** El desgaste y los sectores sustituidos son «Atención»: un disco puede vivir años con ellos.
- **Guías de BIOS** (`src\Tweaks\BiosGuide.cs`): los nombres de menú salen de la documentación del fabricante, citada en el pull request. Si una marca no documenta la ruta, se usan los pasos generales en vez de inventar un menú.

## Hardware que no se ha podido probar

TweakLedger se desarrolló en un equipo con Windows 10 y una gráfica NVIDIA. Lo siguiente está escrito a partir de documentación y necesita que alguien lo confirme en hardware real:

- Los dos ajustes de AMD Radeon (`amd-antilag` y `amd-latency`).
- Los ajustes y preferencias exclusivos de Windows 11.
- El comportamiento en portátiles y en procesadores Intel con núcleos P y E.
- Los ajustes competitivos de Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege y Rust, y la escritura del perfil de NVIDIA por juego.
- Game Boost automático con un juego real, la tarea que abre TweakLedger al iniciar Windows, con su copia en Archivos de programa, y los avisos junto al reloj.
- La protección de los datos en un equipo con varias cuentas.
- En la página Equipo: los SSD SATA, las gráficas AMD e Intel, los portátiles, las placas que nombran sus ranuras de memoria de otra forma y las guías de BIOS de cada marca.

Si tienes uno de esos equipos, la contribución más valiosa es abrir un "Informe de compatibilidad" con el resultado de `--gpu-report` y de `--selftest`, y lo que ocurre al aplicar y revertir cada ajuste. Quita del informe cualquier dato que no quieras publicar.

### Si tienes uno de los juegos nuevos

1. Ejecuta `TweakLedger.exe --games-report juegos.txt`. No cambia nada. Mira que encuentra el juego y su archivo de ajustes.
2. Con el juego cerrado, aplica sus «ajustes competitivos» desde la página Juegos. Abre el juego y mira en su menú que cada opción quedó como dice TweakLedger y que el juego no restableció nada.
3. Cierra el juego, revierte desde Historial y vuelve a mirar.
4. Cuenta en el informe el juego, la tienda (Steam, Epic...) y qué pasó en cada paso. El informe de juegos lleva rutas con tu nombre de usuario: quítalas antes de pegarlo. Con unos pocos informes buenos, el perfil dejará de avisar de que está sin probar.

### Si la página Equipo se equivoca con tu equipo

Abre un informe con el bloque `==== Equipo` de `TweakLedger.exe --analyze informe.txt` y con lo que ves tú: cómo llama tu placa a las ranuras de memoria, qué dice la BIOS, o qué marca otra herramienta para el disco o la temperatura. Si los pasos de la guía de BIOS no coinciden con tus menús, di el modelo de la placa y la versión de la BIOS.

### Si tienes una Radeon

1. Ejecuta `TweakLedger.exe --gpu-report graficos.txt`. No cambia nada. Compara la sección "AMD: funciones del driver" con lo que ves en AMD Software > Juegos > Gráficos: cada función debe coincidir (activada, desactivada o no admitida).
2. Si coincide, aplica uno de los dos ajustes de AMD desde Optimizar y mira que el cambio aparece en AMD Software. Después reviértelo desde Historial y mira que vuelve.
3. Cuenta en el informe la tarjeta, la versión de Adrenalin y qué pasó en cada paso. Con unos pocos informes buenos, los ajustes de AMD podrán dejar de ser opcionales.

El enlace con el driver de AMD está en `src\Core\Adlx.cs`. Las posiciones de cada función salen de las estructuras `...Vtbl` de las cabeceras públicas del SDK de ADLX; `src\Core\AdlxFake.cs` las repite por nombre para la autoprueba. Si añades una función, añádela en los dos sitios y cita la cabecera.

## Publicar una versión

1. Cambia `AppInfo.Version` en `src\Core\Util.cs` y `version` en `app.manifest`, y añade la entrada de la versión en `CHANGELOG.md`.
2. Compila, pasa `--selftest` y revisa las capturas.
3. Sube una etiqueta con el número de la versión precedido de una `v`:

   ```bat
   git tag v3.4.1
   git push origin v3.4.1
   ```

La etiqueta pone en marcha `.github\workflows\release.yml`. Compila en un servidor de GitHub, comprueba que la etiqueta coincide con la versión que declara el ejecutable y crea la versión en Releases, con `TweakLedger.exe` y el texto de su entrada en `CHANGELOG.md`. El ejecutable de Releases sale siempre de ahí y no del equipo de nadie: así cualquiera puede comprobar de qué código salió. Mientras no haya firma, la nota de cada versión avisa de que el ejecutable va sin firmar.

## Firmar una versión

Windows desconfía de un programa sin firma digital: SmartScreen avisa antes de abrirlo y el Control inteligente de aplicaciones de Windows 11 lo bloquea sin dejar hacer una excepción (lo cuenta el README, en «Si Windows lo bloquea»). TweakLedger todavía no se publica firmado. `build.bat` ya sabe firmar; lo que falta es un certificado.

### Qué hace falta

- **Un certificado de firma de código emitido por una autoridad certificadora** en la que Windows confíe, instalado en el equipo o en una llave conectada. Uno hecho por ti mismo no sirve: en los equipos de los demás la firma no se da por válida. Microsoft compara las opciones, con lo que cuesta cada una y a quién admite, en [Code signing options](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options). Para proyectos de código abierto existen además [SignPath Foundation](https://signpath.org/terms), gratuito para los que cumplan sus condiciones, y certificados para desarrolladores de código abierto como el de [Certum](https://shop.certum.eu/code-signing.html).
- **`signtool.exe`**, que viene con el SDK de Windows y con Visual Studio. `build.bat` lo busca en el PATH y en la carpeta del SDK.
- **Conexión a Internet** al compilar, para el sello de tiempo. Sin sello, la firma dejaría de valer el día que caduque el certificado.

### Cómo se firma

1. Copia la huella del certificado desde PowerShell. Copiada de la ventana del certificado puede arrastrar un carácter invisible:

   ```powershell
   Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Format-List Subject, Thumbprint, NotAfter
   ```

2. En la ventana donde vas a compilar, define la variable y compila:

   ```bat
   set TWEAKLEDGER_SIGN_SHA1=PEGA_AQUI_LA_HUELLA
   build.bat
   ```

`build.bat` comprueba la huella y que tiene `signtool.exe` antes de compilar. Después compila, firma con SHA-256, pide el sello de tiempo y comprueba el resultado con `signtool verify /pa /tw`. Solo si todo sale bien escribe `Compilado y FIRMADO` y termina con código 0. Si algo falla termina con error y dice qué: nunca da por firmado un ejecutable que no lo está.

Hay dos variables opcionales. `TWEAKLEDGER_SIGN_TIMESTAMP` cambia el servidor de sello de tiempo, que por defecto es `http://timestamp.digicert.com`: usa el de tu autoridad certificadora si te indica uno. `TWEAKLEDGER_SIGNTOOL` da la ruta de `signtool.exe` cuando está en otro sitio.

### Lo que conviene saber

- **Nunca subas al repositorio un certificado, una clave ni una contraseña.** La huella no es secreta, pero es de quien firma: va en la variable, no en `build.bat`.
- **La comprobación final la hace tu equipo.** Si tu equipo confía en un certificado propio, `build.bat` lo dará por bueno aunque los equipos de los demás no lo hagan. Prueba una versión firmada en otro equipo antes de publicarla.
- **Los servicios que firman con sus propias herramientas** (Azure Artifact Signing, SignPath) no usan la huella: firman el `bin\TweakLedger.exe` que `build.bat` deja cuando no se define la variable.
- **Las compilaciones automáticas de GitHub** (`.github\workflows`) todavía no firman: `build.yml` comprueba que el proyecto compila y `release.yml` publica cada versión, sin firma.
- **SignPath Foundation firma desde la compilación de GitHub**, no desde tu equipo, y solo a los proyectos que acepta. Si acepta este, la firma será un paso más de `release.yml`, cada versión necesitará una aprobación manual y el README tendrá que llevar una «política de firma de código» con el texto que piden [sus condiciones](https://signpath.org/terms). Hasta entonces, el README no debe decir que TweakLedger va firmado.
- **Una firma válida no quita los avisos el primer día.** Según Microsoft, SmartScreen puede seguir avisando de un archivo nuevo hasta que acumula reputación, y el Control inteligente de aplicaciones deja abrir un programa que no conoce cuando lleva una firma válida. Con TweakLedger no está comprobado todavía: ninguna versión se ha firmado.
- **El ejecutable tiene que decir quién es.** Los servicios de firma lo exigen. El nombre, la versión y la licencia que declara salen de `src\AssemblyInfo.cs`, que los toma de `AppInfo`; la autoprueba falla si el ejecutable no declara la versión que enseña la ventana.

## Estilo

- Textos de la interfaz en español, en frases cortas y sin mayúsculas enfáticas.
- Un cambio por pull request, con la descripción de qué se probó y en qué equipo.
- Mantén `--selftest` en verde y sin avisos del compilador con `/warn:4`.
