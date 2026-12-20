# How Improved GPS Markers works

This page explains, in everyday language, what the plugin does inside Space Engineers 2 and
where each part lives in the code. You don't need to know how to program to follow it.

## The idea in one paragraph

Space Engineers 2 draws every GPS marker on your HUD as the same white icon at the same size.
Improved GPS Markers lets you give each of **your own** markers a text colour, an icon colour,
an icon and a size, either fixed or changing with distance, and lets you make one marker your
**active waypoint**. You choose these on the GPS screen, and the plugin draws your markers in that
style on the HUD.

## What happens when the game starts

1. The **SE2 Plugin Loader** tells the game to load `ImprovedGPSMarkers.dll`.
2. The plugin waits until the game engine is fully running. The game actually starts twice, and
   the first start is a short launcher, so the plugin ignores that one.
3. It opens its log file (see [Troubleshooting](TROUBLESHOOTING.md)).
4. It switches on its three **features**, but only after checking that every part of the game each
   one relies on still exists:
   - **Render:** draws your markers in their chosen colour and size on the HUD.
   - **Waypoint highlight:** makes your active waypoint stand out. It needs Render, so it is off
     if Render is off.
   - **Editor:** adds the style picker to the GPS screen.

   If a game update has changed something a feature needs, that feature stays **off**, and the
   log says exactly what's missing. The game and the other features carry on as normal, so the
   plugin can't crash the game because of an update.

## What happens when you pick a style

```
 GPS screen                         The marker                       HUD
 ┌──────────────────────┐  click    ┌──────────────────────┐  every   ┌──────────────┐
 │ TEXT COLOUR  ■■■■... │ ───────►  │ Colour   (game's)    │  frame   │   ◆  Base    │
 │ ICON COLOUR  =●●●... │           │ Icon     (game's)    │ ───────► │   1.2 km     │
 │ ICON         ◆▲●...  │           │ Description + tag    │          └──────────────┘
 │ SIZE    S M L XL AUTO│           │   [igm size=auto ...]│
 └──────────────────────┘           └──────────────────────┘
```

- **Text colour** is stored in the marker's own **colour**, a setting the game already has.
- **Icon** is stored in the marker's own **icon** setting.
- **Size**, **icon colour** and the **waypoint** switch have no place in the game's marker, so
  they're stored as a short tag at the end of the marker's **description**, for example
  `[igm size=1.4 icon=FF8A1F]` or `[igm size=auto wp=1]`.
- The **AUTO size range** applies to every marker, so it's one setting (the ⚙ cog), saved in
  `%APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\settings.txt` as two lines such as `near=500`
  and `far=5000` (see `Settings.cs`).
- **Always show marker names** is also one setting for every marker (the same cog), saved in
  the same file as a third line, `names=1` (always) or `names=0` (only when aimed at).

### Hide your own ship's antenna marker

*File: `Game/OwnShip.cs`. Hooks: `CockpitInputHandlerComponent.UpdateRotationData` and `ComputeReticlePositioning` (after),
`GPSMarkerHelpers.DisplayMarker` (before).*

Saved in the same file as a fourth line, `ownship=1` (hide) or `ownship=0` (show).

On your PC an antenna marker only carries a name, a position and a range, not which ship it
belongs to. So while you pilot (the cockpit's steering hook runs every tick), the plugin notes
where the antennas of the ship you fly are: every 2 seconds it re-reads which antenna blocks
the ship has, and every tick where they are now. Just before the game displays a marker or a
group of overlapping markers on the HUD, any antenna marker within reach of one of those spots
is taken out of the group for that one drawing. If the group is then empty, the game's
drawing of it is skipped; this is the only place the plugin ever skips game code.

"Within reach" is 15 m standing still. The marker's position reaches your PC a moment late,
so it trails behind a fast ship; the reach therefore grows by half a metre for every m/s of
speed, up to 120 m. The antenna, its broadcast and the map screen are never touched, and half
a second after you leave the seat the marker is drawn again.

### Always show marker names

The game draws HUD markers in one of three ways (its `LevelsOfDetail`): *dynamic* (the name
only for the marker under the middle of the screen), *full* (every name, always) and the
map's own. The HUD normally uses dynamic. With the option on, a hook that runs just before
the game displays each marker (`GPSMarkerHelpers.DisplayMarker`) swaps dynamic for the game's
own full for that one drawing. Nothing is drawn by the plugin itself, the map is left alone,
and the game's own setting is not changed. It is its own feature, "Always show marker names
(HUD option)", so if a game update breaks it only this option stops working.

Because everything is stored inside the marker, the game saves your styles with the world, and
in multiplayer it sends them to the server exactly as it does when you rename a marker. The
plugin has **no marker save file of its own** (only the small settings file above), and it never
sends anything anywhere itself.

Players who don't have the plugin see your markers with the chosen icon and text colour. The
icon itself is plain white at normal size for them, as in the normal game.

## How the HUD drawing works

Each frame, the game draws every marker in two steps: first the icon, then the name and
distance next to it. For each of **your personal** markers, the plugin steps in:

1. **Before the marker is drawn,** it reads the marker's tag and adjusts the icon size for that
   one marker. With **AUTO**, the size depends on how far away the marker is: Large when closer
   than the "near" distance, Small beyond the "far" distance, Normal in between.
2. **When the icon is drawn,** it draws it in the chosen colour instead of white.
3. **The name and distance** are then drawn by the game as usual, in the text colour.
4. **The active waypoint** gets its icon drawn 30% larger with a slow, gentle pulse. When it's out
   of view, the game's own arrow at the screen edge gets the same treatment, and so does the group
   icon if it's grouped with nearby markers. Nothing else is added to the HUD.

Mission markers, system markers, groups of overlapping markers, and anything other plugins
draw are left completely alone.

## What the plugin hooks, and on which thread

A *hook* is a place where the plugin asks the game to also run some of the plugin's code.

| Feature | Game function hooked | When it runs | Thread |
|---|---|---|---|
| Render | `GPSMarkerHelpers.DrawSingleMarker` (before and after) | Just before and after the game draws one marker. | HUD drawing thread |
| Render | `GPSMarkerHelpers.DrawIcon` (before) | Just before the game draws a marker's icon. The only hook that can replace game drawing: it returns false to skip the game's white icon, but only for one of your personal markers that is on screen. | HUD drawing thread |
| Waypoint highlight | `GPSMarkerHelpers.DisplayMarker` (before and after) | Just before and after the game shows one marker or group. Notes whether the waypoint is in it. | HUD drawing thread |
| Editor | `GPSMarkerDetail` panel build (after) | When the game finishes building the GPS detail panel. Adds the style section. | Screen (UI) thread |

What each part reads and writes:

- **Drawing hooks** read a marker's colour, icon and description (from the game's memory) and
  change only the drawing settings for that one icon. They write nothing to disk. The only thing
  they write to the log is a one-time "live" line each.
