// =====================================================================================
// Game\OwnShip.cs - "is this antenna marker the ship I'm flying?"
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   A ship's antenna puts a marker on your HUD so you can find the ship. That is useful
//   when you're outside it. When you're in its cockpit, the marker sits on top of you, and
//   at speed it trails behind and tries to catch up, which is distracting.
//
//   With the option on (the cog on the GPS screen: OWN SHIP ANTENNA), this hides that one
//   marker from your HUD while you sit in a cockpit of that ship. The antenna itself is not
//   touched: it keeps broadcasting, other players still see it, and the marker is back the
//   moment you leave the seat. The map screen is not affected.
//
// HOW
//   The game's antenna markers on your PC don't say which ship they belong to - only where
//   they are. And on your PC a ship's blocks don't say which of them are antennas either
//   (only the server knows that). But an antenna is always INSIDE its ship. So, while you
//   pilot, this notes the box each part of your ship fits in (the main body, and any part
//   on a rotor, hinge or piston), and where those boxes are right now. An antenna marker
//   that sits inside one of those boxes is your own ship's.
//
//   Because the marker's position arrives a moment late, the boxes are treated as a little
//   bigger than they are, and bigger still the faster you fly (see Slack).
//
//   Good to know: another ship's antenna that is inside your ship's box - for example a
//   small ship parked in your hangar - is hidden too while you pilot.
// =====================================================================================
using System.Diagnostics;
using System.Reflection;
using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers;
using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace ImprovedGPSMarkers.Game;

internal static class OwnShip
{
    /// <summary>How long after the cockpit's last steering tick you still count as piloting (ms).</summary>
    private const long SeatedMs = 500;
    /// <summary>How often the list of the ship's antennas is re-read (ms).</summary>
    private const long RescanMs = 2000;
    /// <summary>How much bigger than the ship its boxes are treated as, standing still (metres).</summary>
    private const double SlackStill = 15;
    /// <summary>Extra slack per m/s of speed: the marker's position arrives late, so it trails behind (seconds).</summary>
    private const double SlackPerSpeed = 0.5;
    /// <summary>The slack never grows past this (metres), so a ship flying alongside is not hidden too.</summary>
    private const double SlackMost = 120;
    /// <summary>A ship with more separate parts than this only has the first ones tracked (a guard).</summary>
    private const int MostParts = 64;

    /// <summary>One part of your ship: the box it fits in (in its own measurements) and where it is now.</summary>
    private readonly record struct Part(BoundingBox Box, WorldTransform Where);

    /// <summary>Where the parts of your ship are right now, and how much slack to allow. Never changed once made.</summary>
    private sealed record Snapshot(Part[] Parts, double Slack, long At);

    private static Feature _feature = null!;
    private static FieldInfo? _observedBlock;
    private static volatile Snapshot? _now;

    // Only touched by the cockpit's steering tick (one thread).
    private static CubeGridComponent? _grid;
    private static readonly List<CubeGridComponent> Parts = new();
    private static long _scanned;
    private static Vector3D _lastPosition;
    private static long _lastTicks;
    private static double _speed;
    private static bool _loggedSeat, _loggedHide, _loggedNearest;

