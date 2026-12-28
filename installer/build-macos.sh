#!/bin/bash
# Builds dist/TermiusRPC-macos-{arm64,x64}.dmg, or only the one given: build-macos.sh arm64. Needs a Mac and the .NET 10 SDK or newer.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/TermiusRPC.csproj)
mkdir -p dist bin
icons=bin/icon.iconset
rm -rf $icons; mkdir $icons
for size in 16 32 128 256; do sips -z $size $size assets/icon.png --out $icons/icon_${size}x$size.png >/dev/null; done
for size in 16 32 128; do sips -z $((size * 2)) $((size * 2)) assets/icon.png --out $icons/icon_${size}x$size@2x.png >/dev/null; done
iconutil -c icns $icons -o bin/icon.icns

for arch in ${1:-arm64 x64}; do
  root=bin/macos-$arch
  app=$root/TermiusRPC.app/Contents
  rm -rf $root; mkdir -p $app/Resources
  dotnet publish src/TermiusRPC.csproj -c Release -r osx-$arch --self-contained true -p:PublishSingleFile=true -p:DebugType=none -o $app/MacOS
  cp bin/icon.icns $app/Resources/icon.icns
  cat > $app/Info.plist <<END
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>TermiusRPC</string>
    <key>CFBundleIdentifier</key><string>com.systemlukas.termiusrpc</string>
    <key>CFBundleExecutable</key><string>TermiusRPC</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleIconFile</key><string>icon</string>
    <key>CFBundleVersion</key><string>$version</string>
    <key>CFBundleShortVersionString</key><string>$version</string>
    <key>LSMinimumSystemVersion</key><string>14.0</string>
    <key>LSUIElement</key><true/>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
END
  # Not an Apple certificate, but Apple Silicon only runs signed code.
  codesign --force --deep --sign - $root/TermiusRPC.app
  codesign --verify --deep --strict $root/TermiusRPC.app
  ln -s /Applications $root/Applications
  # Now and then this fails with "Resource busy" while macOS is still looking at the new files.
  for try in 1 2 3 4 5; do
    hdiutil create -ov -volname "Termius RPC" -srcfolder $root -format UDZO dist/TermiusRPC-macos-$arch.dmg && break
    [ $try -lt 5 ] || exit 1
    sleep 5
  done
done
