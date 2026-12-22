# Contributing to TweakLedger

Thank you for wanting to improve TweakLedger. This document explains how to build, how the code is organized and which rules any change must follow.

## Build and test

There is nothing to install: the project is built with the C# compiler that ships with Windows.

```bat
build.bat
```

It produces `bin\TweakLedger.exe`, without a digital signature: you do not need one to test a change. How a version that is going to be published gets signed is further down, in [Signing a release](#signing-a-release). Before submitting a change, run the read-only checks:

```bat
bin\TweakLedger.exe --selftest result.txt
bin\TweakLedger.exe --analyze report.txt
bin\TweakLedger.exe --screenshots screenshots
bin\TweakLedger.exe --gpu-report graphics.txt
bin\TweakLedger.exe --games-report games.txt
```

If you use TweakLedger on that same PC, add `--datos folder` to any of them: it will use that folder instead of `C:\Program Files\TweakLedger\Datos` and will not touch your journal or your settings. The window does not accept that option, on purpose: whatever it applied would not end up in the real journal.

- `--selftest` must end in `RESULTADO: TODO OK` (result: all OK): it is always in Spanish. It does not change Windows: it uses a temporary registry key, files in the temporary folder and test entries in the journal, and deletes everything when it finishes. Because it writes to the journal, it does not run if a TweakLedger window is open (even one hidden next to the clock): close it first or use `--datos`. Run it as administrator, which is how Windows opens the program: with normal rights it skips two checks of the data folder and the real 3-second capture of the FPS measurement.
- `--analyze` writes the PC's diagnosis, the reads of the Hardware page and the state of each tweak.
- `--screenshots` saves a screenshot of every screen without applying anything. Check that your change looks right and that the log shows no warnings.
- `--lang` and a language at the end (`--lang en`) gives the screenshots and the reports in that language.
- `--gpu-report` writes the graphics cards, their drivers and what each driver answers about the settings TweakLedger handles. It changes nothing.
- `--games-report` writes the detected games, their settings files and the state of each profile. It changes nothing.

The self-test goes in sections: registry journal, moving FrameForge's data, protection against other accounts and programs, languages, INI files, simulated AMD driver, FPS meter, games, automatic Game Boost, Hardware and system reads. The rules are tested with made-up data, so that they pass the same on any PC; the real reads only check that they respond, and leave `INFO` lines with what they found.

## C# limitations

The Windows compiler is C# 5 on .NET Framework 4.8, so you cannot use:

- String interpolation (`$"..."`), `?.`, `nameof`, expression-bodied members, `out var`, auto-property initializers.
- NuGet packages or third-party DLLs. Anything that is not in .NET Framework is done with P/Invoke.

## Layout

| Folder | Contents |
|---|---|
| `src\Core` | Registry, the languages (`Lang.cs`), backup journal, data folder and the move of the data from when the program was called FrameForge (`LegacyData.cs`), rights (`ProtectedFolder.cs`, `SafeFile.cs`, `UserRights.cs`, `Unelevated.cs`, `OwnExe.cs`, `InstalledCopy.cs`), services, tasks, power, displays, network, NVAPI (NVIDIA), ADLX (AMD), the event reader of the measurement and the reads of disks, sensors and firmware (`DeviceProbe.cs`). |
| `src\Tweaks` | Tweak catalog, what is accepted from a journal others could have written (`JournalGuard.cs`), hardware detection, analysis, cleanup, startup, apps, Game Boost and its automatic mode (`BoostAuto.cs`), game profiles (`GameDefs.cs`, `GameProfiles.cs`, `GameEngine.cs`, `GameConfig.cs`), rules of the Hardware page (`Equipment.cs`, `BiosGuide.cs`), tools and preferences. |
| `src\UI` | Interface: custom controls drawn by the program and one class per page. |
| `src\Lang` | The texts of each language, one file per language. `build.bat` puts them inside the executable. |
| `src\Cli*.cs` | Command-line modes and the self-test. The long sections have their own file: `Cli.Games.cs`, `Cli.GameExtras.cs`, `Cli.Boost.cs`, `Cli.Equipment.cs`, `Cli.Lang.cs`, `Cli.Legacy.cs` and `Cli.Security.cs`. |
| `src\AssemblyInfo.cs` | The name, the version and the license that Windows shows for the executable. They come from `AppInfo` (`src\Core\Util.cs`). |
| `docs\design` | Design specifications of the interface. |

## Rules for a new tweak

A tweak only gets in if it meets all of this:

1. **It is reversible.** Every write goes through `Ctx` (`SetDword`, `SetService`, `SetTask`...), which saves the original value in the journal before changing it. Never write to the registry directly.
2. **It can be checked.** It has a `Check` that reads the real state of the PC, without assuming that TweakLedger applied it.
3. **It says when it does not apply.** If it depends on a Windows version, a vendor or a driver, it declares `Unavailable` with the reason in one sentence.
4. **It has evidence behind it.** Link the vendor's documentation or a reproducible measurement in the pull request. "A video recommends it" does not count.
5. **It does not touch security or anti-cheats.** Out of bounds: VBS, HVCI, Secure Boot, TPM, Defender, UAC, the CPU mitigations, `testsigning`, `nointegritychecks`, and anything to do with the processes of a game or of its anti-cheat.
6. **It tells the truth about its effect.** The text explains what it does, what is lost and how much is really gained. If the benefit is not proven, it goes in Experimental.
7. **It never downloads or runs third-party tools.**

The list of myths that have already been ruled out is in the README, in the section "What TweakLedger deliberately does not do". Before proposing one, check whether it is already there.

### Where each thing goes

- The tweak is declared in `src\Tweaks\Catalog.cs` with a stable lowercase identifier (`my-tweak`). Do not change an identifier that has already been published: users' journals use it to revert.
- The title and the benefit sentence that the user sees go in `src\UI\Meta.cs`.
- If it is a comfort preference and not a performance one, it goes in `src\Tweaks\Preferences.cs`.
- Its texts go in Spanish in the code and translated in each file of `src\Lang` (see the next section).

## Languages

The program thinks in Spanish: its texts are written in Spanish in the code, and each one is translated at the moment it is drawn or written to a report. What decides something, the journal and the technical log never depend on the language, so a journal written in one can be reverted in another.

- **The translations** are in `src\Lang`, one [PO file](https://www.gnu.org/software/gettext/manual/html_node/PO-Files.html) per language: `msgid` is the Spanish text as it is in the code and `msgstr` its translation. Edit them with any text editor or with a program such as Poedit, in UTF-8 and without changing the `msgid`. An entry marked as `fuzzy` (*needs work* in Poedit) is not used until you remove the mark.
- **Correcting a translation** needs nothing else: change the `msgstr`, build and look at it on screen. It is the easiest way to help, and no native speaker has reviewed them yet.
- **What each translation has to keep**: the `{0}`, `{1}`... of the original (in whatever order the language needs), its line breaks, and the paths, commands and registry names. Name the options of Windows, the drivers and the games as they are called in that language.
- **When you write a new text**, compose it with `Lang.F` (with data), `Lang.N` (singular and plural) or `Lang.Join` (a list), never by adding pieces with `+`: that way it can be translated as a whole. Do not call `Lang.T` in the middle of the logic: it is for what draws or writes.
- **To see what is missing**, run `--screenshots folder --lang fr --datos other-folder` (or any other language). Next to the screenshots, `untranslated.txt` lists the texts that came out in Spanish and `cut.txt` the ones that did not fit. The names of programs and devices appear there too, and that is right.
- **The self-test** fails if a language lacks a text that English has, if a translation loses a `{0}` or a line break, or if a Spanish text of the catalog is missing from the files.
- **To add a language**, copy `src\Lang\en.po` under its code (`it.po`), translate it and add one line to `Lang.All` in `src\Core\Lang.cs`, with its code, its name and its culture. If its plurals do not work like the English ones, the rule is in `Lang.Plural`; if it needs another font, in `Tk.UseFonts` (`src\UI\Tokens.cs`).

## Rules for working with administrator rights

TweakLedger runs as administrator on PCs where there are other programs and, sometimes, other accounts. Nothing they can write may decide what it does with those rights:

1. **The user's files and folders** (game settings, temporary files, the Recycle Bin): with `UserRights.Read`, `Write` or `Run`, which work with the normal rights of the user's account.
2. **Folders anyone can write to**: with `SafeFile`, which opens the file, checks where it really is, and reads or deletes that same file. Looking at a path and using it afterwards is not enough: in between it can become a link to somewhere else. To walk a folder, open it once and carry on from it (`Children`, `ChildFolder`, `ChildForDeleting`), not with `Directory` or `DirectoryInfo`: that way the path is not followed a second time, and you also reach what .NET cannot open, such as paths longer than 260 characters.
3. **What TweakLedger stores to use later as administrator** goes in its data folder, inside Program Files, where a standard account cannot create or change anything (`ProtectedFolder`). In ProgramData anyone can leave a folder prepared under whatever name they like: from there it only reads, and only through the filter in rule 8.
4. **Windows programs are started with `Shell.Run` or `Shell.Start` and by their full path** (`Shell.Sys`), never by their name or with `Process.Start`: that way they receive a fixed environment instead of the account's variables, which any program of that account can change, and a temporary folder of their own. If that folder cannot be prepared they are not started: the Windows one and the account's one will not do.
5. **What does not need administrator rights is opened without them** (`Unelevated`): Windows panels, folders, and anything named by a part of the registry or a folder that the user can change, such as a game's uninstaller.
6. **No path that is used as administrator comes from an environment variable**, and the helper processes receive what they need on their command line. To open the program itself again, use `OwnExe.ToRun`, which only gives its path if the file has been verified. The variables are chosen by whoever starts the program, and they can repeat them: Windows uses the first of those with the same name and .NET the last. That is why, at startup, the whole list is written in one go (`OwnExe.FixVariables`), with only one variable of each name and with those that say where Windows is located set to their true values; fixing them one by one does not work.
7. **With an object that comes from a process without administrator rights**, such as Explorer, the .NET COM wrappers are not used: only direct calls to the functions that are needed (see `Unelevated`).
8. **A tweak that writes something new has to be in `JournalGuard`.** If TweakLedger has to bring in a journal from a folder where others could write, it only accepts what that filter recognizes: that tweak, that change, that place and a value that could have been there. With `RegTweak`, or by filling in `Tweak.Sets`, it already is; if it writes in some other way, add it there with its check in `src\Cli.Security.cs`.
9. **A scheduled task is not updated: it is removed and created** (`Tasks.Delete` and `Tasks.Create`). Updated, it would still belong to whoever created it, with whatever permissions they had on it. TweakLedger's own task, when it is already as this version would leave it (`BoostAuto.IsCurrent`), is not touched: that way there is no stretch without it every time a new version is opened. A task only counts as TweakLedger's own if it asks for the highest privilege level and its account is an administrator's (`BoostAuto.IsOwn`): a standard account can register one with the same name and write whatever it wants in its other fields. That is why the account is looked up in the definition as Task Scheduler returns it, and only the value that was found is decoded (`BoostAuto.UserOf`). And `Tasks.Delete` only counts as removed a task that Task Scheduler says does not exist: any other error counts as an error.

## Rules for a game's profile

The games are in `src\Tweaks\GameDefs.cs`. To add one or change a profile:

1. **Only options from the game's menu**, with values that menu accepts. If something cannot be set from the menu, it does not get in.
2. **Only keys that already exist.** `GameConfig` changes the value of a key that is already in the file and leaves the rest intact. Do not add keys or sections.
3. **With the game closed.** Declare all of its processes: they are used to warn that it is open, and also for the NVIDIA profile, the priority and automatic Game Boost.
4. **If the game does not allow its file to be edited, it is not edited.** Leave the profile empty and give the reason in one sentence (settings stored in the account, the game's rules, anti-cheat). Link the source in the pull request.
5. **Matters of taste are not touched.** Field of view, antialiasing or textures go in the menu guide, which is always shown.
6. **`Untested` stays on until someone confirms it** on a real installation: apply, open the game, look at the menu, revert and look again. Meanwhile, the tweak says so in its description.
7. **Add its case to the self-test** (`src\Cli.Games.cs`): a made-up file in the game's format, apply, check and revert.

## Rules for the Hardware page

- **It only reads.** No writing to the BIOS, to a disk's firmware or to a sensor. The only action is restarting to enter the BIOS, and it asks for confirmation.
- **If the PC does not say it, TweakLedger gives no opinion.** A motherboard that does not name its slots, a disk that does not hand over its data or a driver that does not report its temperature are shown as such, never as a guess.
- **The rules are pure functions** (`RamLayout`, `RebarRules`, `DiskRules` and `ThermalRules`, in `src\Tweaks\Equipment.cs`): they take data and return a verdict, without reading anything from the PC. That is why they are tested with made-up data in `src\Cli.Equipment.cs`. A new case comes with its check.
- **"At risk" is only what the disk or Windows declares a failure.** Wear and reallocated sectors are "Attention": a disk can live for years with them.
- **BIOS guides** (`src\Tweaks\BiosGuide.cs`): the menu names come from the manufacturer's documentation, cited in the pull request. If a brand does not document the path, the general steps are used instead of inventing a menu.

## Hardware that could not be tested

TweakLedger was developed on a PC with Windows 10 and an NVIDIA graphics card. The following was written from documentation and needs someone to confirm it on real hardware:

- The two AMD Radeon tweaks (`amd-antilag` and `amd-latency`).
- The tweaks and preferences exclusive to Windows 11.
- The behavior on laptops and on Intel processors with P and E cores.
- The competitive settings for Counter-Strike 2, Apex Legends, Overwatch, Rainbow Six Siege and Rust, and writing the per-game NVIDIA profile.
- Automatic Game Boost with a real game, the task that opens TweakLedger when Windows starts, with its copy in Program Files, and the notifications next to the clock.
- The protection of the data on a PC with several accounts.
- On the Hardware page: SATA SSDs, AMD and Intel GPUs, laptops, motherboards that name their memory slots differently and each brand's BIOS guides.

If you have one of those PCs, the most valuable contribution is to open a "Compatibility report" with the output of `--gpu-report` and of `--selftest`, and what happens when you apply and revert each tweak. Remove from the report anything you do not want to publish.

### If you have one of the new games

1. Run `TweakLedger.exe --games-report games.txt`. It changes nothing. Check that it finds the game and its settings file.
2. With the game closed, apply its competitive settings from the Games page. Open the game and check in its menu that each option ended up as TweakLedger says and that the game did not reset anything.
3. Close the game, revert from History and look again.
4. In the report, give the game, the store (Steam, Epic...) and what happened at each step. The games report contains paths with your user name: remove them before pasting it. With a few good reports, the profile will stop warning that it is untested.

### If the Hardware page gets your PC wrong

Open a report with the `==== Hardware` block from `TweakLedger.exe --analyze report.txt --lang en` and with what you see yourself: what your motherboard calls its memory slots, what the BIOS says, or what another tool shows for the disk or the temperature. If the steps of the BIOS guide do not match your menus, give the motherboard model and the BIOS version.

### If you have a Radeon

1. Run `TweakLedger.exe --gpu-report graphics.txt --lang en`. It changes nothing. Compare the "AMD: driver features" section with what you see in AMD Software > Gaming > Graphics: each feature must match (on, off or not supported).
2. If it matches, apply one of the two AMD tweaks from Optimize and check that the change shows up in AMD Software. Then revert it from History and check that it goes back.
3. In the report, give the card, the Adrenalin version and what happened at each step. With a few good reports, the AMD tweaks will be able to stop being optional.

The binding to AMD's driver is in `src\Core\Adlx.cs`. The positions of the functions come from the `...Vtbl` structures of the public headers of the ADLX SDK; `src\Core\AdlxFake.cs` repeats them by name for the self-test. If you add a function, add it in both places and cite the header.

## Publishing a release

1. Change `AppInfo.Version` in `src\Core\Util.cs` and `version` in `app.manifest`, and add the version's entry to `CHANGELOG.md`.
2. Build, run `--selftest` and review the screenshots in each language (`--lang`).
3. Push a tag with the version number preceded by a `v`:

   ```bat
   git tag v3.5.0
   git push origin v3.5.0
   ```

The tag starts `.github\workflows\release.yml`. It builds on a GitHub server, checks that the tag matches the version the executable declares and creates the release in Releases, with `TweakLedger.exe` and the text of its entry in `CHANGELOG.md`. The executable in Releases always comes from there and not from anyone's PC: that way anyone can check which code it came from. While there is no signature, the notes of each release warn that the executable is unsigned.

## Signing a release

Windows distrusts a program without a digital signature: SmartScreen warns before opening it, and Windows 11's Smart App Control blocks it without letting you make an exception (the README covers it in "If Windows blocks it"). TweakLedger is not yet published signed. `build.bat` already knows how to sign; what is missing is a certificate.

### What you need

- **A code signing certificate issued by a certificate authority** that Windows trusts, installed on the PC or on a connected hardware token (a USB key). One you made yourself will not do: on other people's PCs the signature is not accepted as valid. Microsoft compares the options, with what each one costs and whom it accepts, in [Code signing options](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options). For open-source projects there are also [SignPath Foundation](https://signpath.org/terms), free for those that meet its terms, and certificates for open-source developers such as the one from [Certum](https://shop.certum.eu/code-signing.html).
- **`signtool.exe`**, which comes with the Windows SDK and with Visual Studio. `build.bat` looks for it in the PATH and in the SDK folder.
- **An Internet connection** when building, for the timestamp. Without a timestamp, the signature would stop being valid the day the certificate expires.

### How to sign

1. Copy the certificate's thumbprint from PowerShell. Copied from the certificate window, it can carry an invisible character with it:

   ```powershell
   Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Format-List Subject, Thumbprint, NotAfter
   ```

2. In the window where you are going to build, set the variable and build:

   ```bat
   set TWEAKLEDGER_SIGN_SHA1=PASTE_THE_THUMBPRINT_HERE
   build.bat
   ```

`build.bat` checks the thumbprint and that it has `signtool.exe` before building. Then it builds, signs with SHA-256, requests the timestamp and checks the result with `signtool verify /pa /tw`. Only if everything goes well does it write `Compilado y FIRMADO` (built and SIGNED) and exit with code 0. If anything fails it exits with an error and says what: it never passes off as signed an executable that is not.

There are two optional variables. `TWEAKLEDGER_SIGN_TIMESTAMP` changes the timestamp server, which by default is `http://timestamp.digicert.com`: use your certificate authority's if it gives you one. `TWEAKLEDGER_SIGNTOOL` gives the path to `signtool.exe` when it is somewhere else.

### Things worth knowing

- **Never commit a certificate, a key or a password to the repository.** The thumbprint is not secret, but it belongs to whoever signs: it goes in the variable, not in `build.bat`.
- **The final check is done by your PC.** If your PC trusts a certificate of your own, `build.bat` will accept it even though other people's PCs do not. Test a signed version on another PC before publishing it.
- **The services that sign with their own tools** (Azure Artifact Signing, SignPath) do not use the thumbprint: they sign the `bin\TweakLedger.exe` that `build.bat` leaves when the variable is not set.
- **GitHub's automatic builds** (`.github\workflows`) do not sign yet: `build.yml` checks that the project builds and `release.yml` publishes each release, unsigned.
- **SignPath Foundation signs from the GitHub build**, not from your PC, and only the projects it accepts. If it accepts this one, signing will be one more step in `release.yml`, each release will need a manual approval and the README will have to carry a "code signing policy" with the text that [its terms](https://signpath.org/terms) ask for. Until then, the README must not say that TweakLedger is signed.
- **A valid signature does not remove the warnings on the first day.** According to Microsoft, SmartScreen may keep warning about a new file until it builds up reputation, and Smart App Control lets a program it does not know open when it carries a valid signature. With TweakLedger this is not verified yet: no version has been signed.
- **The executable has to say who it is.** The signing services require it. The name, the version and the license it declares come from `src\AssemblyInfo.cs`, which takes them from `AppInfo`; the self-test fails if the executable does not declare the version that the window shows.

## Style

- Interface text in Spanish in the code, with its translations in `src\Lang`, in short sentences and without emphatic capitals.
- Documentation (the README, this guide, the changelog and the issue templates) in English, giving on-screen names as the program shows them in English.
- One change per pull request, with a description of what was tested and on which PC.
- Keep `--selftest` green and the compiler free of warnings with `/warn:4`.