    /// <summary>Game\Hooks.cs: "Hide your own ship's antenna marker while piloting (HUD option)".</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        // The cockpit's steering runs every tick while you pilot: that tells us you're seated, and in what.
        // (The game has two steering modes, each with its own step; only one runs at a time.)
        f.Postfix(typeof(CockpitInputHandlerComponent), "UpdateRotationData", typeof(OwnShip), nameof(SeatedPostfix));
        f.Postfix(typeof(CockpitInputHandlerComponent), "ComputeReticlePositioning", typeof(OwnShip), nameof(SeatedPostfix));
        _observedBlock = f.NeedField(typeof(CockpitInputHandlerComponent), "_observedBlock");
        // Just before the game displays one marker or group: take your own ship's antenna out of it.
        f.Prefix(typeof(GPSMarkerHelpers), nameof(GPSMarkerHelpers.DisplayMarker), typeof(OwnShip), nameof(DisplayPrefix));
    }

    /// <summary>
    /// Runs every tick while you pilot. Notes where the parts of the ship are. Does nothing
    /// (beyond one cheap check) while the option is off.
    /// </summary>
    private static void SeatedPostfix(CockpitInputHandlerComponent __instance)
    {
        if (!Settings.HideOwnAntenna)
        {
            _now = null;
            _grid = null;       // nothing is kept while the option is off
            Parts.Clear();
            return;
        }
        if (_observedBlock!.GetValue(__instance) is not CubeBlockComponent { Grid: { } grid })
            return;
        long now = Environment.TickCount64;

        // Which parts does this ship have (its body, and anything on rotors, hinges or pistons)?
        // Re-read now and then, and when you change ship.
        if (!ReferenceEquals(grid, _grid) || now - _scanned > RescanMs)
        {
            _grid = grid;
            _scanned = now;
            Parts.Clear();
            foreach (var entity in grid.GetAllGridsInShip())
                if (Parts.Count < MostParts && entity.TryGet<CubeGridComponent>() is { } part)
                    Parts.Add(part);
            if (Parts.Count == 0)
                Parts.Add(grid);
            if (!_loggedSeat) { _loggedSeat = true; Log.Write($"Own-ship antenna option live (piloting a ship made of {Parts.Count} part(s))."); }
        }

        // How fast is the ship going? Worked out from how far it moved since the last tick.
        Vector3D position = grid.Entity.Data.GetWorldTransform().Position;
        long ticks = Stopwatch.GetTimestamp();
        double dt = (ticks - _lastTicks) / (double)Stopwatch.Frequency;
        if (dt > 0.005 && dt < 0.5)
        {
            double speed = Vector3D.Distance(in position, in _lastPosition) / dt;
            if (double.IsFinite(speed))
                _speed += (Math.Min(speed, 2000) - _speed) * 0.2; // smoothed, so one odd tick doesn't matter
        }
        else if (dt >= 0.5)
            _speed = 0; // first tick after a break: no speed known yet
        if (dt > 0.005)
        {
            _lastPosition = position;
            _lastTicks = ticks;
        }

        // The box each part fits in, and where that part is now.
        var parts = new Part[Parts.Count];
        int n = 0;
        foreach (var part in Parts)
        {
            var data = part.Entity.Data;
            if (!data.TryGet<BoundingBoxData>(out var bounds) || !bounds.BoundingBox.Size.IsValid())
                continue;
            parts[n++] = new Part(bounds.BoundingBox, data.GetWorldTransform());
        }
        if (n != parts.Length)
            Array.Resize(ref parts, n);
        _now = new Snapshot(parts, Math.Min(SlackStill + _speed * SlackPerSpeed, SlackMost), now);
    }

    /// <summary>Is this marker the antenna of the ship you are piloting right now?</summary>
    private static bool IsOwn(GPSMarker marker, Snapshot snapshot)
    {
        if (marker is not AntennaMarkersSessionComponent.AntennaHUDMarker)
            return false;
        Vector3D at = marker.Position;
        float slack = (float)snapshot.Slack;
        // How far outside the nearest part's box the marker is (0 = inside it).
        float nearest = float.MaxValue;
        foreach (var part in snapshot.Parts)
        {
            // The marker's position as that part of the ship sees it, so the box test is a simple one.
            Vector3 local = (Vector3)WorldTransform.TransformInv(at, part.Where);
            Vector3 beyond = Vector3.Max(Vector3.Max(part.Box.Min - local, local - part.Box.Max), Vector3.Zero);
            nearest = Math.Min(nearest, beyond.Length());
        }
        // Once: how far the first antenna marker seen is from your ship, so the log can show
        // whether the slack fits. (A distance only - no names, no positions.)
        if (!_loggedNearest)
        {
            _loggedNearest = true;
            Log.Write($"Own-ship antenna check: first antenna marker seen is {nearest:0.0} m outside your ship's box (slack {slack:0} m).");
        }
        return nearest <= slack;
    }

    /// <summary>
    /// Runs just before the game displays one marker, or one group of overlapping markers, on
    /// the HUD. Takes your own ship's antenna marker out of the group for this one drawing. If
    /// nothing is left, the game's drawing of this (now empty) group is skipped - the only case
    /// where this returns false. The map screen is left alone.
    /// </summary>
    private static bool DisplayPrefix(ref MarkerBunch bunch, LevelsOfDetail levelsOfDetail)
    {
        try
        {
            var snapshot = _now;
            if (snapshot == null || levelsOfDetail == LevelsOfDetail.Map || snapshot.Parts.Length == 0)
                return true;
            if (Environment.TickCount64 - snapshot.At > SeatedMs || !Settings.HideOwnAntenna)
                return true; // you've left the seat, or switched the option off

            var markers = bunch.Markers;
            bool removed = false;
            for (int i = markers.Count - 1; i >= 0; i--)
            {
                if (!IsOwn(markers[i].Marker, snapshot))
                    continue;
                markers.RemoveAt(i);
                removed = true;
            }
            if (!removed)
                return true;
            bunch.Markers = markers;
            if (!_loggedHide) { _loggedHide = true; Log.Write("Own-ship antenna marker hidden (first time this session)."); }
            return markers.Count > 0;
        }
        catch (Exception ex)
        {
            // Never let a problem here stop the game drawing its markers.
            _now = null;
            Log.Write($"Own-ship antenna check failed ({ex.GetType().Name}); markers are drawn as normal.");
            return true;
        }
    }
}
