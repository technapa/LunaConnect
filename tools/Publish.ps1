$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$stage=Join-Path $root 'artifacts\Release'
$dest='C:\App\LunaConnect'
$exe=Join-Path $dest 'LunaConnect.exe'
if (Get-Process -Name LunaConnect -ErrorAction SilentlyContinue) {throw 'Fermer LunaConnect après les transferts en cours.'}
dotnet restore "$root\src\LunaConnect.csproj" --locked-mode
if ($LASTEXITCODE) {throw 'NuGet'}
dotnet publish "$root\src\LunaConnect.csproj" -c Release --no-restore -p:PrivateMoves=true -o $stage --nologo
if ($LASTEXITCODE) {throw 'Compilation impossible'}
if (Test-Path -LiteralPath $exe) {
    $backup=Join-Path $root ('artifacts\backups\'+(Get-Date -Format yyyyMMddHHmmssfff))
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    Copy-Item -LiteralPath $exe -Destination $backup
}
New-Item -ItemType Directory -Path $dest -Force | Out-Null
Copy-Item -LiteralPath "$stage\LunaConnect.exe" -Destination $exe -Force
if ((Get-FileHash $exe).Hash -ne (Get-FileHash "$stage\LunaConnect.exe").Hash){throw 'Publication différente'}
Get-FileHash $exe
