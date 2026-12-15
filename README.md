# StruturaOS

A tiny, native **macOS-style shell for Windows 10/11**: a top menu bar, a glass Dock and Spotlight.
Written as a single C# file and compiled with the compiler that ships with Windows (no SDK, no injection, no drivers).
Idle cost: a few MB of RAM and ~0% CPU.

Created by Guilherme. MIT licensed.

## Features

- **Top bar:** logo menu, active app menu (Hide / Zoom / Close / Quit), window list, battery, clock, running/background apps panel.
- **Control panel:** brightness, volume, Wi-Fi, Bluetooth, dark/light, night light, screenshot, lock.
- **Dock:** one transparent window with wallpaper-vibrancy glass, magnification, window previews on hover, running indicators, pin anything (apps, files, folders, links), drag to reorder or remove, drop files on an icon to open them, drop on Trash to recycle, middle-click to launch/close, auto-hide, 5 sizes.
- **Spotlight:** `Alt+Space` for apps, quick maths and web search.
- **App window:** sidebar settings app (shows in Task Manager), on/off switch, start with Windows.
- Uses the native Windows minimize/restore animations.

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
