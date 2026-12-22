# TweakLedger

Optimizador de Windows para jugar, de código abierto. Analiza tu PC, aplica ajustes reversibles con respaldo automático y te dice con honestidad cuáles sirven y cuáles son un mito.

*English: TweakLedger is an open-source Windows gaming optimizer (Windows 10 and 11). Every change is journaled and reversible, tweaks adapt to your hardware and driver version, and popular myths are deliberately left out. The interface is in Spanish.*

---

## Qué hace

- **Inicio**: diagnóstico del equipo y lo que conviene hacer a mano (BIOS, drivers, periféricos).
- **Game Boost**: mientras juegas, cierra o limita las apps de fondo que elijas y devuelve todo al terminar. Puede activarse solo al abrir un juego y desactivarse al cerrarlo.
- **Medir**: mide los FPS reales del juego (media y mínimos) y compara cada medición con la anterior, para saber con datos si un cambio ayudó.
- **Optimizar**: ajustes de energía, gráficos, mouse y teclado, red, interfaz de Windows y segundo plano, en tres niveles: Recomendados, Opcionales y Experimentales. Nada cambia hasta que revisas y confirmas.
- **Juegos**: tu biblioteca, con una tarjeta por juego instalado. Al entrar en un juego ves lo que tiene puesto ahora, sus ajustes competitivos, su perfil de NVIDIA y lo que conviene poner en su menú; desde su menú (⋯) puedes abrir su carpeta o desinstalarlo. Conoce Fortnite, Valorant, Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege, Rust y Marvel Rivals.
- **Equipo**: lo que tu hardware puede dar y no está dando (memoria mal repartida, perfil de memoria apagado, Resizable BAR), con la guía de BIOS de tu marca, la salud de los discos y la temperatura de la gráfica. Solo lee: no cambia nada.
- **Limpieza**: archivos temporales, volcados, cachés y mantenimiento del disco.
- **Arranque**: programas y servicios que se inician con Windows. Los servicios también se pueden detener o iniciar en el momento.
- **Apps**: quita apps preinstaladas y decide cuánto trabaja Office en segundo plano.
- **Herramientas**: servidor DNS, reparación de archivos de Windows, restablecer la red y accesos a los paneles clásicos.
- **Preferencias**: comodidad de Windows (extensiones de archivo, tema oscuro, barra de tareas...).
- **Historial**: cada cambio queda guardado y se revierte con un clic, uno a uno o todos a la vez.

## Requisitos

- Windows 10 (versión 1903 o posterior) o Windows 11, de 64 bits.
- .NET Framework 4.8, que ya viene con esas versiones de Windows. No hay nada que instalar.
- Permisos de administrador.

## Descargar o compilar

- **Descargar**: baja `TweakLedger.exe` de la sección Releases, guárdalo en una carpeta solo para él, dentro de tu carpeta de usuario, y ábrelo desde ahí. Mejor que no sea Descargas: TweakLedger corre como administrador, y conviene que a su lado no haya archivos de otros programas. En otro sitio, como otro disco o una carpeta compartida, las demás cuentas del equipo podrían cambiarlo o dejarle archivos al lado.
- **Compilar**: ejecuta `build.bat`. Usa el compilador de C# que trae Windows y genera `bin\TweakLedger.exe`.

