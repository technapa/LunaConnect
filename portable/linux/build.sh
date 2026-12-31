#!/bin/sh
set -eu
# Run from the repository root with a published framework-dependent core
# and an extracted Microsoft .NET 10 x64 runtime.
core=$1
runtime=$2
edition=$3
case "$edition" in Copy|Full) ;; *) exit 2 ;; esac
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' portable/LunaConnect.Core.csproj)
out=artifacts/distribution/$version
mkdir -p "$out"
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
base=$stage/opt/lunaconnect
mkdir -p "$base/core" "$stage/DEBIAN" "$stage/usr/share/applications" "$stage/usr/share/pixmaps"
cp -R "$runtime" "$base/runtime"
cp "$core"/LunaConnect.Core.* "$base/core/"
info=$("$base/runtime/dotnet" "$base/core/LunaConnect.Core.dll" --build-info </dev/null)
if [ "$info" != "LunaConnect $edition $version" ]; then
    echo "Unexpected engine for $edition $version" >&2
    exit 1
fi
cp assets/LunaConnect.png LICENSE NOTICE.txt SECURITY.md "$base/"
cp assets/LunaConnect.png "$stage/usr/share/pixmaps/lunaconnect.png"
install -m 755 portable/linux/lunaconnect.py "$base/lunaconnect"
cat > "$stage/DEBIAN/control" <<EOF
Package: lunaconnect
Version: $version
Architecture: amd64
Maintainer: TechNapa <technapa@users.noreply.github.com>
Depends: python3, python3-gi, gir1.2-gtk-3.0, gir1.2-webkit2-4.1 (>= 2.40), gstreamer1.0-plugins-good, gstreamer1.0-libav, ffmpeg, iw, libc6, libgcc-s1, libstdc++6, zlib1g, libssl3 | libssl3t64, libicu72 | libicu74 | libicu76 | libicu78
Description: LunaConnect $edition — Wi-Fi transfers from an Insta360 Luna Ultra
EOF
cat > "$stage/usr/share/applications/lunaconnect.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=LunaConnect
Comment=Transfer Luna Ultra media over Wi-Fi
Comment[fr]=Transférer les fichiers de la Luna Ultra en Wi-Fi
Exec=/opt/lunaconnect/lunaconnect
Icon=lunaconnect
Terminal=false
Categories=AudioVideo;Utility;
StartupWMClass=Lunaconnect
EOF
# Files copied from a Windows checkout may otherwise carry write access for everyone.
chmod -R go-w "$stage"
chmod 755 "$stage" "$stage/DEBIAN"
chmod 644 "$stage/DEBIAN/control" "$stage/usr/share/applications/lunaconnect.desktop" "$base/core/"*
dpkg-deb --root-owner-group -Zgzip -z6 --build "$stage" "$out/LunaConnect-$version-linux-amd64-$edition.deb"
