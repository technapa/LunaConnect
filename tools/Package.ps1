# Windows distribution via GitHub Releases. No network publication or signing.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$project=Join-Path $root 'src\LunaConnect.csproj'
$version=([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') {throw 'Invalid version'}
$copy=Join-Path $root 'artifacts\Copy'
$dist=Join-Path $root "artifacts\distribution\$version"
New-Item -ItemType Directory -Force -Path $dist | Out-Null
dotnet restore $project --locked-mode
if($LASTEXITCODE){throw 'Locked restore failed'}
dotnet publish $project -c Release --no-restore -p:PrivateMoves=false -p:UiHarness=false -o $copy --nologo
if($LASTEXITCODE){throw 'Copy edition build failed'}
& "$PSScriptRoot\Publish.ps1"
$checks=@()
foreach ($edition in 'Copy','Full') {
    $bin=if ($edition -eq 'Copy') {$copy} else {Join-Path $root 'artifacts\Release'}
    $exe=Get-Item -LiteralPath (Join-Path $bin 'LunaConnect.exe')
    if ($exe.VersionInfo.ProductName -ne "LunaConnect $edition" -or
        $exe.VersionInfo.FileVersion -ne "$version.0") {throw "Wrong build for $edition"}
    $name="LunaConnect-$version-win-x64-$edition"
    $stage=Join-Path $root ('artifacts\pack-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage | Out-Null
    Copy-Item -LiteralPath $exe.FullName -Destination $stage
    foreach($doc in 'LICENSE','NOTICE.txt','SECURITY.md','docs\START-HERE.txt','docs\third-party\WebView2-LICENSE.txt','docs\third-party\WebView2-NOTICE.txt','docs\third-party\CsWinRT-LICENSE.txt'){
        Copy-Item -LiteralPath (Join-Path $root $doc) -Destination $stage
    }
    $intro=Join-Path $stage 'START-HERE.txt'
    (Get-Content $intro -Raw).Replace('@EDITION@',$edition).Replace('@VERSION@',$version) | Set-Content $intro -Encoding utf8 -NoNewline
    $archive=Join-Path $dist "$name.zip"
    $temp=Join-Path $root ('artifacts\'+[guid]::NewGuid().ToString('N')+'.zip')
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$temp)
    $extract=Join-Path $root ('artifacts\verify-'+[guid]::NewGuid().ToString('N'))
    [IO.Compression.ZipFile]::ExtractToDirectory($temp,$extract)
    $entries=Get-ChildItem -LiteralPath $extract -File
    if ($entries.Count -ne 8) {throw 'Unexpected file count'}
    foreach ($entry in $entries) {
        if ((Get-FileHash $entry.FullName).Hash -ne (Get-FileHash (Join-Path $stage $entry.Name)).Hash) {throw $entry.Name}
    }
    if ((Get-FileHash "$extract\LunaConnect.exe").Hash -ne (Get-FileHash $exe.FullName).Hash) {throw 'Executable mismatch'}
    Copy-Item -LiteralPath $temp -Destination $archive -Force
    $checks+=((Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant()+'  '+$name+'.zip')
}
$checks | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
$checks
