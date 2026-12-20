// =====================================================================================
// Game/IconCatalog.cs - the list of icons a player can choose from
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Builds the rows of icons shown in the GPS-screen style picker, in five groups:
//   points of interest, ships, bases, asteroids and ore, and combat.
//
//   Every icon is a picture that already ships with the game - the plugin adds no images
//   of its own. Because of that, the chosen icon can be stored in the marker itself, and
//   players without the plugin see the same icon too.
//
//   Where the pictures come from: the game's own GPS marker icons, its menu symbols, the
//   small pictures it uses for blocks and ores in the build menu, and a few of the images
//   it offers for LCD screens. The game has no ready-made "ship", "base" or "asteroid"
//   marker symbols, so those groups use the closest pictures it does have (a cockpit, a
//   colony symbol, a rock...).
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
    // The icons offered: (group, name shown in the tooltip, the picture's ID in the game).
    // The IDs were read from the game's own content index (game version 4.1.1.97); the file
    // each one belongs to is noted at the end of its line. Any the game no longer has are
    // filtered out by IsRegistered() below.
    private static readonly (string Group, string Name, string Id)[] Catalog =
    {
        ("POINTS OF INTEREST", "Pin (the game's default)", "3028b8a5-ea46-402a-9317-ee0cadc8a87d"), // UI/HUD/GPS/GPS
        ("POINTS OF INTEREST", "Objective",                "d5af2a12-1508-4046-944f-fccf44723e9e"), // UI/HUD/GPS/Mission-GPS
        ("POINTS OF INTEREST", "Star (outline)",           "887f6acc-d512-49ae-ac5d-870c87a33dbe"), // UI/Library/Icons/star
        ("POINTS OF INTEREST", "Star (gold)",              "175ee2f7-34ae-4d62-a24b-4db356d154cf"), // UI/Library/Icons/star-highlighted
        ("POINTS OF INTEREST", "Flag",                     "677561b7-23f3-44e7-b8c6-77d2d3b00e90"), // UI/Library/Icons/Quest_icon
        ("POINTS OF INTEREST", "Waypoint",                 "07181363-579d-4948-8f59-736f56a8d247"), // UI/Library/Icons/Mission
        ("POINTS OF INTEREST", "Target",                   "eab756aa-8049-4350-8ef6-0a5cdc46de4a"), // MainMenuData/UI/Terminal/from-current-position-icon
        ("POINTS OF INTEREST", "To explore",               "18e8e0e4-575b-480c-85b0-5b1424b9fecd"), // UI/Library/Icons/details
        ("POINTS OF INTEREST", "Warning",                  "9ebecdfd-d0e5-4f02-8a09-86ac5a5e1e87"), // UI/HUD/Character/Warning 80px
        ("POINTS OF INTEREST", "Warning sign",             "f2b8bc51-4ace-41c2-8f9a-e538bdd969c6"), // Blocks/LCDPanels/LCD_Screens/Warning
        ("POINTS OF INTEREST", "Danger",                   "6f7b8023-bc20-4ff3-b289-392552a16a07"), // UI/HUD/GPS/Death
        ("POINTS OF INTEREST", "Keep out",                 "537273e9-5fad-439b-92f2-99d1a9c6fdbe"), // Blocks/LCDPanels/LCD_Screens/Stop
        ("POINTS OF INTEREST", "Safe route",               "588887b2-550b-43d7-800e-4c9053d76e3f"), // Blocks/LCDPanels/LCD_Screens/Green Go
        ("POINTS OF INTEREST", "Locked",                   "9b277e26-d67a-46b5-ad5f-91d677a2a041"), // UI/HUD/GPS/Lock
        ("POINTS OF INTEREST", "Jump point",               "4e98fbe5-ad79-4ac2-9534-6d5c29e57df1"), // UI/HUD/GPS/FastTravel
        ("POINTS OF INTEREST", "Several things",           "29415b69-2eb9-4bf3-bb55-717e67842575"), // UI/HUD/GPS/Stacked

        ("SHIPS", "Ship (cockpit)",        "5071dd8b-723d-4f7c-84a1-33fa769ce6fa"), // Blocks/Cockpit/FighterCockpit icon
        ("SHIPS", "Ship (picture)",        "c1b5b4d8-915f-40a9-90d8-566e2182bd72"), // Blocks/LCDPanels/LCD_Screens/Spaceship 01
        ("SHIPS", "Pilot seat",            "3e6d0985-ab03-4ea9-9222-32f5aa69c663"), // Blocks/FlightSeat icon
        ("SHIPS", "Landing spot",          "968ba11c-3c2a-4042-ac47-01484606cdba"), // Blocks/LandingGear icon
        ("SHIPS", "Dock (connector)",      "ffece9a8-55fb-4763-b993-91fd9d9574c1"), // Blocks/Connectors icon

        ("BASES", "Base",                  "e72b74c1-7e3e-400e-98de-5bb39bce9045"), // UI/Library/Icons/Colonisation_white
        ("BASES", "Outpost",               "a6746f68-9bf6-4165-a5d7-6c1861e2786f"), // UI/Library/Icons/Sector_white
        ("BASES", "Trade station",         "567103f7-bc83-4247-80d0-e34e5ce8d843"), // UI/Library/Icons/trade-icon
        ("BASES", "Workshop",              "20b83fc7-e053-41d8-aac4-b59df4e86563"), // UI/Library/Icons/Crafting
        ("BASES", "Building site",         "622bb465-8ca5-498a-93a1-a270e11998b1"), // Blocks/LCDPanels/LCD_Screens/Construction 01
        ("BASES", "Tools",                 "7f2f8668-c734-4235-be7c-ef1c9ba21fa8"), // MainMenuData/UI/BlockActions/tools-icon
        ("BASES", "Medical",               "acf656d0-18fa-42cb-b790-af88ead77e94"), // Blocks/MedicalRoom icon
        ("BASES", "Health",                "3ef9f3ef-bdbe-4437-bde3-f6002a553ed4"), // UI/HUD/Character/HUD_Health
        ("BASES", "Cargo",                 "4e608bc4-728b-49af-bc61-5e1cd2979666"), // Blocks/CargoContainers icon
        ("BASES", "Reactor",               "b153020c-f066-4958-9903-9f87f53b3801"), // Blocks/Reactor icon
        ("BASES", "Solar",                 "563a219b-3b47-4392-832f-6cb2ce82528a"), // Blocks/SolarPanel icon
        ("BASES", "Power",                 "04442208-6cd7-4682-a3bf-4da5e6dc0eb1"), // MainMenuData/UI/BlockActions/power-Icon
        ("BASES", "Antenna tower",         "db237ea8-4a75-4fcb-88a3-ef4b544013a8"), // Blocks/Antennas icon
        ("BASES", "Signal",                "c6b1e572-cf52-4d4e-bf43-01f814816709"), // UI/HUD/GPS/Signal
        ("BASES", "Antenna",               "0c0cef0f-aade-4e29-b8b9-01aca8750b52"), // UI/HUD/Grid/Antenna Icon
        ("BASES", "Credits",               "bd36407f-85f9-4828-87d2-f73f8ac2243c"), // UI/Library/Icons/currency-icon

        ("ASTEROIDS AND ORE", "Asteroid",        "e15d3a0e-a912-49e2-b968-c77687949e7a"), // MainMenuData/UI/Terminal/Items/StoneOre
        ("ASTEROIDS AND ORE", "Asteroid (dark)", "78f1c2c9-c5ab-4905-8ea0-1993820b6fac"), // Environment/Materials/AsteroidRock icon
        ("ASTEROIDS AND ORE", "Planet or moon",  "80fd4698-498f-48d3-a820-dc81a16f7034"), // UI/Screens/QuickMenu/shape_sphere
        ("ASTEROIDS AND ORE", "Ore deposit",     "b64ff0bd-e0c0-4141-9eb8-39e36b83fff8"), // UI/HUD/GPS/OreDeposit_Icon
        ("ASTEROIDS AND ORE", "Iron ore",        "c1389e92-4630-48b3-ad49-bd8aae0440f8"), // Items/Ores/IronOre icon
        ("ASTEROIDS AND ORE", "Ice",             "17324d0f-c41c-4082-804b-b3784814e0a7"), // Items/Ores/IceOre icon
        ("ASTEROIDS AND ORE", "Mining",          "1885c53a-540c-4aca-9cec-1c019d0d57eb"), // Blocks/Drills icon

        ("COMBAT", "Turret",               "e262bb52-d5e7-4247-b718-a070468ca2b0"), // Blocks/RocketTurret icon
        ("COMBAT", "Weapons",              "4bce2bf1-f4be-4c24-beec-76025f058d3c"), // Blocks/LCDPanels/LCD_Screens/Defense
    };

    // The group for icons the game's own GPS settings list that are not in the table above.
    private const string GameGroup = "POINTS OF INTEREST";

    // The icons offered right now: the group, the name shown in the tooltip, and the picture.
    private static List<(ResourceHandle<TextureAsset> Handle, string Group, string Name)> _current = new();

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
    /// Builds the icon list from the table above plus anything else the game's GPS settings
    /// ("config") list, skipping duplicates and any picture the game doesn't have. Returns the
    /// icons in display order, each with its group and tooltip name.
    /// </summary>
    public static IReadOnlyList<(ResourceHandle<TextureAsset> Handle, string Group, string Name)> Build(GPSMarkersConfiguration? config)
    {
        var list = new List<(ResourceHandle<TextureAsset> Handle, string Group, string Name)>();
        int missing = 0;

        // Adds one icon to the list, unless it's empty, already listed, or missing from the game.
        void Add(ResourceHandle<TextureAsset> h, string group, string name)
        {
            if (h == default || list.Any(x => x.Handle == h))
                return;
            if (!IsRegistered(h))
            {
                missing++;
                return;
            }
            list.Add((h, group, name));
        }

        if (config != null && IsRegistered(config.PlayerCreatedMarkerIcon))
            _fallback = new FallbackBox(config.PlayerCreatedMarkerIcon);
        foreach (var (group, name, id) in Catalog)
            Add(new ResourceHandle<TextureAsset>(Guid.Parse(id)), group, name);
        if (config != null)
        {
            // Normally all of these are in the table already; this catches any a game update adds.
            Add(config.PlayerCreatedMarkerIcon, GameGroup, "Personal marker");
            Add(config.DefaultIcon, GameGroup, "Standard marker");
            Add(config.PlayerBackpackIcon, GameGroup, "Backpack");
            foreach (var h in config.Icons)
                Add(h, GameGroup, "GPS icon");
        }
        if (missing > 0)
            SE2Core.Log.Write($"{missing} icon(s) are not in this game build - not offered.");

        _current = list;
        return list;
    }
}
