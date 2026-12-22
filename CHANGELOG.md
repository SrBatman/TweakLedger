# Historial de versiones

## 3.4.1

Versión de seguridad. Protege lo que TweakLedger hace con permisos de administrador frente a otras cuentas y otros programas del mismo equipo. Si compilaste la 3.4.0, cámbiala por esta.

- **Tus datos, donde solo los cambia un administrador.** Lo que hay que devolver a Windows al revertir se guarda ahora en `C:\Program Files\TweakLedger\Datos`: ahí una cuenta normal no puede crear, cambiar ni mover nada. Si aun así TweakLedger encuentra esa carpeta abierta a otras cuentas, la deja a un lado con otro nombre, empieza una nueva, trae los cambios que reconoce y te lo dice.
- **Si compilaste la 3.4.0**, sus datos estaban en `C:\ProgramData\TweakLedger`. El primer arranque trae de ahí lo que reconoce y te avisa. Esa carpeta no se modifica: puedes borrarla cuando veas que tu Historial está completo.
- **De un Historial anterior solo se trae lo que TweakLedger pudo anotar**, también del de FrameForge: cada cambio ha de ser de un ajuste que lo hace, en ese sitio y con un dato que ese ajuste pudo encontrar allí. Si alguno no se trae, dice cuántos y por qué. Los datos de FrameForge se traen una sola vez: lo que apliques después con él se queda en su Historial, y TweakLedger avisa.
- **Abrir TweakLedger al iniciar Windows** usa una copia guardada en `C:\Program Files\TweakLedger\Inicio`, en vez del archivo que descargaste. Se pone al día al abrir una versión más nueva y se borra al desmarcar la casilla. Si la tarea la creó una versión anterior, la sustituye él solo, aunque no se haya podido traer su Historial. Solo da por suya la tarea de una cuenta de administrador, y no modifica ninguna: la suya, si ya abre esa copia, la deja como está; cualquier otra con ese nombre la quita y crea una nueva. Si al arrancar no consigue ponerla al día, lo dice.
- **Limpieza**: tus carpetas temporales se limpian con los permisos normales de tu cuenta. Cada carpeta se abre una sola vez y se llega a lo de dentro a partir de ella, no por rutas que otro programa pueda cambiar mientras tanto: la limpieza no sigue enlaces ni borra nada de fuera. Lo que en ellas solo puede abrir un administrador ya no se borra. La Papelera se vacía con las mismas comprobaciones, archivo por archivo. Llega también a lo que tiene una ruta de más de 260 caracteres o un nombre acabado en punto o en espacio.
- **Los paneles de Windows y las carpetas se abren sin permisos de administrador**, igual que si los abrieras desde el escritorio.
- **Los programas de Windows que usa TweakLedger** (PowerShell, netsh, DISM y otros) ya no reciben las variables de entorno de tu cuenta, sino unas fijas, y trabajan con una carpeta temporal que está dentro de la de datos. Si no puede prepararla, no los abre. Y para saber dónde está Windows, TweakLedger no se guía por las variables con las que lo abren: se lo pregunta a Windows, y si una le llega repetida se queda con una sola.
- Los archivos de ajustes de los juegos se leen y se cambian con los permisos normales de tu cuenta.
- TweakLedger solo carga librerías y módulos de PowerShell de la carpeta de Windows. Su archivo no se puede cambiar ni renombrar mientras está abierto, y solo se vuelve a abrir a sí mismo si Windows confirma que es el archivo del que arrancó.
- Si ya hay otra versión de TweakLedger abierta, quizá junto al reloj, lo dice y pide cerrarla en vez de mostrar la otra ventana.
- El README explica con qué permisos trabaja, qué no puede evitar y qué hay que borrar para quitarlo del equipo.
- La autoprueba suma 169 comprobaciones: intenta saltarse cada protección en carpetas propias.

## 3.4.0

