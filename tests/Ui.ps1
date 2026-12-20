param([string]$Exe='C:\App\LunaConnect\LunaConnect.exe')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$target=Join-Path $root ('artifacts\ui-'+(Get-Date -Format 'HHmmssfff'))
New-Item -ItemType Directory -Path $target | Out-Null
Write-Output $target
$server=Start-Process -FilePath (Get-Command node.exe).Source -WorkingDirectory $root -ArgumentList 'tests/camera.mjs artifacts/media' -PassThru -WindowStyle Hidden -RedirectStandardOutput "$target\server.log" -RedirectStandardError "$target\server.err"
try {
  $deadline=[Diagnostics.Stopwatch]::StartNew()
  while (!(Select-String -LiteralPath "$target\server.log" -Pattern '^ready$' -Quiet)) {
    if ($server.HasExited -or $deadline.Elapsed.TotalSeconds -ge 10) {
      Get-Content -LiteralPath "$target\server.err"
      throw 'Mock unavailable'
    }
    Start-Sleep -Milliseconds 100
  }
  $info=& "$env:USERPROFILE\.codex\tools\Place-CodexWindow.ps1" -FilePath $Exe -Arguments "--check-ui ""$target"""
  $info | Format-List
  Wait-Process -Id $info.ProcessId -Timeout 45 -ErrorAction SilentlyContinue
  Get-Content "$target\server.log"
  if (Test-Path "$target\error.txt"){Get-Content "$target\error.txt";throw 'UI'}
  if (!(Test-Path "$target\ok.txt")){throw 'UI incomplete'}
  Get-Content "$target\ok.txt"
} finally { if(!$server.HasExited){$server.Kill();$server.WaitForExit()} }
