#!/bin/bash
# Starts the app from the disk image next to a pretend Termius and a pretend Discord: try-macos.sh arm64. Used by the GitHub build.
set -euo pipefail
arch=$1
cd "$(dirname "$0")/.."
# If something hangs, say where: the last commands, and what the app is doing right now.
exec 2> trace.log; PS4='+$SECONDS '; set -x
publish() { echo; echo "::error title=$1::$(tail -${3:-40} "$2" | cut -c1-220 | awk '{printf "%s%%0A", $0}')"; }
(
  sleep 90
  ls -la dist >&2; publish "Stuck at" trace.log 25
  ps -axo pid,etime,stat,command | grep -E 'Termius|hdiutil|swiftc|screencapture|fake-' | grep -v grep > ps.log; publish Processes ps.log
  for id in $(pgrep -x TermiusRPC); do sample $id 1 -file sample.log >/dev/null 2>&1; grep -A45 'Call graph' sample.log > top.log; publish "App $id" top.log 45; done
  pkill -9 -x TermiusRPC; pkill -9 -x Termius; kill -9 $$
) & watchdog=$!
trap '[ $? = 0 ] || publish "Failed at" trace.log 25; pkill -P $watchdog; kill $watchdog 2>/dev/null; pkill -9 -x TermiusRPC; pkill -9 -x Termius; true' EXIT
note() { echo "::notice title=macOS $arch::$*"; }
mkdir -p bin/mnt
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
