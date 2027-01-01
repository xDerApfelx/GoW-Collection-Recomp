# Credits

Thank you to everyone whose work made this possible.

## Code we build on

| Project | By | Used for | Licence |
|---|---|---|---|
| [GoW-Ascension-Recomp](https://github.com/bc160201983/GoW-Ascension-Recomp) | BilalReloaded | The PS3 runtime `ps3kit` and its translators, the basis of everything here. The setup downloads it and applies our patch. | [MIT](licenses/GoW-Ascension-Recomp-MIT.txt) |
| [ps3recomp](https://github.com/sp00nznet/ps3recomp) | sp00nznet | The project `ps3kit` itself comes from | [MIT](licenses/ps3recomp-MIT.txt) |
| [FidelityFX SDK](https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK) | AMD | FSR 1, FSR 3.1 and FSR 4 | [MIT](licenses/FidelityFX-MIT.md) |
| [SMAA](https://github.com/iryoku/smaa) | Jorge Jimenez and others | Anti-aliasing | [MIT](licenses/SMAA-MIT.txt) |
| [Cinzel](https://fonts.google.com/specimen/Cinzel) | Natanael Gama | Font of the launcher | [OFL 1.1](licenses/Cinzel-OFL-1.1.txt) |

Inside the downloaded `ps3kit`: the ATRAC3/ATRAC3+ decoder from [PPSSPP](https://github.com/hrydgard/ppsspp) and
FFmpeg (LGPL-2.1) and [stb](https://github.com/nothings/stb) (public domain / MIT).

## Tools the setup downloads

| Tool | Used for | Licence |
|---|---|---|
| [llvm-mingw](https://github.com/mstorsjo/llvm-mingw) | Compiler | Apache-2.0 with LLVM exception and others |
| [FFmpeg](https://ffmpeg.org), builds by [BtbN](https://github.com/BtbN/FFmpeg-Builds) | Movies and sound | LGPL-3.0 |
| [SDL2](https://github.com/libsdl-org/SDL) | Controllers | zlib |
| [Python](https://www.python.org) (inside the release) | Runs the setup | PSF |
| [.NET](https://github.com/dotnet/runtime) (inside the release) | Runs the launcher | MIT |
| [CMake](https://cmake.org), [Ninja](https://ninja-build.org) | Building | BSD-3-Clause, Apache-2.0 |

[RPCS3](https://github.com/RPCS3/rpcs3) (GPL-2.0): its source and wiki explained how the PS3 behaves. The setup decrypts
the program files with `unself.py` from GoW-Ascension-Recomp, a port of RPCS3's code, and reads the public key for it
from RPCS3's source. Neither is part of this repository.

The launcher loads the covers of the four games from the [libretro thumbnails](https://github.com/libretro-thumbnails)
collection. They belong to Sony Interactive Entertainment and are not part of this repository.

## Ideas, no code taken

| Project | By | What we learned from it | Licence |
|---|---|---|---|
| [SpartanPort](https://github.com/FelipePrado0/SpartanPort) | FelipePrado0 | The model for our launcher: layout, pages and options | GPL-2.0 |
| [Ascension-R](https://github.com/rigaz29/Ascension-R) | rigaz29 | Setup from your own copy instead of a finished game | MIT |
| [bloodborne_pc](https://github.com/deadinside28/bloodborne_pc) | deadinside28 | Help pages and checks at the first start | GPL-2.0 |
| [SCSKiller](https://github.com/BlueHeisenberg/SCSKiller) | BlueHeisenberg | How shaders can be prepared to avoid stutter | GPL-3.0 |
| [gowc-pc](https://github.com/Supermedo/gowc-pc) | Supermedo | A hand-made port of God of War 1 and 2 (US disc), proof that it can be done | none given |
| [Recompiled-At-Dawn](https://github.com/FrankHardman/Recompiled-At-Dawn) | FrankHardman | The same for Chains of Olympus and Ghost of Sparta (US disc) | see there |

Is something missing or wrong? Please open an issue.
