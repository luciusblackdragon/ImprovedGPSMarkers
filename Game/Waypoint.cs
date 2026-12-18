// =====================================================================================
// Game\Waypoint.cs - which marker is the player's active waypoint
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   You can make ONE of your personal markers your "active waypoint" (the WAYPOINT
//   switch on the GPS screen). On the HUD it then stands out from the other markers: its
//   icon - or its arrow at the screen edge when it's out of view - is drawn a little
//   larger with a slow, gentle pulse. Nothing else is added to the HUD.
//
//   Only one waypoint can be active. Choosing a new one switches the old one off, and
//   choosing the active one again switches it off.
//
//   The choice is remembered as "wp=1" in the marker's tag (see MarkerStyle.cs), so it
//   survives saving and reloading. If an old save somehow has more than one marker
//   flagged, only the first one the HUD comes across is treated as active.
// =====================================================================================
using Keen.Game2.Simulation.GameSystems.GPS;

namespace ImprovedGPSMarkers.Game;

internal static class Waypoint
{
    // The active waypoint. "Weak" means this never keeps a deleted marker in memory.
    // "volatile" because the HUD thread reads it while the game thread may change it.
    private static volatile WeakReference<GPSMarker>? _active;

    /// <summary>The active waypoint marker, if there is one and it's still flagged.</summary>
    public static GPSMarker? Active
    {
        get
        {
            if (_active is { } w && w.TryGetTarget(out var m) && MarkerStyle.Read(m.Description).Waypoint)
                return m;
            return null;
        }
    }

    /// <summary>Is this marker the active waypoint?</summary>
    public static bool IsActive(GPSMarker? m) => m != null && ReferenceEquals(Active, m);

    // When the HUD last drew the active waypoint (milliseconds since the PC started).
    private static long _activeSeen;

    /// <summary>
    /// Called by the HUD for each personal marker it draws. If this marker is flagged as the
    /// waypoint and no other waypoint is being drawn - none is known yet (for example just after
    /// loading a save), or the known one hasn't been seen for 2 seconds (you left that world, or
    /// deleted the marker) - this marker becomes the active one.
    /// </summary>
    public static void Notice(GPSMarker m)
    {
        long now = Environment.TickCount64;
        var current = Active;
        if (ReferenceEquals(current, m))
        {
            _activeSeen = now;
            return;
        }
        if (MarkerStyle.Read(m.Description).Waypoint && (current == null || now - _activeSeen > 2000))
        {
            _active = new WeakReference<GPSMarker>(m);
            _activeSeen = now;
        }
    }

    /// <summary>
    /// The WAYPOINT switch was clicked for this marker: make it the active waypoint, or switch it
    /// off if it already is. MUST run on the game thread (it changes marker descriptions).
    /// </summary>
    public static void Toggle(GPSMarker m)
    {
        var current = Active;
        // "Already the waypoint" also covers a flagged marker the HUD hasn't drawn yet (e.g. just
        // after loading), so one click always switches it off.
        bool isOn = ReferenceEquals(current, m) || (current == null && MarkerStyle.Read(m.Description).Waypoint);
        if (isOn)
        {
            m.Description = MarkerStyle.WithWaypoint(m.Description, false);
            _active = null;
            return;
        }
        if (current != null && !ReferenceEquals(current, m))
            current.Description = MarkerStyle.WithWaypoint(current.Description, false); // only one at a time
        m.Description = MarkerStyle.WithWaypoint(m.Description, true);
        _active = new WeakReference<GPSMarker>(m);
    }

    /// <summary>
    /// How strongly the waypoint shows right now: a slow, gentle pulse between 70% and 100%
    /// brightness, once every 1.6 seconds.
    /// </summary>
    public static float Pulse()
    {
        double t = Environment.TickCount64 % 1600 / 1600.0;
        return 0.85f + 0.15f * (float)Math.Cos(t * 2 * Math.PI);
    }

    /// <summary>How much larger the waypoint's icon or arrow is drawn than the marker's own size.</summary>
    public const float Enlarge = 1.3f;
}
