# Termius Discord Rich Presence

Shows what you're doing in [Termius](https://termius.com) on your Discord profile, without giving away your servers.

![The window: a live preview, the settings, and a nickname for each server](assets/window.png)

## What friends see

| In Termius | On Discord |
|---|---|
| A server | Connected to *Homelab*, with a timer |
| SFTP | Transferring files |
| Local terminal or workspace | Local terminal / Working in a workspace |
| Hosts, Keychain, Snippets, … | Browsing hosts, Managing keys, Browsing snippets, … |
| Closed | Nothing |

Give any server a nickname, or hide its name so friends only see "a server".

## Install

Download the file for your system from the [releases](https://github.com/systemlukas/termius-discord-rpc/releases). Discord must be running as a desktop app, with activity sharing turned on in its settings.

**Windows** 10 (version 2004 or newer) or 11, 64-bit: run `TermiusRPC-Setup.exe`. It needs no administrator rights. It isn't code-signed, so Windows may warn about an unknown publisher.

**Mac** with macOS 14 or newer: open `TermiusRPC-macos-arm64.dmg` (Apple Silicon) or `TermiusRPC-macos-x64.dmg` (Intel) and drag the app to Applications.
1. The app isn't signed by Apple, so macOS blocks the first start. Allow it under **System Settings > Privacy & Security > Open Anyway**.
2. Allow **Screen Recording** when the app asks, then quit and reopen it. macOS only shows window titles to apps with this permission. After an update you may have to allow it again.

**Linux**, 64-bit: `sudo apt install ./termius-rpc_*_amd64.deb` on Debian and Ubuntu. Elsewhere, unpack `TermiusRPC-linux-x64.tar.gz` and start `TermiusRPC`. It works on X11, and on Wayland as long as Termius runs through XWayland, which it does by default. If your desktop has no tray, start the app again to open its window.

The app lives in the tray, or the menu bar on a Mac.

## Privacy

- **Addresses:** a name that contains an IP address or domain is never shown. Friends see "a server" unless you set a nickname.
- **Names:** other server names *are* shown until you hide them or turn off **Show server names**.
- **Only the window title** of Termius is read, nothing you type and nothing on your servers. On a Mac this needs the Screen Recording permission, but the app never takes a picture.
- **Network:** the app talks only to the Discord app on your PC. It makes no internet requests of its own.
- **Stored on your PC:** settings and the names of servers you opened, in `%AppData%\TermiusRPC`, `~/Library/Application Support/TermiusRPC` or `~/.config/TermiusRPC`.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) or newer.

```
dotnet run --project src          # run it
dotnet run --project tests        # run the tests
powershell -ExecutionPolicy Bypass -File installer\build.ps1   # Windows installer
installer/build-macos.sh          # Mac disk images
installer/build-linux.sh          # Linux packages
```

| File in `src` | What it does |
|---|---|
| `Tab.cs` | Reads the active tab from the window title, spots addresses |
| `Presence.cs` | Decides what to show |
| `DiscordClient.cs` | Talks to Discord, reconnects by itself |
| `Settings.cs` | Settings and server nicknames |
| `Platform*.cs` | Finds the Termius window on each system, autostart |
| `App.cs`, `MainWindow.cs` | Tray icon and window |

## License

[MIT](LICENSE). Not affiliated with Termius or Discord.
