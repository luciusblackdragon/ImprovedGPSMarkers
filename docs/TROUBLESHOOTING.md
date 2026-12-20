# Troubleshooting

## Where the logs are

| Log | Folder |
|---|---|
| This plugin | `%APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\` (the newest file is the latest game) |
| The game | `%APPDATA%\SpaceEngineers2\Temp\Logs\` |

To open a folder, paste its path into the address bar of File Explorer.

## Reading the plugin log

A healthy start looks like this:

```
[ImprovedGPSMarkers] Plugin loaded (v0.2.0.0).
[ImprovedGPSMarkers] Reference check: checked 38 game types and 52 game members, 0 changed
[ImprovedGPSMarkers] game 4.1.1.97
[ImprovedGPSMarkers] Feature "Coloured, sized personal marker icons (HUD)": ON (3 hooks)
[ImprovedGPSMarkers] Feature "Marker style picker (GPS screen)": ON (1 hooks)
[ImprovedGPSMarkers] Style panel added to the GPS marker detail.
[ImprovedGPSMarkers] Icon picker: 10 icons.
[ImprovedGPSMarkers] Tint hook live (first personal marker drawn).
```

| Line | Meaning |
|---|---|
| `Plugin loaded` | The loader loaded the plugin and the game engine is running. |
| `Reference check: … 0 changed` | Every part of the game the plugin uses is still there. |
| `Feature "…": ON` | That feature is working. |
| `Feature "…": OFF - <reason>` | That feature is switched off, usually after a game update. The reason says what's missing. Everything else keeps working. |
| `Style panel added …` | The picker was added to the GPS screen. |
| `Icon picker: N icons` | How many icons are offered. |
| `Icon … is not a registered texture … not offered` | The game lists an image it doesn't actually have, so it's skipped. This is harmless. |
| `A personal marker had icon …, reset to the default personal icon` | A marker had an icon the game can't draw, so it was fixed automatically. |
| `Tint hook live` / `Size hook live` | Confirms the HUD drawing works (each is shown once). |
| `List icons added to the GPS marker list` / `List icons live` | The icon and colour marks in the GPS list are working. |
| `A personal marker had settings from an older version (AUTO size / waypoint) - tidied` | A marker from before version 0.2.0 had its stored settings rewritten. Shown once; nothing of yours is lost. |
| `Settings file tidied` | The AUTO distances of an older version were removed from the settings file. |
| `N icon(s) are not in this game build - not offered` | A game update removed some pictures; the picker just leaves them out. |

## Symptoms and what to check

| Symptom | What to check |
|---|---|
| No plugin log file at all | The plugin did not load. Check it is enabled in the SE2 Plugin Loader and the folder contains `ImprovedGPSMarkers.dll`. Look in the game log for "Plugin NOT loaded". |
| No style picker on the GPS screen | Select one of your own markers. Then look for `Feature "Marker style picker (GPS screen)"` in the plugin log: `OFF` means a game update changed something. |
| Markers are still white or the same size | Look for `Feature "Coloured, sized personal marker icons (HUD)"`: it should say `ON`. Only your personal markers are changed. |
| The marker list has no icons | Look for `Feature "Marker icon and colour in the list (GPS screen)"`: `OFF`, or the line `GPS screen layout changed`, means a game update changed the list. |
| The marker panel has no dark background behind the new rows | The log says `GPS screen layout changed (panel background not found)`. Everything still works; a game update moved the background. |
| A marker I set to AUTO is now normal size | AUTO was removed in 0.2.0. Pick S, M, L or XL for it. |
| Marker names only show when I aim at them | That is the game's way. Click the cog at the top right of the marker panel on the GPS screen and choose ALWAYS under MARKER NAMES ON HUD. If it has no effect, look for `Feature "Always show marker names (HUD option)"` in the plugin log: `OFF` means a game update changed something. |
| My ship's antenna marker still shows while I fly it | Check the cog: OWN SHIP ANTENNA must be on HIDE, and you must be in a cockpit (not a passenger seat). In the plugin log, `Own-ship antenna option live` shows it noticed you piloting, and `Own-ship antenna check: first antenna marker seen is X m outside your ship's box (slack Y m)` shows how close the first antenna marker was (it is hidden when X is not more than Y); `Feature "Hide your own ship's antenna marker while piloting (HUD option)": OFF` means a game update changed something. |
| Another ship's antenna marker vanishes while I fly | It is very close to your own antenna (within 15 m, more at speed). Set OWN SHIP ANTENNA back to SHOW. |
| My two cog settings went back to the defaults | `settings.txt` was missing or unreadable. The log says `Settings file not readable` or `not saved`. |
| Game crashed | Send the newest plugin log and the game log. Look for `Feature ... error` lines just before it. |

## Common questions

**I don't see the style picker.**
Open the map, go to the **GPS** tab and select one of **your own** markers. Mission and system
markers can't be edited, so the picker stays hidden for them. If it still doesn't appear, check
the log for `Feature "Marker style picker (GPS screen)": OFF`.

**The marker list on the left still shows the old icon.**
The list may only refresh after you reopen the GPS screen. The HUD changes immediately.

**My friends don't see my colours on the icons.**
Players without the plugin see your chosen icon and text colour, but the icon itself stays white
and at normal size.

**After a game update, something stopped working.**
Check the log for `OFF` lines. The plugin switches off only the parts the update affected.
Report the `OFF` line on the project's GitHub page.

## Reporting a bug

Please include:

- what you did and what you expected to happen;
- the newest plugin log, which already has your Windows user name removed;
- your game version, which is shown in the log.
