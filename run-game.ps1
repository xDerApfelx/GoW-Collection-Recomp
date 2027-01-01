# Starts a built game: .\run-game.ps1 gow1 [-Seconds 40]
# -Seconds ends exactly this program after the given time (for tests).
param([string]$Game = 'gow1', [int]$Seconds = 0, [hashtable]$Set = @{})
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot
$data = Get-Content "$r\launcher\games.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$info = $data.games.$Game
if (-not $info) { throw "Unknown game: $Game" }
foreach ($d in "$r\work\hdd0\$Game", "$r\work\hdd1\$Game", "$r\work\run\$Game") { New-Item -ItemType Directory -Force $d | Out-Null }
$vars = @{
    PS3_VFS_ROOT  = "$r\work\disc\$($info.disc)"
    PS3_HDD0_ROOT = "$r\work\hdd0\$Game"
    PS3_HDD1_ROOT = "$r\work\hdd1\$Game"
    PS3_SYS_LANG  = '1'     # English
    RSX_W         = "$($info.width)"   # size of the picture the game itself draws
    RSX_H         = "$($info.height)"
}
foreach ($p in $data.environment.PSObject.Properties) { $vars[$p.Name] = $p.Value }   # also used by the launcher
foreach ($k in $Set.Keys) { $vars[$k] = $Set[$k] }
foreach ($k in $vars.Keys) { Set-Item "env:$k" $vars[$k] }
$log = "$r\work\run\$Game"
$p = Start-Process "$r\build\$Game\$Game.exe" "`"$r\work\elf\$($info.elf)`"" -WorkingDirectory $log -PassThru -RedirectStandardOutput "$log\out.log" -RedirectStandardError "$log\err.log"
$null = $p.Handle   # ExitCode stays empty otherwise
if ($Seconds) {
    if (-not $p.WaitForExit($Seconds * 1000)) { $p.Kill(); $p.WaitForExit(); "Ended after $Seconds s (still running)"; return }
} else { $p.WaitForExit() }
'Ended by itself, code 0x{0:X8}' -f $p.ExitCode
