// =====================================================================================
// Game\ListIcons.cs - each marker's icon and colour, shown in the GPS screen's list
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   The list of markers on the GPS screen normally shows only each marker's name and
//   distance. This file adds, at the left of every marker's line:
//       - a thin upright bar in the marker's TEXT colour,
//       - the marker's ICON, and
//       - a line under the icon in its ICON colour (the text colour if it has none),
//   so you can recognise a marker in the list the same way you do on the HUD.
//
//   The icon itself is shown in white: the game's menus have no way to recolour a
//   picture (only the HUD can), which is why the colours are shown as the bar and line.
//
//   Nothing is saved or changed by this file: it only reads the marker's colour, icon and
//   the plugin's tag in its description, and draws two small things on your own screen.
//
// HOW IT HOOKS IN (for the curious)
//   The game's GPS screen ("GPSView") tells its list how to build the line for a marker
//   through a "template". Once the game has built the screen, this file puts its own
//   template in front of the game's. Ours asks the GAME's template to build the line as
//   usual and then adds the bar and icon to it - so the line itself is still the game's.
//   If a game update changes the list, the feature finds nothing to add to and the list
//   just looks as it always did.
//
// THREADS
//   Everything here runs on the "UI thread" (the screen). It only reads marker values.
// =====================================================================================
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Keen.Game2.Client.UI.MapScreen;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Core.Render;

using Keen.VRage.Library.Utils;
using Keen.VRage.UI.AvaloniaInterface.Bitmaps;
using SE2Core;

namespace ImprovedGPSMarkers.Game;

internal static class ListIcons
{
    private static Feature _feature = null!;

