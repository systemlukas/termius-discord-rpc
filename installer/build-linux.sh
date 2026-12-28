#!/bin/bash
# Builds dist/termius-rpc_VERSION_amd64.deb and dist/TermiusRPC-linux-x64.tar.gz. Needs the .NET 10 SDK or newer.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/TermiusRPC.csproj)
# SKIP_PUBLISH=1 packages what is already in bin/linux.
if [ -z "${SKIP_PUBLISH:-}" ]; then
  rm -rf bin/linux
  dotnet publish src/TermiusRPC.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -o bin/linux
fi
mkdir -p dist
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT

app=$work/deb/opt/termius-rpc
install -d "$app" "$work/deb/usr/bin" "$work/deb/DEBIAN"
install -m644 bin/linux/*.so "$app"
install -m755 bin/linux/TermiusRPC "$app"
install -Dm644 assets/icon.png "$work/deb/usr/share/icons/hicolor/256x256/apps/termius-rpc.png"
install -Dm644 LICENSE "$work/deb/usr/share/doc/termius-rpc/copyright"
ln -s /opt/termius-rpc/TermiusRPC "$work/deb/usr/bin/termius-rpc"
install -d "$work/deb/usr/share/applications"
cat > "$work/deb/usr/share/applications/termius-rpc.desktop" <<END
[Desktop Entry]
Type=Application
Name=Termius RPC
Comment=Shows what you're doing in Termius on Discord
Exec=/opt/termius-rpc/TermiusRPC
Icon=termius-rpc
Terminal=false
Categories=Network;
StartupWMClass=TermiusRPC
END
cat > "$work/deb/DEBIAN/control" <<END
Package: termius-rpc
Version: $version
Architecture: amd64
Maintainer: SystemLukas <noreply@localhost>
Depends: libc6, libstdc++6, libx11-6, libice6, libsm6, libfontconfig1
Section: net
Priority: optional
Homepage: https://github.com/systemlukas/termius-discord-rpc
Description: Discord Rich Presence for Termius
 Shows what you're doing in Termius on your Discord profile,
 without giving away your servers.
END
chmod 644 "$work/deb/usr/share/applications/termius-rpc.desktop"
dpkg-deb --root-owner-group -b "$work/deb" "dist/termius-rpc_${version}_amd64.deb"

cp -r "$app" "$work/TermiusRPC"
tar -czf dist/TermiusRPC-linux-x64.tar.gz --owner=0 --group=0 -C "$work" TermiusRPC
