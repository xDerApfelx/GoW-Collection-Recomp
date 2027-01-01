# Builds the PS3 runtime (ps3kit) with llvm-mingw and runs its tests.
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot -replace '\\', '/'
# The test videos need libx264, which deps/ffmpeg (LGPL) lacks: use the system's FFmpeg for those.
# Decoding still uses the DLLs from deps/ffmpeg.
$x264 = Get-Command ffmpeg -ErrorAction SilentlyContinue
$gen = @(if ($x264) { "-DPS3RECOMP_FFMPEG_EXECUTABLE=$($x264.Source -replace '\\','/')" } else { Write-Warning 'No FFmpeg with libx264 in PATH: the video tests will fail.' })
$env:PATH = "$r/deps/llvm-mingw/bin;$r/deps/cmake/bin;$r/deps/ninja;$r/deps/ffmpeg/bin;$env:PATH"
cmake -S "$r/external/GoW-Ascension-Recomp/ps3kit" -B "$r/build/ps3kit" -G Ninja "-DCMAKE_TOOLCHAIN_FILE=$r/cmake/llvm-mingw.cmake" -DCMAKE_BUILD_TYPE=Release -DPS3RECOMP_BUILD_TESTS=ON -DPS3RECOMP_FFMPEG_RUNTIME=ON "-DPS3RECOMP_FFMPEG_INCLUDE_DIR=$r/deps/ffmpeg/include" @gen
if ($LASTEXITCODE) { exit $LASTEXITCODE }
ninja -C "$r/build/ps3kit" -j 12
if ($LASTEXITCODE) { exit $LASTEXITCODE }
ctest --test-dir "$r/build/ps3kit" -j 6 --timeout 90 --output-on-failure
exit $LASTEXITCODE
