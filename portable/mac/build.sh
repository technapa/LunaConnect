#!/bin/bash
set -eo pipefail
# Run on Apple Silicon from the source root. Supply the official extracted runtime.
runtime=$1
edition=$2
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' portable/LunaConnect.Core.csproj)
out="$PWD/artifacts/distribution/$version"
mkdir -p "$out"
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
app="$stage/LunaConnect.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources/core"
resources="$app/Contents/Resources"
copy=false
flags=()
harness=false
case "$edition" in
  Copy) copy=true ;;
  Full) ;;
  TestCopy) copy=true; harness=true; flags=(-D HARNESS) ;;
  Test) harness=true; flags=(-D HARNESS) ;;
  *) exit 2 ;;
esac
dotnet publish portable/LunaConnect.Core.csproj -c Release -o "$resources/core" -p:CopyOnly="$copy" -p:UiHarness="$harness"
cp -R "$runtime" "$resources/runtime"
if [[ $harness == false ]]; then
  info=$("$resources/runtime/dotnet" "$resources/core/LunaConnect.Core.dll" --build-info </dev/null)
  [[ "$info" == "LunaConnect $edition $version" ]] || { echo "Unexpected engine for $edition $version" >&2; exit 1; }
fi
cp LICENSE NOTICE.txt SECURITY.md "$resources/"
xcrun swiftc -O -target arm64-apple-macos15.0 -parse-as-library portable/mac/Preview.swift -o "$app/Contents/MacOS/LunaPreview"
xcrun swiftc -O -target arm64-apple-macos15.0 "${flags[@]}" portable/mac/main.swift -o "$app/Contents/MacOS/LunaConnect"
mkdir "$stage/LunaConnect.iconset"
for size in 16 32 128 256 512; do
  for scale in 1 2; do
    suffix=''
    if [[ $scale == 2 ]]; then suffix=@2x; fi
    sips -z $((size*scale)) $((size*scale)) assets/LunaConnect.png --out "$stage/LunaConnect.iconset/icon_${size}x$size$suffix.png" >/dev/null
  done
done
iconutil -c icns "$stage/LunaConnect.iconset" -o "$resources/LunaConnect.icns"
cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>LunaConnect</string>
<key>CFBundleName</key><string>LunaConnect</string>
<key>CFBundleDisplayName</key><string>LunaConnect $edition</string>
<key>CFBundleIdentifier</key><string>com.technapa.LunaConnect</string>
<key>CFBundleIconFile</key><string>LunaConnect</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>$version</string>
<key>CFBundleVersion</key><string>$version</string>
<key>LSMinimumSystemVersion</key><string>15.0</string>
<key>NSHighResolutionCapable</key><true/>
<key>NSLocalNetworkUsageDescription</key><string>Transférer les médias de votre Luna Ultra en Wi-Fi. Transfer media from your Luna Ultra over Wi-Fi.</string>
</dict></plist>
EOF
codesign --force --sign - "$app/Contents/MacOS/LunaPreview"
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
if [[ $harness == true ]]; then
  "$app/Contents/MacOS/LunaConnect"
else
  ditto -c -k --keepParent "$app" "$out/LunaConnect-$version-macos-arm64-$edition.zip"
fi
