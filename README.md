# God of War Collection for PC

An unofficial Windows port of **both** PS3 collections: **God of War Collection** and **God of War Collection: Volume II**.
Four games, one launcher, built on your own PC from your own copy.

| Collection | Games | Tested disc |
|---|---|---|
| God of War Collection | God of War, God of War II | Europe, **BCES00791**, version 01.00 |
| God of War Collection: Volume II | Chains of Olympus, Ghost of Sparta | Europe, **BCES01277**, version 01.00 |

These two European discs are the ones we own, use and test. At the moment they are the only supported version. Do you have
another one? [You are welcome to try it](#other-editions) and tell us whether it works. In the US, Volume II is called
*God of War: Origins Collection*. The original games for PS2 and PSP do not work.

It is not an emulator. The PS3 program is translated to C++ once and compiled into a normal Windows program.

**This project contains no game files, no decrypted programs and no code made from them.** You need your own games.

[Deutsche Kurzfassung](README.de.md)

**[Download the latest version](../../releases/latest)** · [What is new](CHANGELOG.md) · [Report a problem](../../issues/new/choose)

## State

Early version, but it already runs well: all four games start, have picture and sound, and reach 60 frames per second on our
PC. We tested them up to their first fights, not from beginning to end. So expect bugs, and please report them.

## Checklist

✅ works · ❌ does not work · ❔ nobody has tested it yet. Can you turn a ❔ into something else? [Tell us](../../issues/new/choose).

### Games

| With the European discs BCES00791 and BCES01277 | God of War | God of War II | Chains of Olympus | Ghost of Sparta |
|---|:---:|:---:|:---:|:---:|
| Setup from a disc folder | ✅ | ✅ | ✅ | ✅ |
| Starts, with picture and sound | ✅ | ✅ | ✅ | ✅ |
| Movies, and skipping them | ✅ | ✅ | ✅ | ✅ |
| First fights | ✅ | ✅ | ✅ | ✅ |
| Dying and going on from the checkpoint | ✅ | ✅ | ✅ | ✅ |
| Saving, and loading after a restart (our test started the save) | ✅ | ✅ | ✅ | ✅ |
| Saving at a save point while playing | ❔ | ❔ | ❔ | ❔ |
| Trophies unlocked while playing | ❔ | ❔ | ❔ | ❔ |
| Played to the end | ❔ | ❔ | ❔ | ❔ |
| Extras after the end, such as challenges and bonus movies | ❔ | ❔ | ❔ | ❔ |

### Editions

The code stands on the disc, on its case and in `PS3_GAME/PARAM.SFO`. The launcher also shows it when you choose an untested copy.

| Disc | Region | Version on the disc | Update by Sony | Works? |
|---|---|---|---|:---:|
| **God of War Collection** | | | | |
| BCES00791 | Europe | 01.00 | 01.01 | ✅ |
| BCES00800 | United Kingdom | 01.00 | 01.01 | ❔ |
| BCUS98229, also sold as BCAS20102 and BCKS10093 | USA, Asia, Korea | 01.00 | 01.01 | ❔ |
| BCUS98229 from the God of War Saga | USA, Canada | 02.00 | not clear | ❔ |
| BLJM60200 | Japan | 01.00 | 01.01 | ❔ |
| **God of War Collection: Volume II / Origins Collection** | | | | |
| BCES01277 | Europe | 01.00 | none | ✅ |
| BCES01278 | United Kingdom | 01.00 | none | ❔ |
| BCUS98289 | USA | 01.00 | none | ❔ |
| BCAS20175 | Asia | 01.00 | none | ❔ |
| BCJS30080 | Japan | 01.01 | none | ❔ |

| PlayStation Store | Codes | Update by Sony | Works? |
|---|---|---|:---:|
| God of War HD | NPEA00255, NPUA80490, NPHA80104 | 01.01 | ❌ |
| God of War II HD | NPEA00256, NPUA80491, NPHA80105 | 01.01 | ❌ |
| Chains of Olympus | NPEA00308, NPUA80637 | none | ❌ |
| Ghost of Sparta | NPEA00309, NPUA80636 | none | ❌ |

Discs and versions are from [Redump](http://redump.org), the codes of the store from the
[RPCS3 compatibility list](https://rpcs3.net/compatibility), the updates from Sony's update server (January 2027).
There may be more. About Sony's update, see [The PS3 update 01.01](#the-ps3-update-0101).

### PC

| | Works? |
|---|:---:|
| Windows 11 | ✅ |
| Windows 10 | ❔ |
| AMD Radeon RX 9000, with FSR 4 and FSR 3.1 | ✅ |
| AMD Radeon RX 6000 and 7000, older cards | ❔ |
| NVIDIA GeForce | ❔ |
| Intel Arc and built-in graphics | ❔ |
| Xbox, PlayStation and other controllers | ❔ |

## What is new

**0.4.3**
- [RecompLauncher](https://recomplauncher.com) can set up and start all four games

**0.4.2**
- All known discs of both collections can be tried, the Japanese ones too
- Copies with the PS3 update mixed in, and PS2 and PSP copies, get a clear answer at once
- A [checklist](#checklist) of what works and what nobody has tested yet

**0.4.1**
- Real covers, so you see at once which game is which
- Other editions can be tried: the setup checks whether they fit

**0.4.0**
- The setup shows each step, the time and the percentage of each game, and keeps running while you use other pages
- A wrong folder is noticed as soon as you choose it
- FSR 4 on more Radeon cards, and FSR 3.1 as a choice of its own
- Many settings tell you the value of the original game

Everything else is in the [changelog](CHANGELOG.md).

## Features

**Picture**
- Internal resolution up to 4K and beyond, in a window or in full screen
- AMD FSR 4, 3.1 and 1, SMAA, sharpening, anisotropic filtering
- Field of view, brightness, contrast, gamma, vibrance
- 60 frames per second like the original, or up to 240 at the right game speed
- Shaders are prepared before the game starts, against stutter

**Playing**
- Xbox, PlayStation and other controllers, or keyboard and mouse. All keys can be changed
- Skippable movies, health bar for enemies, cheats, trophies
- Save backups, export and import, and a mod folder for each game
- Hold a button instead of mashing it, if you like
- The games speak the languages of their disc

**Launcher**
- Presets that fit your monitor and graphics card, and separate settings for a game if you want them
- Setup from your own disc folder or ISO, without any other program
- Updates with one click, previews to try, and the way back to any older version
- In English, German, French, Spanish, Italian, Polish and Russian
- Reports with logs, for when something goes wrong

## What you need

- Windows 10 or 11 (64 bit) and a graphics card with DirectX 12. FSR 4 needs a Radeon RX 6000 or newer; every other card gets FSR 3.1 by itself.
- One or both **European** discs in their original version 01.00. Only these have been tested;
  for others see [Other editions](#other-editions).
- About 3 GB of free space, plus the size of the ISO if you use one (up to 22 GB), and an internet connection for the setup

Nothing else. No emulator, no Python, no compiler: the launcher brings or downloads what it needs into its own folder.

## Which copies work

| You have | Works? | What to do |
|---|---|---|
| Extracted disc folder (contains `PS3_GAME`) | Yes | Choose the folder. It stays where it is and is only read. |
| Jailbreak folder (also contains `PS3_GAME`) | Yes | The same. Program files changed by someone else are refused. |
| Decrypted ISO (`.dec.iso`, or an `.iso` that is already decrypted) | Yes | Choose the file. It is unpacked once; afterwards you may delete the ISO. |
| Encrypted ISO (for example a Redump image) | Not directly | Decrypt it first with its disc key. The setup recognises it and tells you. |
| The disc itself | Not directly | Make a folder with [PS3 Disc Dumper](https://github.com/13xforever/ps3-disc-dumper) and a compatible Blu-ray drive. |
| US, Asian or another disc of the collections | Untested | Try it and tell us, see [Other editions](#other-editions). |
| PSN download (`.pkg`) | Not yet | |

Two kinds of encryption are often mixed up. A "decrypted" folder or ISO only has the *disc* encryption removed. The
four programs on it (`GOW1.self`, `GOW2.self`, `coo.ppu.self`, `gos.ppu.self`) are still encrypted. The setup takes
care of that by itself.

### Other editions

Only the European discs BCES00791 and BCES01277 have been tested. US, Asian and other discs of the collections have not,
because we do not own them. You can try yours:

1. Choose it on the Setup page. The launcher names the edition and warns you that it is untested.
2. The setup compares its programs with the European ones. If they are the same, the games are built as usual.
3. If they differ, the setup stops and shows a line with the edition. Nothing is damaged. Our changes are made for exact places in the European programs, so such an edition needs work of its own.

Either way, [please tell us](../../issues/new/choose), with that line if you got one. That is how support for more editions can
be added. Single games from the PSN (`.pkg`) cannot be chosen yet.

### The PS3 update 01.01

You do not need it, and the launcher does not use it. Almost every disc of the collection holds 01.00; 01.01 only exists as a
download from Sony that is added to it. So whoever has the disc already has the right version. Sony's update for God of War Collection (BCES00791) adds Remote Play for
the PlayStation Vita and two logos at the start. We compared its programs with those on the disc: about 95 % of the code is
the same, and the only PS3 functions it uses in addition are those that look for the update itself. We found no sign of better
graphics or speed. Volume II has no update.

Did you install the update in RPCS3 or on a PS3? That does not matter: it lies in a folder of its own, and your disc copy stays
as it was. Only a copy with the update mixed into the disc folder cannot be used. The launcher notices that and says so.

## Setup

1. Download the ZIP from [Releases](../../releases/latest) and unpack it to a folder of its own with a short path, for example `C:\Games\GoW`.
2. Start `God of War Collection.exe`, pick a game and click **SET UP**. Windows may warn about an unknown program: **More info**, **Run anyway**.
3. Choose the folder or ISO of each collection you have. One is enough.
4. Click **Start setup**. The first time it downloads about 0.4 GB of free tools, then it builds every game in a few minutes. The page shows each step and each game in percent; you can use the other pages meanwhile.
5. Play. If the setup stops, starting it again continues where it was.

Everything stays in the launcher's own folder; your copy of the games is only read. All saves are in `saves`, mods go to
`mods/<game>`, screenshots to `screenshots`. **Your saves are in this folder too:** export them on the
Game page before you delete it.

The long part is compiling: each game is about a million lines of C++ that are turned into a Windows program once.
Shaders are not part of it, the game prepares them while it starts.

## Updates

The launcher asks GitHub for a new version at every start. It shows what is new and installs it with one click, after
checking the download. Settings, saves, mods and your built games stay. If an update changes the games themselves, the
Setup page says so and builds them again. You can turn the check off on the Launcher page.
Click the version number at the top right to see every version, previews included, and to change to any of them. Going back
keeps your saves, settings and mods too; the games are then built again.
Started from RecompLauncher, it does not check: RecompLauncher installs the updates then.

## Privacy

The launcher sends no usage data. It only asks GitHub for updates, and loads four covers from there once.

## Translations

A language is one file in [launcher/languages](launcher/languages): English on the left, the translation on the right. The
present ones were made with AI. If something sounds wrong, [say so](https://github.com/xDerApfelx/GoW-Collection-Recomp/issues/new?template=translation.yml), as directly as you like
and in any language; one word is enough. For a new language, copy a file, name it after the
language (`pt.json`) and put it into the same folder: the launcher offers it at once. Whatever is missing appears in English.

## Help and feedback

Found a bug, have a wish, or want to tell us how it runs? The **Support** page in the launcher opens the right form on
GitHub with your PC details filled in. For a problem it also puts a ZIP with the logs on your desktop: drag it into the
form, together with screenshots or a video. Nothing is sent until you submit it. We can only test on an AMD card, so
reports from NVIDIA and Intel are especially welcome.

## Problems

| Message | Meaning |
|---|---|
| ... has never been tested | The copy is another edition. You can try it, see [Other editions](#other-editions). |
| This edition contains a different program | It cannot be built yet. Please report the line that is shown. |
| Several games in this folder | Choose the folder of one collection, not the folder above it. |
| Still encrypted, decrypt the ISO first | The disc encryption is still there, see the table above. |
| A changed program or a different version | The program file was patched, as in some jailbreak copies, or is not version 01.00. |
| A step failed | Report it with the ZIP from the Support page. It holds `work/setup.log`. |
| The picture stutters | Normal at first while shaders are prepared. It gets smooth afterwards. |

## Questions

**Do I need an emulator or a PS3?** No. You need your own copy of the disc as a folder or ISO. [Which copies work](#which-copies-work) lists them.

**Where can I download the games?** Not here, and we do not help with it. Please do not ask in the issues.

**Is God of War III or Ascension included?** No, only the two collections with their four games.

**Does it run on Linux, Steam Deck or a Mac?** Nobody has played it there yet. The setup is prepared for it: with Python 3.12,
`python3 setup.py "/path/to/your/copy"` builds the same Windows programs, and the launcher is meant to run through Proton or Wine.
We have no such PC to play on, so if you try it, please [tell us](https://github.com/xDerApfelx/GoW-Collection-Recomp/issues/new?template=feedback.yml)
how far you got. Wine needs the font Arial or a replacement for it (`winetricks corefonts`), or the launcher closes at once. On a Mac it is even less certain: the games need Direct3D 12 and a processor with AVX2.

**More than 60 FPS?** Up to 240, at the right game speed. 60 is like the original and the safest choice.

**Which graphics settings should I take?** The Graphics page marks the preset that fits your PC.

**Can I use my old saves?** Saves from RPCS3 should fit, but nobody has tested it yet. Saves from a real PS3 are encrypted and do not work. Saves from the PS2 and PSP games do not fit.

## For developers

| Path | Content |
|---|---|
| `setup.py` | everything from your copy to the finished game; needs Python 3.12, which a release brings along |
| `games/` | build project, hooks (`common/`) and `patch_code.py`, which puts them into the translated code |
| `patches/ps3kit.patch` | our changes to the PS3 runtime |
| `launcher/` | launcher in C# (WPF); `games.json` lists the games |
| `tests/` | tests for the setup |
| `check.py`, `hooks/` | stop a push that contains keys, personal data or game files; switch on with `git config core.hooksPath hooks` |
| `work/`, `deps/`, `external/`, `games/*/src`, `games/*/spu` | made on your PC, never committed |

```powershell
python setup.py "D:\God of War Collection" "D:\Volume II.dec.iso"   # what the launcher does
python setup.py --help                          # all options, such as --games gow1
python build-game.py gow1                       # build one game again
.\build-launcher.ps1                            # needs the .NET 9 SDK
.\build-runtime.ps1                             # build the runtime and run its tests
python -m unittest discover tests               # tests of the setup
& ".\God of War Collection.exe" --test out.txt  # tests of the launcher
```

Visual Studio is not needed. Never add game files, decrypted programs or generated code to a pull request.

## Made with AI

Large parts of this project were written with the help of Claude, an AI by Anthropic, and tested by a person on a real PC.

## Credits and licence

Our own code is under the [MIT licence](LICENSE). This project stands on the work of others, above all
[GoW-Ascension-Recomp](https://github.com/bc160201983/GoW-Ascension-Recomp) by BilalReloaded and
[ps3recomp](https://github.com/sp00nznet/ps3recomp) by sp00nznet. Everyone is listed in [CREDITS.md](CREDITS.md).

God of War is a trademark of Sony Interactive Entertainment. This is a private fan project, not connected with or
approved by Sony.
