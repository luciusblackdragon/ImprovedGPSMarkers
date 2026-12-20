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
//   they are. So, while you pilot, this notes where your ship's antennas are (a few times a
//   second it re-reads which antennas the ship has; every tick, where they are now). An
//   antenna marker that sits at one of those spots is your own ship's. Because the marker's
//   position arrives a moment late, "at that spot" allows a little slack that grows with
//   your speed (see Slack).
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
    /// <summary>A marker this close to one of your antennas is yours, standing still (metres).</summary>
    private const double SlackStill = 15;
    /// <summary>Extra slack per m/s of speed: the marker's position arrives late, so it trails behind (seconds).</summary>
    private const double SlackPerSpeed = 0.5;
    /// <summary>The slack never grows past this (metres), so a ship flying alongside is not hidden too.</summary>
    private const double SlackMost = 120;
    /// <summary>A ship with more antennas than this only has the first ones tracked (a guard).</summary>
    private const int MostAntennas = 64;

    /// <summary>Where your ship's antennas are right now, and how much slack to allow. Never changed once made.</summary>
    private sealed record Snapshot(Vector3D[] Antennas, double Slack, long At);

    private static Feature _feature = null!;
    private static FieldInfo? _observedBlock;
    private static volatile Snapshot? _now;

    // Only touched by the cockpit's steering tick (one thread).
    private static CubeGridComponent? _grid;
    private static readonly List<AntennaComponent> Antennas = new();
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
    /// Runs every tick while you pilot. Notes where the ship's antennas are. Does nothing
    /// (beyond one cheap check) while the option is off.
    /// </summary>
    private static void SeatedPostfix(CockpitInputHandlerComponent __instance)
    {
        if (!Settings.HideOwnAntenna)
        {
            _now = null;
            _grid = null;       // nothing is kept while the option is off
            Antennas.Clear();
            return;
        }
        if (_observedBlock!.GetValue(__instance) is not CubeBlockComponent { Grid: { } grid })
            return;
        long now = Environment.TickCount64;

        // Which antennas does this ship have? Re-read now and then, and when you change ship.
        if (!ReferenceEquals(grid, _grid) || now - _scanned > RescanMs)
        {
            _grid = grid;
            _scanned = now;
            Antennas.Clear();
            grid.VisitAllBlocksWithComponent<AntennaComponent>(a => { if (Antennas.Count < MostAntennas) Antennas.Add(a); });
            if (!_loggedSeat) { _loggedSeat = true; Log.Write($"Own-ship antenna option live (piloting a ship with {Antennas.Count} antenna(s))."); }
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

        // Where is each antenna now? (An antenna can sit on a moving part with its own grid.)
        var spots = new Vector3D[Antennas.Count];
        int n = 0;
        foreach (var antenna in Antennas)
        {
            if (antenna.Entity.TryGet<CubeBlockComponent>() is not { Grid: { } home } block)
                continue;
            // The game puts the marker at the antenna block plus a small offset of the block's
            // own (e.g. the tip of the mast). Same sum here, so the spot matches the marker.
            WorldTransform homeTransform = home.Entity.Data.GetWorldTransform();
            var place = block.Data.GetRelativeTransform();
            Vector3 offset = Vector3.Transform(HUDMarkerPositionOffsetBaseComponent.GetOffsetOnEntity(antenna.Entity), place.Orientation);
            spots[n++] = WorldTransform.Transform((Vector3D)((Vector3)place.Position + offset), homeTransform);
        }
        if (n != spots.Length)
            Array.Resize(ref spots, n);
        _now = new Snapshot(spots, Math.Min(SlackStill + _speed * SlackPerSpeed, SlackMost), now);
    }

    /// <summary>Is this marker the antenna of the ship you are piloting right now?</summary>
    private static bool IsOwn(GPSMarker marker, Snapshot snapshot)
    {
        if (marker is not AntennaMarkersSessionComponent.AntennaHUDMarker)
            return false;
        Vector3D at = marker.Position;
        double nearest = double.MaxValue;
        foreach (var spot in snapshot.Antennas)
            nearest = Math.Min(nearest, Vector3D.DistanceSquared(in at, in spot));
        // Once: how far the first antenna marker seen is from your antennas, so the log can
        // show whether the slack fits. (A distance only - no names, no positions.)
        if (!_loggedNearest)
        {
            _loggedNearest = true;
            Log.Write($"Own-ship antenna check: first antenna marker seen is {Math.Sqrt(nearest):0.0} m from your nearest antenna (slack {snapshot.Slack:0} m).");
        }
        return nearest <= snapshot.Slack * snapshot.Slack;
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
            if (snapshot == null || levelsOfDetail == LevelsOfDetail.Map || snapshot.Antennas.Length == 0)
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
