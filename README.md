# TweakLedger

An open-source Windows optimizer for gaming, for Windows 10 and 11. It analyzes your PC, applies reversible tweaks with an automatic backup, adapts them to your hardware and driver version, and tells you honestly which ones help and which ones are a myth.

**The program itself is in Spanish**: its interface, its reports and its messages. This documentation is in English and gives on-screen names exactly as the program shows them, with their meaning in English alongside.

*Español: el programa está en español; solo esta documentación está en inglés.*

---

## What it does

- **Inicio** (Home): a diagnosis of your PC and what is worth doing by hand (BIOS, drivers, peripherals).
- **Game Boost**: while you play, it closes or limits the background apps you choose and puts everything back when you finish. It can turn itself on when a game opens and off when it closes.
- **Medir** (Measure): measures the game's real FPS (average and lows) and compares each measurement with the previous one, so you know from data whether a change helped.
- **Optimizar** (Optimize): tweaks for power, graphics, mouse and keyboard, network, the Windows interface and background activity, in three levels: Recomendados (Recommended), Opcionales (Optional) and Experimentales (Experimental). Nothing changes until you review and confirm.
- **Juegos** (Games): your library, with one card per installed game. Opening a game's card shows what the game has set right now, its competitive settings, its NVIDIA profile and what is worth setting in the game's own menu; from the card's menu (⋯) you can open the game's folder or uninstall it. It knows Fortnite, Valorant, Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege, Rust and Marvel Rivals.
- **Equipo** (Hardware): what your hardware can deliver and is not delivering (memory badly split between channels, memory profile turned off, Resizable BAR), with the BIOS guide for your brand, disk health and GPU temperature. It only reads: it changes nothing.
- **Limpieza** (Cleanup): temporary files, dumps, caches and disk maintenance.
- **Arranque** (Startup): programs and services that start with Windows. Services can also be stopped or started on the spot.
- **Apps**: removes preinstalled apps and lets you decide how much Office works in the background.
- **Herramientas** (Tools): DNS server, Windows file repair, network reset and shortcuts to the classic control panels.
- **Preferencias** (Preferences): Windows comfort settings (file extensions, dark theme, taskbar...).
- **Historial** (History): every change is saved and can be reverted with one click, one by one or all at once.

## Requirements

- Windows 10 (version 1903 or later) or Windows 11, 64-bit.
- .NET Framework 4.8, which already ships with those versions of Windows. There is nothing to install.
- Administrator rights.

## Download or build

- **Download**: get `TweakLedger.exe` from the Releases section, save it in a folder of its own inside your user folder, and open it from there. Preferably not Downloads: TweakLedger runs as administrator, and it is better to have no files from other programs next to it. Anywhere else, such as another drive or a shared folder, the other accounts on the PC could change it or leave files beside it.
- **Build**: run `build.bat`. It uses the C# compiler that ships with Windows and produces `bin\TweakLedger.exe`.