TweakLedger todavía no se publica con firma digital, así que Windows puede avisar antes de abrirlo o negarse a hacerlo. Qué significa y qué puedes hacer está en [Si Windows lo bloquea](#si-windows-lo-bloquea).

### Si vienes de FrameForge

TweakLedger es el nombre nuevo de FrameForge, que se llamó así hasta la versión 3.3.1. La primera vez que lo abres trae tus datos de `C:\ProgramData\FrameForge` a su propia carpeta: lo que tenías aplicado aparece en **Historial** y se revierte desde aquí.

- Cierra antes FrameForge, también si está junto al reloj.
- Desde entonces usa solo `TweakLedger.exe` y borra el ejecutable antiguo. Los datos se traen una sola vez: si aplicas algo más con FrameForge, se queda en su Historial y TweakLedger te avisa.
- Si tenías marcado que se abriera con Windows, TweakLedger cambia esa tarea por la suya.
- Solo se traen los cambios que TweakLedger sabe hacer. Si alguno no se trae, te dice cuántos, y el motivo queda en la página Registro.
- La carpeta antigua se queda como estaba. Bórrala cuando compruebes que tu Historial está completo.

## Cómo usarlo

1. Abre `TweakLedger.exe`. Windows pedirá permisos de administrador; son necesarios.
2. **Inicio**: lee el estado de tu PC y lo que conviene hacer a mano.
3. **Optimizar**: pulsa **Aplicar recomendados**, o activa los interruptores uno a uno y pulsa **Revisar y aplicar**.
   - En la revisión puedes crear un **punto de restauración de Windows**; viene marcado cuando son muchos cambios o alguno necesita reinicio.
   - Despliega cualquier fila para leer qué hace exactamente, su riesgo y su impacto.
4. **Juegos**: pulsa la carátula de un juego para ver sus ajustes, activa los que quieras y repasa la guía de su menú. Cierra el juego antes de aplicar.
5. **Equipo**: mira si la memoria, la BIOS, los discos o la temperatura piden algo. Esta página no cambia nada: te dice qué hacer y dónde.
6. **Limpieza**, **Arranque** y **Apps**: revisa la selección antes de confirmar. Quitar apps y limpiar no se puede deshacer.
7. **Reinicia** Windows.
8. Antes de cada sesión de juego, activa **Game Boost** y desactívalo al terminar. O marca **Activarlo solo al abrir un juego** en esa página y deja que lo haga TweakLedger.

Puedes revertir todo en **Historial**.

## Si Windows lo bloquea

TweakLedger **todavía no se publica con firma digital**. La firma es lo que permite a Windows comprobar quién publicó un programa y que nadie lo cambió por el camino. Conseguirla cuesta dinero o exige cumplir los requisitos de un servicio de firma, y el proyecto aún no la tiene. No es un problema de licencias ni un fallo de tu equipo. Sin firma, Windows no sabe de quién es el programa y puede reaccionar de dos maneras:

- **«Windows protegió su PC»** (SmartScreen, en Windows 10 y 11). Es un aviso. Si bajaste TweakLedger de la sección Releases de este proyecto, pulsa **Más información** y después **Ejecutar de todas formas**. Si te llegó por otro camino, no lo abras: bájalo de aquí o compílalo tú.
- **«El Control inteligente de aplicaciones bloqueó una aplicación que podría no ser segura»** (Windows 11). Es un bloqueo, no un aviso: no trae botón para continuar y, según Microsoft, no se puede hacer una excepción para un solo programa. Mientras TweakLedger no tenga firma, solo quedan dos salidas: esperar a una versión firmada o desactivar esa protección, que es una decisión tuya sobre tu equipo. Desactivarla te deja sin ella frente a cualquier programa, no solo frente a TweakLedger, y no te pedimos que lo hagas por este. Si lo valoras, lee antes las [preguntas frecuentes de Microsoft](https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003): explican cómo se desactiva y si tu versión de Windows permite volver a activarla después, algo que antes exigía reinstalar Windows.

Para ver si una copia está firmada y por quién, abre sus Propiedades y busca la pestaña **Firmas digitales**: si no aparece, no lleva firma. O pregúntalo en PowerShell:

```powershell
Get-AuthenticodeSignature .\TweakLedger.exe | Format-List Status, SignerCertificate
```

Una copia sin firma responde `NotSigned`.

Compilarlo tú evita el aviso de SmartScreen, que solo aparece con archivos que vienen de Internet. **No está comprobado** que evite el bloqueo del Control inteligente de aplicaciones: ese control examina cada programa al abrirlo, y un ejecutable recién compilado tampoco lleva firma.

Si mantienes una copia del proyecto y quieres publicarla firmada, `build.bat` ya sabe hacerlo: lo explica [CONTRIBUTING.md](CONTRIBUTING.md), en «Firmar una versión».

---

## Compatibilidad

TweakLedger detecta el equipo y solo ofrece lo que aplica. Lo que no aplica aparece plegado como "no disponible en este equipo", con el motivo.

| | Qué cambia |
|---|---|
| **Windows 10 y 11** | Cada ajuste indica si depende de la versión. Noticias e intereses es de Windows 10; Widgets, Copilot y algunas preferencias son de Windows 11. |
| **Portátiles** | El plan de energía deja de ser recomendado y avisa de que gasta batería. No se aconseja cambiar la velocidad de la RAM. Inicio añade consejos propios. |
| **Procesadores Intel y AMD** | Los consejos de memoria y BIOS se redactan según la plataforma. Game Boost usa el orden de núcleos que declara el propio procesador, así que funciona con núcleos P y E de Intel. |
| **Gráficas NVIDIA, AMD e Intel** | Los ajustes del driver dependen del fabricante y de la versión instalada (ver la sección siguiente). |
| **Juegos** | La página Juegos solo muestra los juegos que encuentra instalados, y lo que depende del propio juego (por ejemplo, de la versión de DirectX que usa) dice por qué no está disponible. El resto de TweakLedger sirve para cualquier juego. |
| **Placas y equipos de marca** | La guía de BIOS usa los menús de la marca detectada: ASUS, MSI, Gigabyte, ASRock, Biostar, HP, Dell, Lenovo o Acer. Si el equipo no dice su marca, la eliges tú o se muestran los pasos generales. |
| **Discos y sensores** | La salud de los discos y la temperatura de la gráfica se leen por las vías de Windows, sin utilidades del fabricante. Lo que un equipo no publica se dice tal cual («el driver no publica su temperatura»); no se inventa. |

## Gráficos: NVIDIA, AMD e Intel según el driver

TweakLedger no aplica una lista fija de valores. Antes de ofrecer un ajuste del driver comprueba que **tu driver lo tiene**, y el texto de cada ajuste cambia con la versión cuando su efecto depende de ella. Lo que tu driver no admite aparece como "no disponible", con el motivo.

### NVIDIA

Se usa NVAPI, la interfaz oficial de NVIDIA, sobre el perfil global (lo mismo que cambia el Panel de control de NVIDIA). Para cada ajuste se compara la versión del driver con la que lo estrenó y, además, **se le pregunta al propio driver** si conoce el ajuste y qué valores admite.

| Ajuste | Nivel | Desde el driver | Cómo se adapta |
|---|---|---|---|
| Caché de sombreadores de 16 GB | Recomendado | 496.13 | NVIDIA subió el tope por defecto de 4 GB a 8, 12 y, desde la serie 590, 16 GB. Con un driver reciente aparece como "Ya estaba así"; con uno anterior se sube a 16 GB. Nunca reduce un tope mayor ni "Ilimitado". |
| Modo de latencia baja = Activado | Recomendado | 436.02 | Deja un solo fotograma en cola. Hasta el driver 551.23 solo actúa en DirectX 9 y 11; desde entonces, también en DirectX 12. Si ya lo tienes en "Ultra", se respeta. En juegos con Reflex manda Reflex. |
| Frecuencia de actualización preferida = La más alta | Opcional | cualquiera | Para juegos antiguos en pantalla completa que piden 60 Hz. |
| Filtrado de texturas = Alto rendimiento | Opcional | cualquiera | Cosmético: cerca de 1% de FPS, sin efecto en la latencia. |
| Modo de energía = Máximo rendimiento | Experimental | cualquiera | Solo en sobremesa: en portátiles no se ofrece. |

Lo que no se cambia de forma global, a propósito: la sincronización vertical y el límite de FPS (dependen de si usas G-SYNC y chocan con la generación de fotogramas), G-SYNC, la optimización de subprocesos, el método de presentación de Vulkan/OpenGL, el sesgo de LOD, DLSS y Smooth Motion. Inicio explica qué conviene revisar a mano.

### AMD Radeon

Se usa ADLX, la librería oficial que AMD instala con el driver (Adrenalin 23.2.1 o posterior) y con la que funciona AMD Software. TweakLedger no escribe ajustes de Radeon en el registro: los nombres y formatos cambian entre versiones del driver y AMD no los documenta.

| Ajuste | Nivel | Qué hace |
|---|---|---|
| Radeon Anti-Lag activado | Opcional | El procesador no se adelanta a la gráfica. Al activarlo, el driver apaga Radeon Chill; TweakLedger anota los dos para poder volver. |
| Sin funciones del driver que añaden retraso | Opcional | Apaga, solo si estaban encendidas, Radeon Chill, Enhanced Sync, el límite de FPS del driver y Fluid Motion Frames. No toca Radeon Boost, la nitidez, el escalado ni la sincronización vertical. |

Cómo se protege un equipo que no se ha podido probar:

- **Proceso aparte.** La ventana nunca carga la librería del driver. Cada lectura y cada cambio los hace un proceso auxiliar que termina al acabar: si la librería fallara, se cae ese proceso y no TweakLedger.
- **Solo lo que el driver declara admitir.** Se pregunta función por función (`IsSupported`). Lo que tu gráfica o tu driver no tienen, no se toca.
- **Cada cambio se lee de vuelta.** Si el driver no lo aplicó, TweakLedger lo dice en lugar de darlo por bueno.
- **Nunca** se activa Anti-Lag+, Chill, Boost, Enhanced Sync, el escalado ni la generación de fotogramas, ni se borra la caché de sombreadores.
- **Gráfica correcta.** Con una Radeon integrada y otra gráfica dedicada, la integrada no se toca.

> **Sin probar en hardware real.** El desarrollo se hizo sin una Radeon. El orden de las funciones de ADLX se tomó de las cabeceras públicas del SDK de AMD y se comprobó con un driver simulado dentro de la autoprueba, pero nadie ha confirmado todavía los dos ajustes en una tarjeta real. Por eso son opcionales y no entran en *Aplicar recomendados*. Si tienes una Radeon, mira [CONTRIBUTING.md](CONTRIBUTING.md).

### Intel

No hay ajustes del driver de Intel. Se aplican los de Windows (preferencia de gráfica por juego, juegos en ventana, HAGS, MPO) y los consejos de Inicio.

### Informe de gráficos

`TweakLedger.exe --gpu-report informe.txt` escribe, sin cambiar nada, las gráficas del equipo, sus drivers y lo que cada driver responde sobre los ajustes que TweakLedger maneja. Es lo que conviene adjuntar al informar de un problema con una tarjeta o un driver concretos.

---

## Juegos: un perfil por juego

La página **Juegos** es una cuadrícula con una tarjeta por cada juego conocido que encuentra instalado: su carátula, su nombre y cuántos de sus ajustes están activos. Pulsa la carátula para abrir el juego. Dentro, todo lo suyo está en tres apartados:

- **En el juego**: los ajustes de su archivo, una tabla con lo que el juego tiene puesto ahora mismo frente a lo recomendado, y la guía de su menú.
- **En el driver de NVIDIA**: su perfil, con el valor de cada ajuste y de dónde sale.
- **En Windows**: las optimizaciones de pantalla completa y la prioridad de CPU.

Como en Optimizar, nada cambia hasta que revisas y confirmas. El buscador de Optimizar también encuentra estos ajustes y te lleva a ellos.

| Juego | Ajustes en su archivo | Perfil de NVIDIA | Casilla de pantalla completa | Guía del menú |
|---|---|---|---|---|
| Fortnite | Sí: pantalla completa, sin VSync ni desenfoque | Sí | No: solo usa DirectX 12 | Sí |
| Counter-Strike 2 | Sí | Sí | Sí | Sí |
| Apex Legends | Sí | Sí | No: solo usa DirectX 12 | Sí |
| Overwatch | Sí | Sí | Sí | Sí |
| Rainbow Six Siege | Sí | Sí | No: solo usa DirectX 12 | Sí |
| Rust | Sí | Sí | Sí | Sí |
| Valorant | No: guarda sus ajustes en tu cuenta de Riot y los vuelve a bajar al iniciar sesión | Sí | Sí | Sí |
| Marvel Rivals | No: NetEase prohíbe modificar sus archivos de gráficos y el juego detecta los cambios | Sí | No: solo usa DirectX 12 | Sí |

**Ajustes competitivos.** Los perfiles de Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege y Rust cambian, en el archivo de ajustes del juego, las opciones que más pesan en FPS y latencia (modo de pantalla, sincronización vertical, sombras, efectos). Todos siguen las mismas reglas:

- Solo se tocan opciones que **el menú del propio juego ofrece**, con valores que ese menú admite. Nada de órdenes ocultas.
- Solo se cambia una opción que **ya está en el archivo**. TweakLedger no añade líneas: si una versión nueva del juego renombra una opción, no la encuentra y no escribe nada.
- Todo lo demás se conserva tal cual: codificación, comentarios, espacios y saltos de línea.
- Hay que **cerrar el juego** antes de aplicar o revertir: al salir, el juego vuelve a escribir su archivo.
- Antes se guarda una copia completa del archivo y el valor anterior de cada opción. Al revertir desde Historial, cada una vuelve a como estaba.
- Si el archivo está marcado como solo lectura, no se toca y se dice.
- Lo que va a gustos (campo de visión, antialiasing, texturas) no se cambia: está en la guía.

> **Sin probar en instalaciones reales.** Estos cinco perfiles se escribieron con la documentación de cada juego y con el formato de sus archivos, y la autoprueba los recorre con archivos inventados, pero nadie los ha confirmado todavía con el juego instalado. TweakLedger lo avisa en cada uno. Después de aplicar, mira en el menú del juego que todo quedó como esperas, y cuéntalo: mira [CONTRIBUTING.md](CONTRIBUTING.md).

**Perfil de NVIDIA por juego.** Escribe tres valores en el perfil que el driver ya trae para ese juego (el de «Configuración de programa» del Panel de control de NVIDIA): modo de energía en máximo rendimiento, filtrado de texturas en alto rendimiento y la frecuencia de actualización más alta. Solo actúan mientras el juego está abierto; tu configuración global y los demás programas no cambian. No crea ni borra perfiles, y al revertir vuelve el valor que había en cada uno. La vista del juego enseña el perfil tal como está, lo actives o no: el valor de cada ajuste para ese juego y si sale de su perfil, de tu configuración global o del valor por defecto del driver.

**Optimizaciones de pantalla completa.** Desde Windows 10 1703, cuando un juego pide «pantalla completa» Windows lo muestra en realidad como una ventana sin bordes que él optimiza, para que Alt+Tab, el volumen y las notificaciones salgan al instante. Muchas guías aseguran que eso añade retraso. Lo que se sabe:

- Microsoft afirma que rinde igual o mejor que la pantalla completa exclusiva, y no se ha encontrado ninguna medición publicada que demuestre lo contrario. Aun así hay jugadores que notan tirones y la quitan; por eso el ajuste es experimental.
- Solo cuenta en juegos de **DirectX 10 u 11** puestos en «Pantalla completa». DirectX 12 no tiene pantalla completa exclusiva a la que volver: en un juego que solo usa DirectX 12 la casilla no cambia nada, y TweakLedger no la ofrece.
- El ajuste marca en el programa del juego la casilla «Deshabilitar optimizaciones de pantalla completa» (Propiedades > Compatibilidad), solo para tu usuario, y al revertir la desmarca. Las demás opciones de compatibilidad que tuviera ese programa se conservan. Si abriste TweakLedger con la contraseña de otra cuenta de administrador no se ofrece, porque quedaría marcada en esa otra cuenta.
- A cambio, Alt+Tab tarda más y la pantalla parpadea al salir del juego. Mide con la página Medir antes de quedártelo.

**Prioridad alta de CPU.** Sigue siendo experimental y de beneficio no demostrado; hay una por juego.

**Guía del menú.** Lo que conviene poner a mano dentro de cada juego: baja latencia (Reflex o Anti-Lag 2), sincronización vertical, sombras y efectos. Se muestra siempre, también en los juegos cuyo archivo no se edita.

**Carátulas.** Salen de archivos que ya están en tu disco: la carátula que Steam guarda en su caché, la ilustración de arranque del juego si es vertical o, si no hay ninguna de las dos, el icono de su programa. TweakLedger no incluye imágenes de ningún juego ni descarga nada.

**Desinstalar un juego.** En el menú de cada tarjeta (⋯, o clic derecho) está **Desinstalar…**. TweakLedger no borra archivos de ningún juego; solo abre, con tus permisos normales y no como administrador, lo que ya existe para eso:

- Si el juego es de Steam, la ventana de desinstalar de Steam.
- Si el juego registró su propio desinstalador en Windows (el que abre «Aplicaciones instaladas»), ese. Tienen que coincidir el nombre y la carpeta del juego, para no abrir por error el desinstalador del lanzador entero.
- Si es de Epic Games Launcher, que no ofrece un desinstalador por juego, los pasos y un botón que abre el lanzador.
- En cualquier otro caso, los pasos y un botón que abre Aplicaciones de Windows.

TweakLedger te pide confirmación antes de abrirlo, porque no todos los desinstaladores vuelven a preguntar; a partir de ahí es ese programa el que borra el juego. Antes propone revertir lo que cambió para ese juego, y no abre el desinstalador mientras el juego esté abierto. Cuando el juego desaparece del disco, quita su tarjeta.

`TweakLedger.exe --games-report juegos.txt` escribe, sin cambiar nada, los juegos detectados, dónde están sus archivos, el estado de cada perfil, de dónde sale la imagen de su tarjeta y qué se abriría para desinstalarlo.

## Game Boost automático

En la página **Game Boost**, marca **Activarlo solo al abrir un juego**:

- TweakLedger se queda junto al reloj; cerrar la ventana solo la oculta. Para cerrarlo del todo, haz clic derecho en su icono y elige «Salir de TweakLedger».
- Cada pocos segundos mira si está abierto alguno de los juegos que conoce (por el nombre de su proceso, esté donde esté instalado) o alguno que hayas añadido con **Añadir un juego…**. Para mirar no abre ni toca ningún proceso.
- Al abrir un juego activa Game Boost con lo que tengas marcado. Al cerrarlo, lo desactiva y devuelve todo.
- Si lo desactivas a mano con el juego abierto, no insiste hasta que cierres el juego.
- En automático solo cierra las apps cuyo cierre ya confirmaste alguna vez al activarlo a mano. El resto de lo que marcaste se aplica igual.
- No abre diálogos ni le quita el foco al juego.
- **Abrir TweakLedger al iniciar Windows** es opcional: crea una tarea de Windows que lo abre sin ventana, junto al reloj, medio minuto después de iniciar sesión. Lo abre como administrador y sin preguntarte cada vez, así que márcalo solo si lo vas a usar. Lo que abre es una copia que TweakLedger guarda en `C:\Program Files\TweakLedger\Inicio`, donde solo un administrador puede cambiarla, y que pone al día cuando abres una versión más nueva. Queda anotada en Historial, y se quita con su copia desde ahí o desmarcando la casilla.

## Equipo: hardware desaprovechado, discos y temperaturas

La página **Equipo** solo lee. No cambia la BIOS, el firmware ni ningún ajuste: explica qué está dejando rendimiento sin usar y dónde se arregla.

| Qué mira | Qué te dice |
|---|---|
| **Reparto de la memoria** | Si todos los módulos están en un canal, o si un canal tiene más memoria que el otro, y el cambio exacto que lo arregla («intercambia el módulo de la ranura A2 con el de la B1»). Si la placa no dice en qué canal está cada ranura, o la memoria va soldada, no opina. |
| **Perfil de memoria** | Si la memoria funciona por debajo de la velocidad para la que se vendió: el perfil XMP, DOCP o EXPO está apagado. |
| **Resizable BAR** | Si la gráfica lo admite y está apagado, y lo que hace falta para activarlo. En una Intel Arc es importante, porque sin él pierde mucho rendimiento; en las demás es una sugerencia. |
| **Guía de BIOS** | La tecla para entrar y dónde están el perfil de memoria y Resizable BAR en los menús de tu marca: ASUS, MSI, Gigabyte, ASRock, Biostar, HP, Dell, Lenovo o Acer. Puedes elegir otra. El botón **Reiniciar y entrar en la BIOS** pide confirmación y hace lo mismo que pulsar la tecla al encender. |
| **Discos** | Lo que cada disco cuenta de su propia salud (registro NVMe o atributos SMART): temperatura, horas encendido, desgaste, bloques de reserva y sectores dañados. «En riesgo» se reserva para lo que el propio disco o Windows declaran como fallo; el desgaste y los sectores sustituidos son «Atención». |
| **Temperatura de la gráfica** | La lectura actual, la temperatura a la que la tarjeta empieza a bajar su rendimiento y la máxima de tu última sesión de juego. |

**Avisos.** Mientras TweakLedger está abierto (también oculto junto al reloj) y hay un juego en marcha, mide la temperatura de la gráfica cada pocos segundos. Si llega a su límite, o se queda a un paso, y se mantiene, avisa una vez por sesión; al cerrar el juego guarda la máxima. Cuando arranca con Windows revisa los discos y solo avisa si alguno va mal. Todo esto aparece también en Inicio, con un enlace a su explicación en Equipo.

Cosas que conviene saber:

- Los discos se consultan sin pedir acceso de lectura ni de escritura, así que la consulta no puede cambiar nada en ellos. Un disco externo USB, o uno detrás de un controlador RAID, puede no entregar sus datos.
- La temperatura es la que el driver gráfico publica a Windows, la misma del Administrador de tareas. Los drivers antiguos y muchas gráficas integradas no la publican.
- Los nombres de menú de cada marca salen de la documentación del fabricante y cambian con el modelo y la versión de la BIOS: tómalos como orientación.

---

## Qué hace cada ajuste

Los nombres son los que ves en **Optimizar**. Cada fila se despliega con la explicación completa.

**Recomendados** (los activa el botón *Aplicar recomendados*):

| Ajuste | Detalle |
|---|---|
| Plan de energía para juegos | Basado en Alto rendimiento: procesador al 100% mínimo, sin aparcar núcleos, sin suspensión USB, PCIe sin ASPM. No desactiva los estados de reposo de la CPU. En portátiles pasa a opcional. |
| Menos CPU reservada para segundo plano | MMCSS SystemResponsiveness = 10. |
| Relojes del sistema por defecto | Quita `useplatformclock` y `useplatformtick` solo si alguna guía los había puesto. |
| Monitores a su frecuencia máxima | Cada monitor a sus Hz máximos. |
| Modo de juego de Windows | Windows prioriza el juego y pausa Windows Update mientras juegas. |
| Xbox Game Bar sin grabación de fondo | Sin grabación en segundo plano; la superposición Win+G sigue funcionando. |
| Juegos en ventana optimizados | Solo en Windows 11 22H2 o posterior: los juegos DirectX 10 y 11 en ventana o sin bordes usan el modo de presentación moderno. |
| Juegos en la gráfica dedicada | Solo en equipos con gráfica integrada y dedicada: los juegos conocidos que estén instalados se marcan como "Alto rendimiento". |
| NVIDIA: caché de sombreadores de 16 GB | Según el driver (ver la sección de gráficos). |
| NVIDIA: modo de latencia baja | Un solo fotograma en cola. Según el driver. |
| Mouse sin aceleración | Cursor 1:1. |
| Sin avisos de teclas especiales | Evita la ventana de Shift ×5 en mitad de la partida. |
| USB sin ahorro de energía | Windows no apaga mouse, teclado ni auriculares USB. |
| Tarjeta de red sin ahorro de energía | PnPCapabilities y EEE/Green Ethernet si el driver lo expone. |
| Red sin agrupar interrupciones | Interrupt Moderation desactivado. Mejora de microsegundos. |
| Windows Update sin compartir subida | No sube actualizaciones a otros PCs. |
| Windows sin animaciones | Ventanas, menús, listas y barra de tareas sin animación. |
| Menús sin retardo | Los submenús se abren sin la espera de 400 ms. |
| Barra de tareas sin extras | Oculta Noticias e intereses, los Widgets, Reunirse ahora y los destacados de búsqueda. |
| Sin anuncios ni apps instaladas solas | Sin apps promocionadas, sin Bing en Inicio, sin historial de actividad. |
| Telemetría de Windows al mínimo | DiagTrack y tareas de recopilación que provocan picos de CPU y disco. |
| Sin servicios de mapas ni modo demo | MapsBroker, RetailDemo y TrkWks. |
| Sin tareas programadas prescindibles | Mapas, WinSAT, diagnósticos de energía y solucionador automático. |
| Fortnite en pantalla completa sin VSync | Edita GameUserSettings.ini con copia de seguridad. Solo si Fortnite está instalado. Está en la página Juegos. |

**Opcionales** (dependen de cómo uses el PC):

- Sin sombras ni transparencias, OneDrive desactivado, Sin hibernación, Repetición de teclado más rápida.
- Tráfico de juego con marca prioritaria (QoS DSCP 46), Sin Inicio rápido de Windows.
- Apps de la Store sin segundo plano, Sin indexación de archivos, Sin cola de impresión, Sin compresión de memoria.
- Servicios poco usados en manual, Sin programas instalados por la BIOS (WPBT), Sin apps que se instalan al conectar dispositivos, Ubicación desactivada, Copilot y la IA de Windows desactivados.
- Navegadores: Edge y Chrome sin segundo plano, Edge sin funciones extra, Brave sin funciones extra.
- Gráficos: NVIDIA con la frecuencia preferida más alta, NVIDIA con filtrado en alto rendimiento, AMD Radeon Anti-Lag, AMD sin funciones que añaden retraso.
- Juegos (en la página Juegos): ajustes competitivos de Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege y Rust, y perfil de NVIDIA de cada juego instalado.

**Experimentales** (sin beneficio comprobado; activa uno a la vez y mide):

- Temporizador del sistema sin pausas (`disabledynamictick`), Turnos de CPU cortos y fijos (Win32PrioritySeparation 0x2A), Programación de GPU por hardware (HAGS), Sin superposiciones multiplano (MPO).
- Interrupciones MSI en la tarjeta gráfica y en la de red.
- Juegos (en la página Juegos): prioridad alta de CPU para cada juego instalado (IFEO) y optimizaciones de pantalla completa deshabilitadas para cada juego instalado que use DirectX 10 u 11.
- NVIDIA: máximo rendimiento siempre (solo sobremesa).

---

## Lo que solo se puede hacer a mano

Inicio muestra estos consejos cuando aplican a tu equipo:

- **Perfil de memoria**: si la RAM funciona por debajo de su velocidad nominal, activa en la BIOS el perfil XMP, DOCP o EXPO. Es la mejora gratuita más grande en muchos sobremesa. Con 4 módulos o kits mezclados puede no ser estable: comprueba con TestMem5 u OCCT. Los pasos salen con los menús de la marca de tu placa.
- **Reparto de la memoria**: si todos los módulos están en un canal, o un canal tiene más memoria que el otro, Equipo dice qué módulo cambiar de ranura.
- **Resizable BAR**: si tu gráfica lo admite y está apagado, se activa en la BIOS.
- **Discos y temperatura**: un disco que avisa de fallos pide una copia de seguridad cuanto antes; una gráfica que llega a su límite jugando, limpieza y mejor ventilación.
- **Driver de red**: si la tarjeta usa el driver genérico de Windows, instala el del fabricante.
- **Mouse y router**: 1000 Hz de polling, puerto USB trasero, y SQM o QoS anti-bufferbloat en el router.
- **Dentro del juego**: baja latencia activada (Reflex o Anti-Lag 2), VSync desactivado dentro del juego y pantalla completa.
- **G-SYNC o FreeSync**: actívalo, con VSync activado en el panel del driver y los FPS limitados unos pocos por debajo de los Hz.

---

## Lo que TweakLedger no hace a propósito

Todo esto aparece en guías de "tweaks", pero la documentación de Microsoft, NVIDIA, AMD y Riot, y las mediciones publicadas (valleyofdoom/PC-Tuning, djdallmann/GamingPCSetup), lo desaconsejan:

| Ajuste | Por qué no |
|---|---|
| Desactivar VBS, Integridad de memoria, Secure Boot o TPM | Son protecciones de Windows y Vanguard puede exigirlas (error **VAN:RESTRICTION 5**). |
| Desactivar Defender, UAC, el firewall o las mitigaciones Spectre/Meltdown | Riesgo de seguridad, casi sin ganancia. |
| `testsigning`, `nointegritychecks`, `debug` en BCD | Bloquean Vanguard y Easy Anti-Cheat. |
| `useplatformclock true` o desactivar HPET | Forzar HPET hace cada lectura de tiempo unas 30 veces más lenta. |
| NetworkThrottlingIndex = FFFFFFFF | Medido: no baja la latencia y sube la latencia DPC de la red. |
| TcpAckFrequency / TCPNoDelay (Nagle) | Los juegos competitivos usan UDP; Nagle solo afecta a TCP. |
| MouseDataQueueSize / KeyboardDataQueueSize | Es un tamaño de búfer, no un retraso. Valores bajos pueden perder pulsaciones. |
| Servicios de "timer resolution" | Desde Windows 10 2004 solo afectan al propio programa; cada juego pide su resolución. |
| Desactivar SysMain | No da FPS, y con un disco duro empeora los tiempos de carga. |
| Desactivar el archivo de paginación | Algunos juegos dan tirones o se cierran. |
| Borrar Prefetch o la caché de sombreadores en cada limpieza | Empeora la carga y causa tirones. |
| Plan "Ultimate Performance" | Sin diferencia medible frente a Alto rendimiento en sobremesa. |
| Process Lasso o prioridades forzadas en Valorant | Hay informes de conflictos con Vanguard; por eso la prioridad por IFEO es experimental. |
| Deshabilitar las optimizaciones de pantalla completa en todo Windows, con valores del registro | Microsoft documenta la casilla de cada programa, no un interruptor general, y afirma que las optimizaciones rinden igual o mejor. TweakLedger solo ofrece esa casilla, juego a juego y como experimental, y no en los juegos que solo usan DirectX 12, donde no cambia nada. |
| Reagrupar svchost (SvcHostSplitThresholdInKB) | Ahorra muy poca memoria y puede interferir con los servicios de Xbox. |
| Deshabilitar "los 20 servicios" de los tutoriales | En un Windows actual ya están en manual y parados: deshabilitarlos no libera nada y rompe funciones sin avisar. |
| "Limpiadores de RAM" que vacían la memoria de todo | Con memoria libre no dan nada, y las apps tienen que volver a cargar sus datos. |
| DistributeTimers, PowerThrottlingOff, LargeSystemCache | Sin documentación ni mediciones. |
| Desactivar IPv6 o Teredo | Microsoft lo desaconseja, y Teredo lo usan los servicios de Xbox. |
| Quitar Edge o todas las apps de la Store | Windows lo reinstala y rompería los juegos de la Store. |
| Desactivar BitLocker | Baja la seguridad del disco a cambio de una ganancia que no se nota en juegos. |
| Editar los archivos de ajustes de Valorant o de Marvel Rivals | Valorant los guarda en la cuenta de Riot y los vuelve a bajar; NetEase prohíbe modificar los de Marvel Rivals y el juego lo detecta. |
| Órdenes ocultas o valores fuera del menú en los archivos de los juegos | Los juegos los limitan o los sancionan. Solo se cambian opciones que el propio menú ofrece. |
| Cambiar ajustes de la BIOS, voltajes o ventiladores | TweakLedger explica dónde está cada opción y lee sensores; no escribe en el firmware ni controla el hardware. |
| Descargar y ejecutar herramientas de terceros | TweakLedger no descarga nada. |

---

## Respaldo y reversión

- Antes de cada cambio se guarda el **valor original** en `C:\Program Files\TweakLedger\Datos\backup.json`.
- En esa carpeta una cuenta normal no puede crear, cambiar ni mover nada, porque lo que guarda se devuelve a Windows con permisos de administrador. Si aun así TweakLedger ve que otras cuentas pueden escribir en ella, no se fía: la deja a un lado con otro nombre (`Datos-anterior-` y la fecha), empieza una nueva, trae los cambios que reconoce y te lo dice.
- Se cubren registro, servicios, tareas programadas, BCD, plan de energía, ajustes del driver gráfico (también los perfiles de NVIDIA por juego), monitores, dispositivos USB, DNS, archivos, cada opción de los archivos de ajustes de los juegos y la casilla de compatibilidad de sus programas.
- En **Historial** puedes revertir un cambio o todos. Las claves que creó TweakLedger se borran si quedan vacías.
- Si algo no arranca, usa el punto de restauración "TweakLedger - antes de aplicar ajustes" (Configuración → Recuperación).
- Registro detallado: `C:\Program Files\TweakLedger\Datos\logs\`.

**No se puede deshacer desde TweakLedger**: la limpieza, quitar apps, restablecer la red, desinstalar Office y desinstalar un juego (eso lo hace el desinstalador del propio juego). Siempre piden confirmación.

## Cómo quitar TweakLedger

TweakLedger no se instala: es un solo archivo. Para dejar el equipo como estaba antes de usarlo:

1. Si Game Boost está activo, desactívalo. Si usas el modo automático, desmarca **Activarlo solo al abrir un juego**.
2. En **Historial**, pulsa **Revertir todo**. Devuelve cada ajuste a su valor original y quita la tarea de «Abrir TweakLedger al iniciar Windows» con su copia, si la creaste. Lo que no se puede deshacer está en [Respaldo y reversión](#respaldo-y-reversión).
3. Cierra TweakLedger. Si su icono sigue junto al reloj, haz clic derecho en él y elige «Salir de TweakLedger».
4. Borra `TweakLedger.exe`.
5. Borra la carpeta `C:\Program Files\TweakLedger`, que guarda el respaldo, tus preferencias, el registro y la copia que se abre con Windows, si la creaste. Sin el respaldo ya no se puede revertir nada: por eso va después de «Revertir todo». Windows te pedirá permiso de administrador.
6. Si usaste una versión anterior, borra también la carpeta donde guardaba sus datos: `C:\ProgramData\TweakLedger` (la 3.4.0) o `C:\ProgramData\FrameForge` (hasta la 3.3.1).

No deja nada más: ni servicios, ni claves propias en el registro, ni archivos en otras carpetas. Los puntos de restauración que creó siguen en Windows hasta que Windows los retire.

## Medir el resultado

No te fíes de la sensación. Mide antes y después con la página **Medir**: pulsa Medir, cambia al juego y juega la misma escena cada vez. Guarda la media, los mínimos del 1% y del 0,1%, y te dice la diferencia frente a tu medición de referencia. Usa el mismo método que PresentMon (el tiempo entre presentaciones) y funciona con juegos DirectX 9 a 12; los de Vulkan u OpenGL puros todavía no se pueden medir.

Si prefieres herramientas externas:

- **CapFrameX** o **PresentMon**: FPS medio, 1% low y 0.1% low.
- La superposición de latencia de tu tarjeta gráfica.
- Usa siempre la misma escena: una repetición, un mapa de práctica o un benchmark.

---

## Estado de las pruebas

TweakLedger se desarrolló en un sobremesa con Windows 10 22H2 y una gráfica NVIDIA. Ahí se comprobó cada lectura, la autoprueba y las capturas de todas las pantallas. Lo siguiente está escrito a partir de documentación y **no se ha probado en hardware real**:

- Los dos ajustes de AMD Radeon. La autoprueba los recorre enteros contra un driver simulado, pero eso no sustituye a una tarjeta real.
- Los ajustes y preferencias exclusivos de Windows 11.
- El comportamiento en portátiles y con procesadores Intel de núcleos P y E.
- Los ajustes de NVIDIA con drivers distintos del 617.
- La página Medir de principio a fin, con un juego en marcha. El cálculo se comprobó con series conocidas, el lector de eventos con una traza real de Windows y los eventos que escucha con el manifiesto del sistema. La captura en vivo solo la ha hecho la autoprueba: lanzada como administrador con un juego de DirectX abierto, midió 3 segundos y reconoció el juego entre lo que presentaba fotogramas. Falta contrastar sus cifras con las de otra herramienta y medir un juego de DirectX 9.

De lo que añadió la versión 3.2, esto es lo que se comprobó y lo que falta:

- **Perfiles de juego.** La autoprueba edita y revierte archivos inventados con el formato de cada juego, y detecta juegos en una biblioteca inventada. Los ajustes competitivos de Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege y Rust **no se han aplicado en una instalación real** de esos juegos. El perfil de NVIDIA por juego se leyó de un driver real, pero no se ha escrito ni revertido en uno.
- **Game Boost automático.** La decisión de cuándo activar y cuándo desactivar se prueba con un reloj simulado. **No se ha probado el ciclo real**: abrir y cerrar un juego con TweakLedger junto al reloj, la tarea que lo abre al iniciar Windows y el arranque sin ventana.
- **Equipo.** Las reglas (reparto de la memoria, Resizable BAR, veredicto de los discos, temperatura) se prueban con datos inventados, y las lecturas se comprobaron en el equipo de desarrollo, con un SSD NVMe, un disco duro SATA y una gráfica NVIDIA. **Falta confirmar en hardware real** el desgaste de los SSD SATA, la temperatura de las gráficas AMD e Intel, los portátiles y las placas que nombran sus ranuras de memoria de otra forma.
- **Guías de BIOS.** Se escribieron con la documentación de cada fabricante; **nadie las ha seguido** todavía en un equipo de cada marca. El botón «Reiniciar y entrar en la BIOS» no se ha pulsado durante el desarrollo.
- **Avisos.** Los de temperatura mientras se juega y los de discos al arrancar con Windows **no se han visto en una situación real**: solo se han probado sus reglas. Sí se vio, en un equipo real con Fortnite, que reconoce la partida y guarda la temperatura máxima de la gráfica.

De lo que añadió la versión 3.3:

- **Tarjetas y vista de cada juego.** Se comprobaron con capturas en el equipo de desarrollo, que solo tenía juegos de Epic Games Launcher y de Riot; el modo de capturas pulsa las tarjetas por el mismo camino que el ratón. **Falta verlas con juegos de Steam, Battle.net, Ubisoft Connect o EA app instalados.**
- **Desinstalar.** Qué se abre para cada juego se decide con reglas que la autoprueba recorre con programas inventados. **Nadie ha pulsado «Abrir desinstalador» durante el desarrollo**: no se ha desinstalado ningún juego con TweakLedger, ni se han comprobado en un equipo real la dirección que abre la ventana de desinstalar de Steam, la que abre la biblioteca de Epic Games Launcher ni el arranque del desinstalador sin permisos de administrador desde la ventana de TweakLedger.
- **Optimizaciones de pantalla completa.** Marcar y desmarcar la casilla se prueba contra una clave propia del registro; en la clave real solo se ha leído. **No se ha medido su efecto en ningún juego**, y no está comprobado si un juego hereda la casilla que tenga marcada su lanzador.
- **Carátulas.** Las tres formas en que Steam ha guardado sus carátulas se prueban con archivos inventados, y una caché real de Steam se leyó en el equipo de desarrollo. Los demás lanzadores no guardan la carátula en un sitio estable: sus juegos muestran la ilustración de arranque, si la tienen, o el icono de su programa.

De lo que añadió la versión 3.3.1:

- **Firma digital.** El paso de firma de `build.bat` se probó con un firmador simulado (qué órdenes recibe y qué ocurre cuando la firma o su comprobación fallan), con el `signtool` real pidiéndole un certificado que no existe, y el servidor de sello de tiempo que usa por defecto respondió a una petición de prueba. **Ninguna versión se ha firmado todavía con un certificado de una autoridad certificadora**: no está comprobado que una copia firmada pase el Control inteligente de aplicaciones, ni cuánto tarda SmartScreen en dejar de avisar. Tampoco se ha abierto TweakLedger en un equipo con ese control activado: lo que cuenta [Si Windows lo bloquea](#si-windows-lo-bloquea) sale de la documentación de Microsoft y del bloqueo que comunicó un usuario con Windows 11.

De lo que añadió la versión 3.4:

- **Cambio de nombre.** El traslado de los datos se prueba con carpetas y diarios inventados: copia cortada a medias, diario en uso, dañado o cambiado por los dos programas. Y sobre una copia de los datos reales de un equipo que usaba FrameForge 3.3.1, el diario llegó idéntico y sus ajustes se leyeron como aplicados. **No se ha probado** en un equipo con la tarea de inicio o las directivas QoS que creaba FrameForge.
- **Protección de los datos y de los permisos.** La autoprueba intenta saltarse cada protección en carpetas propias: enlaces de varios tipos, permisos cambiados, diarios con órdenes ajenas, una carpeta que cambia mientras se limpia, rutas de más de 260 caracteres y nombres acabados en punto o en espacio, una Papelera inventada, una copia del programa dañada, otra idéntica que no es la que está abierta y variables de entorno repetidas. Aparte se probó con un programa que cambia subcarpetas por enlaces mientras se limpia, sin que se borrara nada de fuera, y con unas 94 000 entradas de diario alteradas campo a campo. Todo eso se ejecutó con los permisos normales de una cuenta. La autoprueba se pasó además como administrador: así es como comprueba de verdad que con los permisos normales de la cuenta no se escribe en una carpeta de administradores, que el programa puede trabajar con esos permisos en vez de con los suyos y que lo que abre a través del escritorio corre sin los de administrador. **Falta comprobar con el programa abierto** la carpeta de datos en Archivos de programa, la tarea de inicio con su copia y la apertura de paneles y carpetas desde su ventana. **No se ha probado** en un equipo con varias cuentas.

Si tienes uno de esos equipos o de esos juegos, tu informe es la contribución más útil. Mira [CONTRIBUTING.md](CONTRIBUTING.md).

## Detalles técnicos

- **Lenguaje**: C# sobre .NET Framework 4.8, sin dependencias. El registro, los servicios, WMI, el Programador de tareas y las pantallas se usan con las API de Windows; los drivers gráficos, con las interfaces oficiales de cada fabricante (NVAPI de NVIDIA y ADLX de AMD). TweakLedger no incluye código ni archivos de NVIDIA ni de AMD: usa las librerías que instala el propio driver.
- **Lecturas del equipo**: la salud de los discos sale del registro de salud NVMe o de los atributos SMART, pedidos a Windows sin acceso de lectura ni de escritura al disco; la temperatura de la gráfica, de los sensores que su driver publica a Windows; Resizable BAR, de los rangos de memoria que Windows asignó a la tarjeta; y el reparto de la memoria, de los nombres que la placa da a sus ranuras.
- **Permisos**: TweakLedger necesita los de administrador para cambiar Windows, y procura que ningún otro programa ni otra cuenta se sirva de ellos.
  - Sus datos y la copia que se abre con Windows están en `C:\Program Files\TweakLedger`, donde solo un administrador puede crear o cambiar algo.
  - La tarea que lo abre al iniciar Windows solo la da por suya si es de una cuenta de administrador, y no modifica ninguna: la suya, si ya abre su copia, la deja como está; cualquier otra con ese nombre, también la de una versión anterior, la quita y crea una nueva.
  - De un diario que estuvo en una carpeta donde escribían otros, como el de una versión anterior, solo acepta, cambio a cambio, lo que ese mismo ajuste pudo anotar.
  - Los archivos de ajustes de los juegos y tus carpetas temporales los abre, los cambia y los limpia con los permisos normales de tu cuenta.
  - La limpieza abre cada carpeta una sola vez y llega a lo de dentro a partir de ella, no por rutas que otro programa pueda cambiar mientras tanto. No sigue enlaces ni borra nada de fuera. La Papelera se vacía así, archivo por archivo, y no con la función de Windows.
  - Los paneles de Windows, las carpetas y los desinstaladores de los juegos se abren sin permisos de administrador, a través del escritorio.
  - Solo carga librerías y módulos de PowerShell de la carpeta de Windows, y los programas de Windows que usa reciben un entorno fijo en vez de las variables de tu cuenta, con una carpeta temporal en la que solo entran los administradores. Si no puede prepararla, no los abre. Dónde está Windows se lo pregunta a Windows, no a las variables de entorno con las que lo abren.
  - Mantiene abierto su propio archivo mientras corre, y solo se vuelve a abrir a sí mismo si Windows confirma que es el archivo del que arrancó.
  - Lo que no puede evitar: un programa que ya tiene permisos de administrador, o uno que corre con tu cuenta y prepara el terreno antes de que abras TweakLedger. Por ejemplo, cambiando `TweakLedger.exe`, los archivos que tiene al lado o la configuración de .NET de tu cuenta, o dejando algo en las carpetas de tu perfil, que los programas de Windows que abre TweakLedger siguen usando. Guardarlo en una carpeta solo para él lo hace más difícil, pero no imposible. Y si lo guardas donde escriben otras cuentas, como otro disco o una carpeta compartida, esas cuentas pueden hacer lo mismo: por eso conviene tenerlo dentro de tu carpeta de usuario.
- **Línea de comandos**:
  - `TweakLedger.exe --analyze informe.txt`: diagnóstico, lectura del equipo y estado de cada ajuste. Solo lectura.
  - `TweakLedger.exe --measure 30 medicion.txt`: mide 30 segundos sin abrir la ventana y lista los procesos que presentaron fotogramas.
  - `TweakLedger.exe --selftest resultado.txt`: pruebas internas. No cambia Windows. No se ejecuta mientras haya una ventana de TweakLedger abierta, aunque esté oculta junto al reloj.
  - `TweakLedger.exe --gpu-report informe.txt`: gráficas, drivers y lo que cada driver admite. Solo lectura.
  - `TweakLedger.exe --games-report juegos.txt`: juegos detectados, sus archivos de ajustes, el estado de cada perfil, la imagen de su tarjeta y cómo se desinstalaría cada uno. Solo lectura.
  - `TweakLedger.exe --screenshots carpeta`: una captura de cada pantalla, sin aplicar nada.
  - Con `--datos carpeta` al final, cualquiera de los anteriores usa esa carpeta en lugar de `C:\Program Files\TweakLedger\Datos` para el diario, los ajustes y el registro. Sirve para probar una compilación sin tocar los datos del equipo.
  - `TweakLedger.exe --tray`: arranca sin ventana, junto al reloj. Es lo que usa la tarea de Game Boost automático.
- **Código**: `src\Core` (acceso a Windows y diario), `src\Tweaks` (ajustes y detección), `src\UI` (interfaz).

## Privacidad

TweakLedger no recoge datos ni los envía a ningún sitio. No tiene telemetría, no busca actualizaciones y no abre ninguna conexión de red: todo lo que lee del equipo se queda en el equipo. Los informes de la línea de comandos son archivos de texto que solo salen de tu PC si tú los compartes; llevan nombres de tu hardware y rutas con tu usuario, así que repásalos antes de publicarlos.

Tres herramientas tocan la red porque tú lo pides, y quien actúa es Windows u otro programa, no TweakLedger: la reparación de archivos de Windows puede hacer que Windows descargue archivos de Windows Update, el cambio de servidor DNS decide a qué servidor preguntará Windows desde entonces, y desinstalar un juego abre su lanzador o su desinstalador.

*This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.*

## Contribuir

Lee [CONTRIBUTING.md](CONTRIBUTING.md). El historial de versiones está en [CHANGELOG.md](CHANGELOG.md).

## Licencia y aviso

Licencia [MIT](LICENSE). TweakLedger cambia la configuración de Windows: se ofrece tal cual, sin garantía. Crea el punto de restauración que propone y revisa lo que aplicas.
