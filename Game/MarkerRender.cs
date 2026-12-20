// =====================================================================================
// Game\MarkerRender.cs - drawing personal markers on the HUD in their chosen style
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Normally the game draws every GPS marker icon in plain white, all at the same size.
//   Only the marker's name, distance and its off-screen arrow use the marker's colour.
//
//   This file steps in while the game draws the HUD and, for YOUR PERSONAL markers only
//   (the ones you placed and can edit), changes two things:
//     - SIZE:  makes that marker's icon bigger or smaller - either a fixed size, or
//              (AUTO) bigger when you're close and smaller when you're far away.
//     - COLOUR: draws the icon in the marker's colour instead of white. If the marker
//              has its own icon colour, the icon and arrow use that, while the name and
//              distance keep the text colour.
//
//     - WAYPOINT: your one active waypoint (see Game\Waypoint.cs) is drawn a little
//              larger with a slow, gentle pulse - its icon on screen, or its arrow at
//              the screen edge when out of view, or the group icon if it's grouped with
//              nearby markers - so it's easy to pick out. Nothing else is added.
//
//   Everything else - mission markers, other system markers, groups of overlapping
//   markers ("bunches"), and anything other plugins draw - is left exactly as the game
//   draws it.
//
// HOW IT HOOKS IN (for the curious)
//   For each marker (or group of overlapping markers) the game calls "DisplayMarker",
//   which calls "DrawSingleMarker" for a lone marker, which calls "DrawIcon" to draw its
//   icon or edge arrow. Using the Harmony library, this plugin asks to be called just
//   BEFORE some of these ("prefix") and just AFTER ("postfix"):
//     0. Before DisplayMarker: note whether the active waypoint is in this marker/group.
//     1. Before DrawSingleMarker: note which marker is being drawn and enlarge/shrink its
//        icon size for this one drawing.
//     2. Before DrawIcon: if it's that personal marker, draw the icon in colour ourselves
//        and tell the game to skip its own white drawing.
//     3. After DrawSingleMarker: forget the marker again.
//   If any part of the game this relies on is missing after an update, the feature is
//   simply switched off (see SE2Core\Feature.cs) and the game draws markers as normal.
//
// THREADS
//   The HUD is drawn on a background "thread" (a separate line of work running at the
//   same time as the rest of the game). Game data must only be CHANGED on the main game
//   thread, so the one change this file ever makes (repairing a broken icon) is handed
//   over to the main thread via the game's "UpdateQueue".
// =====================================================================================
using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Utils;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Contracts;
using SE2Core;

namespace ImprovedGPSMarkers.Game;

internal static class MarkerRender
{
    // The personal marker currently being drawn (or nothing), and its own icon colour if it
    // has one. "ThreadStatic" gives each drawing thread its own copy, so two threads drawing
    // at once can never mix up each other's markers.
    [ThreadStatic] private static GPSMarker? _drawing;
    [ThreadStatic] private static ColorSRGB? _iconColor;
    // Is the active waypoint in the marker/group being displayed right now?
    [ThreadStatic] private static bool _waypointHere;

    // Each "...live" message is written to the log only once, to confirm the hook works.
    private static bool _loggedSize, _loggedTint, _loggedAuto, _loggedWaypoint, _loggedNames;

    /// <summary>
    /// Tells the safety library (SE2Core) which game functions this feature hooks into, and
    /// which of this file's functions to call. Nothing is hooked until every one is found.
    /// </summary>
    public static void Declare(Feature f)
    {
        f.Prefix(typeof(GPSMarkerHelpers), nameof(GPSMarkerHelpers.DrawSingleMarker), typeof(MarkerRender), nameof(DrawSinglePrefix));
        f.Postfix(typeof(GPSMarkerHelpers), nameof(GPSMarkerHelpers.DrawSingleMarker), typeof(MarkerRender), nameof(DrawSinglePostfix));
        f.Prefix(typeof(GPSMarkerHelpers), nameof(GPSMarkerHelpers.DrawIcon), typeof(MarkerRender), nameof(DrawIconPrefix));
    }

    /// <summary>
    /// The waypoint highlight is its own feature (see Game\Hooks.cs), so if a game update breaks
    /// these two hooks only the highlight switches off - colours and sizes keep working.
    /// </summary>
    public static void DeclareWaypoint(Feature f)
    {
        f.Prefix(typeof(GPSMarkerHelpers), nameof(GPSMarkerHelpers.DisplayMarker), typeof(MarkerRender), nameof(DisplayPrefix));
        f.Postfix(typeof(GPSMarkerHelpers), nameof(GPSMarkerHelpers.DisplayMarker), typeof(MarkerRender), nameof(DisplayPostfix));
    }

