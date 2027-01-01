# Checks: reassigning a key, and "close the launcher on start" including finding the running game again.
param([string]$Part = 'keys')
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\test-start.ps1" -Games @() -FunctionsOnly
function Go { $script:p = Start-Process "$r\God of War Collection.exe" -ArgumentList 'test' -PassThru; [void](Find 'Controls') }
if ($Part -eq 'keys') {
  Go; Click 'Controls'; Click 'W'
  [uint32]$v = 0; [void][W.U]::GetWindowThreadProcessId([W.U]::GetForegroundWindow(), [ref]$v)
  if ($v -eq $p.Id) { [W.U]::keybd_event(0x5A, 0, 0, 0); [W.U]::keybd_event(0x5A, 0, 2, 0); Start-Sleep 1; [void](Find 'Z'); "Key: $((Get-Content $env:GOW_SETTINGS -Raw | ConvertFrom-Json).'key.ls_up') (should be Z)" } else { 'Key: skipped, the launcher is not in front' }
} else {
  Go; Click 'Launcher'; Choose 'When a game starts' 'Close the launcher'; Click 'Graphics'; Choose 'Display mode' 'Window'; Click 'PLAY'
  "Launcher closed: $($p.WaitForExit(5000))"; Start-Sleep 8; $g = Get-Process gow1; "Game keeps running: $(-not $g.HasExited)"
  Go; [void](Find 'QUIT'); 'New launcher finds the running game: yes'
  foreach ($m in 0x100, 0x101) { [void][W.U]::PostMessageW($g.MainWindowHandle, $m, 0x1B, 0) }
  "Game ended: $($g.WaitForExit(10000))"; [void](Find 'PLAY'); 'Launcher ready again: yes'
}
[void]$p.CloseMainWindow(); if (-not $p.WaitForExit(4000)) { Stop-Process -Id $p.Id }
