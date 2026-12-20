# Privacy and security

This page sets out plainly what Improved GPS Markers does and doesn't do with your PC and your
data.

## Summary

- **No internet:** the plugin never connects to the internet or any server, so it sends nothing.
- **No personal data:** it collects nothing about you, your PC or your Steam account.
- **Two small local files:** its own log, and a settings file holding the AUTO size range
  (two numbers). Both stay on your PC.
- **Changes only your own markers:** it only changes the style of personal markers, and only
  when you click in the style picker.
- **No keys or input capture:** it doesn't listen to the keyboard or mouse outside its own panel.

## What the audit checked

The whole source (every `.cs` file, including the shared `SE2Core` folder) was searched for
network code (`HttpClient`, `WebRequest`, sockets, `HttpListener`), starting other programs
(`Process`), the clipboard, user or machine names, Steam IDs, loading other code (`Assembly.Load`,
`Activator`, native `DllImport`) and reading chat or player names. None of it is used. The only
file access is the log, the settings file, and a start-up read of the plugin's own `.dll` (to check
what it was built against). The only deletion is old log files, as described below.

## What the plugin reads

| What | Why |
|---|---|
| Your personal GPS markers (name, colour, icon, description), from the game's memory | To draw them in their chosen style and show the picker. |
| The game's own GPS settings and icon list | To offer only icons the game really has. |
| Its own program file (`ImprovedGPSMarkers.dll`) | A start-up check that every part of the game it uses still exists. |

The settings file is also written when you change the AUTO size range. It is a tiny two-line file
that is rewritten in one go; if it is ever damaged, it is ignored and the defaults are used.

Besides its own settings file (read strictly: only `near` and `far`, only whole numbers in range,
only a small file), it doesn't read your saves, documents, browser, other programs, or any other
files.

## What the plugin writes

| What | Where | Contents |
|---|---|---|
| A log file | `%APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\ImprovedGPSMarkers_<date>_<time>_<number>.log` | Start-up messages, which features are ON or OFF, the game version, and any errors. |
| A settings file | `%APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\settings.txt` | Four lines: the AUTO size range in metres, e.g. `near=500` and `far=5000`, `names=0` or `names=1` (always show marker names), and `ownship=0` or `ownship=1` (hide your own ship's antenna marker while piloting). Nothing else. |
| Your marker styles | Inside your markers, in the game's own world save | Colour, icon, and a short `[igm …]` tag such as `[igm size=1.4 icon=FF8A1F]`. |

About the log:

- It never contains marker names, coordinates, chat, player names or Steam IDs.
- Any mention of your Windows user folder (`C:\Users\<your name>`) is replaced with
  `%USERPROFILE%` before it's written, so the log can be shared in a bug report without
  revealing who you are.
- Only the 10 newest logs are kept. Older ones are deleted, and the plugin only ever deletes
  files in its own log folder whose names start with `ImprovedGPSMarkers_` and end in `.log`.
- The number in the file name is a process number, which helps tell apart the two times the
  game starts. It's not an ID for you or your PC.

## Multiplayer

The plugin sends nothing to the server beyond what the game's own GPS screen would send when you
change a marker's colour, icon or description. It doesn't add any network traffic of its own. Styles reach the server the same way any
change to a marker does: through the game's own saving and syncing of marker colour, icon and
description.

Marker data from a server or from other players is treated as untrusted:

- The `[igm …]` tag only accepts simple `name=value` pairs made of letters, digits and dots.
  Sizes are kept between 0.5× and 2.5×, and anything unexpected is ignored.
- Reading a tag is limited to 50 milliseconds, so a description crafted to make it slow can't
  freeze the game.
- A marker icon the game doesn't actually have, which would otherwise crash the game, is
  replaced with the default icon.

## Built-in safety

- Every hook is checked before it's switched on, and errors in the plugin's own code are caught,
  so a problem turns that feature off instead of crashing the game.
- A bad value never reaches the game: sizes are kept between 0.5x and 2.5x (the HUD draws a
  non-finite or zero size as normal), and distances you type must be 10 m to 10,000 km.
- Changes to markers are only made on the game's main thread, and only for markers that are
  still personal and editable at that moment.
- The release build contains no paths from the developer's PC: the build replaces them with
  `/_/`, and no debug-symbol file is produced.

## Building from source

Building is only for developers; players don't need to do it. The build runs one PowerShell
helper from the project, `tools/find-game.ps1` (this is the only program the project starts, and
only while building, never while the game runs). It:

- reads Steam's location from the Windows registry and Steam's own library list, only to find
  where Space Engineers 2 is installed;
- remembers the Steam folder in `%LOCALAPPDATA%\prototype-engineers\steam-path.txt`, and the
  game folder in `Game2Dir.local.props` next to the project.

`Game2Dir.local.props` is listed in `.gitignore`, so it's never uploaded to GitHub.

## Third-party code

The plugin uses [Harmony](https://github.com/pardeike/Harmony) 2.4.2 (MIT licence), the
standard open-source library that game plugins use to add hooks. It's the same version the
other SE2 Plugin Loader plugins use.

## A general word of caution

Any game plugin runs with the same permissions as the game itself. This one is open source, so
anyone can read exactly what it does, but only install plugins from places you trust, and back
up saves you care about.

## Reporting a problem

If you find a security or privacy issue, please open an issue on the project's GitHub page.
Don't include anything personal in it: plugin logs already have your Windows user name removed.
