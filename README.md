# Improved GPS Markers

A Space Engineers 2 client plugin for the SE2 Plugin Loader. Give your personal GPS markers
their own **colour**, **icon** and **size**, so a base, an ore field and a danger zone don't
all look like the same marker. The GPS list shows each marker's icon and colours too.

Author: Lucius Blackdragon. Current version: 0.2.2.

## Before you run it

This is a community plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start. Only run it if you trust
where you got it, and back up any save you care about first. The full source is in this
repository, so you can read exactly what it does.

## Privacy in one line

No internet access and no personal data collected. The only files it writes are its own local
log (no marker names, Windows user name removed) and a two-line settings file for its two
on/off options. See [Privacy and security](docs/PRIVACY-AND-SECURITY.md).

## Requirements

- Space Engineers 2 (Steam), on Windows.
- The SE2 Plugin Loader.
- Built against game version 4.1.1.97. A newer game usually works, but an update can switch part
  of the plugin off (see Known limits).

## Install

1. Get the folder `ImprovedGPSMarkers`. It contains `plugin.json`, `ImprovedGPSMarkers.dll`,
   `ImprovedGPSMarkers.deps.json` and `0Harmony.dll`.
2. Add it to the SE2 Plugin Loader as a local plugin. Or copy the folder into
   `%APPDATA%\SpaceEngineers2\PluginLoader\Plugins\`.
3. Enable the plugin in the loader.
4. Start the game.

It runs alongside other loader plugins: it uses no keyboard keys, has its own Harmony id and
uses the same Harmony version (2.4.2) as the other loader plugins.

## Use it

1. Open the map screen and go to the **GPS** tab.
2. Select one of your personal markers (create one with "Add from current position").
3. Under the name and coordinates there is a style section. Click a tile to apply it. The HUD
   marker changes straight away. The tile that matches the marker's current style has a white
   outline.
4. The **cog** button at the top right of the marker panel opens two settings that apply to all
   markers (see below).

Mission, contract and other system markers are read-only and are not changed. The game does not
show the marker panel for them.

In the list of markers on the left, every marker now has a small mark in front of its name: an
upright bar in its text colour, its icon, and a line under the icon in its icon colour.

## What it does

| Part of the style section | What it does |
|---|---|
| **Text colour** | 12 HUD colours for the marker's name and distance. |
| **Icon colour** | `=` (same as the text colour, the default) or any of the 12 colours, for the icon and its off-screen arrow. |
| **Icon** | Ten icons: the game's own pin, objective, ore deposit, signal and danger symbols, plus a **ship** (a cockpit), a **base** (the colony symbol), an **asteroid** (a rock), a **point of interest** (a star) and a **warning** triangle. Hover over one to see its name. |
| **Size** | **S** (small), **M** (normal), **L** (large) or **XL** (extra large). |
| **Cog** (top right of the marker panel) | Settings for all markers: **marker names on the HUD** and **own ship antenna** (both explained below). |

About the icons: every picture already ships with the game, so players without the plugin see
your chosen icon too. The game has no ready-made "ship", "base" or "asteroid" marker symbols,
so those use the closest pictures it has. The ship and asteroid are full-colour pictures and
not flat symbols. An icon colour other than white tints the whole picture, so leave the icon
colour on `=` with white text, or pick white, to see a picture in its own colours.

The marker panel keeps the game's own width and every row fits on one line of it. The panel
is made taller for the new rows; on a small screen the style section scrolls if there is not
enough room.

## Keys

None. The plugin binds no keys.

## Always show marker names

The game shows a marker's name and distance on the HUD only while the exact middle of your
screen is on that marker. In first person that is the marker you fly towards; in third person
it rarely is, so you usually see icons with no text.

To change that: open the map's GPS tab, select one of your own markers, click the cog at the
top right of the marker panel and under **MARKER NAMES ON HUD** choose **ALWAYS**. Every marker on screen then shows its name and
distance all the time, in first and third person. Choose **AIMED AT** to go back to the game's
way. It is off (AIMED AT) until you change it, it applies to all markers, and the map screen is
not affected.

## Hide your own ship's antenna marker while you fly it

A ship's antenna puts a marker on your HUD so you can find the ship. When you are in its
cockpit, that marker sits on top of you, and at speed it trails behind and chases you.

To hide it: open the map's GPS tab, select one of your own markers, click the cog at the top
right of the marker panel and under **OWN SHIP ANTENNA** choose **HIDE**. The marker then disappears from your HUD only while you
sit in a cockpit of that ship, and is back the moment you get out. The antenna is not switched
off: other players still see it, and so do you from outside. Choose **SHOW** to go back to the
game's way. It is off (SHOW) until you change it, and the map screen is not affected.

Good to know: the game does not tell your PC which ship an antenna marker belongs to, so the
plugin goes by position: an antenna marker inside the space your ship takes up is treated as
yours. Another ship's antenna inside that space (a small ship parked in your hangar, say), or
within about 15 m of it (more at speed, up to 120 m), is hidden too while you pilot.

## Coming from an older version

Versions before 0.2.0 also had an **AUTO** size (by distance) and a **WAYPOINT** switch. Both
are gone: AUTO did not work well, and the game's own waypoint feature covers the other.

Your existing markers keep working, and nothing is lost:

- A marker that was set to AUTO is now normal size (M). Old L and XL markers stay L and XL, at
  the new, smaller sizes.
- The waypoint switch is simply forgotten.
- The plugin quietly rewrites its own short tag at the end of such a marker's description the
  first time the marker is drawn on the HUD or selected on the GPS screen. Your own description
  text, the marker's name, position, colours and icon are not touched.
- The two AUTO distances are removed from the settings file; your other two options are kept.

## Where your choices are saved

| What | Where |
|---|---|
| Text colour | The marker's own colour (a game setting). |
| Icon | The marker's own icon (a game setting). |
| Size, icon colour | A short tag at the end of the marker's description, e.g. `[igm size=l icon=FF8A1F]`. |
| Marker names option, own ship antenna option | `%APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\settings.txt` (two lines: `names=0` and `ownship=0`). |
| Log | `%APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\ImprovedGPSMarkers_<date>_<time>_<number>.log` (the newest 10 are kept). |

The plugin has no save file of its own for markers: the game saves them with your world.

## Single player and multiplayer

- **Single player:** everything is saved with the world.
- **Multiplayer:** a style is a normal change to a marker, so the game syncs it exactly as it
  does when you rename a marker. The plugin sends nothing itself. Other players who do not have
  the plugin see your chosen icon and text colour, but a plain white icon at normal size. Players
  who do have the plugin see your full style. The two cog settings are on your own PC and are
  not shared.

## Known limits

- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can switch a part off; the
  log says which (see [Troubleshooting](docs/TROUBLESHOOTING.md)).
- In the marker list the icon is shown in its own colours, with the marker's colours as a bar and
  a line beside it: the game's menus cannot recolour a picture (only the HUD can).
- The icons were chosen from the game's files for version 4.1.1.97. If a game update removes
  a picture, that icon is no longer offered and a marker using it shows the default pin.
- Only your personal markers can be styled.
- A very long marker description may be shortened (from the end) to make room for the tag, because
  the game allows 250 characters.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\`

What the log lines mean: [Troubleshooting](docs/TROUBLESHOOTING.md).

## Documentation

- [How it works](docs/HOW-IT-WORKS.md): a plain-English tour of what the plugin does and where
  each part is in the code. Every source file also starts with an **IN PLAIN ENGLISH** summary.
- [Privacy and security](docs/PRIVACY-AND-SECURITY.md): what it reads, what it writes, and what
  it never does.
- [Troubleshooting](docs/TROUBLESHOOTING.md): logs, common questions and reporting bugs.
- [Changelog](CHANGELOG.md)

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

## Build from source

You need the .NET 9 SDK and Space Engineers 2 installed through Steam.

1. Open a terminal in the project folder.
2. Run `dotnet build -c Release`.

The build runs one local helper script, `tools\find-game.ps1`, to find the game through Steam
(see [Privacy and security](docs/PRIVACY-AND-SECURITY.md#building-from-source)). It then builds
and lays out the ready-to-import loader folder at `dist\loader\ImprovedGPSMarkers\`. Bump
`<Version>` in the `.csproj` for each release (it is written into `plugin.json`).

To test a build, copy that folder over the plugin's folder in
`%APPDATA%\SpaceEngineers2\PluginLoader\Plugins\` (with the game closed).

Source: https://github.com/luciusblackdragon/ImprovedGPSMarkers

## Licence

MIT - see [LICENSE](LICENSE).