- **El programa pasa a llamarse TweakLedger.** Hasta la versión 3.3.1 se llamaba FrameForge, un nombre que ya usaban otros programas. No cambia ningún ajuste ni lo que hace. En este historial, las versiones anteriores aparecen ya con el nombre nuevo.
- **Tus datos vienen contigo**: si el equipo tiene los de una versión anterior (`C:\ProgramData\FrameForge`), el primer arranque copia a la carpeta nueva el diario, las copias de archivos, los ajustes y el registro. Todo lo que estaba aplicado se puede revertir desde aquí. La carpeta antigua no se modifica.
  - Si la copia se corta a medias, el siguiente arranque la repite entera. Si no puede copiar el diario, TweakLedger no se abre con uno vacío: dice por qué.
  - Si después se vuelve a usar la versión anterior, sus cambios también se traen. Cuando los dos diarios ya son distintos, avisa en vez de mezclarlos.
- **No se abre a la vez que la versión anterior**, para que no haya dos programas llevando diarios distintos.
- Reconoce lo que la versión anterior creó en Windows con su nombre: las directivas QoS cuentan como aplicadas, y la tarea que abre el programa con Windows se sustituye al volver a marcar su casilla.
- `--datos`: los informes, las capturas y la autoprueba pueden usar otra carpeta en lugar de `C:\ProgramData`, para probar una compilación sin tocar los datos del equipo.
- La autoprueba suma 13 comprobaciones del traslado, con carpetas y diarios inventados.

## 3.3.1

- **El ejecutable declara quién es**: su nombre, su descripción, su versión y su licencia aparecen en Propiedades > Detalles y en el Administrador de tareas. Antes salía sin nombre y con la versión 0.0.0.0. Los servicios de firma de código lo exigen para saber qué firman.
- **Firma digital, preparada**: `build.bat` firma `bin\TweakLedger.exe` cuando se le da la huella de un certificado de firma de código (variable `TWEAKLEDGER_SIGN_SHA1`): usa SHA-256, pide un sello de tiempo y comprueba la firma antes de darla por buena. Si se le pide firmar y no puede, termina con error. Sin esa variable compila igual que antes y avisa de que el ejecutable va sin firma. **Esta versión sigue sin firma**: hace falta un certificado emitido por una autoridad certificadora, que el proyecto todavía no tiene.
- **Documentación**: el README explica por qué Windows puede avisar antes de abrir TweakLedger o bloquearlo (SmartScreen y el Control inteligente de aplicaciones de Windows 11) y qué se puede hacer, cómo quitar TweakLedger del equipo y qué hace con tus datos (nada sale del equipo); CONTRIBUTING explica cómo publicar y cómo firmar una versión.
- **Publicación automática**: al subir la etiqueta de una versión, GitHub compila el ejecutable y lo publica en Releases junto a las novedades de esa versión, para que cualquiera pueda comprobar de qué código salió.
- La autoprueba suma una comprobación: que el ejecutable declara el mismo nombre y la misma versión que enseña la ventana.

## 3.3.0

- **Juegos, como una biblioteca**: la página pasa de una lista de bloques a una cuadrícula con una tarjeta por juego instalado: carátula, nombre y cuántos ajustes tiene activos. Al pulsar la carátula se abre la vista de ese juego, en tres apartados:
  - *En el juego*: sus ajustes y una tabla con lo que el juego tiene ahora mismo en su archivo frente a lo recomendado.
  - *En el driver de NVIDIA*: el perfil del juego, con el valor de cada ajuste y de dónde sale (de su perfil o de la configuración global).
  - *En Windows*: las optimizaciones de pantalla completa y la prioridad de CPU.
- **Carátulas sin descargar nada**: salen de archivos que ya están en el disco (la carátula que Steam guarda en su caché, la ilustración de arranque del juego o el icono de su programa). TweakLedger no incluye imágenes de ningún juego.
- **Menú de cada juego (⋯ o clic derecho)**: ver sus ajustes, abrir su carpeta y **Desinstalar…**. TweakLedger no borra archivos de ningún juego: tras pedir confirmación abre, con los permisos normales del usuario, el desinstalador que el juego registró en Windows o la ventana de desinstalar de Steam, que es quien lo borra. Para los juegos de Epic Games Launcher, que no ofrece un desinstalador por juego, explica los pasos y abre el lanzador. Antes propone revertir lo que TweakLedger cambió para ese juego.
- **Optimizaciones de pantalla completa, por juego** (experimental): marca en el programa del juego la casilla «Deshabilitar optimizaciones de pantalla completa» de Windows y la desmarca al revertir, sin tocar las demás opciones de compatibilidad de ese programa. Se ofrece en los juegos que usan DirectX 10 u 11; en los que solo usan DirectX 12 (Fortnite, Apex Legends, Rainbow Six Siege y Marvel Rivals) aparece como no disponible, con el motivo. Su beneficio no está demostrado, y TweakLedger lo dice.
- **Buscar en Optimizar** encuentra también los ajustes de los juegos instalados y lleva a su sitio en Juegos.
- La autoprueba suma 59 comprobaciones: la casilla de compatibilidad contra una clave propia, el plan de desinstalación con programas inventados (no abre ni desinstala nada) y la elección de la carátula. El modo de capturas pulsa las tarjetas por el mismo camino que el ratón y avisa si alguna deja de responder.
- **Corrección en la documentación**: el README decía que Riot no admite la casilla de pantalla completa con Vanguard. No es así: la página de Riot sobre el modo de compatibilidad trata de otra opción de esa misma pestaña, y su guía de problemas con Alt+Tab indica marcar esa casilla en `VALORANT.exe`.

