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

Download `TermiusRPC-Setup.exe` from the [releases](https://github.com/systemlukas/termius-discord-rpc/releases) and run it. It needs 64-bit Windows 10 (version 2004 or newer) or Windows 11, and no administrator rights. It isn't code-signed, so Windows may warn about an unknown publisher.

The app lives in the tray. Discord must be running as a desktop app, with activity sharing turned on in its settings.

**Mac:** the older 1.0 app is still available under [v1.0.0](https://github.com/systemlukas/termius-discord-rpc/releases/tag/v1.0.0). The new version is planned for Mac and Linux.

## Privacy

- **Addresses:** a name that contains an IP address or domain is never shown. Friends see "a server" unless you set a nickname.
- **Names:** other server names *are* shown until you hide them or turn off **Show server names**.
- **Only the window title** of Termius is read, nothing you type and nothing on your servers.
- **Network:** the app talks only to the Discord app on your PC. It makes no internet requests of its own.
- **Stored on your PC:** settings and the names of servers you opened, in `%AppData%\TermiusRPC`.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) or newer.

```powershell
dotnet run --project src          # run it
dotnet run --project tests        # run the tests
powershell -ExecutionPolicy Bypass -File installer\build.ps1   # build dist\TermiusRPC-Setup.exe
```

| File in `src` | What it does |
|---|---|
| `Tab.cs` | Reads the active tab from the window title, spots addresses |
| `Presence.cs` | Decides what to show |
| `DiscordClient.cs` | Talks to Discord, reconnects by itself |
| `Settings.cs` | Settings and server nicknames |
| `Platform.cs` | Finds the Termius window, autostart |
| `App.cs`, `MainWindow.cs` | Tray icon and window |

## License

[MIT](LICENSE). Not affiliated with Termius or Discord.
