// =====================================================================================
// Game\Hooks.cs - the list of the plugin's features
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The plugin is made of five independent features:
//     1. "Render" - draws your personal markers on the HUD in their chosen colour and
//        size (Game\MarkerRender.cs).
//     2. "Names" - the option to always show marker names on the HUD (Game\MarkerRender.cs).
//     3. "OwnAntenna" - the option to hide your own ship's antenna marker while you
//        pilot that ship (Game\OwnShip.cs).
//     4. "Editor" - adds the style picker to the GPS screen (Game\StylePanel.cs).
//     5. "List" - shows each marker's icon and colour in the GPS screen's list
//        (Game\ListIcons.cs).
//
//   When the game starts, the safety library (SE2Core) checks that every part of the
//   game each feature needs still exists, and only then switches that feature on. The
//   log gets one line per feature saying ON or OFF (and why). So if a game update
//   breaks one feature, only that feature turns off - the game and the other features
//   keep working.
//
// PLAYING NICELY WITH OTHER PLUGINS
//   - It uses its own Harmony name ("se2.improvedgpsmarkers") and the same Harmony
//     version (2.4.2) as the other SE2 Plugin Loader plugins.
//   - It uses no keyboard keys at all, so it can never clash with another plugin's keys.
//   - Only one hook ever replaces game drawing (the icon of a personal marker that is
//     on screen). Every other marker, arrow and group is drawn by the game as normal.
// =====================================================================================
using SE2Core;

namespace ImprovedGPSMarkers.Game;

// "[FeatureDeclarations]" is a label that tells SE2Core "the feature list is in here".
[FeatureDeclarations]
internal static class Hooks
{
    // The five features. Other files use these to run code "as part of" a feature, so that
    // an error in that code switches off just that feature instead of crashing the game.
    public static Feature Render = null!, Names = null!, OwnAntenna = null!, Editor = null!, List = null!;

    /// <summary>Called once by SE2Core at start-up to define the features.</summary>
    public static void Declare()
    {
        Render = Feature.Define("Coloured, sized personal marker icons (HUD)", MarkerRender.Declare);
        Names = Feature.Define("Always show marker names (HUD option)", MarkerRender.DeclareNames);
        OwnAntenna = Feature.Define("Hide your own ship's antenna marker while piloting (HUD option)", OwnShip.Declare);
        Editor = Feature.Define("Marker style picker (GPS screen)", StylePanel.Declare);
        List = Feature.Define("Marker icon and colour in the list (GPS screen)", ListIcons.Declare);
    }
}
