<#
.SYNOPSIS
    Checks where Ctrl+Win dictation goes (docs/specs/dictation.md, "Insertion") on real windows.
.DESCRIPTION
    Opens three small test windows: Edit Lab (a text box, tests/EditingLab/edit-host.ps1), No Text Lab (a file list,
    tests/EditingLab/no-text-host.ps1) and No Paste Lab (a slider, no-paste-host.ps1). It brings Edit Lab to the front
    and runs dictation-lab.selftest.txt through VoiceAssistant.exe --self-test: transcripts are scripted (no microphone),
    and the two Ctrl+Win taps are simulated, window switches in between included.
      D1  dictation into a text box is typed, and the status says "Typed into ..."
      D2  another window in front when the text is ready: nothing typed, kept for Paste last dictation, and said so
      D4  Paste last dictation into the text box afterwards types it
      D3  a list in focus (no text box): saved on the idea board
      D5  a slider in focus (nothing takes a paste): after about 3 s, saved on the idea board
    The self-test keeps its own idea board in memory; your board.json is still backed up first and restored afterwards.
    The text is pasted through the clipboard, and your clipboard is put back after each paste. Voice Assistant must not
    be running. Run it while you're not using the PC: it switches windows and types, and stops at the first failed check.
.EXAMPLE
    .\tests\DictationLab\run.ps1 -Exe .\src\VoiceAssistant.App\bin\Release\net10.0-windows\win-arm64\VoiceAssistant.exe
#>
param([Parameter(Mandatory)] [string] $Exe)

$ErrorActionPreference = 'Stop'

# Windows only lets the process that produced the last input change the foreground window. Tap an unassigned key (F24)
# first, and refuse to run unless the test window really is in front (otherwise the dictation could go to your windows).
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class DictationLabWindow {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  public static int ProcessOf(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); return (int)pid; }
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  public static bool BringToFront(IntPtr h) {
    for (int i = 0; i < 5; i++) {
      keybd_event(0x87, 0, 0, UIntPtr.Zero); keybd_event(0x87, 0, 2, UIntPtr.Zero);
      ShowWindow(h, 9); SetForegroundWindow(h);
      System.Threading.Thread.Sleep(300);
      if (GetForegroundWindow() == h) return true;
    }
    return false;
  }
}
"@

function Wait-LabWindow([string] $title) {
    for ($i = 0; $i -lt 60; $i++) {
        $window = [DictationLabWindow]::FindWindow([NullString]::Value, $title) # $null would arrive as "", a class name
        if ($window -ne [IntPtr]::Zero) { return $window }
        Start-Sleep -Milliseconds 250
    }
    return [IntPtr]::Zero
}

$here = $PSScriptRoot
$editingLab = Join-Path (Split-Path $here) 'EditingLab'
$boardFile = Join-Path $env:APPDATA 'VoiceAssistant\board.json'
$backup = "$boardFile.dictationlab-backup"
$hosts = @()

if (Get-Process VoiceAssistant -ErrorAction SilentlyContinue) { throw 'Voice Assistant is running; exit it first (tray › Exit).' }
if (Test-Path $boardFile) { Copy-Item $boardFile $backup -Force }
Remove-Item $boardFile -ErrorAction SilentlyContinue
try {
    # pwsh hides its own console; the test forms themselves are shown normally.
    $hosts = foreach ($hostScript in (Join-Path $editingLab 'edit-host.ps1'), (Join-Path $editingLab 'no-text-host.ps1'), (Join-Path $here 'no-paste-host.ps1')) {
        Start-Process pwsh -ArgumentList "-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$hostScript`"" -PassThru
    }

    foreach ($title in 'No Paste Lab', 'No Text Lab', 'Edit Lab') {
        if ((Wait-LabWindow $title) -eq [IntPtr]::Zero) { throw "The test window '$title' didn't open; nothing was run." }
    }

    $edit = Wait-LabWindow 'Edit Lab'
    if (-not [DictationLabWindow]::BringToFront($edit)) {
        $owner = (Get-Process -Id ([DictationLabWindow]::ProcessOf([DictationLabWindow]::GetForegroundWindow())) -ErrorAction SilentlyContinue).ProcessName
        throw "The test window could not be brought to the front (in front: $owner); nothing was run."
    }

    $out = Join-Path $env:TEMP 'va-dictationlab.out.txt'
    Remove-Item $out -ErrorAction SilentlyContinue
    $p = Start-Process $Exe -ArgumentList "--self-test `"$(Join-Path $here 'dictation-lab.selftest.txt')`" `"$out`"" -PassThru
    if (-not $p.WaitForExit(240000)) { Stop-Process -Id $p.Id; throw 'self-test timed out' }
    $lines = Get-Content $out
    $lines
    $pass = @($lines | Where-Object { $_ -match '^\s+PASS' }).Count
    $fail = @($lines | Where-Object { $_ -match '^\s+FAIL' }).Count
    Write-Host "`n$pass passed, $fail failed" -ForegroundColor $(if ($fail -eq 0 -and $pass -gt 0) { 'Green' } else { 'Red' })
}
finally {
    foreach ($labHost in $hosts) { if ($labHost -and -not $labHost.HasExited) { Stop-Process -Id $labHost.Id } }
    Remove-Item $boardFile -ErrorAction SilentlyContinue
    if (Test-Path $backup) { Move-Item $backup $boardFile -Force }
}
