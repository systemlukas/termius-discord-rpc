#!/bin/bash
# Starts the app from the disk image next to a pretend Termius and a pretend Discord: try-macos.sh arm64. Used by the GitHub build.
set -euo pipefail
arch=$1
cd "$(dirname "$0")/.."
note() { echo "::notice title=macOS $arch::$*"; }
hdiutil attach -quiet -nobrowse -mountpoint bin/mnt dist/TermiusRPC-macos-$1.dmg
cp -R bin/mnt/TermiusRPC.app bin/TermiusRPC.app
hdiutil detach -quiet bin/mnt
exe=bin/TermiusRPC.app/Contents/MacOS/TermiusRPC
$exe --snapshot "$PWD/dist/window-macos-$1.png"; test -s dist/window-macos-$1.png; note "window drawn"

fake=bin/Termius.app/Contents/MacOS; mkdir -p $fake
swiftc tests/fake-termius.swift -o $fake/Termius
$fake/Termius "Termius - Test Server" & termius=$!
sleep 3
seen=$($exe --check || true); note "sees: $seen"

# macOS gives its own temp folder to apps, and that is where Discord puts its socket.
python3 tests/fake-discord.py "${TMPDIR}discord-ipc-0" 25 > discord.log & sleep 1
$exe --background & app=$!
sleep 12
kill -0 $app; $exe; kill -0 $app # a second start only opens the window of the first
screencapture -x dist/screen-macos-$1.png || true
kill $app $termius; sleep 1
note "discord: $(tr '\n' ';' < discord.log)"
grep -q hello discord.log
case $seen in
  "Window title: Termius - Test Server") grep -q "Connected to Test Server" discord.log ;;
  *"Screen Recording"*) note "this machine doesn't allow reading titles, so only the hint was tested" ;;
  *) exit 1 ;;
esac
