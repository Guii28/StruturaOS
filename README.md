# StruturaOS

A tiny, native **macOS-style shell for Windows 10/11**: a top menu bar, a glass Dock and Spotlight.
Written as a single C# file and compiled with the compiler that ships with Windows (no SDK, no injection, no drivers).
Idle cost: a few MB of RAM and ~0% CPU.

Created by Guilherme José Taborda ([@guijtaborda](https://instagram.com/guijtaborda) on Instagram). MIT licensed.

![StruturaOS desktop](docs/showcase/01-desktop.png)

## Tour

### Dock
Magnification with names, running indicators, and a right-click menu to open, pin or remove.

![Dock magnification](docs/showcase/02-dock-zoom.png)

<img src="docs/showcase/03-dock-menu.png" alt="Dock right-click menu" width="600">

### Top bar and logo menu
<img src="docs/showcase/04-logo-menu.png" alt="Logo menu" width="420">

### Control panel
Wi-Fi, Bluetooth, airplane mode, dark mode, night light, focus, brightness, volume, screenshot, Task Manager, lock.

<img src="docs/showcase/05-control-panel.png" alt="Control panel" width="420">

### Running and background apps
See what is using memory and close it.

<img src="docs/showcase/06-running-apps.png" alt="Running apps panel" width="440">

### Spotlight
Click the magnifier in the top bar, or press `Alt+Space` (if another launcher already owns that shortcut, use the magnifier).

<img src="docs/showcase/07-spotlight.png" alt="Spotlight" width="720">

### Status face
A small note-page character in the middle of the top bar: rest, working, waiting for your approval, done, blocked.

<img src="docs/showcase/08-face-states.png" alt="Face states" width="520">

Click it to see the latest notifications.

<img src="docs/showcase/09-notifications.png" alt="Notification history" width="600">

### Settings app
| Overview | Dock |
| --- | --- |
| <img src="docs/showcase/10-settings-overview.png" width="420"> | <img src="docs/showcase/11-settings-dock.png" width="420"> |

| System | About |
| --- | --- |
| <img src="docs/showcase/12-settings-system.png" width="420"> | <img src="docs/showcase/13-settings-about.png" width="420"> |

## Tiny on purpose

Measured on Windows 11 with the Dock, top bar and Spotlight running:

| | |
| --- | --- |
| Executable | ~190 KB (a single C# file, no runtime to install) |
| RAM at idle (Task Manager) | **~5-12 MB** |
| RAM during the genie animation | rises for under a second (about 120 MB working set on the test PC), then is given back |
| Reserved memory | ~220 MB, mostly the fixed cost of WPF itself: an empty WPF window reserves ~130 MB on the same PC. Untouched reserved memory does not use RAM. |
| RAM with the settings window open | ~23-29 MB |
| CPU at idle | **~0%** (nothing runs on a timer while you are not touching it) |

How it stays small: the Dock is one transparent window with pre-rendered icon bitmaps scaled by transforms, animation frames are only requested while something is moving, window changes arrive through Windows events instead of polling, icons are cached, and the working set is trimmed after activity. There are no background services, no injection and no drivers.

## Features

- **Top bar:** logo menu, active app menu (Hide / Zoom / Close / Quit), window list, battery, clock, running/background apps panel.
- **Control panel:** brightness, volume, Wi-Fi, Bluetooth, dark/light, night light, screenshot, lock.
- **Dock:** one transparent window with wallpaper-vibrancy glass, smooth spring magnification, macOS-style genie minimize and restore (from a Dock icon or from the window's own minimize button; speed Off/Fast/Normal/Slow in Settings > Dock), unread badges from Windows (WhatsApp, Telegram, Outlook...), window previews on hover, running indicators, pin anything (apps, files, folders, links), drag to reorder or remove, drop files on an icon to open them, drop on Trash to recycle, middle-click to launch/close, auto-hide, 5 sizes.
- **Spotlight:** `Alt+Space` or the magnifier icon for apps, quick maths and web search.
- **Status face:** notifications and approval state for Claude Code or any program.
- **App window:** sidebar settings app (shows in Task Manager), on/off switch, start with Windows.
- Uses the native Windows minimize/restore animations.

## Install

Download **StruturaOS-Setup.exe** from the latest release and run it. It installs for your user (no administrator), adds a Start Menu shortcut and an entry in Settings > Apps > Installed apps, where you can **Uninstall** it (that also brings the Windows taskbar back). Your Dock and settings live in %APPDATA%\StruturaOS and are kept across updates; the uninstaller asks before deleting them. Silent switches: `/S` install, `/U` uninstall, `/AUTOSTART`, `/NOLAUNCH`, `/D=folder`.

To build the installer yourself: run build.ps1, then installer\build-installer.ps1.

## Build and run

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
.\StruturaOS.exe
```

## Shortcuts

| Keys | Action |
| --- | --- |
| `Alt+Space` | Spotlight |
| `Win+Alt+D` | Auto-hide the Dock |
| `Win+Alt+T` | Toggle the Windows taskbar |
| `Ctrl+Alt+Shift+Q` | Emergency quit (restores the taskbar) |

## If anything goes wrong

Run `.\StruturaOS.exe --restore`, press the emergency quit keys, or use the logo menu -> Quit.
Opening `StruturaOS.exe` again turns a paused StruturaOS back on. Errors are logged to `%APPDATA%\StruturaOS\error.log`.

## Settings

`%APPDATA%\StruturaOS\config.txt` and `dock.txt` (one pinned item per line: `Name|Path|Arguments|Match`).

## Updates

The app checks GitHub releases about once a day and shows it in the settings window (Overview -> Version). Press the button to open the release page and download the new .exe; the app never downloads or replaces files by itself.

## Notes

StruturaOS hides the Windows taskbar while it runs and restores it when you quit. The executable is not code-signed, so Windows SmartScreen may warn the first time you run it.


## Status face (notifications and approvals)

The top bar has a small face in the middle. Any program can make it react:

```
StruturaOS.exe --signal work   "Claude is working"
StruturaOS.exe --signal ask    "Claude wants to run a command"
StruturaOS.exe --signal ok     "Task finished"
StruturaOS.exe --signal error  "Something went wrong"
StruturaOS.exe --signal denied "You denied the command"
StruturaOS.exe --signal clear
```

Or drop a text file `state|message|source` with the `.sig` extension into `%APPDATA%\Strutura\bus`. Click the face to see the last notifications. The folder is shared on purpose, so StruturaNotes and StruturaAI can use the same face later; each app still works alone.

## Wallpaper

StruturaOS looks best with its wallpaper. Download [StruturaOS Wallpaper](wallpaper/StruturaOS-Wallpaper.png), right-click the file and choose *Set as desktop background*.

![StruturaOS Wallpaper](wallpaper/StruturaOS-Wallpaper.png)
