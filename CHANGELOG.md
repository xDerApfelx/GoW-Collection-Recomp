# Changelog

## Next version

After this update the games have to be built again once. The launcher offers it. Settings, saves and mods stay.

### New

- **Settings for a single game.** A switch on the pages Graphics, Performance, Game and Cheats: turn it on, and what you change there counts for the chosen game only. Off, all four games share their settings as before.
- **Every version, whenever you like.** Click the version number at the top right: updates, previews that are not fully tested yet, and all older versions. Install any of them, and go back at any time. Your saves are backed up first.
- **Five more launcher languages:** French, Spanish, Italian, Polish and Russian. They were translated with AI: if something sounds wrong, tell us with the new form on the Support page. A language is one file in `launcher/languages`, so you can also add your own. English stays the main language. The news on the launcher page and the messages of the setup are in English and German only.
- **Hold instead of mash** (page Game). When the game wants a button pressed quickly, holding it is enough.
- **Take your saves with you.** Export them as a ZIP file and import them again, also from a folder. Saves from RPCS3 should fit, but nobody has tested it yet.
- **Save the game's textures** (page Mods) as PNG files while you play, with a short guide to making your own.

### Improved

- **The graphics page says what really happens.** You choose the upscaler and a step such as Performance or Native, and read below what is drawn and what is shown: “Draws 1280 × 720, shows 3840 × 2160”. Only steps that fit your monitor are offered.
- **New presets: Original, Fast, Balanced, Best picture.** They fit your monitor, say what they do, and one of them is recommended for your graphics card.
- **An update is installed completely or not at all.** If it stops half-way, everything is put back. Files that a version no longer has are removed, and settings of a newer version survive the way back to an older one.
- Chains of Olympus has the cover of the American edition.
- The setup can also run on Linux and macOS and builds the same Windows programs there, for Proton or Wine. Nobody has played that way yet: reports are welcome.
- Frame rate, priority and texture memory say which value we recommend.
- The mods page explains where mods come from, and why those for PS2, PSP and PC do not fit.

### Fixed

- **God of War 1: button mashing above 60 FPS.** The bar emptied twice as fast at 120 FPS and four times as fast at 240. The other three games never had this error.
- The preset “Quality” turned FSR 4 and 3.1 off on a Full HD monitor, and was the same as “4K” in Chains of Olympus and Ghost of Sparta.

## 0.4.3

Ready for [RecompLauncher](https://recomplauncher.com).

If you come from 0.4.0 or later, nothing has to be built again. Settings, saves and mods stay. Without RecompLauncher, everything works as before.

### New

- **RecompLauncher can set up and start all four games.** It shows each game on its own, asks for your disc, runs our setup with its own progress bar and backs up your saves.

### Changed

- When RecompLauncher starts this launcher, it does not look for updates itself. RecompLauncher installs them.

## 0.4.2

Every copy gets a clear answer, and a checklist shows what works.

If you come from 0.4.0 or 0.4.1, nothing has to be built again. Settings, saves and mods stay.

### New

- **All known discs can be tried.** The launcher knows the other discs of both collections by their code: United Kingdom, USA, Asia and Japan. It warns you that yours is untested, and the setup compares the programs.
- **A checklist.** The [readme](https://github.com/xDerApfelx/GoW-Collection-Recomp#checklist) shows what works in each game, which editions exist, and what nobody has tested yet. You can help to fill it.

### Improved

- **Copies with the PS3 update 01.01 mixed in are noticed at once.** Until now the setup only stopped after loading its tools. An update installed in RPCS3 or on a PS3 never was a problem. You do not need the update.
- **PS2 and PSP copies get a clear answer.** The launcher says that only the two PS3 collections work.
- **Safety check for the project.** Nothing is built or published while a key, personal data or a game file is in a commit.

### Fixed

- Japanese discs were refused, because the launcher looked for the English title.

### Known

- Saving, and loading after a restart, works in all four games. Our test started the save itself; saving at a save point while playing is not tested yet.
- No other edition than BCES00791 and BCES01277 has been tested yet. Please tell us how yours does.
- Nobody has played one of the games to the end yet.

## 0.4.1

Real covers, and a way to try other editions.

If you come from 0.4.0, nothing has to be built again. Settings, saves and mods stay.

### New

- **Covers of the original games.** Every game can be told apart at a glance. The launcher loads the four pictures once from the public [libretro collection](https://github.com/libretro-thumbnails); they are not part of this project.
- **Other editions can be tried.** Until now the launcher refused every disc except the two European ones, BCES00791 and BCES01277. Now it warns you that yours is untested and lets the setup compare the programs. If they are the same, the games are built. If not, you get a line to report.

### Known

- No other edition than BCES00791 and BCES01277 has been tested yet. Please tell us how yours does.
- Nobody has played one of the games to the end yet.

## 0.4.0

A clearer setup, a picture for each game, and more choice for FSR.

**After this update the games are built again once.** Open the Setup page and click **Start setup**. Settings, saves and mods stay.

### New

- **Setup with real progress.** You see the current step, the time and the percentage of each game. You can use all other pages and change the language meanwhile, and closing the launcher asks first.
- **Wrong copies are noticed at once.** The launcher checks a folder or ISO as soon as you choose it. Volume II in the field of the first collection is moved to its own field.
- **Other editions are named.** US, Asian and PSN versions cannot be built yet. The launcher says which one you have and asks you to report it.
- **Each game has its own picture**, made from the films of your own copy.
- **FSR 3.1 as a choice of its own** on cards that can run FSR 4. It is lighter on the card.
- **Original values.** Many settings now say what the original game uses.

### Improved

- FSR 4 is now also offered on Radeon RX 6000 and 7000. If it does not start, the game tries FSR 3.1. We could not test this on those cards.
- "Window size" shows the real size when the game runs in full screen.
- A new setup needs about 0.5 GB less space.

### Fixed

- The setup could stop with "file in use", because the launcher itself was using a file of the game.
- Choosing a folder that holds several games picked one of them by chance. Now the launcher asks for the folder of one game.

### Known

- Nobody has played one of the games to the end yet.
- Tested only on Windows 11 with a Radeon RX 9070 XT. Reports from NVIDIA and Intel cards are very welcome.

## 0.3.0

First public version.

- All four games in one launcher, in English and German
- Setup from your own copy: disc folder, jailbreak folder or decrypted ISO. Nothing else has to be installed.
- Updates with one click
- Reports with logs, and forms for problems, ideas and feedback
- FSR 1, 3.1 and 4, up to 240 frames per second, field of view, cheats, skippable movies, mods, trophies and save backups

Known: nobody has played one of the games to the end yet.
