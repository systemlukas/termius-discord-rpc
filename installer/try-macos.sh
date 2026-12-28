#!/bin/bash
# Starts the app from the disk image next to a pretend Termius and a pretend Discord: try-macos.sh arm64. Used by the GitHub build.
# Each part runs on its own, so one failure doesn't hide the others.
set -uo pipefail
arch=$1; failed=0
cd "$(dirname "$0")/.."
say() { echo; echo "::$1 title=$2 $arch::$(tail -${4:-40} "$3" | cut -c1-200 | awk '{printf "%s%%0A", $0}')"; }
fail() { failed=1; say error "$1" "$2"; }
# limited SECONDS LOG COMMAND...: 0 if it ends by itself in time, otherwise records what it is doing and stops it.
limited() {
  local seconds=$1 log=$2; shift 2
  "$@" > "$log" 2>&1 & local id=$!
  while [ $seconds -gt 0 ] && kill -0 $id 2>/dev/null; do sleep 1; seconds=$((seconds - 1)); done
  if kill -0 $id 2>/dev/null; then echo "still running, stopped" >> "$log"; kill -9 $id; return 1; fi
  wait $id
}

mkdir -p bin/mnt
hdiutil attach -quiet -nobrowse -mountpoint bin/mnt dist/TermiusRPC-macos-$arch.dmg
cp -R bin/mnt/TermiusRPC.app bin/TermiusRPC.app
hdiutil detach -quiet bin/mnt
exe=bin/TermiusRPC.app/Contents/MacOS/TermiusRPC

fake=bin/Termius.app/Contents/MacOS; mkdir -p $fake
swiftc tests/fake-termius.swift -o $fake/Termius
$fake/Termius "Termius - Test Server" & termius=$!
sleep 3

limited 15 check.log $exe --check; say notice "Sees" check.log
grep -qE 'Window title: Termius - Test Server|Screen Recording' check.log || fail "Termius not seen" check.log

limited 20 snapshot.log $exe --snapshot "$PWD/dist/window-macos-$arch.png" && [ -s dist/window-macos-$arch.png ] || fail "Window not drawn" snapshot.log

# macOS gives its own temp folder to apps, and that is where Discord puts its socket.
python3 tests/fake-discord.py "${TMPDIR}discord-ipc-0" 25 > discord.log 2>&1 & sleep 1
$exe --background > app.log 2>&1 & app=$!
sleep 10
# A second start only opens the window of the first.
limited 10 second.log $exe || fail "Second start" second.log
sleep 2
kill -0 $app || fail "App ended" app.log
screencapture -x dist/screen-macos-$arch.png & sleep 3
# Small enough to look at in the build's messages.
sips -s format jpeg -s formatOptions 45 -Z 760 dist/screen-macos-$arch.png --out screen.jpg >/dev/null 2>&1 && echo "::notice title=Screen $arch::$(base64 -i screen.jpg | tr -d '\n')"
kill $app; sleep 2; kill -9 $app $termius 2>/dev/null
say notice "App" app.log; say notice "Discord" discord.log
if grep -q 'Window title' check.log; then expected="Connected to Test Server"; else expected=hello; fi
grep -q "$expected" discord.log || fail "Discord got the wrong thing" discord.log
exit $failed
