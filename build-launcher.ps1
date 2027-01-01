# Builds the launcher: "God of War Collection.exe" in the main folder.
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'   # no usage data to Microsoft
dotnet publish "$r/launcher/src/Launcher.csproj" -c Release -o "$r/build/launcher/out" --nologo -v q
if ($LASTEXITCODE) { throw 'The launcher could not be built.' }
Copy-Item "$r/build/launcher/out/God of War Collection.exe" $r -Force
'Done: God of War Collection.exe'
