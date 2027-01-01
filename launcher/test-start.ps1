# Uses the finished launcher like a player: every page, one setting, then starts and ends the games one after another.
param([string[]]$Games = @('gow1', 'gow2', 'coo', 'gos'), [int]$Seconds = 30, [string]$Display = 'Window', [switch]$FunctionsOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -Name U -Namespace W -MemberDefinition @'
[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr h, out uint p);
[DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, System.IntPtr e);
[DllImport("user32.dll")] public static extern bool PostMessageW(System.IntPtr h, uint m, System.IntPtr w, System.IntPtr l);
'@
$r = Split-Path $PSScriptRoot
$env:GOW_SETTINGS = "$r\build\launcher\test-settings.json"; $env:AUDIO_MUTE = '1'
[void](New-Item -ItemType Directory -Force (Split-Path $env:GOW_SETTINGS)); Remove-Item $env:GOW_SETTINGS -ErrorAction SilentlyContinue
$A = [Windows.Automation.AutomationElement]; $names = @{ gow1 = 'God of War'; gow2 = 'God of War II'; coo = 'Chains of Olympus'; gos = 'Ghost of Sparta' }
function Find($name, $sek = 8) {
  for ($i = 0; $i -lt $sek * 10; $i++) {
    $f = $A::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition $A::ProcessIdProperty, $p.Id))
    if ($f) { $e = $f.FindFirst('Descendants', (New-Object Windows.Automation.AndCondition (New-Object Windows.Automation.PropertyCondition $A::NameProperty, $name), (New-Object Windows.Automation.NotCondition (New-Object Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([Windows.Automation.ControlType]::Text))))); if ($e) { return $e } }
    Start-Sleep -Milliseconds 100
  }
  throw "Not found: $name"
}
function Click($name) { (Find $name).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 400 }
function Choose($field, $value) {
  (Find $field).GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 300
  $e = (Find $field).FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition $A::NameProperty, $value))
  $e.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 500
}
if ($FunctionsOnly) { return }
$p = Start-Process "$r\God of War Collection.exe" -ArgumentList 'test' -PassThru
try {
  foreach ($s in 'Graphics', 'Performance', 'Game', 'Cheats', 'Controls', 'Trophies', 'Mods', 'Support', 'Launcher') { Click $s }
  Click 'Graphics'
  if ($Display -eq 'Window') { Choose 'Display mode' 'Window'; Choose 'Window size' "1280 $([char]0xD7) 720" }
  (Find 'Show in the game').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500
  $w = Get-Content $env:GOW_SETTINGS -Raw | ConvertFrom-Json; "Settings: display=$($w.display) window=$($w.window) fps=$($w.fps)"
  Click 'Home'
  foreach ($s in $Games) {
    Click $names[$s]; $before = @(Get-ChildItem "$r\screenshots" -Filter *.png -ErrorAction SilentlyContinue).Count
    Click 'PLAY'; Start-Sleep $Seconds
    $g = Get-Process $s -ErrorAction SilentlyContinue
    if (-not $g) { "$s ERROR: not running"; continue }
    [uint32]$v = 0; [void][W.U]::GetWindowThreadProcessId([W.U]::GetForegroundWindow(), [ref]$v)
    if ($v -eq $g.Id) { [W.U]::keybd_event(0x7B, 0, 0, 0); Start-Sleep -Milliseconds 120; [W.U]::keybd_event(0x7B, 0, 2, 0); Start-Sleep 3 }   # F12 only while the game is in front
    $after = @(Get-ChildItem "$r\screenshots" -Filter *.png -ErrorAction SilentlyContinue).Count
    foreach ($m in 0x100, 0x101) { [void][W.U]::PostMessageW($g.MainWindowHandle, $m, 0x1B, 0) }
    $gone = $g.WaitForExit(10000); Start-Sleep 2
    "$s : in front=$($v -eq $g.Id) screenshots=+$($after - $before) ended with Esc=$gone code=$($g.ExitCode)"
    if (-not $gone) { Stop-Process -Id $g.Id }
    [void](Find 'PLAY' 5)
  }
} finally { if (-not $p.HasExited) { [void]$p.CloseMainWindow(); if (-not $p.WaitForExit(4000)) { Stop-Process -Id $p.Id } } }
