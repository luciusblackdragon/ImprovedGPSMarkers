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
//           [igm size=l icon=FF8A1F]
//       "igm" stands for ImprovedGPSMarkers. The tag never leaves the marker, is never
//       sent anywhere else, and contains only these settings.
//
//   OLDER VERSIONS
//   Earlier versions of the plugin also had an AUTO size (by distance) and a WAYPOINT
//   switch, and wrote sizes as numbers. Markers saved by those versions still work: the
//   old tag is read, anything no longer used is ignored, and the tag is quietly rewritten
//   in today's form the next time the marker is seen (see Game\MarkerRender.cs).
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
    // 1.0 is the game's normal size; 1.2 means 20% bigger; 0.8 means a fifth smaller.
    // The steps are deliberately gentle: XL is clearly bigger without filling the screen.
    // ---------------------------------------------------------------------------------
    public static readonly (string Label, string Tooltip, float Scale)[] Sizes =
    {
        ("S",  "Small",       0.8f),
        ("M",  "Normal",      1.0f),
        ("L",  "Large",       1.2f),
        ("XL", "Extra large", 1.45f),
    };

    /// <summary>The size for a name saved in a tag ("s", "m", "l", "xl"); false for anything else.</summary>
    private static bool TrySizeByName(string name, out float scale)
    {
        foreach (var (label, _, s) in Sizes)
            if (string.Equals(label, name, StringComparison.OrdinalIgnoreCase)) { scale = s; return true; }
        scale = 1f;
        return false;
    }

    /// <summary>
    /// Older versions saved the size as a number (0.75, 1, 1.4 or 1.85). This turns such a number
    /// into today's size with the same NAME: an old "L" stays L, an old "XL" stays XL.
    /// </summary>
    private static float SizeFromOldNumber(float v) =>
        v < 0.9f ? Sizes[0].Scale : v < 1.2f ? Sizes[1].Scale : v < 1.6f ? Sizes[2].Scale : Sizes[3].Scale;

    // ---------------------------------------------------------------------------------
    // THE DESCRIPTION TAG
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// The settings the plugin keeps in the tag:
    ///   Size      1 = normal (one of the sizes in the list above)
    ///   IconColor empty = "same as the text colour"
    ///   Outdated  the tag was written by an older version and should be rewritten (not saved)
    /// </summary>
    public readonly record struct Extra(float Size, ColorSRGB? IconColor, bool Outdated = false)
    {
        /// <summary>No tag: normal size, icon the same colour as the text.</summary>
        public static readonly Extra None = new(1f, null);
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
        bool outdated = false;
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
                        // Today's form: the size's name.
                        if (TrySizeByName(val, out float named))
                            size = named;
                        // Older form: a number. "NaN" (not-a-number) and "Infinity" count as numbers
                        // to the computer, so they are rejected explicitly.
                        else if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v))
                        {
                            size = SizeFromOldNumber(v);
                            outdated = true;
                        }
                        // Anything else - including the old "auto" - means normal size.
                        else
                            outdated = true;
                    }
                    // A colour is 6 hexadecimal digits: two each for red, green and blue (e.g. FF8A1F).
                    else if (key == "icon" && val.Length == 6 &&
                             int.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
                        icon = new ColorSRGB((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
                    // Any other name ("wp", "near", "far" from older versions, or anything
                    // unknown) is ignored, and removed when the tag is rewritten.
                    else
                        outdated = true;
                }
                // A tag that says nothing (for example only "size=m") is not needed at all.
                if (!outdated && size == 1f && icon == null)
                    outdated = true;
            }
        }
        catch (RegexMatchTimeoutException)
        {
            size = 1f; icon = null; outdated = false; // too slow: use normal settings, change nothing
        }

        var extra = new Extra(size, icon, outdated);
        if (Cache.Count > 512)
            Cache.Clear();
        Cache[description] = extra;
        return extra;
    }

    /// <summary>
    /// Returns the description with the plugin's tag updated to hold <paramref name="extra"/>.
    /// The player's own text is kept as it is. If nothing differs from normal, the tag is removed.
    /// If the result would be longer than the game allows, the player's text is shortened to fit.
    /// </summary>
    public static string Write(string? description, Extra extra)
    {
        string rest;
        try { rest = Tag.Replace(description ?? "", "").Trim(); }
        catch (RegexMatchTimeoutException) { return description ?? ""; } // can't read it safely: change nothing

        var parts = new List<string>();
        foreach (var (label, _, scale) in Sizes)
            if (scale != 1f && Math.Abs(extra.Size - scale) < 0.01f)
                parts.Add("size=" + label.ToLowerInvariant());
        if (extra.IconColor is { } c) parts.Add($"icon={c.R:X2}{c.G:X2}{c.B:X2}");
        if (parts.Count == 0)
            return rest;

        string tag = "[igm " + string.Join(" ", parts) + "]";
        // If the player's own text plus the tag is longer than the game allows, the player's
        // text is shortened (from the end) just enough to fit - never thrown away completely.
        int room = DescriptionMax - tag.Length - 1;
        if (rest.Length > room)
            rest = room > 0 ? rest[..room].TrimEnd() : "";
        return rest.Length == 0 ? tag : $"{rest} {tag}";
    }

    /// <summary>The description with only the size changed.</summary>
    public static string WithSize(string? description, float size) => Write(description, Read(description) with { Size = size });

    /// <summary>
    /// The description with its tag rewritten in today's form: the same size and icon colour,
    /// without anything older versions stored. The player's own text is untouched.
    /// </summary>
    public static string Tidy(string? description) => Write(description, Read(description));

    /// <summary>The description with only the icon colour changed (null = "same as text colour").</summary>
    public static string WithIconColor(string? description, ColorSRGB? color) => Write(description, Read(description) with { IconColor = color });

    /// <summary>Are two colours the same? (Compares red, green and blue; ignores transparency.)</summary>
    public static bool SameColor(ColorSRGB a, ColorSRGB b) => a.R == b.R && a.G == b.G && a.B == b.B;
}