    /// <summary>
    /// "Always show marker names" is its own feature too (see Game\Hooks.cs): if a game update
    /// breaks its hook, only that option stops working.
    /// </summary>
    public static void DeclareNames(Feature f)
    {
        f.Prefix(typeof(GPSMarkerHelpers), nameof(GPSMarkerHelpers.DisplayMarker), typeof(MarkerRender), nameof(NamesPrefix));
    }

    /// <summary>
    /// Runs just before the game displays one marker or group on the HUD. The game has three
    /// ways to show a marker: "dynamic" (the name only for the marker in the middle of your
    /// screen - what you normally get on the HUD), "full" (every name, always) and the map's
    /// own. With the option on, this swaps "dynamic" for the game's own "full" for this one
    /// drawing. The map is left alone. Never stops the game's drawing.
    /// </summary>
    private static void NamesPrefix(ref LevelsOfDetail levelsOfDetail)
    {
        if (levelsOfDetail == LevelsOfDetail.Dynamic && Settings.AlwaysNames)
        {
            levelsOfDetail = LevelsOfDetail.Full;
            if (!_loggedNames) { _loggedNames = true; Log.Write("Always-show-names live (first marker shown with its name)."); }
        }
    }

    /// <summary>
    /// STEP 0 - runs just before the game displays one marker or one group of overlapping markers.
    /// Notes whether the active waypoint is among them. Never stops the game's drawing.
    /// </summary>
    private static void DisplayPrefix(ref MarkerBunch bunch)
    {
        _waypointHere = false;
        var markers = bunch.Markers;
        for (int i = 0; i < markers.Count; i++)
        {
            var m = markers[i].Marker;
            if (!IsPersonal(m))
                continue;
            Waypoint.Notice(m); // picks up a waypoint saved in the world, after loading
            if (Waypoint.IsActive(m))
                _waypointHere = true;
        }
    }

    /// <summary>Runs just after: forget again.</summary>
    private static void DisplayPostfix() => _waypointHere = false;

    /// <summary>Is this one of the player's own, editable markers? (Mission and system markers are not.)</summary>
    public static bool IsPersonal(GPSMarker? marker) => marker?.GPSMarkerType is { Editable: true };

    /// <summary>
    /// STEP 1 - runs just before the game draws one marker. For a personal marker it remembers
    /// the marker and changes the icon size for this one drawing. Never stops the game's drawing.
    /// </summary>
    /// <param name="settings">The game's drawing settings for this marker (icon size, fonts, ...).
    /// "ref" means changes made here are used by the game for this drawing.</param>
    /// <param name="marker">The marker being drawn.</param>
    /// <param name="distance">How far away the marker is, in metres (used by AUTO size).</param>
    private static void DrawSinglePrefix(ref GPSMarkerHelpers.MarkerDrawSettings settings, GPSMarker marker, double distance)
    {
        if (!IsPersonal(marker))
        {
            _drawing = null;
            return;
        }
        _drawing = marker;

        var extra = MarkerStyle.Read(marker.Description); // size and icon colour from the marker's tag
        _iconColor = extra.IconColor;
        float scale = extra.Size;
        if (extra.IsAuto)
        {
            scale = MarkerStyle.DistanceScale(distance, Settings.Near, Settings.Far); // one range for all markers
            if (!_loggedAuto) { _loggedAuto = true; Log.Write($"Distance size live (first marker {distance:0} m -> x{scale:0.00})."); }
        }
        // Final safety check: only ever apply a sensible, real number as a size.
        if (!float.IsFinite(scale) || scale <= 0f)
            scale = 1f;
        if (scale != 1f)
        {
            // These settings are a private copy for this one marker, so other markers are unaffected.
            settings.IconHalfSize *= scale;
            if (!_loggedSize) { _loggedSize = true; Log.Write($"Size hook live (first scaled marker x{scale})."); }
        }
    }

    /// <summary>STEP 3 - runs just after the game has drawn the marker: forget it.</summary>
    private static void DrawSinglePostfix() => _drawing = null;

    // Markers already queued for repair, so each is only repaired once. ("Weak" means this list
    // never keeps a deleted marker in memory.)
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GPSMarker, object> Repairing = new();

