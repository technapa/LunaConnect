# Run after collecting the packages built on each platform.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$version=([xml](Get-Content "$root\src\LunaConnect.csproj" -Raw)).Project.PropertyGroup.Version
$desktop=([xml](Get-Content "$root\portable\LunaConnect.Core.csproj" -Raw)).Project.PropertyGroup.Version
if ($version -ne $desktop -or $version -notmatch '^\d+\.\d+\.\d+$') {throw 'Inconsistent versions'}
$dist=Join-Path $root "artifacts\distribution\$version"
$checks=foreach ($edition in 'Copy','Full') {
    foreach ($suffix in "win-x64-$edition.zip","macos-arm64-$edition.zip","linux-amd64-$edition.deb") {
        $name="LunaConnect-$version-$suffix"
        $path=Join-Path $dist $name
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$name
        }
    }
}
if (!$checks) {throw 'No release packages'}
$checks | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
$checks