TweakLedger is not yet published with a digital signature, so Windows may warn before opening it or refuse to open it. What that means and what you can do is in [If Windows blocks it](#if-windows-blocks-it).

### If you are coming from FrameForge

TweakLedger is the new name of FrameForge, which was called that up to version 3.3.1. The first time you open it, it brings your data from `C:\ProgramData\FrameForge` into its own folder: what you had applied shows up in **Historial** and can be reverted from here.

- Close FrameForge first, also if it is sitting next to the clock (the notification area).
- From then on use only `TweakLedger.exe` and delete the old executable. The data is brought over only once: if you apply anything else with FrameForge, it stays in FrameForge's own Historial and TweakLedger warns you.
- If you had it set to open with Windows, TweakLedger replaces that task with its own.
- Only the changes TweakLedger knows how to make are brought over. If any are left out, it tells you how many, and the reason is recorded in the log: the **Registro técnico** (technical log) tab of **Historial**.
- The old folder is left as it was. Delete it once you have checked that your Historial is complete.

## How to use it

1. Open `TweakLedger.exe`. Windows will ask for administrator rights; they are required.
2. **Inicio**: read the state of your PC and what is worth doing by hand.
3. **Optimizar**: press **Aplicar recomendados** (apply the recommended ones), or turn on the switches one by one and press **Revisar y aplicar** (review and apply).
   - In the review you can create a **Windows restore point**; it comes ticked when there are many changes or one of them needs a restart.
   - Expand any row to read exactly what it does, its risk and its impact.
4. **Juegos**: click a game's cover to see its settings, turn on the ones you want and go through its menu guide. Close the game before applying.
5. **Equipo**: see whether the memory, the BIOS, the disks or the temperature call for anything. This page changes nothing: it tells you what to do and where.
6. **Limpieza**, **Arranque** and **Apps**: review the selection before confirming. Removing apps and cleaning cannot be undone.
7. **Restart** Windows.
8. Before each gaming session, turn on **Game Boost** and turn it off when you finish. Or tick **Activarlo solo al abrir un juego** (turn it on automatically when a game opens) on that page and let TweakLedger do it.

You can revert everything in **Historial**.

## If Windows blocks it

TweakLedger **is not yet published with a digital signature**. A signature is what lets Windows check who published a program and that nobody changed it along the way. Getting one costs money or means meeting the requirements of a signing service, and the project does not have one yet. It is not a licensing problem, nor a fault in your PC. Without a signature, Windows does not know whose program it is and can react in two ways:

- **"Windows protected your PC"** (SmartScreen, on Windows 10 and 11). It is a warning. If you downloaded TweakLedger from this project's Releases section, click **More info** and then **Run anyway**. If it reached you some other way, do not open it: download it from here or build it yourself.
- **"Smart App Control blocked an app that may be unsafe"** (Windows 11). It is a block, not a warning: it has no button to continue and, according to Microsoft, no exception can be made for a single program. While TweakLedger is unsigned there are only two ways out: wait for a signed version, or turn that protection off, which is your decision about your own PC. Turning it off leaves you without it against every program, not just TweakLedger, and we are not asking you to do it for this one. If you are considering it, first read [Microsoft's FAQ](https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003): it explains how it is turned off and whether your version of Windows lets you turn it back on afterwards, something that used to require reinstalling Windows.

To see whether a copy is signed and by whom, open its Properties and look for the **Digital Signatures** tab: if it is not there, the file is unsigned. Or ask PowerShell:

```powershell
Get-AuthenticodeSignature .\TweakLedger.exe | Format-List Status, SignerCertificate
```

An unsigned copy answers `NotSigned`.

Building it yourself avoids the SmartScreen warning, which only appears for files that come from the Internet. **It has not been verified** that it avoids the Smart App Control block: that control examines every program when it is opened, and a freshly built executable is unsigned too.

If you maintain a copy of the project and want to publish it signed, `build.bat` already knows how: [CONTRIBUTING.md](CONTRIBUTING.md) explains it under "Signing a release".

---

## Compatibility

TweakLedger detects the PC and only offers what applies. What does not apply is shown collapsed as "no disponible en este equipo" (not available on this PC), with the reason.

| | What changes |
|---|---|
| **Windows 10 and 11** | Each tweak says whether it depends on the version. News and interests belongs to Windows 10; Widgets, Copilot and some preferences belong to Windows 11. |
| **Laptops** | The power plan stops being recommended and warns that it uses battery. No advice is given about changing the RAM speed. Inicio adds laptop-specific advice. |
| **Intel and AMD processors** | The memory and BIOS advice is worded for the platform. Game Boost uses the core order that the processor itself declares, so it works with Intel's P and E cores. |
| **NVIDIA, AMD and Intel graphics** | Driver tweaks depend on the vendor and on the installed version (see the next section). |
| **Games** | The Juegos page only shows the games it finds installed, and whatever depends on the game itself (for example, on the DirectX version it uses) says why it is not available. The rest of TweakLedger works for any game. |
| **Motherboards and brand-name PCs** | The BIOS guide uses the menus of the detected brand: ASUS, MSI, Gigabyte, ASRock, Biostar, HP, Dell, Lenovo or Acer. If the PC does not say its brand, you choose it or the general steps are shown. |
| **Disks and sensors** | Disk health and GPU temperature are read through Windows, without vendor utilities. What a PC does not report is stated as such ("el driver no publica su temperatura": the driver does not report its temperature); nothing is made up. |

## Graphics: NVIDIA, AMD and Intel, depending on the driver

TweakLedger does not apply a fixed list of values. Before offering a driver tweak it checks that **your driver has it**, and the text of each tweak changes with the version when its effect depends on it. What your driver does not support is shown as "no disponible" (not available), with the reason.

### NVIDIA

It uses NVAPI, NVIDIA's official interface, on the global profile (the same one the NVIDIA Control Panel changes). For each setting it compares the driver version with the one that introduced it and, in addition, **asks the driver itself** whether it knows the setting and which values it accepts.

| Setting | Level | Since driver | How it adapts |
|---|---|---|---|
| Shader cache size of 16 GB | Recommended | 496.13 | NVIDIA raised the default cap from 4 GB to 8, 12 and, since the 590 series, 16 GB. With a recent driver it shows as "Ya estaba así" (it was already set that way); with an older one it is raised to 16 GB. It never lowers a larger cap or "Unlimited". |
| Low Latency Mode = On | Recommended | 436.02 | Keeps a single frame queued. Up to driver 551.23 it only acts in DirectX 9 and 11; since then, in DirectX 12 as well. If you already have it on "Ultra", that is respected. In games with Reflex, Reflex takes over. |
| Preferred refresh rate = Highest available | Optional | any | For old fullscreen games that ask for 60 Hz. |
| Texture filtering = High performance | Optional | any | Cosmetic: about 1% FPS, no effect on latency. |
| Power management mode = Prefer maximum performance | Experimental | any | Desktop only: it is not offered on laptops. |

What is deliberately not changed globally: vertical sync and the FPS cap (they depend on whether you use G-SYNC, and they clash with frame generation), G-SYNC, threaded optimization, the Vulkan/OpenGL present method, LOD bias, DLSS and Smooth Motion. Inicio explains what is worth checking by hand.

### AMD Radeon

It uses ADLX, the official library that AMD installs with the driver (Adrenalin 23.2.1 or later) and that AMD Software itself works with. TweakLedger does not write Radeon settings to the registry: the names and formats change between driver versions and AMD does not document them.

| Tweak | Level | What it does |
|---|---|---|
| Radeon Anti-Lag on | Optional | The processor does not get ahead of the GPU. When it is turned on, the driver turns Radeon Chill off; TweakLedger records both so it can go back. |
| No driver features that add latency | Optional | Turns off, only if they were on, Radeon Chill, Enhanced Sync, the driver's FPS limit and Fluid Motion Frames. It does not touch Radeon Boost, sharpening, upscaling or vertical sync. |

How a PC that could not be tested is protected:

- **A separate process.** The window never loads the driver's library. Every read and every change is done by a helper process that exits when it is done: if the library failed, that process would crash, not TweakLedger.
- **Only what the driver declares it supports.** It asks feature by feature (`IsSupported`). What your card or your driver does not have is not touched.
- **Every change is read back.** If the driver did not apply it, TweakLedger says so instead of taking it for granted.
- **It never** turns on Anti-Lag+, Chill, Boost, Enhanced Sync, upscaling or frame generation, and it never clears the shader cache.
- **The right GPU.** With an integrated Radeon and a different dedicated GPU, the integrated one is not touched.

> **Not tested on real hardware.** Development was done without a Radeon. The order of the ADLX functions was taken from the public headers of AMD's SDK and checked against a simulated driver inside the self-test, but nobody has yet confirmed the two tweaks on a real card. That is why they are optional and are not part of *Aplicar recomendados*. If you have a Radeon, see [CONTRIBUTING.md](CONTRIBUTING.md).

### Intel

There are no Intel driver tweaks. The Windows ones apply (per-game GPU preference, windowed games, HAGS, MPO), along with the advice in Inicio.

### Graphics report

`TweakLedger.exe --gpu-report report.txt` writes, without changing anything, the PC's graphics cards, their drivers and what each driver answers about the settings TweakLedger handles. It is what you should attach when reporting a problem with a specific card or driver.

---

## Games: one profile per game

The **Juegos** (Games) page is a grid with one card for each known game it finds installed: its cover art, its name and how many of its tweaks are active. Click the cover to open that game's view. Inside, everything about it is in three sections:

- **En el juego** (in the game): the tweaks to its file, a table with what the game has set right now against what is recommended, and its menu guide.
- **En el driver de NVIDIA** (in the NVIDIA driver): its profile, with the value of each setting and where it comes from.
- **En Windows** (in Windows): fullscreen optimizations and CPU priority.

As in Optimizar, nothing changes until you review and confirm. The search box in Optimizar also finds these tweaks and takes you to them.

| Game | Tweaks to its file | NVIDIA profile | Fullscreen checkbox | Menu guide |
|---|---|---|---|---|
| Fortnite | Yes: fullscreen, no VSync or motion blur | Yes | No: it only uses DirectX 12 | Yes |
| Counter-Strike 2 | Yes | Yes | Yes | Yes |
| Apex Legends | Yes | Yes | No: it only uses DirectX 12 | Yes |
| Overwatch | Yes | Yes | Yes | Yes |
| Rainbow Six Siege | Yes | Yes | No: it only uses DirectX 12 | Yes |
| Rust | Yes | Yes | Yes | Yes |
| Valorant | No: it keeps its settings in your Riot account and downloads them again when you sign in | Yes | Yes | Yes |
| Marvel Rivals | No: NetEase forbids modifying its graphics files and the game detects changes | Yes | No: it only uses DirectX 12 | Yes |

**Competitive settings.** The profiles for Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege and Rust change, in the game's settings file, the options that weigh most on FPS and latency (display mode, vertical sync, shadows, effects). They all follow the same rules:

- Only options that **the game's own menu offers** are touched, with values that menu accepts. No hidden commands.
- Only an option that **is already in the file** is changed. TweakLedger does not add lines: if a new version of the game renames an option, it does not find it and writes nothing.
- Everything else is kept as it is: encoding, comments, spaces and line breaks.
- You have to **close the game** before applying or reverting: when it exits, the game writes its file again.
- First a full copy of the file and the previous value of each option are saved. When you revert from Historial, each one goes back to what it was.
- If the file is marked read-only, it is not touched and TweakLedger says so.
- Matters of taste (field of view, antialiasing, textures) are not changed: they are in the guide.

> **Not tested on real installations.** These five profiles were written from each game's documentation and the format of its files, and the self-test runs through them with made-up files, but nobody has yet confirmed them with the game installed. TweakLedger says so on each one. After applying, check in the game's menu that everything ended up as you expect, and tell us: see [CONTRIBUTING.md](CONTRIBUTING.md).

**Per-game NVIDIA profile.** It writes three values to the profile the driver already ships for that game (the one under "Program Settings" in the NVIDIA Control Panel): power management mode at maximum performance, texture filtering at high performance and the highest refresh rate. They only act while the game is open; your global settings and the other programs do not change. It does not create or delete profiles, and reverting restores the value each one had. The game's view shows the profile as it is, whether you turn the tweak on or not: the value of each setting for that game and whether it comes from its profile, from your global settings or from the driver's default.

**Fullscreen optimizations.** Since Windows 10 1703, when a game asks for "fullscreen" Windows actually shows it as a borderless window that it optimizes, so that Alt+Tab, the volume control and notifications appear instantly. Many guides claim that this adds latency. What is known:

- Microsoft states that it performs as well as or better than exclusive fullscreen, and no published measurement proving otherwise has been found. Even so, some players notice stutter and turn it off; that is why the tweak is experimental.
- It only matters in **DirectX 10 or 11** games set to "Fullscreen". DirectX 12 has no exclusive fullscreen to go back to: in a game that only uses DirectX 12 the checkbox changes nothing, and TweakLedger does not offer it.
- The tweak ticks the "Disable fullscreen optimizations" checkbox on the game's program (Properties > Compatibility), for your user only, and unticks it on revert. Any other compatibility options that program had are kept. If you opened TweakLedger with the password of another administrator account it is not offered, because the checkbox would end up ticked on that other account.
- In exchange, Alt+Tab takes longer and the screen flickers when you leave the game. Measure with the Medir page before keeping it.

**High CPU priority.** It is still experimental and of unproven benefit; there is one per game.

**Menu guide.** What is worth setting by hand inside each game: low latency (Reflex or Anti-Lag 2), vertical sync, shadows and effects. It is always shown, also for the games whose file is not edited.

**Cover art.** It comes from files that are already on your disk: the cover Steam keeps in its cache, the game's splash image if it is vertical or, if there is neither, its program's icon. TweakLedger does not include images of any game and downloads nothing.

**Uninstalling a game.** In each card's menu (⋯, or right-click) there is **Desinstalar…** (uninstall). TweakLedger does not delete any game's files; it only opens, with your normal rights and not as administrator, what already exists for that:

- If the game is from Steam, Steam's uninstall window.
- If the game registered its own uninstaller in Windows (the one "Installed apps" opens), that one. Both the game's name and its folder have to match, so as not to open the whole launcher's uninstaller by mistake.
- If it is from Epic Games Launcher, which offers no per-game uninstaller, the steps and a button that opens the launcher.
- In any other case, the steps and a button that opens the Windows Apps settings.

TweakLedger asks for confirmation before opening it, because not every uninstaller asks again; from there on it is that program that deletes the game. Before that, TweakLedger offers to revert what it changed for that game, and it does not open the uninstaller while the game is open. When the game disappears from the disk, it removes its card.

`TweakLedger.exe --games-report games.txt` writes, without changing anything, the detected games, where their files are, the state of each profile, where the image on each card comes from and what would be opened to uninstall it.

## Automatic Game Boost

On the **Game Boost** page, tick **Activarlo solo al abrir un juego** (turn it on automatically when a game opens):

- TweakLedger stays next to the clock; closing the window only hides it. To quit it completely, right-click its icon and choose "Salir de TweakLedger" (quit TweakLedger).
- Every few seconds it looks at whether any of the games it knows is open (by its process name, wherever it is installed) or any you added with **Añadir un juego…** (add a game). To look, it does not open or touch any process.
- When a game opens it turns Game Boost on with whatever you have ticked. When the game closes, it turns it off and puts everything back.
- If you turn it off by hand with the game open, it does not insist until you close the game.
- In automatic mode it only closes the apps whose closing you already confirmed at some point when turning it on by hand. The rest of what you ticked is applied all the same.
- It does not open dialogs or take the focus away from the game.
- **Abrir TweakLedger al iniciar Windows** (open TweakLedger when Windows starts) is optional: it creates a Windows task that opens it without a window, next to the clock, half a minute after you sign in. It opens it as administrator and without asking you each time, so tick it only if you are going to use it. What it opens is a copy that TweakLedger keeps in `C:\Program Files\TweakLedger\Inicio`, where only an administrator can change it, and which it brings up to date when you open a newer version. It is recorded in Historial, and it is removed along with its copy from there or by unticking the box.

## Equipo: untapped hardware, disks and temperatures

The **Equipo** (Hardware) page only reads. It does not change the BIOS, the firmware or any setting: it explains what is leaving performance unused and where it is fixed.

| What it looks at | What it tells you |
|---|---|
| **Memory layout** | Whether all the modules are on one channel, or one channel has more memory than the other, and the exact change that fixes it ("intercambia el módulo de la ranura A2 con el de la B1": swap the module in slot A2 with the one in B1). If the motherboard does not say which channel each slot is on, or the memory is soldered, it gives no opinion. |
| **Memory profile** | Whether the memory is running below the speed it was sold for: the XMP, DOCP or EXPO profile is off. |
| **Resizable BAR** | Whether the GPU supports it and it is off, and what is needed to turn it on. On an Intel Arc it matters, because without it the card loses a lot of performance; on the others it is a suggestion. |
| **BIOS guide** | The key to get in and where the memory profile and Resizable BAR are in your brand's menus: ASUS, MSI, Gigabyte, ASRock, Biostar, HP, Dell, Lenovo or Acer. You can pick another one. The **Reiniciar y entrar en la BIOS** (restart and enter the BIOS) button asks for confirmation and does the same as pressing the key at power-on. |
| **Disks** | What each disk reports about its own health (NVMe log or SMART attributes): temperature, power-on hours, wear, spare blocks and bad sectors. "En riesgo" (at risk) is reserved for what the disk itself or Windows declares a failure; wear and reallocated sectors are "Atención" (attention). |
| **GPU temperature** | The current reading, the temperature at which the card starts to lower its performance and the maximum of your last gaming session. |

**Warnings.** While TweakLedger is open (also hidden next to the clock) and a game is running, it measures the GPU temperature every few seconds. If it reaches its limit, or gets within a step of it, and stays there, it warns once per session; when the game closes it saves the maximum. When it starts with Windows it checks the disks and only warns if one of them is doing badly. All of this also appears in Inicio, with a link to its explanation in Equipo.

Things worth knowing:

- The disks are queried without asking for read or write access, so the query cannot change anything on them. An external USB disk, or one behind a RAID controller, may not hand over its data.
- The temperature is the one the graphics driver reports to Windows, the same one Task Manager shows. Old drivers and many integrated GPUs do not report it.
- Each brand's menu names come from the manufacturer's documentation and change with the model and the BIOS version: take them as a guide.

---

## What each tweak does

The names are the ones you see in **Optimizar**, with their meaning in English. Each row expands to show the full explanation.

**Recomendados** (Recommended; the *Aplicar recomendados* button turns these on):

| Name on screen | What it does |
|---|---|
| Plan de energía para juegos | **Gaming power plan.** Based on High performance: processor minimum at 100%, no core parking, no USB suspend, PCIe without ASPM. It does not disable the CPU's idle states. On laptops it becomes optional. |
| Menos CPU reservada para segundo plano | **Less CPU reserved for background work.** MMCSS SystemResponsiveness = 10. |
| Relojes del sistema por defecto | **Default system clocks.** Removes `useplatformclock` and `useplatformtick`, only if some guide had set them. |
| Monitores a su frecuencia máxima | **Monitors at their maximum refresh rate.** Each monitor at its maximum Hz. |
| Modo de juego de Windows | **Windows Game Mode.** Windows prioritizes the game and pauses Windows Update while you play. |
| Xbox Game Bar sin grabación de fondo | **Xbox Game Bar without background recording.** No recording in the background; the Win+G overlay keeps working. |
| Juegos en ventana optimizados (Windows 11) | **Optimized windowed games.** Only on Windows 11 22H2 or later: DirectX 10 and 11 games in a window or borderless use the modern presentation mode. |
| Juegos en la gráfica dedicada | **Games on the dedicated GPU.** Only on PCs with an integrated and a dedicated GPU: the known games that are installed are set to "High performance". |
| NVIDIA: caché de sombreadores de 16 GB | **NVIDIA: 16 GB shader cache.** Depends on the driver (see the graphics section). |
| NVIDIA: modo de latencia baja | **NVIDIA: low latency mode.** A single frame queued. Depends on the driver. |
| Mouse sin aceleración | **Mouse without acceleration.** 1:1 pointer. |
| Sin avisos de teclas especiales | **No Sticky Keys prompts.** Avoids the Shift ×5 window in the middle of a match. |
| USB sin ahorro de energía | **USB without power saving.** Windows does not power down USB mice, keyboards or headsets. |
| Tarjeta de red sin ahorro de energía | **Network adapter without power saving.** PnPCapabilities, and EEE/Green Ethernet if the driver exposes it. |
| Red sin agrupar interrupciones | **Network without interrupt moderation.** Interrupt Moderation turned off. A gain of microseconds. |
| Windows Update sin compartir subida | **Windows Update without upload sharing.** It does not upload updates to other PCs. |
| Windows sin animaciones | **Windows without animations.** Windows, menus, lists and the taskbar without animation. |
| Menús sin retardo | **Menus without delay.** Submenus open without the 400 ms wait. |
| Barra de tareas sin extras | **Taskbar without extras.** Hides News and interests, Widgets, Meet Now and search highlights. |
| Sin anuncios ni apps instaladas solas | **No ads or self-installing apps.** No promoted apps, no Bing in Start, no activity history. |
| Telemetría de Windows al mínimo | **Windows telemetry at the minimum.** DiagTrack and the data-collection tasks that cause CPU and disk spikes. |
| Sin servicios de mapas ni modo demo | **No maps services or demo mode.** MapsBroker, RetailDemo and TrkWks. |
| Sin tareas programadas prescindibles | **No dispensable scheduled tasks.** Maps, WinSAT, power diagnostics and the automatic troubleshooter. |
| Fortnite en pantalla completa sin VSync | **Fortnite in fullscreen without VSync.** Edits GameUserSettings.ini with a backup copy. Only if Fortnite is installed. It is on the Juegos page. |

**Opcionales** (Optional; they depend on how you use the PC):

- *Sin sombras ni transparencias* (no shadows or transparency), *OneDrive desactivado* (OneDrive disabled), *Sin hibernación* (no hibernation), *Repetición de teclado más rápida* (faster keyboard repeat).
- *Tráfico de juego con marca prioritaria* (game traffic marked as priority: QoS DSCP 46), *Sin Inicio rápido de Windows* (no Windows Fast Startup).
- *Apps de la Store sin segundo plano* (Store apps without background activity), *Sin indexación de archivos* (no file indexing), *Sin cola de impresión* (no print spooler), *Sin compresión de memoria* (no memory compression).
- *Servicios poco usados en manual* (rarely used services set to manual), *Sin programas instalados por la BIOS* (no programs installed by the BIOS: WPBT), *Sin apps que se instalan al conectar dispositivos* (no apps that install themselves when you connect devices), *Ubicación desactivada* (location disabled), *Copilot y la IA de Windows desactivados* (Copilot and Windows AI disabled).
- Browsers: *Edge y Chrome sin segundo plano* (Edge and Chrome without background activity), *Edge sin funciones extra* (Edge without extra features), *Brave sin funciones extra* (Brave without extra features).
- Graphics: *NVIDIA: frecuencia preferida, la más alta* (preferred refresh rate: highest available), *NVIDIA: filtrado en alto rendimiento* (texture filtering at high performance), *AMD: Radeon Anti-Lag*, *AMD: sin funciones que añaden retraso* (no features that add latency).
- Games (on the Juegos page): the competitive settings for Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege and Rust, and the NVIDIA profile of each installed game.

**Experimentales** (Experimental; no proven benefit: turn on one at a time and measure):

- *Temporizador del sistema sin pausas* (system timer without pauses: `disabledynamictick`), *Turnos de CPU cortos y fijos* (short, fixed CPU time slices: Win32PrioritySeparation 0x2A), *Programación de GPU por hardware* (hardware-accelerated GPU scheduling, HAGS), *Sin superposiciones multiplano (MPO)* (no multiplane overlays).
- *Interrupciones MSI en la tarjeta gráfica* and *Interrupciones MSI en la tarjeta de red* (MSI interrupts on the graphics card and on the network adapter).
- Games (on the Juegos page): high CPU priority for each installed game (IFEO), and fullscreen optimizations disabled for each installed game that uses DirectX 10 or 11.
- *NVIDIA: máximo rendimiento siempre* (always maximum performance; desktop only).

---

## What can only be done by hand

Inicio shows this advice when it applies to your PC:

- **Memory profile**: if the RAM runs below its rated speed, turn on the XMP, DOCP or EXPO profile in the BIOS. It is the biggest free improvement on many desktops. With 4 modules or mixed kits it may not be stable: check with TestMem5 or OCCT. The steps are shown with the menus of your motherboard's brand.
- **Memory layout**: if all the modules are on one channel, or one channel has more memory than the other, Equipo says which module to move to another slot.
- **Resizable BAR**: if your GPU supports it and it is off, you turn it on in the BIOS.
- **Disks and temperature**: a disk that reports failures calls for a backup as soon as possible; a GPU that reaches its limit while gaming, for cleaning and better airflow.
- **Network driver**: if the adapter uses Windows' generic driver, install the manufacturer's.
- **Mouse and router**: 1000 Hz polling, a rear USB port, and SQM or anti-bufferbloat QoS on the router.
- **Inside the game**: low latency turned on (Reflex or Anti-Lag 2), VSync turned off inside the game, and fullscreen.
- **G-SYNC or FreeSync**: turn it on, with VSync on in the driver's panel and the FPS capped a few below the Hz.

---

## What TweakLedger deliberately does not do

All of this appears in "tweak" guides, but the documentation from Microsoft, NVIDIA, AMD and Riot, and the published measurements (valleyofdoom/PC-Tuning, djdallmann/GamingPCSetup), advise against it:

| Tweak | Why not |
|---|---|
| Disabling VBS, Memory integrity, Secure Boot or TPM | They are Windows protections and Vanguard can require them (error **VAN:RESTRICTION 5**). |
| Disabling Defender, UAC, the firewall or the Spectre/Meltdown mitigations | A security risk, for almost no gain. |
| `testsigning`, `nointegritychecks`, `debug` in BCD | They block Vanguard and Easy Anti-Cheat. |
| `useplatformclock true` or disabling HPET | Forcing HPET makes each read of the clock about 30 times slower. |
| NetworkThrottlingIndex = FFFFFFFF | Measured: it does not lower latency and it raises the network's DPC latency. |
| TcpAckFrequency / TCPNoDelay (Nagle) | Competitive games use UDP; Nagle only affects TCP. |
| MouseDataQueueSize / KeyboardDataQueueSize | It is a buffer size, not a delay. Low values can drop inputs. |
| "Timer resolution" services | Since Windows 10 2004 they only affect the program itself; each game requests its own resolution. |
| Disabling SysMain | It gives no FPS, and with a hard disk it makes load times worse. |
| Disabling the page file | Some games stutter or close. |
| Deleting Prefetch or the shader cache on every cleanup | It makes loading worse and causes stutter. |
| The "Ultimate Performance" plan | No measurable difference from High performance on a desktop. |
| Process Lasso or forced priorities in Valorant | There are reports of conflicts with Vanguard; that is why the IFEO priority is experimental. |
| Disabling fullscreen optimizations for all of Windows, with registry values | Microsoft documents each program's checkbox, not a global switch, and states that the optimizations perform as well or better. TweakLedger only offers that checkbox, game by game and as experimental, and not in the games that only use DirectX 12, where it changes nothing. |
| Regrouping svchost (SvcHostSplitThresholdInKB) | It saves very little memory and can interfere with the Xbox services. |
| Disabling "the 20 services" from the tutorials | On a current Windows they are already set to manual and stopped: disabling them frees nothing and breaks features without warning. |
| "RAM cleaners" that empty the memory of everything | With free memory they give nothing, and apps have to load their data again. |
| DistributeTimers, PowerThrottlingOff, LargeSystemCache | No documentation and no measurements. |
| Disabling IPv6 or Teredo | Microsoft advises against it, and the Xbox services use Teredo. |
| Removing Edge or all the Store apps | Windows reinstalls it, and it would break the Store games. |
| Disabling BitLocker | It lowers the disk's security in exchange for a gain that cannot be noticed in games. |
| Editing the settings files of Valorant or Marvel Rivals | Valorant keeps them in the Riot account and downloads them again; NetEase forbids modifying those of Marvel Rivals and the game detects it. |
| Hidden commands or values outside the menu in the games' files | Games limit them or penalize them. Only options the menu itself offers are changed. |
| Changing BIOS settings, voltages or fans | TweakLedger explains where each option is and reads sensors; it does not write to the firmware or control the hardware. |
| Downloading and running third-party tools | TweakLedger downloads nothing. |

---

## Backup and revert

- Before every change the **original value** is saved in `C:\Program Files\TweakLedger\Datos\backup.json`.
- In that folder a standard account cannot create, change or move anything, because what it holds is handed back to Windows with administrator rights. If TweakLedger nevertheless sees that other accounts can write to it, it does not trust it: it sets it aside under another name (`Datos-anterior-` and the date), starts a new one, brings over the changes it recognizes and tells you.
- It covers the registry, services, scheduled tasks, BCD, the power plan, graphics driver settings (the per-game NVIDIA profiles too), monitors, USB devices, DNS, files, each option in the games' settings files and the compatibility checkbox of their programs.
- In **Historial** you can revert one change or all of them. The keys TweakLedger created are deleted if they end up empty.
- If something does not start, use the restore point "TweakLedger - antes de aplicar ajustes" (before applying tweaks), in Settings → Recovery.
- Detailed log: `C:\Program Files\TweakLedger\Datos\logs\`.

**Cannot be undone from TweakLedger**: cleaning, removing apps, resetting the network, uninstalling Office and uninstalling a game (the game's own uninstaller does that). They always ask for confirmation.

## How to remove TweakLedger

TweakLedger has no installer: it is a single file. To leave the PC as it was before you used it:

1. If Game Boost is active, turn it off. If you use the automatic mode, untick **Activarlo solo al abrir un juego**.
2. In **Historial**, press **Revertir todo** (revert everything). It returns each tweak to its original value and removes the "Abrir TweakLedger al iniciar Windows" task along with its copy, if you created it. What cannot be undone is listed in [Backup and revert](#backup-and-revert).
3. Close TweakLedger. If its icon is still next to the clock, right-click it and choose "Salir de TweakLedger".
4. Delete `TweakLedger.exe`.
5. Delete the folder `C:\Program Files\TweakLedger`, which holds the backup, your preferences, the log and the copy that opens with Windows, if you created it. Without the backup nothing can be reverted any more: that is why this comes after "Revertir todo". Windows will ask you for administrator permission.
6. If you used an earlier version, also delete the folder where it kept its data: `C:\ProgramData\TweakLedger` (3.4.0) or `C:\ProgramData\FrameForge` (up to 3.3.1).

It leaves nothing else behind: no services, no registry keys of its own, no files in other folders. The restore points it created stay in Windows until Windows removes them.

## Measuring the result

Do not trust the feeling. Measure before and after with the **Medir** (Measure) page: press Medir, switch to the game and play the same scene each time. It saves the average and the 1% and 0.1% lows, and tells you the difference from your baseline measurement. It uses the same method as PresentMon (the time between presents) and works with DirectX 9 to 12 games; pure Vulkan or OpenGL games cannot be measured yet.

If you prefer external tools:

- **CapFrameX** or **PresentMon**: average FPS, 1% low and 0.1% low.
- Your graphics card's latency overlay.
- Always use the same scene: a replay, a practice map or a benchmark.

---

## Test status

TweakLedger was developed on a desktop PC with Windows 10 22H2 and an NVIDIA graphics card. Every read, the self-test and the screenshots of every screen were checked there. The following was written from documentation and **has not been tested on real hardware**:

- The two AMD Radeon tweaks. The self-test runs through them completely against a simulated driver, but that is no substitute for a real card.
- The tweaks and preferences exclusive to Windows 11.
- The behavior on laptops and with Intel processors that have P and E cores.
- The NVIDIA tweaks with drivers other than 617.
- The Medir page from start to finish, with a game running. The calculation was checked with known series, the event reader with a real Windows trace, and the events it listens to against the system manifest. The live capture has only been done by the self-test: run as administrator with a DirectX game open, it measured for 3 seconds and recognized the game among the processes presenting frames. Its figures still have to be compared with another tool's, and a DirectX 9 game still has to be measured.

Of what version 3.2 added, this is what was checked and what is still to be checked:

- **Game profiles.** The self-test edits and reverts made-up files in each game's format, and detects games in a made-up library. The competitive settings for Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege and Rust **have not been applied to a real installation** of those games. The per-game NVIDIA profile was read from a real driver, but it has not been written or reverted on one.
- **Automatic Game Boost.** The decision of when to turn on and when to turn off is tested with a simulated clock. **The real cycle has not been tested**: opening and closing a game with TweakLedger next to the clock, the task that opens it when Windows starts, and starting without a window.
- **Equipo.** The rules (memory layout, Resizable BAR, disk verdict, temperature) are tested with made-up data, and the reads were checked on the development PC, with an NVMe SSD, a SATA hard disk and an NVIDIA graphics card. **Still to be confirmed on real hardware**: the wear of SATA SSDs, the temperature of AMD and Intel GPUs, laptops, and motherboards that name their memory slots differently.
- **BIOS guides.** They were written from each manufacturer's documentation; **nobody has followed them** yet on a PC of each brand. The "Reiniciar y entrar en la BIOS" button was not pressed during development.
- **Warnings.** The temperature ones while gaming and the disk ones when starting with Windows **have not been seen in a real situation**: only their rules have been tested. What was seen, on a real PC with Fortnite, is that it recognizes the session and saves the GPU's maximum temperature.

Of what version 3.3 added:

- **Cards and each game's view.** They were checked with screenshots on the development PC, which only had games from Epic Games Launcher and from Riot; the screenshot mode clicks the cards through the same path as the mouse. **They still have to be seen with games from Steam, Battle.net, Ubisoft Connect or EA app installed.**
- **Uninstalling.** What is opened for each game is decided by rules that the self-test runs through with made-up programs. **Nobody pressed "Abrir desinstalador" (open uninstaller) during development**: no game has been uninstalled with TweakLedger, and these have not been checked on a real PC: the address that opens Steam's uninstall window, the one that opens the Epic Games Launcher library, and starting the uninstaller without administrator rights from TweakLedger's window.
- **Fullscreen optimizations.** Ticking and unticking the checkbox is tested against a registry key of its own; the real key has only been read. **Its effect has not been measured in any game**, and it has not been verified whether a game inherits the checkbox its launcher has ticked.
- **Cover art.** The three ways Steam has stored its covers are tested with made-up files, and a real Steam cache was read on the development PC. The other launchers do not keep the cover in a stable place: their games show the splash image, if they have one, or their program's icon.

Of what version 3.3.1 added:

- **Digital signature.** The signing step in `build.bat` was tested with a simulated signer (which commands it receives and what happens when signing or its verification fails), with the real `signtool` asked for a certificate that does not exist, and the timestamp server it uses by default answered a test request. **No version has yet been signed with a certificate from a certificate authority**: it has not been verified that a signed copy gets past Smart App Control, nor how long SmartScreen takes to stop warning. Nor has TweakLedger been opened on a PC with that control turned on: what [If Windows blocks it](#if-windows-blocks-it) says comes from Microsoft's documentation and from the block reported by a user with Windows 11.

Of what version 3.4 added:

- **The rename.** Moving the data is tested with made-up folders and journals: a copy cut off halfway, a journal in use, damaged or changed by both programs. And on a copy of the real data from a PC that used FrameForge 3.3.1, the journal arrived identical and its tweaks were read as applied. **It has not been tested** on a PC with the startup task or the QoS policies that FrameForge created.
- **Protection of the data and of the administrator rights.** The self-test tries to get around each protection in folders of its own: links of several kinds, changed permissions, journals carrying someone else's instructions, a folder that changes while it is being cleaned, paths longer than 260 characters and names ending in a dot or a space, a made-up Recycle Bin, a damaged copy of the program, an identical one that is not the one that is open, and repeated environment variables. Separately, it was tested with a program that swaps subfolders for links while cleaning is in progress, without anything outside being deleted, and with about 94,000 journal entries altered field by field. All of that was run with an account's normal rights. The self-test was also run as administrator: that is how it really checks that the account's normal rights cannot write to an administrators-only folder, that the program can work with those rights instead of its own, and that what it opens through the desktop runs without administrator rights. **Still to be checked with the program open**: the data folder in Program Files, the startup task with its copy, and opening panels and folders from its window. **It has not been tested** on a PC with several accounts.

If you have one of those PCs or one of those games, your report is the most useful contribution. See [CONTRIBUTING.md](CONTRIBUTING.md).

## Technical details

- **Language**: C# on .NET Framework 4.8, with no dependencies. The registry, services, WMI, Task Scheduler and displays are used through the Windows APIs; the graphics drivers, through each vendor's official interfaces (NVIDIA's NVAPI and AMD's ADLX). TweakLedger does not include code or files from NVIDIA or AMD: it uses the libraries that the driver itself installs.
- **Hardware reads**: disk health comes from the NVMe health log or the SMART attributes, requested from Windows without read or write access to the disk; the GPU temperature, from the sensors its driver reports to Windows; Resizable BAR, from the memory ranges Windows assigned to the card; and the memory layout, from the names the motherboard gives its slots.
- **Rights**: TweakLedger needs administrator rights to change Windows, and it tries to make sure that no other program and no other account makes use of them.
  - Its data and the copy that opens with Windows are in `C:\Program Files\TweakLedger`, where only an administrator can create or change anything.
  - It only treats the task that opens it when Windows starts as its own if it belongs to an administrator account, and it does not modify any: its own, if it already opens its copy, is left as it is; any other with that name, including one from an earlier version, is removed and a new one is created.
  - From a journal that was in a folder where others could write, such as an earlier version's, it only accepts, change by change, what that same tweak could have recorded.
  - It opens, changes and cleans the games' settings files and your temporary folders with your account's normal rights.
  - Cleaning opens each folder only once and reaches what is inside starting from it, not through paths another program could change in the meantime. It does not follow links or delete anything outside. The Recycle Bin is emptied the same way, file by file, and not with the Windows function.
  - Windows panels, folders and the games' uninstallers are opened without administrator rights, through the desktop.
  - It only loads libraries and PowerShell modules from the Windows folder, and the Windows programs it uses receive a fixed environment instead of your account's variables, with a temporary folder that only administrators can get into. If it cannot prepare that folder, it does not open them. Where Windows is, it asks Windows, not the environment variables it was started with.
  - It keeps its own file open while it runs, and it only opens itself again if Windows confirms that it is the file it started from.
  - What it cannot prevent: a program that already has administrator rights, or one that runs under your account and prepares the ground before you open TweakLedger. For example, by changing `TweakLedger.exe`, the files next to it or your account's .NET configuration, or by leaving something in your profile folders, which the Windows programs TweakLedger opens keep using. Keeping it in a folder of its own makes that harder, but not impossible. And if you keep it where other accounts can write, such as another drive or a shared folder, those accounts can do the same: that is why it is best kept inside your user folder.
- **Command line**:
  - `TweakLedger.exe --analyze report.txt`: diagnosis, hardware reads and the state of each tweak. Read-only.
  - `TweakLedger.exe --measure 30 measurement.txt`: measures for 30 seconds without opening the window and lists the processes that presented frames.
  - `TweakLedger.exe --selftest result.txt`: internal tests. It does not change Windows. It does not run while a TweakLedger window is open, even if it is hidden next to the clock.
  - `TweakLedger.exe --gpu-report report.txt`: graphics cards, drivers and what each driver supports. Read-only.
  - `TweakLedger.exe --games-report games.txt`: detected games, their settings files, the state of each profile, the image on their card and how each one would be uninstalled. Read-only.
  - `TweakLedger.exe --screenshots folder`: a screenshot of every screen, without applying anything.
  - With `--datos folder` at the end, any of the above uses that folder instead of `C:\Program Files\TweakLedger\Datos` for the journal, the settings and the log. It is for testing a build without touching the PC's data.
  - `TweakLedger.exe --tray`: starts without a window, next to the clock. It is what the automatic Game Boost task uses.
- **Code**: `src\Core` (Windows access and journal), `src\Tweaks` (tweaks and detection), `src\UI` (interface).

## Privacy

TweakLedger does not collect data or send it anywhere. It has no telemetry, does not check for updates and opens no network connection: everything it reads from the PC stays on the PC. The command-line reports are text files that only leave your PC if you share them; they contain the names of your hardware and paths with your user name, so go over them before publishing them.

Three tools touch the network because you ask for it, and the one acting is Windows or another program, not TweakLedger: the Windows file repair may make Windows download files from Windows Update, changing the DNS server decides which server Windows will ask from then on, and uninstalling a game opens its launcher or its uninstaller.

*This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.*

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md). The version history is in [CHANGELOG.md](CHANGELOG.md).

## License and disclaimer

[MIT](LICENSE) license. TweakLedger changes Windows settings: it is provided as is, without warranty. Create the restore point it offers and review what you apply.