    /// <summary>
    /// Called from the GPS screen when you select one of your own markers.
    /// Fixes a personal marker whose saved icon is an image the game can't actually draw (an early
    /// version of this plugin could pick two such images, and drawing them crashed the game).
    /// The marker's icon is set back to the game's normal personal-marker icon. This also keeps
    /// the world safe for players who don't have the plugin.
    /// </summary>
    public static void Repair(GPSMarker m)
    {
        lock (Repairing) // "lock" = only one thread at a time may run this part
        {
            if (Repairing.TryGetValue(m, out _))
                return;
            Repairing.Add(m, new object());
        }
        var bad = m.Icon;
        // Hand the change to the main game thread, the only place game data may be changed.
        Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => Hooks.Render.Run(() =>
        {
            if (m.Icon == bad) // still broken? (the player may have changed it meanwhile)
            {
                m.Icon = IconCatalog.Fallback;
                // PRIVACY: the marker's name and position are deliberately NOT written to the log.
                Log.Write($"A personal marker had icon {bad}, which isn't in this game build - reset to the default personal icon.");
            }
        }));
    }

    /// <summary>
    /// STEP 2 - runs just before the game draws a marker's icon. For the personal marker noted in
    /// step 1 it draws the icon in colour itself and returns false ("game, skip your own drawing").
    /// In every other case it returns true and the game draws as normal.
    ///
    /// The drawing below copies what the game's own DrawIcon does for an on-screen icon, with one
    /// difference: the colour passed to DrawImage is the marker's colour instead of white.
    /// </summary>
    /// <param name="color">The marker's colour. Changed here to the icon colour when one is set.</param>
    /// <param name="icon">The image to draw. Swapped for the default icon if it can't be drawn.</param>
    /// <param name="fontSize">Out: text size for the name (larger when you're aiming at the marker).</param>
    /// <param name="inFocus">Out: is the crosshair over this marker?</param>
    /// <param name="__result">Out: the screen area the icon covers (the game places the text next to it).</param>
    private static bool DrawIconPrefix(ref GPSMarkerHelpers.MarkerDrawSettings settings, ImmediateDrawBatch drawBatch,
        Vector2 iconPosition, Vector2 reticlePosition, bool outsideScreen, ref ColorSRGB color,
        ref ResourceHandle<TextureAsset> icon, ref float fontSize, ref bool inFocus, ref BoundingBox2 __result)
    {
        // The active waypoint (alone, or inside a group): draw its icon/arrow a little larger
        // and gently pulsing. These settings are this one icon's private copy, so the name and
        // distance text are not affected. Done once per displayed marker/group.
        if (_waypointHere)
        {
            _waypointHere = false;
            settings.IconHalfSize *= Waypoint.Enlarge;
            settings.Opacity *= Waypoint.Pulse();
            if (!_loggedWaypoint) { _loggedWaypoint = true; Log.Write("Waypoint highlight live."); }
        }

        var m = _drawing;
        if (m == null)
            return true; // not a personal marker: the game draws it

        // Safety check: is this icon really the noted marker's? If not (for example the icon of
        // a group of markers), leave it to the game.
        if (icon != m.Icon || !MarkerStyle.SameColor(color, m.Color))
        {
            _drawing = null;
            return true;
        }

        // An image the game doesn't have would crash it: draw the default icon instead. This only
        // changes what is drawn on YOUR screen. The marker itself is only fixed when you select it
        // on the GPS screen (see StylePanel.Select), so drawing the HUD never changes saved data.
        if (!IconCatalog.IsRegistered(icon))
            icon = IconCatalog.Fallback;

        // Use the separate icon colour, if the marker has one (keeping the game's transparency).
        // The name and distance are drawn later by the game, still in the text colour.
        if (_iconColor is { } ic)
            color = new ColorSRGB(ic.R, ic.G, ic.B, color.A);

        // Marker off the edge of the screen: the game draws an arrow instead, already in "color".
        if (outsideScreen)
            return true;

        // Draw the icon: a square centred on the marker's screen position.
        float half = settings.IconHalfSize;
        var destination = new BoundingBox2(iconPosition - half, iconPosition + half);
        drawBatch.DrawImage(icon, in destination, GPSMarkerHelpers.ApplyOpacity(color, settings.Opacity), false, null, (BoundingBox2I?)null);

        // Work out, as the game does, whether the crosshair is over the marker (slightly
        // enlarged area), which makes the name text bigger.
        var focusBox = destination;
        focusBox.Inflate(settings.MarkerBBInflateAmount);
        inFocus = focusBox.Contains(reticlePosition) == ContainmentType.Contains;
        fontSize = inFocus ? settings.FocusFontSize : settings.RegularFontSize;
        __result = destination;

        if (!_loggedTint) { _loggedTint = true; Log.Write("Tint hook live (first personal marker drawn)."); }
        return false;
    }
}
