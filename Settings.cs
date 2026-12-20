// =====================================================================================
// Settings.cs - the plugin's own settings that apply to ALL markers
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Most choices belong to one marker and are saved in that marker (see MarkerStyle.cs).
//   Three things are different: they apply to every marker, so they are kept here, set from
//   the cog (⚙) on the GPS screen:
//     - the AUTO size range, for every marker set to AUTO;
//     - whether marker names are always shown on the HUD, or only for the marker you aim at;
//     - whether your own ship's antenna marker is hidden while you pilot that ship.
//
//   They are saved in one small text file on your PC:
//       %APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\settings.txt
//   containing just four lines, for example
//       near=500
//       far=5000
//       names=0
//       ownship=0
//   (near/far in metres: Large icon closer than "near", Small further than "far", Normal
//   between. names: 1 = always show names, 0 = only when aimed at, as the game does.
//   ownship: 1 = hide your own ship's antenna marker while you pilot it, 0 = show it.)
//   Nothing else is ever written to it, and it is never sent anywhere.
//
// SAFETY
//   The file is read with strict rules: only these four names, only whole numbers in the
//   allowed range, and only a small file. Anything else is ignored and the defaults are used.
// =====================================================================================
using System.Globalization;
using SE2Core;

namespace ImprovedGPSMarkers;

internal static class Settings
{
    private static readonly string FilePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", "ImprovedGPSMarkers", "settings.txt");

    // The pair is kept together, so a reader on another thread never sees one new and one old
    // number. Read by the HUD many times a second, set from the GPS screen; "volatile" makes sure
    // every thread sees the newest pair.
    private sealed record Range(int Near, int Far);
    private static volatile Range _range = new(MarkerStyle.DefaultNear, MarkerStyle.DefaultFar);
    private static volatile bool _alwaysNames;
    private static volatile bool _hideOwnAntenna;
    private static volatile bool _loaded;
    private static readonly object Lock = new();

    /// <summary>Large icon when closer than this many metres (AUTO size).</summary>
    public static int Near { get { Load(); return _range.Near; } }

    /// <summary>Small icon when further than this many metres (AUTO size).</summary>
    public static int Far { get { Load(); return _range.Far; } }

    /// <summary>Show every marker's name on the HUD all the time (true), or only for the one you aim at (false, the game's way).</summary>
    public static bool AlwaysNames { get { Load(); return _alwaysNames; } }

    /// <summary>Hide your own ship's antenna marker on the HUD while you sit in a cockpit of that ship.</summary>
    public static bool HideOwnAntenna { get { Load(); return _hideOwnAntenna; } }

    /// <summary>Reads the file now (called when the GPS screen opens, so the HUD never has to).</summary>
    public static void Preload() => Load();

    /// <summary>Reads the file the first time a setting is needed.</summary>
    private static void Load()
    {
        if (_loaded) return;
        lock (Lock)
        {
            if (_loaded) return;
            try
            {
                var info = new System.IO.FileInfo(FilePath);
                if (!info.Exists || info.Length > 1024)
                    return; // no file yet (or not one of ours): defaults (see "finally")
                int near = MarkerStyle.DefaultNear, far = MarkerStyle.DefaultFar;
                foreach (string line in System.IO.File.ReadAllLines(FilePath))
                {
                    var parts = line.Split('=', 2);
                    if (parts.Length != 2) continue;
                    // The two on/off choices: exactly "0" or "1", anything else is ignored.
                    string name = parts[0].Trim();
                    if (name is "names" or "ownship")
                    {
                        string flag = parts[1].Trim();
                        if (flag is "0" or "1")
                        {
                            if (name == "names") _alwaysNames = flag == "1";
                            else _hideOwnAntenna = flag == "1";
                        }
                        continue;
                    }
                    if (!int.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int v) ||
                        v < MarkerStyle.MinRange || v > MarkerStyle.MaxRange)
                        continue;
                    switch (parts[0].Trim())
                    {
                        case "near": near = v; break;
                        case "far": far = v; break;
                    }
                }
                if (far > near) _range = new Range(near, far);
            }
            catch (Exception ex)
            {
                Log.Write($"Settings file not readable ({ex.GetType().Name}) - using the default AUTO range.");
            }
            finally
            {
                _loaded = true; // only once the file has been read, so no one sees the defaults by mistake
            }
        }
    }

    /// <summary>Sets and saves the AUTO size range for all markers. Returns false if it isn't a sensible range.</summary>
    public static bool SetRange(int near, int far)
    {
        if (near < MarkerStyle.MinRange || far > MarkerStyle.MaxRange || far <= near)
            return false;
        Load();
        _range = new Range(near, far);
        Save();
        return true;
    }

    /// <summary>Sets and saves whether marker names are always shown on the HUD.</summary>
    public static void SetAlwaysNames(bool always)
    {
        Load();
        _alwaysNames = always;
        Save();
    }

    /// <summary>Sets and saves whether your own ship's antenna marker is hidden while you pilot it.</summary>
    public static void SetHideOwnAntenna(bool hide)
    {
        Load();
        _hideOwnAntenna = hide;
        Save();
    }

    /// <summary>Writes the four lines to the settings file (this plugin's own file, nothing else).</summary>
    private static void Save()
    {
        lock (Lock)
        {
            try
            {
                var range = _range;
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
                System.IO.File.WriteAllText(FilePath,
                    $"near={range.Near.ToString(CultureInfo.InvariantCulture)}\nfar={range.Far.ToString(CultureInfo.InvariantCulture)}\nnames={(_alwaysNames ? "1" : "0")}\nownship={(_hideOwnAntenna ? "1" : "0")}\n");
            }
            catch (Exception ex)
            {
                Log.Write($"Settings file not saved ({ex.GetType().Name}) - your choices apply until the game closes.");
            }
        }
    }
}
