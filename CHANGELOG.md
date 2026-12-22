# Changelog

## 3.5.0

- **TweakLedger in six languages**: English, Spanish, French, German, Simplified Chinese and Japanese. It opens in the language of Windows (in English if it is another one), and it is changed with the globe at the bottom of the sidebar or in **Preferences**, on the spot and without closing anything. Until now it was only in Spanish.
  - Everything is in the chosen language: the window, the notices, the menu next to the clock and the reports. The technical log and the self-test are always in Spanish, so that they can be compared between PCs.
  - The language changes nothing else: what you applied in one can be reverted in another, and the data of earlier versions is still valid.
  - No native speaker has reviewed the translations yet. Each one is a text file in `src\Lang`: CONTRIBUTING explains how to correct them and how to add a language.
- Texts that did not fit are no longer cut: notices, results and the rows that cannot be opened take two lines, and the Game Boost options go one below the other in a narrow window.
- `--lang`: the reports and the screenshots can be asked for in a language other than the chosen one (`--lang en`).
- The self-test gains 25 checks: how the texts are put together, and that no language lacks any or loses a figure.

## 3.4.1

Security release. It protects what TweakLedger does with administrator rights from other accounts and other programs on the same PC. If you built 3.4.0, replace it with this one.

- **Your data, where only an administrator can change it.** What has to be handed back to Windows on revert is now stored in `C:\Program Files\TweakLedger\Datos`: there a standard account cannot create, change or move anything. If TweakLedger still finds that folder open to other accounts, it sets it aside under another name, starts a new one, brings over the changes it recognizes and tells you.
- **If you built 3.4.0**, its data was in `C:\ProgramData\TweakLedger`. The first start brings over what it recognizes from there and lets you know. That folder is not modified: you can delete it once you see that your Historial (History) is complete.
- **From an earlier Historial, only what TweakLedger could have recorded is brought over**, FrameForge's included: each change has to belong to a tweak that makes it, in that place and with a value that tweak could have found there. If any are left out, it says how many and why. FrameForge's data is brought over only once: what you apply with it afterwards stays in its own Historial, and TweakLedger warns you.
- **Abrir TweakLedger al iniciar Windows** (open TweakLedger when Windows starts) uses a copy kept in `C:\Program Files\TweakLedger\Inicio`, instead of the file you downloaded. It is brought up to date when you open a newer version and deleted when you untick the box. If the task was created by an earlier version, TweakLedger replaces it on its own, even if that version's Historial could not be brought over. It only treats a task as its own if it belongs to an administrator account, and it does not modify any: its own, if it already opens that copy, is left as it is; any other with that name is removed and a new one is created. If it cannot bring it up to date at startup, it says so.
- **Limpieza** (Cleanup): your temporary folders are cleaned with your account's normal rights. Each folder is opened only once and what is inside is reached starting from it, not through paths another program could change in the meantime: cleaning does not follow links or delete anything outside. What only an administrator can open in them is no longer deleted. The Recycle Bin is emptied with the same checks, file by file. It also reaches what has a path longer than 260 characters or a name ending in a dot or a space.
- **Windows panels and folders are opened without administrator rights**, just as if you opened them from the desktop.
- **The Windows programs TweakLedger uses** (PowerShell, netsh, DISM and others) no longer receive your account's environment variables but a fixed set, and they work with a temporary folder that is inside the data folder. If TweakLedger cannot prepare that folder, it does not open them. And to know where Windows is, TweakLedger does not go by the variables it was started with: it asks Windows, and if a variable reaches it more than once, it keeps only one.
- The games' settings files are read and changed with your account's normal rights.
- TweakLedger only loads libraries and PowerShell modules from the Windows folder. Its file cannot be changed or renamed while it is open, and it only opens itself again if Windows confirms that it is the file it started from.
- If another version of TweakLedger is already open, perhaps next to the clock, it says so and asks you to close it instead of showing the other window.
- The README explains which rights it works with, what it cannot prevent and what has to be deleted to remove it from the PC.
- The self-test gains 169 checks: it tries to get around each protection in folders of its own.

## 3.4.0

- **The program is now called TweakLedger.** Up to version 3.3.1 it was called FrameForge, a name other programs were already using. No tweak changes, and neither does what each one does. In this changelog, the earlier versions already appear under the new name.
- **Your data comes with you**: if the PC has the data of an earlier version (`C:\ProgramData\FrameForge`), the first start copies the journal, the file backups, the settings and the log to the new folder. Everything that was applied can be reverted from here. The old folder is not modified.
  - If the copy is cut off halfway, the next start repeats it in full. If it cannot copy the journal, TweakLedger does not open with an empty one: it says why.
  - If the earlier version is used again afterwards, its changes are brought over too. When the two journals are already different, it warns instead of merging them.
