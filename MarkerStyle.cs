// =====================================================================================
// MarkerStyle.cs - the plugin's rules for colours, sizes and how they are saved
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   This file holds the "menu" of choices a player can make for a personal GPS marker
//   (the 12 colours, the sizes) and the rules for remembering those choices.
//
//   HOW CHOICES ARE SAVED
//   A GPS marker in the game already has a colour, an icon and a description. The
//   game saves these with your world and, in multiplayer, keeps them in step with the
//   server. This plugin reuses them instead of inventing its own save file:
//     - TEXT COLOUR  -> the marker's own colour (so players without the plugin still see it)
//     - ICON         -> the marker's own icon
//     - SIZE and a separate ICON COLOUR have no place in the game's marker, so they are
//       written as a short tag at the end of the marker's description, for example
//           [igm size=1.4 icon=FF8A1F]      or      [igm size=auto]
//       "igm" stands for ImprovedGPSMarkers. The tag never leaves the marker, is never
//       sent anywhere else, and contains only these settings.
//
//   This file never talks to the game directly; it only works on plain values (text,
//   numbers, colours), which makes it easy to read and safe to change.
// =====================================================================================
using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Keen.VRage.Library.Mathematics;

namespace ImprovedGPSMarkers;

internal static class MarkerStyle
{
    // ---------------------------------------------------------------------------------
    // THE COLOUR LIST
    // 12 colours picked to suit the Space Engineers 2 HUD: bright, clear "signal" colours
    // that stand out against space, planets and the game's white interface.
    // Each entry is (name shown in the tooltip, red/green/blue values from 0 to 255).
    // White is first because it is the game's normal marker colour.
    // ---------------------------------------------------------------------------------
    public static readonly (string Name, ColorSRGB Color)[] Palette =
    {
        ("Standard white",  new ColorSRGB(255, 255, 255)),
        ("Signal orange",   new ColorSRGB(255, 138, 31)),
        ("Amber",           new ColorSRGB(255, 194, 51)),
        ("Hazard yellow",   new ColorSRGB(245, 225, 60)),
        ("Bio green",       new ColorSRGB(139, 224, 78)),
        ("Emerald",         new ColorSRGB(47, 208, 138)),
        ("Ice cyan",        new ColorSRGB(60, 215, 240)),
        ("Nav blue",        new ColorSRGB(76, 155, 255)),
        ("Nebula violet",   new ColorSRGB(154, 124, 255)),
        ("Plasma magenta",  new ColorSRGB(228, 91, 216)),
        ("Red alert",       new ColorSRGB(255, 74, 61)),
        ("Hull grey",       new ColorSRGB(160, 170, 180)),
    };

    // ---------------------------------------------------------------------------------
    // THE SIZE LIST
    // Each entry is (button label, tooltip, how much bigger or smaller than normal).
    // 1.0 is the game's normal size; 1.4 means 40% bigger; 0.75 means a quarter smaller.
    // AUTO is a special value meaning "work the size out from the distance".
    // ---------------------------------------------------------------------------------

    /// <summary>The special size value that means "size by distance".</summary>
    public const float AutoSize = -1f;

    public static readonly (string Label, string Tooltip, float Scale)[] Sizes =
    {
        ("S",    "Small",  0.75f),
        ("M",    "Normal", 1.0f),
        ("L",    "Large",  1.4f),
        ("XL",   "Huge",   1.85f),
        ("AUTO", "By distance: bigger when close, smaller far away", AutoSize),
    };

    // ---------------------------------------------------------------------------------
    // SIZE BY DISTANCE (the AUTO option)
    // Within 50 m the icon is twice normal size. At 20 km or more it is 0.7x normal.
    // In between it shrinks smoothly. The shrinking is "logarithmic", which simply means
    // each step of 10x further away shrinks it by the same amount - so going from 100 m
    // to 1 km feels like the same change as going from 1 km to 10 km.
    // ---------------------------------------------------------------------------------
    private const double NearMeters = 50, FarMeters = 20000;
    private const float NearScale = 2.0f, FarScale = 0.7f;

    /// <summary>How big (compared to normal) an AUTO-sized icon should be at this distance in metres.</summary>
    public static float DistanceScale(double meters)
    {
        // "!(meters > NearMeters)" is also true for an invalid number, so bad input gives
        // a sensible size instead of an error.
        if (!(meters > NearMeters)) return NearScale;
        if (meters >= FarMeters) return FarScale;
        // 0 at 50 m, 1 at 20 km, evenly spread on a logarithmic scale in between.
        double t = Math.Log(meters / NearMeters) / Math.Log(FarMeters / NearMeters);
        return (float)(NearScale + (FarScale - NearScale) * t);
    }

    // ---------------------------------------------------------------------------------
    // THE DESCRIPTION TAG
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// The two settings the plugin keeps in the tag: the size (1 = normal, or AutoSize), and
    /// an optional icon colour (empty = "same as the text colour").
    /// </summary>
    public readonly record struct Extra(float Size, ColorSRGB? IconColor)
    {
        /// <summary>No tag: normal size, icon the same colour as the text.</summary>
        public static readonly Extra None = new(1f, null);
        public bool IsAuto => Size == AutoSize;
    }