## 3.2.0

- **Página Juegos**: un perfil por juego. A Fortnite y Valorant se suman Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege, Rust y Marvel Rivals. Cada juego instalado muestra sus ajustes y una guía de lo que conviene poner a mano en su menú.
  - *Ajustes competitivos* (Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege y Rust): cambia en el archivo de ajustes del juego las opciones que más pesan en FPS y latencia. Solo toca opciones que el menú del propio juego ofrece y que ya están en el archivo, con el juego cerrado, y guarda antes una copia del archivo y el valor anterior de cada opción. Todavía sin probar en instalaciones reales de esos juegos.
  - *Perfil de NVIDIA por juego*: modo de energía, filtrado de texturas y frecuencia preferida en el perfil que el driver ya trae para ese juego. Solo actúan con el juego abierto; la configuración global no cambia.
  - Valorant y Marvel Rivals no tienen ajustes de archivo, a propósito: Valorant guarda los suyos en la cuenta de Riot y NetEase prohíbe modificar los de Marvel Rivals.
- **Game Boost automático**: se activa al abrir un juego y se desactiva al cerrarlo. Mientras está en uso, TweakLedger se queda junto al reloj y, si lo marcas, se abre solo al iniciar Windows. Puedes añadir otros juegos eligiendo su ejecutable.
- **Página Equipo** (solo lectura): memoria mal repartida entre canales, con el cambio de módulos que lo arregla; perfil de memoria apagado; Resizable BAR; guía de BIOS según la marca de la placa o del equipo, con un atajo para reiniciar y entrar en la BIOS; salud de cada disco y temperatura de la gráfica.
- **Avisos de hardware**: Inicio enlaza cada aviso con su explicación en Equipo. Si la gráfica llega a su límite de temperatura mientras juegas, TweakLedger lo avisa y guarda la máxima de la sesión. Cuando arranca con Windows revisa los discos y solo avisa si alguno va mal.
- `--games-report`: informe de solo lectura de los juegos detectados, sus archivos de ajustes y el estado de cada perfil.
- La autoprueba añade la detección de juegos con una biblioteca inventada, el modo automático con un reloj simulado y las reglas de Equipo con datos inventados.
- Inicio: al desplegar un consejo ya no se repite la frase que se lee en la fila.
- Cuando el ajuste de un juego no se puede aplicar o revertir, la fila dice el motivo: archivo de ajustes marcado como solo lectura, juego abierto, archivo no encontrado o driver sin perfil para el juego. Antes, cualquier fallo del ajuste de Fortnite se contaba como «Fortnite estaba abierto».
- Fortnite: si `GameUserSettings.ini` está marcado como solo lectura, el ajuste lo dice sin anotar nada en el diario. Antes dejaba una entrada en Historial que no se podía revertir mientras el archivo siguiera así.

## 3.1.0

- **Página Medir**: mide los FPS reales del juego durante 30, 60 o 120 segundos (media, mínimos del 1% y del 0,1%, fotograma más lento) escuchando en Windows cada presentación, como PresentMon. Guarda cada medición, permite marcar una como referencia y muestra la diferencia. No toca el juego. Funciona con DirectX 9 a 12.
- `--measure`: la misma medición desde la línea de comandos.

## 3.0.1

