# Changelog

The version number goes up with every change. It is set in `<Version>` in
`ImprovedGPSMarkers.csproj` and shown by the SE2 Plugin Loader.

## 0.1.1

- **Size by distance:** new AUTO size makes markers bigger when close and smaller when far away.
- **Separate icon colour:** the icon and its off-screen arrow can have a different colour from
  the name and distance text.
- **Safety:**
  - marker settings that come from other players or a server are checked more strictly, and
    "NaN" or "Infinity" sizes and oversized descriptions are rejected;
  - the HUD no longer changes saved markers;
  - a broken icon is only repaired when you select the marker.
- **Privacy:** the log no longer contains marker names or your Windows user name.
- Removed setup files left over from the prototype kit that this plugin doesn't use.
- Plain-English comments in every file, and new documentation in `docs/`.

## 0.1.0

First test build.

- Style picker on the GPS screen for personal markers: colour, icon and size (S, M, L, XL).
- 12 colours chosen to suit the SE2 HUD.
- Icons are chosen from the game's own images; images the game doesn't actually have are
  filtered out.
- Markers with an icon the game can't draw are repaired automatically instead of crashing the game.
- Designed for the SE2 Plugin Loader: no key bindings, its own Harmony name, Harmony 2.4.2.
