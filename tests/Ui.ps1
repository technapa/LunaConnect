param([switch]$CopyOnly,[string]$Media='artifacts/media',[switch]$CameraActions)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$variant=if($CopyOnly){'Copy'}else{'Private'}
$out=Join-Path $root "artifacts\Harness-$variant"
$exe=Join-Path $out 'LunaConnect.UIHarness.exe'
$enableMoves=(!$CopyOnly).ToString().ToLowerInvariant()
dotnet publish "$root\src\LunaConnect.csproj" -c Release --no-restore -p:UiHarness=true "-p:PrivateMoves=$enableMoves" -o $out --nologo
if($LASTEXITCODE){throw 'UI harness'}
$target=Join-Path $root ('artifacts\ui-'+(Get-Date -Format 'HHmmssfff'))
New-Item -ItemType Directory -Path $target | Out-Null
if ($CameraActions) { New-Item -ItemType File -Path "$target\camera-actions" | Out-Null }
Write-Output $target
$server=Start-Process -FilePath (Get-Command node.exe).Source -WorkingDirectory $root -ArgumentList "tests/camera.mjs `"$Media`"" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$target\server.log" -RedirectStandardError "$target\server.err"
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
  if ($CopyOnly -and (Select-String -Quiet -Path "$target\server.log" -Pattern '^removed ')){throw 'Unexpected delete'}
  Get-Content "$target\ok.txt"
} finally { if(!$server.HasExited){$server.Kill();$server.WaitForExit()} }
