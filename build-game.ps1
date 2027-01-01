# Builds one game of the collection: .\build-game.ps1 gow1
param([string]$Game = 'gow1', [switch]$Configure)
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot -replace '\\', '/'
$env:PATH = "$r/deps/llvm-mingw/bin;$r/deps/cmake/bin;$r/deps/ninja;$env:PATH"
$python = if ($env:GOW_PYTHON) { $env:GOW_PYTHON } elseif (Test-Path "$r/deps/python/python.exe") { "$r/deps/python/python.exe" } else { (Get-Command python).Source }
$python = $python -replace '\\', '/'
$cache = "$r/build/$Game/CMakeCache.txt"   # from another place or another Python: start over
if (Test-Path $cache) {
    $known = Get-Content -LiteralPath $cache -Encoding UTF8
    if ($known -notcontains "CMAKE_HOME_DIRECTORY:INTERNAL=$r/games" -or -not ($known -like "*Python3_EXECUTABLE*=*" | Where-Object { $_.EndsWith("=$python") })) { Remove-Item -LiteralPath $cache, "$r/build/$Game/build.ninja" -ErrorAction SilentlyContinue }
}
if ($Configure -or -not (Test-Path "$r/build/$Game/build.ninja")) {
    cmake -S "$r/games" -B "$r/build/$Game" -G Ninja "-DGAME=$Game" "-DCMAKE_TOOLCHAIN_FILE=$r/cmake/llvm-mingw.cmake" -DCMAKE_BUILD_TYPE=Release "-DCMAKE_C_FLAGS_RELEASE=-O2 -DNDEBUG" "-DCMAKE_CXX_FLAGS_RELEASE=-O2 -DNDEBUG" -DPS3RECOMP_FFMPEG_RUNTIME=ON "-DPS3RECOMP_FFMPEG_INCLUDE_DIR=$r/deps/ffmpeg/include" -DPS3RECOMP_PAD_SDL2=ON "-DSDL2_DIR=$r/deps/SDL2-2.32.10/cmake" "-DPython3_EXECUTABLE=$python"
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
& $python "$r/games/patch_code.py" $Game
if ($LASTEXITCODE) { exit $LASTEXITCODE }
# The large translated files need 2-4 GB of RAM each.
$jobs = [int][Math]::Max(1, [Math]::Min([Math]::Min(7, $env:NUMBER_OF_PROCESSORS), [Math]::Floor((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 4GB)))
"jobs $jobs"   # setup.py reads this
ninja -C "$r/build/$Game" -j $jobs -k 0 $Game
if ($LASTEXITCODE) { exit $LASTEXITCODE }
foreach ($f in "ffmpeg/bin/avcodec-63.dll", "ffmpeg/bin/avutil-61.dll", "ffmpeg/bin/swresample-7.dll", "SDL2-2.32.10/lib/x64/SDL2.dll") {
    $from = [IO.FileInfo]"$r/deps/$f"; $to = [IO.FileInfo]"$r/build/$Game/$($from.Name)"
    if (-not $to.Exists -or $to.Length -ne $from.Length -or $to.LastWriteTimeUtc -ne $from.LastWriteTimeUtc) { Copy-Item $from.FullName $to.FullName }   # the same file may be in use
}
Set-Content "$r/build/$Game/built" (Get-Date -Format s)   # the launcher offers to build again when its sources are newer