    /// <summary>Tells SE2Core what this feature hooks into (see Game\Hooks.cs).</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        // Hook the moment the game finishes building the GPS screen. ("XamlIlPopulate" is the
        // name of the function the interface library uses to build it.)
        f.Postfix(typeof(GPSView), "!XamlIlPopulate", typeof(ListIcons), nameof(PopulatePostfix));
    }

    // GPS screens that already have our template, so it is never added twice.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GPSView, object> Attached = new();

    // The marks currently in a list, so they can be redrawn when a marker's style changes.
    // "Weak" means this never keeps a closed screen's lines in memory. UI thread only.
    private static readonly List<WeakReference<Mark>> Live = new();

    // Each icon's picture, loaded once. Empty (null) for an icon whose picture can't be loaded.
    // UI thread only.
    private static readonly Dictionary<ResourceHandle<TextureAsset>, IImage?> Pictures = new();

    private static bool _loggedFirst;

    /// <summary>Runs right after the game has built a GPS screen. "__1" is the screen being built.</summary>
    private static void PopulatePostfix(object __1) => _feature.Run(() =>
    {
        if (__1 is not GPSView view || Attached.TryGetValue(view, out _))
            return;
        Attached.Add(view, new object());

        // The list is the control the game named "PART_TreeView".
        Control? list = null;
        foreach (var node in view.GetLogicalDescendants())
            if (node is Control { Name: "PART_TreeView" } c) { list = c; break; }
        if (list == null)
        {
            Log.Write("GPS screen layout changed (marker list not found) - list icons not added.");
            return;
        }
        // The game's own template for a marker's line.
        IDataTemplate? gameTemplate = null;
        foreach (var t in list.DataTemplates)
            if (t is ITypedDataTemplate { DataType: { } type } && type == typeof(GPSMarkerViewModel)) { gameTemplate = t; break; }
        if (gameTemplate == null)
        {
            Log.Write("GPS screen layout changed (marker line template not found) - list icons not added.");
            return;
        }
        list.DataTemplates.Insert(0, new LineTemplate(gameTemplate)); // first in the list = asked first
        Log.Write("List icons added to the GPS marker list.");
    });

    /// <summary>A marker's style changed: redraw every mark that is on screen. UI thread.</summary>
    public static void Refresh()
    {
        for (int i = Live.Count - 1; i >= 0; i--)
        {
            if (Live[i].TryGetTarget(out var mark))
                mark.Show();
            else
                Live.RemoveAt(i);
        }
    }

    /// <summary>
    /// Our template for a marker's line: the game's own line, plus the mark. If anything about
    /// the game's line is not as expected, the line is returned exactly as the game built it.
    /// </summary>
    private sealed class LineTemplate : IDataTemplate
    {
        private readonly IDataTemplate _game;
        public LineTemplate(IDataTemplate game) => _game = game;

        public bool Match(object? data) => data is GPSMarkerViewModel && _feature.On;

        public Control? Build(object? param)
        {
            var line = _game.Build(param);
            try
            {
                if (line is Grid grid)
                    Decorate(grid);
            }
            catch (Exception ex)
            {
                // Never let a problem here stop the game showing its list.
                Log.Write($"List icon not added to a line ({ex.GetType().Name}).");
            }
            return line;
        }

        /// <summary>Adds the mark at the left of the line and moves the name right to make room.</summary>
        private static void Decorate(Grid grid)
        {
            // The marker's name is the game's first piece of text in the line's first column.
            TextBlock? name = null;
            foreach (var child in grid.Children)
                if (child is TextBlock t && Grid.GetColumn(t) == 0) { name = t; break; }
            if (name == null)
                return;
            var mark = new Mark();
            Grid.SetColumn(mark.Root, 0);
            grid.Children.Add(mark.Root);
            // The game leaves 16 units before the name; the mark needs 28.
            var pad = name.Padding;
            name.Padding = new Thickness(Math.Max(pad.Left, 28), pad.Top, pad.Right, pad.Bottom);

            // Follow whichever marker this line is showing (lines are re-used as the list scrolls).
            grid.DataContextChanged += (_, _) => _feature.Run(() => { mark.Marker = (grid.DataContext as GPSMarkerViewModel)?.GPSMarker; mark.Show(); });
            mark.Marker = (grid.DataContext as GPSMarkerViewModel)?.GPSMarker;
            mark.Show();
            Live.Add(new WeakReference<Mark>(mark));
            if (Live.Count > 256)
                Live.RemoveAll(w => !w.TryGetTarget(out _)); // forget lines that no longer exist
            if (!_loggedFirst) { _loggedFirst = true; Log.Write("List icons live (first marker line built)."); }
        }
    }

    /// <summary>The bar and icon for one line of the list.</summary>
    private sealed class Mark
    {
        public readonly StackPanel Root = new()
        {
            Orientation = Orientation.Horizontal, Spacing = 4, IsHitTestVisible = false, // clicks go through to the line
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
        };
        private readonly Border _bar = new() { Width = 3, Height = 18, CornerRadius = new CornerRadius(1) };
        private readonly Image _icon = new() { Width = 14, Height = 14 };
        private readonly Border _under = new() { Width = 16, Height = 2, CornerRadius = new CornerRadius(1) };
        public GPSMarker? Marker;

        public Mark()
        {
            var column = new StackPanel { Orientation = Orientation.Vertical, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            column.Children.Add(_icon);
            column.Children.Add(_under);
            Root.Children.Add(_bar);
            Root.Children.Add(column);
        }

        /// <summary>Draws the mark for the current marker (or hides it if there is none).</summary>
        public void Show()
        {
            var m = Marker;
            Root.IsVisible = m != null;
            if (m == null)
                return;
            var text = m.Color;
            var iconColor = MarkerRender.IsPersonal(m) && MarkerStyle.Read(m.Description).IconColor is { } own ? own : text;
            _bar.Background = new SolidColorBrush(Color.FromRgb(text.R, text.G, text.B));

            _under.Background = new SolidColorBrush(Color.FromRgb(iconColor.R, iconColor.G, iconColor.B));
            var picture = Picture(m.Icon);
            _icon.Source = picture;
            _icon.Opacity = picture == null ? 0 : 1; // no picture: keep the space, show nothing
        }
    }

    /// <summary>The picture for an icon (loaded once), or nothing if the game can't provide it.</summary>
    private static IImage? Picture(ResourceHandle<TextureAsset> handle)
    {
        if (Pictures.TryGetValue(handle, out var known))
            return known;
        IImage? picture = null;
        try
        {
            // An image the game doesn't have is shown as the default icon, as on the HUD.
            var safe = IconCatalog.IsRegistered(handle) ? handle : IconCatalog.Fallback;
            picture = MarkupImageConvert.Convert(safe) as IImage;
        }
        catch (Exception ex)
        {
            Log.Write($"Icon {handle}: no picture for the list ({ex.GetType().Name}).");
        }
        if (Pictures.Count > 256)
            Pictures.Clear(); // can't grow without limit
        Pictures[handle] = picture;
        return picture;
    }
}
