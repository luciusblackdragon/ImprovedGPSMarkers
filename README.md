# Improved GPS Markers

A Space Engineers 2 client plugin for the SE2 Plugin Loader. Give your personal GPS markers
their own **colour**, **icon** and **size**, so a base, an ore field and a danger zone don't
all look like the same white dot.

## Before you run it

This is a community plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start. Only run it if you trust
where you got it, and back up any save you care about first.

## Privacy in one line

No internet access and no personal data collected. The only files it writes are its own local
log (no marker names, Windows user name removed) and a two-line settings file for the AUTO size
range. See
[Privacy and security](docs/PRIVACY-AND-SECURITY.md).

## Install (SE2 Plugin Loader)

Use the folder `ImprovedGPSMarkers` (it contains `plugin.json`, `ImprovedGPSMarkers.dll` and
`0Harmony.dll`). Add it to the loader as a local plugin, or copy the folder into
`%APPDATA%\SpaceEngineers2\PluginLoader\Plugins\`, enable it, and start the game.

It runs alongside other loader plugins: it binds no keys, uses its own Harmony id and the same
Harmony version (2.4.2) as the other loader plugins.

## Use it

1. Open the map screen and go to the **GPS** tab.
2. Select one of your personal markers (create one with "Add from current position").
3. Under the name and coordinates there is a **Text colour**, **Icon colour**, **Icon**, **Size**
   and **Waypoint** picker. Click to
   apply - the HUD marker changes straight away.

Mission, contract and other system markers are read-only and are not changed.

## What it does

- **Text colour**: 12 HUD colours for the name and distance.
- **Icon colour**: `=` (same as the text, the default) or any of the 12 colours, for the icon and
  its off-screen arrow.
- **Icon**: choose from the game's own GPS and station icons.
- **Size**: Small, Normal, Large or Huge icon on the HUD, or **AUTO**: Large when close, Normal in
  between, Small far away.
- **⚙ Settings** (the cog at the top right of the style section): the **AUTO size range** for all
  markers at once - "L within" and "S beyond" (defaults 500 m and 5 km; type e.g. `800m` or
  `1.5km` and press Enter).
- **Waypoint** (at the top of the style section): switch it **ON** to make the marker your active waypoint. On the HUD it's drawn
  slightly larger with a slow, gentle pulse, so you can pick it out among your other markers,
  including its arrow at the screen edge when it's out of view. Only one marker can be the waypoint;
  turning it on for another switches the old one off.
- Colour and icon are stored in the marker itself, so they are saved with the world and kept
  in multiplayer. Players without the plugin see your chosen icon and coloured text, but a
  plain white icon at normal size.
- Size, icon colour and the waypoint switch are stored as a short `[igm …]` tag at the end of
  the marker's description. The AUTO size range is one setting for all markers, saved on your PC.
- The style section fits any screen size: rows wrap on a narrow panel, and it scrolls if there
  isn't room for all of it.

## Keys

None.

## Known limits

- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can switch a part off; the
  log says which.
- The marker list on the left of the GPS screen may show the old icon until it refreshes.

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

Building runs one local helper script, `tools\find-game.ps1`, to find the game through Steam
(see [Privacy and security](docs/PRIVACY-AND-SECURITY.md#building-from-source)).

`dotnet build` finds Space Engineers 2 through Steam, builds, and lays out the ready-to-import
loader folder at `dist\loader\ImprovedGPSMarkers\`. Bump `<Version>` in the `.csproj` for each
release (it is written into `plugin.json`).
To test a build, copy that folder over the plugin's folder in
`%APPDATA%\SpaceEngineers2\PluginLoader\Plugins\` (with the game closed).

## Licence

MIT - see [LICENSE](LICENSE).