- **It does not open at the same time as the earlier version**, so that there are not two programs keeping different journals.
- It recognizes what the earlier version created in Windows under its name: the QoS policies count as applied, and the task that opens the program with Windows is replaced when you tick its box again.
- `--datos`: the reports, the screenshots and the self-test can use another folder instead of `C:\ProgramData`, to test a build without touching the PC's data.
- The self-test gains 13 checks of the move, with made-up folders and journals.

## 3.3.1

- **The executable declares who it is**: its name, its description, its version and its license appear in Properties > Details and in Task Manager. Before, it showed no name and version 0.0.0.0. Code signing services require it to know what they are signing.
- **Digital signature, ready**: `build.bat` signs `bin\TweakLedger.exe` when it is given the thumbprint of a code signing certificate (variable `TWEAKLEDGER_SIGN_SHA1`): it uses SHA-256, requests a timestamp and checks the signature before accepting it. If it is asked to sign and cannot, it exits with an error. Without that variable it builds as before and warns that the executable is unsigned. **This version is still unsigned**: it takes a certificate issued by a certificate authority, which the project does not have yet.
- **Documentation**: the README explains why Windows may warn before opening TweakLedger or block it (SmartScreen and Windows 11's Smart App Control) and what can be done, how to remove TweakLedger from the PC and what it does with your data (nothing leaves the PC); CONTRIBUTING explains how to publish and how to sign a release.
- **Automatic publishing**: when a version's tag is pushed, GitHub builds the executable and publishes it in Releases together with what is new in that version, so that anyone can check which code it came from.
- The self-test gains one check: that the executable declares the same name and the same version that the window shows.

## 3.3.0

- **Juegos (Games), as a library**: the page goes from a list of blocks to a grid with one card per installed game: cover art, name and how many tweaks it has active. Clicking the cover opens that game's view, in three sections:
  - *En el juego* (in the game): its tweaks and a table with what the game has in its file right now against what is recommended.
  - *En el driver de NVIDIA* (in the NVIDIA driver): the game's profile, with the value of each setting and where it comes from (its profile or the global settings).
  - *En Windows* (in Windows): fullscreen optimizations and CPU priority.
- **Cover art without downloading anything**: it comes from files that are already on the disk (the cover Steam keeps in its cache, the game's splash image or its program's icon). TweakLedger does not include images of any game.
- **Each game's menu (⋯ or right-click)**: view its tweaks, open its folder and **Desinstalar…** (uninstall). TweakLedger does not delete any game's files: after asking for confirmation it opens, with the user's normal rights, the uninstaller the game registered in Windows or Steam's uninstall window, which is what deletes it. For games from Epic Games Launcher, which offers no per-game uninstaller, it explains the steps and opens the launcher. Before that it offers to revert what TweakLedger changed for that game.
- **Fullscreen optimizations, per game** (experimental): it ticks the Windows "Disable fullscreen optimizations" checkbox on the game's program and unticks it on revert, without touching that program's other compatibility options. It is offered for the games that use DirectX 10 or 11; for those that only use DirectX 12 (Fortnite, Apex Legends, Rainbow Six Siege and Marvel Rivals) it shows as not available, with the reason. Its benefit is not proven, and TweakLedger says so.
- **Searching in Optimizar** (Optimize) also finds the tweaks of the installed games and takes you to their place in Juegos (Games).
- The self-test gains 59 checks: the compatibility checkbox against a key of its own, the uninstall plan with made-up programs (it does not open or uninstall anything) and the choice of cover art. The screenshot mode clicks the cards through the same path as the mouse and warns if any of them stops responding.
- **Documentation fix**: the README said that Riot does not support the fullscreen checkbox with Vanguard. That is not so: Riot's page about compatibility mode deals with another option on that same tab, and its guide to Alt+Tab problems says to tick that checkbox on `VALORANT.exe`.

## 3.2.0

- **Juegos page**: one profile per game. Fortnite and Valorant are joined by Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege, Rust and Marvel Rivals. Each installed game shows its tweaks and a guide to what is worth setting by hand in its menu.
  - *Ajustes competitivos* (competitive settings; Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege and Rust): changes, in the game's settings file, the options that weigh most on FPS and latency. It only touches options that the game's own menu offers and that are already in the file, with the game closed, and first saves a copy of the file and the previous value of each option. Still untested on real installations of those games.
  - *Perfil de NVIDIA por juego* (per-game NVIDIA profile): power management mode, texture filtering and preferred refresh rate in the profile the driver already ships for that game. They only act with the game open; the global settings do not change.
  - Valorant and Marvel Rivals have no file tweaks, on purpose: Valorant keeps its settings in the Riot account and NetEase forbids modifying those of Marvel Rivals.
- **Automatic Game Boost**: it turns on when a game opens and off when it closes. While it is in use, TweakLedger stays next to the clock and, if you tick it, opens by itself when Windows starts. You can add other games by choosing their executable.
- **Equipo page** (Hardware; read-only): memory badly split between channels, with the module swap that fixes it; memory profile turned off; Resizable BAR; a BIOS guide for the brand of the motherboard or of the PC, with a shortcut to restart and enter the BIOS; the health of each disk and the GPU temperature.
- **Hardware warnings**: Inicio (Home) links each warning to its explanation in Equipo. If the GPU reaches its temperature limit while you play, TweakLedger warns you and saves the session's maximum. When it starts with Windows it checks the disks and only warns if one of them is doing badly.
- `--games-report`: a read-only report of the detected games, their settings files and the state of each profile.
- The self-test adds game detection with a made-up library, the automatic mode with a simulated clock and the Equipo rules with made-up data.
- Inicio: expanding a piece of advice no longer repeats the sentence you read in the row.
- When a game's tweak cannot be applied or reverted, the row gives the reason: settings file marked read-only, game open, file not found or driver without a profile for the game. Before, any failure of the Fortnite tweak was counted as "Fortnite estaba abierto" (Fortnite was open).
- Fortnite: if `GameUserSettings.ini` is marked read-only, the tweak says so without recording anything in the journal. Before, it left an entry in Historial that could not be reverted while the file stayed that way.

## 3.1.0

- **Medir page** (Measure): measures the game's real FPS for 30, 60 or 120 seconds (average, 1% and 0.1% lows, slowest frame) by listening in Windows to every present, like PresentMon. It saves each measurement, lets you mark one as the baseline and shows the difference. It does not touch the game. It works with DirectX 9 to 12.
- `--measure`: the same measurement from the command line.

## 3.0.1

- **Arranque > Servicios** (Startup > Services): each service can be stopped or started on the spot ("Detener ahora" / "Iniciar ahora", stop now / start now, when you expand the row). Before, you could only switch between automatic and manual, and a running service kept running until a restart. When you set a running one to manual, the notice offers to stop it.
- Going to a tweak the PC does not support opens the "no disponibles" (not available) group to show the reason.

## 3.0.0

The first version designed for any PC and published as open source.

- **General hardware detection**: Windows version and edition, laptop or desktop, Intel or AMD processor, every graphics card with its vendor and its driver, and the type of disks.
- **The analysis no longer assumes a particular PC**: the memory, BIOS, network and graphics advice is worded according to what was detected. It adds notices for laptops, PCs with an integrated and a dedicated GPU, old graphics drivers and what is worth checking by hand in the NVIDIA panel or in AMD Software.
- **NVIDIA depending on the driver**: each tweak is offered only if the installed driver has it (the version is compared and the driver itself is asked). The shader cache adapts to the default value of each driver series; a new low latency mode tweak, which explains whether your driver applies it in DirectX 12; a new preferred refresh rate tweak. Texture filtering becomes optional and the power management mode is not offered on laptops.
- **AMD Radeon** (not tested on real hardware): Radeon Anti-Lag and "sin funciones que añaden retraso" (no features that add latency: Chill, Enhanced Sync, FPS limit and Fluid Motion Frames), through the official ADLX library in a separate process, with a check of every change and revert from Historial. They are optional.
- **Windows 11**: optimizations for windowed games (22H2 or later), MPO adapted to 24H2, the background apps policy that Windows 11 needs and the catalog of apps that ship with Windows 11.
- **Laptops and PCs with two GPUs**: the installed games are set to use the dedicated GPU; the power plan stops being recommended; hibernation and the power-saving tweaks warn of the cost in battery; the window fits on small screens or at high scaling.
- **Tweaks depending on the PC**: the Fortnite and Valorant ones only appear if the game is installed; each tweak says why it is not available when it depends on the Windows version, the vendor or the driver.
- `--gpu-report`: a read-only report of the graphics cards, their drivers and what each driver supports.
- MIT license, contributing guide, report templates, automatic build and this changelog.

## 2.2.1

- Reverting a tweak no longer deletes values of another one that shares the same registry key.
- "Reabrir con permisos" (reopen with rights) waits for the previous window to finish closing.
- Inicio only warns about tweaks that were fully active and stopped being so.
- A DNS or preference change that fails halfway undoes itself.
- The Windows repair can be stopped.

## 2.2.0

- **Preferencias** (Preferences) page: Windows comfort switches (file extensions, dark theme, taskbar, Num Lock...), with the original value saved in Historial.

## 2.1.0

- New tweaks: rarely used services set to manual, blocking programs installed by the BIOS (WPBT), no apps that install themselves when you connect devices, location, Copilot and Windows AI, Edge and Brave without extra features, and MPO.
- **Herramientas** (Tools) page: DNS server, Windows file check (DISM + SFC), network reset and shortcuts to the classic control panels.
- Inicio warns about any tweak that Windows turns off and applies it again with one click.

## 2.0.x

- Redesigned interface with custom controls, pending changes that are reviewed before applying and custom dialogs.
- **Apps** page: remove preinstalled apps and three levels for Office.
- Per-app Game Boost (close, limit or ignore), with an option to reserve the fastest cores for the game.
- Windows animations and visual effects.
- Single window, and fixes from a code review.

## 1.0.0

- Initial catalog of reversible tweaks, cleanup, startup programs, Game Boost, PC analysis and backup journal.
