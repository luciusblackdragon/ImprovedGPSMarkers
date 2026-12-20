// =====================================================================================
// Game/IconCatalog.cs - the list of icons a player can choose from
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Builds the row of icons shown in the GPS-screen style picker: ten in all - the game's
//   own marker symbols, plus one each for a ship, a base, an asteroid and a general point
//   of interest.
//
//   Every icon is a picture that already ships with the game - the plugin adds no images
//   of its own. Because of that, the chosen icon can be stored in the marker itself, and
//   players without the plugin see the same icon too.
//
//   The game has no ready-made "ship", "base" or "asteroid" marker symbols, so those use
//   the closest pictures it does have: a cockpit, the colony symbol and a rock.
//
//   Each game picture is identified by a "GUID" - a long unique ID such as
//   3028b8a5-ea46-402a-9317-ee0cadc8a87d. A game update can remove a picture, and drawing
//   one the game doesn't have crashes it. So every icon is checked first, and only icons
//   the game really has are offered.
// =====================================================================================
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Extensions;
using Keen.VRage.Library.Utils;

namespace ImprovedGPSMarkers.Game;

internal static class IconCatalog
{
    // The icons offered: (name shown in the tooltip, the picture's ID in the game). Kept to ten
    // so they sit on one line of the marker panel. The IDs were read from the game's own
    // content index (game version 4.1.1.97); the file each one belongs to is noted at the end
    // of its line. Any the game no longer has are filtered out by IsRegistered() below.
    private static readonly (string Name, string Id)[] Catalog =
    {
        ("Pin (the game's default)", "3028b8a5-ea46-402a-9317-ee0cadc8a87d"), // UI/HUD/GPS/GPS
        ("Objective",                "d5af2a12-1508-4046-944f-fccf44723e9e"), // UI/HUD/GPS/Mission-GPS
        ("Point of interest",        "175ee2f7-34ae-4d62-a24b-4db356d154cf"), // UI/Library/Icons/star-highlighted
        ("Ship",                     "5071dd8b-723d-4f7c-84a1-33fa769ce6fa"), // Blocks/Cockpit/FighterCockpit icon
        ("Base",                     "e72b74c1-7e3e-400e-98de-5bb39bce9045"), // UI/Library/Icons/Colonisation_white
        ("Asteroid",                 "e15d3a0e-a912-49e2-b968-c77687949e7a"), // MainMenuData/UI/Terminal/Items/StoneOre
        ("Ore deposit",              "b64ff0bd-e0c0-4141-9eb8-39e36b83fff8"), // UI/HUD/GPS/OreDeposit_Icon
        ("Signal",                   "c6b1e572-cf52-4d4e-bf43-01f814816709"), // UI/HUD/GPS/Signal
        ("Warning",                  "9ebecdfd-d0e5-4f02-8a09-86ac5a5e1e87"), // UI/HUD/Character/Warning 80px
        ("Danger",                   "6f7b8023-bc20-4ff3-b289-392552a16a07"), // UI/HUD/GPS/Death
    };

    // The most icons ever offered: one line of the marker panel.
    private const int MaxIcons = 10;

    // Remembers, for each image, whether the game has it (checked once, then reused).
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ResourceHandle<TextureAsset>, bool> Registered = new();

    /// <summary>
    /// The game's normal personal-marker icon. Used as the safe replacement for any icon the game
    /// can't draw. Starts as the known ID, and is updated from the game's own settings when available.
    /// </summary>
    public static ResourceHandle<TextureAsset> Fallback => _fallback.Handle;

    // Kept inside a small read-only box that is swapped as a whole, so the HUD thread can never
    // read a half-updated value while the GPS screen is updating it.
    private sealed record FallbackBox(ResourceHandle<TextureAsset> Handle);
    private static volatile FallbackBox _fallback = new(new(Guid.Parse("3028b8a5-ea46-402a-9317-ee0cadc8a87d")));

    /// <summary>
    /// Does the game actually have this image? Asked for every marker on every HUD frame, so the
    /// answer is remembered. Any error while checking counts as "no", which is the safe answer.
    /// </summary>
    public static bool IsRegistered(ResourceHandle<TextureAsset> handle) =>
        Registered.GetOrAdd(handle, h =>
        {
            try { return h.IsGuid() && h.TryGetFileHandle(out _); }
            catch { return false; }
        });

    /// <summary>
    /// Builds the icon list from the table above, skipping any picture the game doesn't have.
    /// If that leaves room on the line, icons from the game's own GPS settings ("config") that
    /// are not in the table are added. Returns the icons in display order with their names.
    /// </summary>
    public static IReadOnlyList<(ResourceHandle<TextureAsset> Handle, string Name)> Build(GPSMarkersConfiguration? config)
    {
        var list = new List<(ResourceHandle<TextureAsset> Handle, string Name)>();
        int missing = 0;

        // Adds one icon to the list, unless it's empty, already listed, missing from the game,
        // or the line is full.
        void Add(ResourceHandle<TextureAsset> h, string name)
        {
            if (h == default || list.Count >= MaxIcons || list.Any(x => x.Handle == h))
                return;
            if (!IsRegistered(h))
            {
                missing++;
                return;
            }
            list.Add((h, name));
        }

        if (config != null && IsRegistered(config.PlayerCreatedMarkerIcon))
            _fallback = new FallbackBox(config.PlayerCreatedMarkerIcon);
        foreach (var (name, id) in Catalog)
            Add(new ResourceHandle<TextureAsset>(Guid.Parse(id)), name);
        if (config != null)
        {
            // Normally all of these are in the table already; this catches any a game update adds.
            Add(config.PlayerCreatedMarkerIcon, "Personal marker");
            Add(config.DefaultIcon, "Standard marker");
            Add(config.PlayerBackpackIcon, "Backpack");
            foreach (var h in config.Icons)
                Add(h, "GPS icon");
        }
        if (missing > 0)
            SE2Core.Log.Write($"{missing} icon(s) are not in this game build - not offered.");

        return list;
    }
}