- **Style picker clicks** are handed to the game's main thread (the game's `UpdateQueue`), which
  changes the marker's colour, icon or description. This is checked again just before the change.
- **Settings** are read from `settings.txt` once (when the GPS screen first opens or the HUD first
  needs them) and written when you change the range, the marker names option or the own ship antenna option.
- **Icon repair:** when you select one of your markers whose icon the game cannot draw, the icon
  is reset to the default personal-marker icon, on the main game thread.
- **The log** is written once a second by a background timer.

## Safety nets built in

| Risk | What the plugin does |
|---|---|
| A game update changes something the plugin uses | The affected feature switches off and the log explains why; nothing crashes. |
| An error in the plugin's own code | It's caught; that feature switches off; the game keeps running. |
| A marker has an icon the game doesn't actually have, which would crash the game when drawn | The default icon is drawn instead on your screen. The marker itself is fixed when you select it on the GPS screen. |
| A marker description crafted to slow the plugin down | Reading the tag is given 50 milliseconds at most, after which the marker uses normal settings. |
| Changing markers that aren't yours | Only personal, editable markers can be changed, and this is checked again just before each change. |
| Clashing with other plugins | No keyboard keys are used; it has its own Harmony name and uses the same Harmony version as other loader plugins. |

## Where things are in the code

Every file starts with an **IN PLAIN ENGLISH** section explaining what it does.

| File | What it's for |
|---|---|
| `ImprovedGPSMarkersPlugin.cs` | The front door: waits for the game, opens the log, switches the features on. |
| `MarkerStyle.cs` | The rules: the 12 colours, the sizes, the distance formula, and reading and writing the `[igm …]` tag. |
| `Settings.cs` | The AUTO size range, the marker names option and the own ship antenna option, read from and saved to `settings.txt`. |
| `Game/Hooks.cs` | The list of the five features. |
| `Game/OwnShip.cs` | Works out which antenna marker is the ship you are flying, and hides it if you chose that. |
| `Game/MarkerRender.cs` | Drawing your markers on the HUD in colour and at the right size. |
| `Game/StylePanel.cs` | The style picker on the GPS screen. |
| `Game/Waypoint.cs` | Which marker is the one active waypoint, and the gentle pulse. |
| `Game/IconCatalog.cs` | Which icons are offered (only images the game really has). |
| `SE2Core/` | A small shared safety library: the log, and switching features on only when safe. |
| `tools/find-game.ps1` | Used only when **building**: finds where Steam installed the game. |
| `ImprovedGPSMarkers.csproj` | The build recipe: what to compile and how to lay out the loader folder. |

### Words you'll see in the code

- **Hook, prefix, postfix:** a hook is a place where the plugin asks the game to run some of the
  plugin's code. A *prefix* runs just before a game function, and a *postfix* just after.
- **Harmony:** the standard, widely used library that plugins use to add hooks.
- **Thread:** a separate line of work running at the same time as others. The HUD, the screens
  and the game itself each run on their own thread. Game data is only ever changed on the game's
  main thread.
- **GUID:** a long unique ID the game uses to name each image, for example
  `3028b8a5-ea46-402a-9317-ee0cadc8a87d`.
- **Personal marker:** a marker you created and can edit. In the code it's called `Editable`.
