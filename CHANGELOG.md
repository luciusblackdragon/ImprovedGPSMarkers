# Changelog

The version number goes up with every change. It is set in `<Version>` in
`ImprovedGPSMarkers.csproj` and shown by the SE2 Plugin Loader.

## 0.2.2

- **Fixed: "hide own ship antenna" did nothing.** The plugin looked for the ship's antenna
  blocks, but on your PC the game does not say which blocks are antennas, so it found none.
  It now hides any antenna marker that is inside the space your ship takes up.

## 0.2.1

- **Fewer icons: ten, on one line.** 0.2.0 offered 46, which pushed the marker panel off the
  screen. The picker now has the game's own five symbols plus a ship (cockpit), a base (colony
  symbol), an asteroid (rock), a point of interest (star) and a warning triangle. A marker that
  already uses one of the removed icons keeps it.
- **The marker panel is back to the game's own width**, and every row fits on one line of it
  (the colour tiles are a little smaller), so the panel stays inside its part of the window.

## 0.2.0

- **AUTO size removed.** It did not work well. Markers that used it are now normal size (M).
- **Sizes made gentler.** S is 0.8, M is 1 (the game's size), L is 1.2 and XL is 1.45 times
  the game's size. XL used to be 1.85 times, which was far too big. Markers that were L or XL
  stay L or XL at the new sizes.
- **46 icons in five groups:** points of interest, ships, bases, asteroids and ore, and
  combat. All are pictures that ship with the game, so players without the plugin see them too.
- **The GPS list shows each marker's icon and colours**, at the left of its name.
- **Waypoint switch removed.** The game's own waypoint feature does the job.
- **The settings button is now a proper cog, at the top right of the marker panel.** The old
  one sat under the coordinates and the game's font could not show its symbol.
- **The marker panel is wider and taller**, so every row fits on one line and the panel's
  background reaches behind all of it.
- **Old markers and settings are tidied automatically.** Anything an older version stored for
  AUTO or the waypoint is quietly removed from a marker the first time it is drawn or selected,
  and from the settings file. Your own description text and your other settings are kept.

## 0.1.6

- **New option: hide your own ship's antenna marker while you fly it.** Click the cog on the
  GPS screen and choose **HIDE** under OWN SHIP ANTENNA. The marker disappears from your HUD
  only while you sit in that ship's cockpit; the antenna stays on, so you can still find the
  ship from outside and other players still see it. Off until you switch it on.

## 0.1.5

- **New option: always show marker names.** The game shows a marker's name and distance only
  while the middle of your screen is on it, so in third person you mostly see bare icons.
  Click the cog on the GPS screen and choose **ALWAYS** under MARKER NAMES ON HUD to show
  every marker's name all the time. Off until you switch it on; applies to all markers.

## 0.1.4

- Author shown as "Lucius Blackdragon" in the plugin loader.

## 0.1.3

- **Fixed: waypoint button off the screen.** WAYPOINT is now at the top of the style section,
  and the section fits any screen size: rows wrap on a narrow panel and it scrolls if there
  isn't room for all of it.
- **AUTO size range is now one setting for all markers**, under the new ⚙ cog at the top right
  of the style section. It's saved in a small settings file on your PC. Distances saved in
  markers by 0.1.2 are ignored and removed the next time the marker is changed.

## 0.1.2

- **AUTO size reworked:** now switches between L (close), M (in between) and S (far away);
  XL is still available as a fixed size.
- **AUTO RANGE:** when AUTO is selected, set the distances yourself ("L within" and
  "S beyond", e.g. `500`, `800m`, `1.5km`). Defaults are 500 m and 5 km.
- **Waypoint:** make one personal marker your active waypoint. On the HUD it's drawn slightly
  larger with a gentle pulse (its icon, its arrow at the screen edge, or its group's icon), so it
  stands out from your other markers. Only one can be active at a time. It is a separate feature,
  so if a game update breaks it, colours and sizes keep working.
- A description that's near the game's 250-character limit is now shortened to fit the plugin's
  settings, instead of being replaced.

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
