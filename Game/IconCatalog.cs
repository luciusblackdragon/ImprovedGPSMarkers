// =====================================================================================
// Game\IconCatalog.cs - the list of icons a player can choose from
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Builds the row of icons shown in the GPS-screen style picker. Every icon is an
//   image that already ships with the game - the plugin adds no images of its own.
//   Because of that, the chosen icon can be stored in the marker itself, and players
//   without the plugin see the same icon too (just in white).
//
//   Where the icons come from:
//     1. The game's own GPS marker icons (personal marker, standard marker, backpack...).
//     2. The small images the game offers for LCD screens ("station icons").
//
//   Each game image is identified by a "GUID" - a long unique ID such as
//   3028b8a5-ea46-402a-9317-ee0cadc8a87d. Some IDs the game lists don't actually exist
//   in the current game build, and drawing one of those crashes the game. So every icon
//   is checked first, and only icons the game really has are offered.
// =====================================================================================
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Extensions;
using Keen.VRage.Library.Utils;

namespace ImprovedGPSMarkers.Game;

internal static class IconCatalog
{
    // The image IDs listed in the game's LCD image list
    // (GameData\Vanilla\Content\System\Configurations\LcdImageCatalogConfiguration.def).
    // Some of these are not in the game (two weren't, when this was written); they are
    // filtered out by IsRegistered() below.
    private static readonly string[] LcdCatalog =
    {
        "0c37e2cf-7215-4cd4-b4ba-82843e903051",
        "6f7b8023-bc20-4ff3-b289-392552a16a07",
        "3028b8a5-ea46-402a-9317-ee0cadc8a87d",
        "d5af2a12-1508-4046-944f-fccf44723e9e",
        "b64ff0bd-e0c0-4141-9eb8-39e36b83fff8",
        "4577e525-7cad-4224-90d9-0188e2dfc44c",
        "c6b1e572-cf52-4d4e-bf43-01f814816709",
        "e5d91627-3a2c-4de2-b752-48544f3710e0",
    };

    // The icons offered right now, with the name shown in each one's tooltip.
    private static List<(ResourceHandle<TextureAsset> Handle, string Name)> _current = new();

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
    /// Builds the icon list from the game's GPS settings ("config") plus the LCD images, skipping
    /// duplicates and any image the game doesn't have. Returns the icons in display order.
    /// </summary>
    public static IReadOnlyList<ResourceHandle<TextureAsset>> Build(GPSMarkersConfiguration? config)
    {
        var list = new List<(ResourceHandle<TextureAsset>, string)>();

        // Adds one icon to the list, unless it's empty, already listed, or missing from the game.
        void Add(ResourceHandle<TextureAsset> h, string name)
        {
            if (h == default || list.Any(x => x.Item1 == h))
                return;
            if (!IsRegistered(h))
            {
                SE2Core.Log.Write($"Icon {h} is not a registered texture in this game build - not offered.");
                return;
            }
            list.Add((h, name));
        }

        if (config != null)
        {
            if (IsRegistered(config.PlayerCreatedMarkerIcon))
                _fallback = new FallbackBox(config.PlayerCreatedMarkerIcon);
            Add(config.PlayerCreatedMarkerIcon, "Personal marker (default)");
            Add(config.DefaultIcon, "Standard marker");
            Add(config.PlayerBackpackIcon, "Backpack");
            foreach (var h in config.Icons)
                Add(h, "GPS icon");
        }
        foreach (var g in LcdCatalog)
            Add(new ResourceHandle<TextureAsset>(Guid.Parse(g)), "Station icon");

        _current = list;
        return list.Select(x => x.Item1).ToList();
    }

    /// <summary>The tooltip text for the icon at this position in the list, e.g. "Station icon 5".</summary>
    public static string NameOf(int index) =>
        index >= 0 && index < _current.Count ? $"{_current[index].Name} {index + 1}" : $"Icon {index + 1}";
}