- **Arranque > Servicios**: cada servicio se puede detener o iniciar en el momento («Detener ahora» / «Iniciar ahora» al desplegar la fila). Antes solo se podía cambiar entre automático y manual, y un servicio en ejecución seguía en marcha hasta reiniciar. Al pasar a manual uno que está en ejecución, el aviso ofrece detenerlo.
- Ir a un ajuste que el equipo no admite abre el grupo de "no disponibles" para mostrar el motivo.

## 3.0.0

Primera versión pensada para cualquier equipo y publicada como código abierto.

- **Detección de hardware general**: versión y edición de Windows, portátil o sobremesa, procesador Intel o AMD, todas las tarjetas gráficas con su fabricante y su driver, y tipo de discos.
- **El análisis ya no supone un equipo concreto**: los consejos de memoria, BIOS, red y gráficos se redactan según lo detectado. Añade avisos para portátiles, equipos con gráfica integrada y dedicada, drivers gráficos antiguos y lo que conviene revisar a mano en el panel de NVIDIA o en AMD Software.
- **NVIDIA según el driver**: cada ajuste se ofrece solo si el driver instalado lo tiene (se compara la versión y se pregunta al propio driver). La caché de sombreadores se adapta al valor por defecto de cada serie de drivers; nuevo ajuste de modo de latencia baja, que explica si tu driver lo aplica en DirectX 12; nuevo ajuste de frecuencia de actualización preferida. El filtrado de texturas pasa a opcional y el modo de energía no se ofrece en portátiles.
- **AMD Radeon** (sin probar en hardware real): Radeon Anti-Lag y "sin funciones que añaden retraso" (Chill, Enhanced Sync, límite de FPS y Fluid Motion Frames), mediante la librería oficial ADLX en un proceso aparte, con comprobación de cada cambio y reversión desde Historial. Son opcionales.
- **Windows 11**: optimizaciones para juegos en ventana (22H2 o posterior), MPO adaptado a 24H2, la directiva de apps en segundo plano que Windows 11 necesita y el catálogo de apps que trae Windows 11.
- **Portátiles y equipos con dos gráficas**: los juegos instalados se marcan para usar la gráfica dedicada; el plan de energía deja de ser recomendado; la hibernación y los ajustes de ahorro avisan del coste en batería; la ventana cabe en pantallas pequeñas o con mucha escala.
- **Ajustes según el equipo**: los de Fortnite y Valorant solo aparecen si el juego está instalado; cada ajuste indica por qué no está disponible cuando depende de la versión de Windows, del fabricante o del driver.
- `--gpu-report`: informe de solo lectura de las gráficas, sus drivers y lo que cada driver admite.
- Licencia MIT, guía de contribución, plantillas de informes, compilación automática y este historial.

## 2.2.1

- Revertir un ajuste ya no borra valores de otro que comparte la misma clave del registro.
- "Reabrir con permisos" espera a que la ventana anterior termine de cerrarse.
- Inicio solo avisa de ajustes que estuvieron activos del todo y dejaron de estarlo.
- Un cambio de DNS o de preferencia que falla a medias se deshace solo.
- La reparación de Windows se puede detener.

## 2.2.0

- Página **Preferencias**: interruptores de comodidad de Windows (extensiones de archivo, tema oscuro, barra de tareas, Bloq Num...), con el valor original guardado en Historial.

## 2.1.0

- Ajustes nuevos: servicios poco usados en manual, bloqueo de programas instalados por la BIOS (WPBT), sin apps que se instalan al conectar dispositivos, ubicación, Copilot y la IA de Windows, Edge y Brave sin funciones extra, y MPO.
- Página **Herramientas**: servidor DNS, comprobación de archivos de Windows (DISM + SFC), restablecer la red y accesos a los paneles clásicos.
- Inicio avisa de cualquier ajuste que Windows desactive y lo vuelve a aplicar con un clic.

## 2.0.x

- Interfaz rediseñada con controles propios, cambios pendientes que se revisan antes de aplicar y diálogos propios.
- Página **Apps**: quitar apps preinstaladas y tres niveles para Office.
- Game Boost por aplicación (cerrar, limitar o ignorar), con opción de reservar los núcleos más rápidos para el juego.
- Animaciones y efectos visuales de Windows.
- Ventana única y correcciones de una revisión de código.

## 1.0.0

- Catálogo inicial de ajustes reversibles, limpieza, programas de inicio, Game Boost, análisis del equipo y diario de respaldo.