    // The game allows marker descriptions of at most 250 characters.
    private const int DescriptionMax = 250;

    // SAFETY: descriptions can come from other players on a server, so the tag reader is
    // given a strict time limit. If a description were ever crafted to make the reader slow,
    // it gives up after 50 milliseconds and the marker just shows with normal settings.
    private static readonly TimeSpan ReadLimit = TimeSpan.FromMilliseconds(50);

    // A "regular expression" is a pattern for finding text. This one finds the tag:
    // "[igm", then any number of " name=value" pairs, then "]". Names are lower-case letters;
    // values are letters, digits and dots only - nothing else is ever accepted.
    private static readonly Regex Tag = new(@"\s*\[igm(?<kv>(?:\s+[a-z]+=[0-9A-Za-z.]+)*)\s*\]",
        RegexOptions.CultureInvariant, ReadLimit);
    // And this one picks out each "name=value" pair inside the tag.
    private static readonly Regex Pair = new(@"([a-z]+)=([0-9A-Za-z.]+)",
        RegexOptions.CultureInvariant, ReadLimit);

    // The HUD asks for every marker's settings many times a second, so the answer for each
    // description is remembered here instead of being worked out again every time.
    // It is emptied if it ever holds more than 512 descriptions, so it can't grow without limit.
    private static readonly ConcurrentDictionary<string, Extra> Cache = new(StringComparer.Ordinal);

    /// <summary>Reads the plugin's settings out of a marker's description (normal settings if there is no tag).</summary>
    public static Extra Read(string? description)
    {
        if (string.IsNullOrEmpty(description))
            return Extra.None;
        // SAFETY: the game limits descriptions to 250 characters, so anything much longer didn't
        // come from the normal game and is ignored rather than examined.
        if (description.Length > DescriptionMax + 50)
            return Extra.None;
        if (Cache.TryGetValue(description, out var cached))
            return cached;

        float size = 1f;
        ColorSRGB? icon = null;
        try
        {
            var m = Tag.Match(description);
            if (m.Success)
            {
                foreach (Match p in Pair.Matches(m.Groups["kv"].Value))
                {
                    string key = p.Groups[1].Value, val = p.Groups[2].Value;
                    if (key == "size")
                    {
                        if (val == "auto")
                            size = AutoSize;
                        // SAFETY: "NaN" (not-a-number) and "Infinity" count as numbers to the
                        // computer, so they are rejected explicitly; real sizes are kept between
                        // 0.5x and 2.5x whatever the tag says.
                        else if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v))
                            size = Math.Clamp(v, 0.5f, 2.5f);
                    }
                    // A colour is 6 hexadecimal digits: two each for red, green and blue (e.g. FF8A1F).
                    else if (key == "icon" && val.Length == 6 &&
                             int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
                        icon = new ColorSRGB((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
                    // Any other name is ignored.
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            size = 1f; icon = null; // too slow to read: use normal settings (see "SAFETY" above)
        }

        var extra = new Extra(size, icon);
        if (Cache.Count > 512)
            Cache.Clear();
        Cache[description] = extra;
        return extra;
    }

    /// <summary>
    /// Returns the description with the plugin's tag updated to hold <paramref name="extra"/>.
    /// The player's own text is kept as it is. If nothing differs from normal, the tag is removed.
    /// If the result would be longer than the game allows, only the tag is kept.
    /// </summary>
    public static string Write(string? description, Extra extra)
    {
        string rest;
        try { rest = Tag.Replace(description ?? "", "").Trim(); }
        catch (RegexMatchTimeoutException) { return description ?? ""; } // can't read it safely: change nothing

        var parts = new List<string>();
        if (extra.IsAuto) parts.Add("size=auto");
        else if (Math.Abs(extra.Size - 1f) > 0.001f) parts.Add("size=" + extra.Size.ToString("0.##", CultureInfo.InvariantCulture));
        if (extra.IconColor is { } c) parts.Add($"icon={c.R:X2}{c.G:X2}{c.B:X2}");
        if (parts.Count == 0)
            return rest;

        string tag = "[igm " + string.Join(" ", parts) + "]";
        string joined = rest.Length == 0 ? tag : $"{rest} {tag}";
        return joined.Length <= DescriptionMax ? joined : tag;
    }

    /// <summary>The description with only the size changed.</summary>
    public static string WithSize(string? description, float size) => Write(description, Read(description) with { Size = size });

    /// <summary>The description with only the icon colour changed (null = "same as text colour").</summary>
    public static string WithIconColor(string? description, ColorSRGB? color) => Write(description, Read(description) with { IconColor = color });

    /// <summary>Are two colours the same? (Compares red, green and blue; ignores transparency.)</summary>
    public static bool SameColor(ColorSRGB a, ColorSRGB b) => a.R == b.R && a.G == b.G && a.B == b.B;
}
