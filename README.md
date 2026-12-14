# WinDock

A minimal, Finder-style top dock for Windows 10/11, built from scratch in C#.

![WinDock screenshot](docs/screenshot.png)

WinDock is a single 24-pixel bar pinned to the top edge of the screen. It
reserves that space like a real app bar (the Windows taskbar is untouched), and
draws everything itself on a layered surface â€” including an optional frosted
glass tint.

## Features

**Left side**
- Your logo (replaceable PNG). Click it for a system menu: About This PC,
  System Settings, App Store, Task Manager, Hibernate / Sleep / Restart /
  Shut Down, Lock / Log out, plus WinDock Settings, Restart Bar, Exit Bar.
- Foreground app name with an app menu: About (exe properties), Open File
  Location, Quit, Force Quit.

**Middle**
- Animated googly eyes that follow the cursor: blinking (with eyelids), idle
  glances, sleepy droop with floating Zzz after 15 s, sunglasses on sunny days,
  happy `^ ^` while music plays, a wink when paused, big pupils on fast
  downloads, small pupils + worried brows when the CPU is pegged, eyes that
  dilate at night, and glances at the Bluetooth icon / mic dot when they
  appear.

**Right side**
- Now-playing artist â€” title plus prev / play / next (Google Material icons),
  album art thumbnail, and only while an audio session exists.
  Click the text to jump to the source app/tab.
- Up/down network speeds, Bluetooth icon only while a device is connected.
- Weather icon + temperature (Open-Meteo; moon icon at night); click for a
  forecast popup (today's high/low + next hours). Rain/snow draws subtle
  particles over the glass.
- Clipboard history (text only): click an entry to copy it again.
- CPU / RAM readout; click for the top hungry apps popup.
- Caps/Num Lock pill, only while a lock key is engaged.
- Mic-in-use privacy dot at the far-right edge.

All popups close when you click anywhere outside them.

## Requirements

- Windows 10 or 11 (x64)
- .NET Framework 4.x (preinstalled on Windows)
- No admin rights needed

## Run it

1. Download / clone this repository.
2. Run `WinDock.exe`.
3. Optional: put a shortcut to `WinDock.exe` in
   `shell:startup` to launch it at login.

To stop it: logo menu â†’ **Exit Bar**.

## Build from source

The source is a single file, `WinDock.cs`, compiled with the .NET Framework
C# compiler that ships with Windows:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

`build.ps1` uses `csc.exe` from `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\`
and pulls the UI Automation assemblies from the GAC â€” no Visual Studio needed.

## Configuration

Edit `settings.ini` and restart (logo menu â†’ **Restart Bar**).

| Key | Default | Meaning |
| --- | --- | --- |
| `height` | `24` | Bar height in pixels |
| `theme` | `auto` | `auto`, `dark`, or `light` |
| `darkback` / `lightback` | `#202024` / `#F2F2F4` | Bar colors |
| `frostedglass` | `1` | Translucent frosted tint (0 = solid) |
| `showwhenpaused` | `1` | Keep media text/controls while paused |
| `format` | `{artist} â€” {title}` | Now-playing format (`{title}`, `{artist}`, `{app}`) |
| `fontname` | `Segoe UI` | UI font |
| `logopath` | `logo.png` | Logo image (relative to the exe) |
| `iconfontpath` | `materialicons.ttf` | Icon font (built-in drawings as fallback) |
| `shownetwork` | `1` | Network speed readout |
| `showbluetoothwhenconnected` | `1` | Bluetooth icon only while connected |
| `showalbumart` | `1` | Album art thumbnail |
| `showweather` | `1` | Weather icon + temperature |
| `weatherlocation` | *(blank)* | City name; blank = auto-detect by IP |
| `weatherunit` | `c` | `c` or `f` |
| `showclipboard` | `1` | Clipboard history icon |
| `showappicon` | `1` | Foreground app icon (menu works either way) |
| `showcpuram` | `1` | CPU / RAM readout |
| `showlocks` | `1` | Caps/Num Lock pill |
| `showeyes` | `1` | Googly eyes |
| `showprivacy` | `1` | Mic-in-use privacy dot |
| `showscreenshot` | `0` | Screenshot button (opens Snipping Tool) |
| `pollms` | `1000` | Poll interval in milliseconds |
| `autoupdate` | `1` | Check GitHub Releases and update automatically |
| `updaterepo` | *(blank)* | Your repo as `OWNER/WinDock` (blank = disabled) |
| `updatecheckhours` | `6` | Hours between update checks |

## Auto-updates

WinDock can update itself from your GitHub Releases:

1. Set `updaterepo=YOURNAME/WinDock` in `settings.ini`.
2. Publish a release:
   - Bump `AppVersion` in `WinDock.cs` (for example `"1.0.0"` → `"1.0.1"`).
   - Run `build.ps1`.
   - GitHub → **Releases** → new release, tag `v1.0.1`, attach `WinDock.exe`.
3. Every install checks within 6 hours (and at startup): it downloads the new
   `WinDock.exe`, swaps it in, and restarts the bar automatically.

Updates are silent, need no admin rights, and only work when WinDock lives in a
writable folder (e.g. `C:\WinDock`, not `Program Files`). The logo menu's
**Check for Updates** triggers a check on demand.

## Notes

- The Windows taskbar is not modified, replaced, or hidden.
- Weather uses [Open-Meteo](https://open-meteo.com/) (no API key needed) and
  falls back to [wttr.in](https://wttr.in/) by IP when no city is set.
- Media info comes from Windows SMTC; Bluetooth state from WinRT;
  microphone use from WASAPI capture sessions.
- Clipboard history is in-memory only (cleared on restart) and never stores
  images.

## Third-party assets

- `materialicons.ttf` â€” Google Material Icons, Apache License 2.0.
  See `LICENSES.md`.

## License

MIT â€” see `LICENSE`.

