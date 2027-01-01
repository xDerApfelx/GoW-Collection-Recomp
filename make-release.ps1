# Packs a release that needs nothing else installed: the repository, the launcher with .NET inside, and Python.
# No game files. Runs on GitHub, see .github/workflows/build.yml.
param([string]$Tag)
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot; $out = "$r/build/release"
$version = ([xml](Get-Content "$r/launcher/src/Launcher.csproj")).Project.PropertyGroup.Version | Where-Object { $_ }
if ($Tag -and $Tag -ne "v$version") { throw "Launcher.csproj has version $version, not $Tag." }
$name = "GoW-Collection-Recomp-$version"
$notes = [regex]::Match((Get-Content "$r/CHANGELOG.md" -Raw -Encoding UTF8), "(?ms)^## $([regex]::Escape($version))\s*`$(.*?)(?=^## |\z)").Groups[1].Value.Trim()
if (!$notes) { throw "CHANGELOG.md has nothing about $version." }
if (Test-Path $out) { Remove-Item $out -Recurse }
New-Item -ItemType Directory $out | Out-Null
[IO.File]::WriteAllText("$out/notes.md", $notes)

dotnet publish "$r/launcher/src/Launcher.csproj" -c Release -o "$out/launcher" --nologo -v q -p:SelfContained=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
if ($LASTEXITCODE) { throw 'The launcher could not be built.' }

$url = 'https://www.python.org/ftp/python/3.13.17/python-3.13.17-embeddable-amd64.zip'
Invoke-WebRequest $url -OutFile "$out/python.zip" -UseBasicParsing
if ((Get-FileHash "$out/python.zip").Hash -ne '0ba1ee4bfcbdc3a559d27e2e9ce76d04a7839947a23f46375872c755c0d463b8') { throw 'Python has a different checksum.' }
Expand-Archive "$out/python.zip" "$out/python"
Remove-Item "$out/python/*._pth"   # with this file, scripts could not import the modules next to them

$files = @("--add-file=$out/launcher/God of War Collection.exe", "--prefix=$name/deps/python/") + @(Get-ChildItem "$out/python" -File | ForEach-Object { "--add-file=$($_.FullName)" })
git -C $r archive --format=zip "--prefix=$name/" @files "--prefix=$name/" -o "$out/$name.zip" HEAD
if ($LASTEXITCODE) { throw 'The package could not be made.' }
"Done: $out/$name.zip ($([int]((Get-Item "$out/$name.zip").Length / 1MB)) MB)"
