// =====================================================================================
// Settings.cs - the plugin's own settings that apply to ALL markers
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   Most choices belong to one marker and are saved in that marker (see MarkerStyle.cs).
//   Two things are different: they apply to every marker, so they are kept here, set from
//   the cog at the top right of the marker panel on the GPS screen:
//     - whether marker names are always shown on the HUD, or only for the marker you aim at;
//     - whether your own ship's antenna marker is hidden while you pilot that ship.
//
//   They are saved in one small text file on your PC:
//       %APPDATA%\SpaceEngineers2\ImprovedGPSMarkers\settings.txt
//   containing just two lines, for example
//       names=0
//       ownship=0
//   (names: 1 = always show names, 0 = only when aimed at, as the game does.
//   ownship: 1 = hide your own ship's antenna marker while you pilot it, 0 = show it.)
//   Nothing else is ever written to it, and it is never sent anywhere.
//
//   OLDER VERSIONS also kept two distances for an "AUTO" size here ("near=" and "far=").
//   That option is gone. If the file still has those lines they are ignored, and the file
//   is quietly rewritten without them; your two choices above are kept.
//
// SAFETY
//   The file is read with strict rules: only these two names, only "0" or "1", and only a
//   small file. Anything else is ignored and the defaults are used.
// =====================================================================================
using SE2Core;

namespace ImprovedGPSMarkers;

internal static class Settings
{
    private static readonly string FilePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", "ImprovedGPSMarkers", "settings.txt");

    // Read by the HUD many times a second, set from the GPS screen; "volatile" makes sure
    // every thread sees the newest value.
    private static volatile bool _alwaysNames;
    private static volatile bool _hideOwnAntenna;
    private static volatile bool _loaded;
    private static readonly object Lock = new();

    /// <summary>Show every marker's name on the HUD all the time (true), or only for the one you aim at (false, the game's way).</summary>
    public static bool AlwaysNames { get { Load(); return _alwaysNames; } }

    /// <summary>Hide your own ship's antenna marker on the HUD while you sit in a cockpit of that ship.</summary>
    public static bool HideOwnAntenna { get { Load(); return _hideOwnAntenna; } }

    /// <summary>Reads the file now (called when the GPS screen opens, so the HUD rarely has to).</summary>
    public static void Preload() => Load();

    /// <summary>Reads the file the first time a setting is needed.</summary>
    private static void Load()
    {
        if (_loaded) return;
        lock (Lock)
        {
            if (_loaded) return;
            bool oldLines = false;
            try
            {
                var info = new System.IO.FileInfo(FilePath);
                if (!info.Exists || info.Length > 1024)
                    return; // no file yet (or not one of ours): defaults (see "finally")
                foreach (string line in System.IO.File.ReadAllLines(FilePath))
                {
                    var parts = line.Split('=', 2);
                    if (parts.Length != 2) continue;
                    string name = parts[0].Trim(), flag = parts[1].Trim();
                    // The two on/off choices: exactly "0" or "1", anything else is ignored.
                    if (name is "names" or "ownship")
                    {
                        if (flag is "0" or "1")
                        {
                            if (name == "names") _alwaysNames = flag == "1";
                            else _hideOwnAntenna = flag == "1";
                        }
                    }
                    // Left over from the AUTO size of older versions: no longer used.
                    else if (name is "near" or "far")
                        oldLines = true;
                }
            }
            catch (Exception ex)
            {
                Log.Write($"Settings file not readable ({ex.GetType().Name}) - using the defaults.");
            }
            finally
            {
                _loaded = true; // only once the file has been read, so no one sees the defaults by mistake
            }
            if (oldLines)
            {
                Save(); // the same two choices, without the old lines
                Log.Write("Settings file tidied: the AUTO size distances from an older version were removed.");
            }
        }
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

    /// <summary>Writes the two lines to the settings file (this plugin's own file, nothing else).</summary>
    private static void Save()
    {
        lock (Lock)
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
                System.IO.File.WriteAllText(FilePath,
                    $"names={(_alwaysNames ? "1" : "0")}\nownship={(_hideOwnAntenna ? "1" : "0")}\n");
            }
            catch (Exception ex)
            {
                Log.Write($"Settings file not saved ({ex.GetType().Name}) - your choices apply until the game closes.");
            }
        }
    }
}
