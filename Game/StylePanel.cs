// =====================================================================================
// Game\StylePanel.cs - the style picker on the GPS screen
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   When you open the map and go to the GPS tab, the game shows a detail panel for the
//   selected marker (its name and coordinates). This file adds to that panel:
//       a COG button - top right of the panel: opens the settings for ALL markers -
//                      whether marker names always show on the HUD, and whether your own
//                      ship's antenna marker is hidden while you pilot it
//       TEXT COLOUR  - 12 colours for the marker's name and distance
//       ICON COLOUR  - "=" (same as the text) or one of the 12 colours, for the icon
//       ICON         - the icons the game has (see Game\IconCatalog.cs)
//       SIZE         - S, M, L or XL
//   The tile matching the marker's current style has a white outline.
//
//   The panel is made wider and as tall as it needs to be, so every row fits on one line
//   and the game's panel background reaches down behind the new rows. On a small screen,
//   if it would run off the bottom, the new rows scroll instead.
//
//   The game only shows this panel for YOUR PERSONAL markers. Mission and system markers
//   can't be edited, so there is nothing to change for those.
//
//   Clicking a tile changes the marker itself. The game then saves the change with the
//   world and, in multiplayer, sends it to the server - exactly as when you rename a
//   marker. This file never saves or sends anything on its own.
//
// HOW IT HOOKS IN (for the curious)
//   The game's screens are built with a user-interface library called Avalonia. The GPS
//   detail panel is a class called "GPSMarkerDetail". Once the game has finished building
//   that panel, this file adds one more row to its layout containing the style section.
//
// THREADS
//   The screen runs on the "UI thread"; game data may only be changed on the main game
//   thread. So a click doesn't change the marker directly: it hands the change over to
//   the game thread through the game's "UpdateQueue". When the marker changes, the
//   outlines are refreshed back on the UI thread.
// =====================================================================================
using System.ComponentModel;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Keen.Game2.Client.UI.MapScreen;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.UI.AvaloniaInterface.Bitmaps;
using SE2Core;

namespace ImprovedGPSMarkers.Game;

internal static class StylePanel
{
    // A private setting of the game's GPS screen that holds the game's GPS options (including
    // its icon list). It isn't normally reachable from outside, so it's looked up by name; if a
    // game update renames it, the feature switches off rather than misbehaving.
    private static FieldInfo? _configField; // GPSViewModel._markersConfiguration
    private static Feature _feature = null!;

    /// <summary>Tells SE2Core what this feature hooks into (see Game\Hooks.cs).</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        // Hook the moment the game finishes building a GPS detail panel. ("XamlIlPopulate" is
        // the name of the function the interface library uses to build it; the "|" lists an
        // alternative name the same function can have.)
        f.Postfix(typeof(GPSMarkerDetail), "!XamlIlPopulate|!XamlIlPopulate$PST0600175F", typeof(StylePanel), nameof(PopulatePostfix));
        _configField = f.NeedField(typeof(GPSViewModel), "_markersConfiguration");
    }

    // Panels that already have a style section, so one is never added twice.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GPSMarkerDetail, object> Attached = new();

    /// <summary>
    /// Runs right after the game has built a GPS detail panel. "__1" is the panel being built.
    /// "_feature.Run" means any error in here switches this feature off instead of crashing.
    /// </summary>
    private static void PopulatePostfix(object __1) => _feature.Run(() =>
    {
        if (__1 is GPSMarkerDetail detail && !Attached.TryGetValue(detail, out _))
        {
            Attached.Add(detail, new object());
            Attach(detail);
        }
    });

    // The panel's new width. The game's is 350; 550 lets the longest icon group (16 tiles) sit on one line,
    // with room to spare for a scroll bar on a small screen.
    private const double PanelWidth = 550;
    // The height the game gives the panel's background (GPSView: the "PrimaryPanel" behind it).
    private const double GameBackHeight = 235;

    /// <summary>Adds the cog to the panel's top line and the style section as a new bottom row.</summary>
    private static void Attach(GPSMarkerDetail detail)
    {
        if (detail.Content is not Grid grid)
        {
            Log.Write("GPSMarkerDetail layout changed (no root Grid) - style panel not added.");
            return;
        }
        var view = new View(detail, grid);
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.Height = double.NaN; // the game fixed the panel's height; let it grow to fit the new row
        grid.Width = PanelWidth;  // ...and make it wide enough for every row to fit on one line
        Grid.SetRow(view.Host, grid.RowDefinitions.Count - 1);
        grid.Children.Add(view.Host);
        // The cog: top line of the panel (beside the "marker name" heading), right-hand end.
        Grid.SetRow(view.Cog, 0);
        grid.Children.Add(view.Cog);
        Log.Write("Style panel added to the GPS marker detail.");
    }

    /// <summary>
    /// One style section. It follows whichever marker is selected on the GPS screen.
    /// </summary>
    private sealed class View
    {
        // ---- Look: dark glass tiles with thin light outlines, white for "selected", to
        // match the SE2 interface. Colours are written as (opacity, red, green, blue) in hex.
        private readonly IBrush TileBack = new SolidColorBrush(Color.FromArgb(0x55, 0x10, 0x16, 0x1C));
        private readonly IBrush TileHover = new SolidColorBrush(Color.FromArgb(0x88, 0x2A, 0x36, 0x42));
        private readonly IBrush Outline = new SolidColorBrush(Color.FromArgb(0x66, 0xC8, 0xD2, 0xDC));
        private readonly IBrush Selected = new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));
        private readonly IBrush Muted = new SolidColorBrush(Color.FromArgb(0xB0, 0xC8, 0xD2, 0xDC));

        // ---- The pieces of the section.
        public readonly ScrollViewer Host;          // what goes into the game's panel: scrolls if the screen is short
        private readonly StackPanel Root;           // the whole section, rows stacked top to bottom
        private readonly GPSMarkerDetail _detail;   // the game's panel it sits in
        private readonly WrapPanel _colors = new() { Orientation = Orientation.Horizontal };     // TEXT COLOUR row
        private readonly WrapPanel _iconColors = new() { Orientation = Orientation.Horizontal }; // ICON COLOUR row ([0] is "=")
        private readonly StackPanel _icons = new() { Spacing = 2 };                              // ICON rows, one per group
        private readonly List<Border> _iconTiles = new();                                        // every icon tile, in the same order as _iconSet
        private readonly WrapPanel _sizes = new() { Orientation = Orientation.Horizontal };      // SIZE row
        private readonly StackPanel _settings = new() { Spacing = 4, IsVisible = false };      // what the cog opens
        public readonly Border Cog;                 // the settings button, top right of the game's panel
        private readonly Grid _grid;                // the game panel's own layout
        private Control? _back;                     // the game's background behind the panel (stretched to fit)
        private Border _namesAimedTile = null!, _namesAlwaysTile = null!;   // MARKER NAMES choice (in the cog's settings)
        private Border _ownShowTile = null!, _ownHideTile = null!;          // OWN SHIP ANTENNA choice (in the cog's settings)

        // ---- What it's currently showing.
        private GPSViewModel? _vm;        // the game's GPS screen data (which marker is selected, etc.)
        private GPSMarker? _marker;       // the selected marker, if it's a personal one
        private IReadOnlyList<ResourceHandle<TextureAsset>> _iconSet = Array.Empty<ResourceHandle<TextureAsset>>(); // icons in the ICON row, in order
        private bool _attached;           // is the panel on screen right now?
        private readonly List<TextBlock> _headers = new();

        /// <summary>Builds all the rows and tiles, and starts following the selected marker.</summary>
        public View(GPSMarkerDetail detail, Grid grid)
        {
            _detail = detail;
            _grid = grid;
            Root = new StackPanel { Margin = new Thickness(8, 4, 8, 8), Spacing = 4 };
            Host = new ScrollViewer
            {
                Content = Root, IsVisible = false,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            };

            // The cog button. It is DRAWN as a shape rather than typed as a character, because
            // the game's font has no cog character.
            // (The hole in the middle is a dark dot drawn on top of the wheel.)
            var wheel = new Panel { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            wheel.Children.Add(new Avalonia.Controls.Shapes.Path { Data = CogShape(), Fill = Selected, Width = 18, Height = 18, Stretch = Stretch.Uniform });
            wheel.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(0x1A, 0x22, 0x2A)),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            Cog = Tile(wheel, "Settings for all markers (marker names on the HUD, your own ship's antenna)", ToggleSettings);
            Cog.HorizontalAlignment = HorizontalAlignment.Right;
            Cog.VerticalAlignment = VerticalAlignment.Center;
            Cog.Margin = new Thickness(0, 0, 10, 0);

            // The cog's settings: whether names are always shown on the HUD, or only for the
            // marker you aim at...
            _settings.Children.Add(Header("MARKER NAMES ON HUD - ALL MARKERS"));
            var names = new WrapPanel { Orientation = Orientation.Horizontal };
            _namesAimedTile = Tile(TileText("AIMED AT"), "The game's way: a marker's name shows only while the middle of your screen is on it. In third person that is rarely the marker you fly towards.",
                () => { Settings.SetAlwaysNames(false); ShowNames(); });
            _namesAimedTile.Width = 84;
            _namesAlwaysTile = Tile(TileText("ALWAYS"), "Every marker on screen shows its name and distance all the time, in first and third person.",
                () => { Settings.SetAlwaysNames(true); ShowNames(); });
            _namesAlwaysTile.Width = 72;
            names.Children.Add(_namesAimedTile);
            names.Children.Add(_namesAlwaysTile);
            _settings.Children.Add(names);
            // ...and whether your own ship's antenna marker is hidden while you pilot that ship.
            _settings.Children.Add(Header("OWN SHIP ANTENNA - WHILE PILOTING"));
            var own = new WrapPanel { Orientation = Orientation.Horizontal };
            _ownShowTile = Tile(TileText("SHOW"), "The game's way: the antenna marker of the ship you are flying stays on your HUD.",
                () => { Settings.SetHideOwnAntenna(false); ShowNames(); });
            _ownShowTile.Width = 60;
            _ownHideTile = Tile(TileText("HIDE"), "Hides the antenna marker of the ship you are flying, only while you sit in its cockpit. The antenna stays on: the marker is back as soon as you get out, and other players still see it.",
                () => { Settings.SetHideOwnAntenna(true); ShowNames(); });
            _ownHideTile.Width = 60;
            own.Children.Add(_ownShowTile);
            own.Children.Add(_ownHideTile);
            _settings.Children.Add(own);
            Root.Children.Add(_settings);

            Root.Children.Add(Header("TEXT COLOUR"));
            Root.Children.Add(_colors);
            Root.Children.Add(Header("ICON COLOUR"));
            Root.Children.Add(_iconColors);
            Root.Children.Add(Header("ICON"));
            Root.Children.Add(_icons);
            Root.Children.Add(Header("SIZE"));
            Root.Children.Add(_sizes);

            // TEXT COLOUR: square swatches. Clicking sets the marker's own colour.
            for (int i = 0; i < MarkerStyle.Palette.Length; i++)
            {
                var (name, c) = MarkerStyle.Palette[i];
                var swatch = new Border
                {
                    Width = 18, Height = 18, CornerRadius = new CornerRadius(2),
                    Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)),
                };
                _colors.Children.Add(Tile(swatch, name, () => Apply(m => m.Color = c)));
            }

            // ICON COLOUR: "=" first (use the text colour), then round swatches. Clicking stores
            // the icon colour in the marker's description tag (see MarkerStyle.cs).
            var same = new TextBlock { Text = "=", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Selected,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _iconColors.Children.Add(Tile(same, "Same as text colour", () => Apply(m => m.Description = MarkerStyle.WithIconColor(m.Description, null))));
            for (int i = 0; i < MarkerStyle.Palette.Length; i++)
            {
                var (name, c) = MarkerStyle.Palette[i];
                var swatch = new Border
                {
                    Width = 18, Height = 18, CornerRadius = new CornerRadius(9), // round, to tell this row apart
                    Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)),
                };
                _iconColors.Children.Add(Tile(swatch, name, () => Apply(m => m.Description = MarkerStyle.WithIconColor(m.Description, c))));
            }

            // SIZE: text buttons. Clicking stores the size in the marker's description tag.
            foreach (var (label, tip, scale) in MarkerStyle.Sizes)
            {
                var text = new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Selected,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var tile = Tile(text, tip, () => Apply(m => m.Description = MarkerStyle.WithSize(m.Description, scale)));
                tile.Width = 40;
                _sizes.Children.Add(tile);
            }

            // (The ICON row is filled in later, by BuildIcons, once the game's icon list is known.)

            // Only follow the game's data while the panel is on screen. Markers live longer than
            // the GPS screen, so staying connected to them would keep this panel in memory forever.
            detail.DataContextChanged += (_, _) => _feature.Run(() => { if (_attached) BindVm(_detail.DataContext as GPSViewModel); });
            // Keep the section within the screen: never taller than the space below its top edge.
            // ...and keep the game's panel background as tall as the panel now is.
            Host.LayoutUpdated += (_, _) => _feature.Run(() => { FitToScreen(); FitBackground(); });
            Settings.Preload(); // read the settings file now, on the screen thread, not later in the HUD
            detail.AttachedToVisualTree += (_, _) => _feature.Run(() =>
            {
                _attached = true;
                FindBackground();
                ApplyThemeText();
                BindVm(_detail.DataContext as GPSViewModel);
            });
            detail.DetachedFromVisualTree += (_, _) => _feature.Run(() =>
            {
                _attached = false;
                BindVm(null);
            });
        }

        /// <summary>Makes a small row heading such as "SIZE".</summary>
        private TextBlock Header(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 12, Foreground = Muted, Margin = new Thickness(0, 4, 0, 0) };
            _headers.Add(t);
            return t;
        }

        /// <summary>
        /// The outline of a cog wheel: eight square teeth around a disc. Worked out with a little
        /// trigonometry instead of using a picture file, so the plugin still ships no images of
        /// its own.
        /// </summary>
        private static Geometry CogShape()
        {
            const int teeth = 8;
            const double outer = 10, root = 7.4;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            double step = 2 * Math.PI / teeth;
            for (int i = 0; i < teeth; i++)
            {
                double a = i * step;
                // Each tooth: two corners on the outer circle, then two on the inner ("root") circle.
                foreach (var (angle, radius) in new[] { (a - step * 0.16, outer), (a + step * 0.16, outer), (a + step * 0.30, root), (a + step * 0.70, root) })
                    sb.Append(sb.Length == 0 ? "M " : "L ")
                      .Append((radius * Math.Cos(angle)).ToString("0.###", inv)).Append(',')
                      .Append((radius * Math.Sin(angle)).ToString("0.###", inv)).Append(' ');
            }
            sb.Append("Z");
            return Geometry.Parse(sb.ToString());
        }

        /// <summary>
        /// Finds the game's background behind this panel: a separate bordered box in the same cell
        /// of the GPS screen's layout, which the game gives a fixed height. Found by its place and
        /// that height, so if a game update changes the layout it is simply not found (and the
        /// new rows then just show without a background).
        /// </summary>
        private void FindBackground()
        {
            if (_back != null || _detail.Parent is not Grid screen)
                return;
            int column = Grid.GetColumn(_detail), row = Grid.GetRow(_detail);
            foreach (var child in screen.Children)
                if (!ReferenceEquals(child, _detail) && Grid.GetColumn(child) == column && Grid.GetRow(child) == row &&
                    Math.Abs(child.Height - GameBackHeight) < 0.5)
                {
                    _back = child;
                    return;
                }
            Log.Write("GPS screen layout changed (panel background not found) - the style rows show without a background.");
        }

        /// <summary>Makes the game's background as tall as the panel is now (never shorter than the game made it).</summary>
        private void FitBackground()
        {
            if (_back == null)
                return;
            double wanted = Math.Max(GameBackHeight, Math.Ceiling(_grid.Bounds.Height));
            if (double.IsFinite(wanted) && Math.Abs(_back.Height - wanted) > 1)
                _back.Height = wanted; // changes only when the panel's height changes, so this settles at once
        }

        /// <summary>The words on a wide tile.</summary>
        private TextBlock TileText(string text) => new()
        {
            Text = text, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Selected,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };

        /// <summary>Outlines whichever MARKER NAMES and OWN SHIP ANTENNA choices are in use.</summary>
        private void ShowNames()
        {
            bool always = Settings.AlwaysNames;
            Mark(_namesAimedTile, !always);
            Mark(_namesAlwaysTile, always);
            bool hide = Settings.HideOwnAntenna;
            Mark(_ownShowTile, !hide);
            Mark(_ownHideTile, hide);
        }

        /// <summary>The cog was clicked: show or hide the settings for all markers.</summary>
        private void ToggleSettings()
        {
            _settings.IsVisible = !_settings.IsVisible;
            if (_settings.IsVisible) ShowNames();
            Mark(Cog, _settings.IsVisible);
        }

        /// <summary>
        /// Limits the section's height to the space left between its top edge and the bottom of
        /// the window, so on a small screen it scrolls instead of running off the bottom.
        /// </summary>
        private void FitToScreen()
        {
            if (!Host.IsVisible || TopLevel.GetTopLevel(Host) is not { } top)
                return;
            var at = Host.TranslatePoint(new Point(0, 0), top);
            var below = Host.TranslatePoint(new Point(0, 100), top);
            if (at == null || below == null)
                return;
            // How much the screen is scaled between this panel and the window (1 = not at all), so
            // the room left on screen is turned into the panel's own units.
            double scale = (below.Value.Y - at.Value.Y) / 100;
            if (!(scale > 0.05)) scale = 1;
            double room = Math.Max(140, (top.Bounds.Height - at.Value.Y - 24) / scale);
            if (double.IsFinite(room) && Math.Abs(Host.MaxHeight - room) > 2)
                Host.MaxHeight = room; // changes only when the room changes, so this settles at once
        }

        /// <summary>Once on screen, uses the game's own label colour for the headings, so they match.</summary>
        private void ApplyThemeText()
        {
            if (_detail.TryFindResource("HighContrast", out var brush) && brush is IBrush b)
                foreach (var h in _headers)
                    h.Foreground = b;
        }

        /// <summary>
        /// Makes one clickable tile around <paramref name="content"/>, with a tooltip, a hover
        /// highlight, and <paramref name="onClick"/> run when clicked.
        /// </summary>
        private Border Tile(Control content, string tooltip, Action onClick)
        {
            var tile = new Border
            {
                Width = 28, Height = 28, Margin = new Thickness(0, 0, 4, 4), CornerRadius = new CornerRadius(3),
                Background = TileBack, BorderBrush = Outline, BorderThickness = new Thickness(1),
                Child = content, Cursor = new Cursor(StandardCursorType.Hand),
            };
            if (content is Border inner) { inner.HorizontalAlignment = HorizontalAlignment.Center; inner.VerticalAlignment = VerticalAlignment.Center; }
            ToolTip.SetTip(tile, tooltip);
            tile.PointerEntered += (_, _) => tile.Background = TileHover;
            tile.PointerExited += (_, _) => tile.Background = TileBack;
            tile.PointerPressed += (_, e) => { e.Handled = true; _feature.Run(onClick); };
            return tile;
        }

        /// <summary>
        /// Starts (or stops, with null) following the game's GPS screen data: which marker is
        /// selected. The first time, also builds the ICON row from the game's icon list.
        /// </summary>
        private void BindVm(GPSViewModel? vm)
        {
            if (ReferenceEquals(vm, _vm))
                return;
            if (_vm != null)
                _vm.PropertyChanged -= OnVmChanged;
            _vm = vm;
            if (_vm != null)
            {
                _vm.PropertyChanged += OnVmChanged;
                if (_iconSet.Count == 0)
                    BuildIcons(_configField?.GetValue(_vm) as GPSMarkersConfiguration);
            }
            Select(_vm?.SelectedMarker);
        }

        /// <summary>The game says something on the GPS screen changed: if it's the selection, follow it.</summary>
        private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GPSViewModel.SelectedMarker))
                _feature.Run(() => Select(_vm?.SelectedMarker));
        }

        /// <summary>
        /// Shows the section for the newly selected marker if it's a personal (editable) one, and
        /// hides it otherwise. A marker still carrying settings from an older version is tidied. Listens for changes to that marker so the outlines stay correct.
        /// </summary>
        private void Select(GPSMarkerViewModel? markerVm)
        {
            if (_marker != null)
                _marker.PropertyChanged -= OnMarkerChanged;
            _marker = markerVm is { IsReadOnly: false } ? markerVm.GPSMarker : null;
            if (_marker != null)
            {
                _marker.PropertyChanged += OnMarkerChanged;
                if (!IconCatalog.IsRegistered(_marker.Icon))
                    MarkerRender.Repair(_marker); // its icon can't be drawn: fix it (see MarkerRender.cs)
                if (MarkerStyle.Read(_marker.Description).Outdated)
                    MarkerRender.Tidy(_marker);   // settings from an older version: rewrite them
            }
            Host.IsVisible = _marker != null;
            Highlight();
        }

        /// <summary>The marker changed (this arrives on the game thread): refresh the outlines, and the list's icons, on the UI thread.</summary>
        private void OnMarkerChanged(object? sender, PropertyChangedEventArgs e)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => _feature.Run(() => { Highlight(); ListIcons.Refresh(); }));
        }

        /// <summary>
        /// Fills the ICON rows, one row per group (points of interest, ships, bases...), each
        /// with a small label. Each icon's picture is loaded first; any icon whose picture can't
        /// be loaded is left out, so every icon offered is one the game can really draw.
        /// </summary>
        private void BuildIcons(GPSMarkersConfiguration? config)
        {
            var candidates = IconCatalog.Build(config);
            var shown = new List<ResourceHandle<TextureAsset>>();
            _icons.Children.Clear();
            _iconTiles.Clear();
            string? group = null;
            WrapPanel? row = null;
            foreach (var (handle, groupName, name) in candidates)
            {
                IImage? img = null;
                try { img = MarkupImageConvert.Convert(handle) as IImage; }
                catch (Exception ex) { Log.Write($"Icon {handle}: no preview ({ex.GetType().Name}) - not offered."); }
                if (img == null)
                    continue;
                if (row == null || groupName != group)
                {
                    group = groupName;
                    _icons.Children.Add(new TextBlock { Text = groupName, FontSize = 10, Foreground = Muted, Margin = new Thickness(0, 2, 0, 0) });
                    row = new WrapPanel { Orientation = Orientation.Horizontal };
                    _icons.Children.Add(row);
                }
                shown.Add(handle);
                var tile = Tile(new Image { Source = img, Width = 22, Height = 22 }, name, () => Apply(m => m.Icon = handle));
                _iconTiles.Add(tile);
                row.Children.Add(tile);
            }
            _iconSet = shown;
            Log.Write($"Icon picker: {_iconSet.Count} icons.");
            Highlight();
        }

        /// <summary>Puts a white outline on the tiles that match the selected marker's current style.</summary>
        private void Highlight()
        {
            var m = _marker;
            if (m == null)
                return;
            // TEXT COLOUR
            for (int i = 0; i < _colors.Children.Count; i++)
                Mark(_colors.Children[i], MarkerStyle.SameColor(m.Color, MarkerStyle.Palette[i].Color));
            // ICON
            for (int i = 0; i < _iconTiles.Count && i < _iconSet.Count; i++)
                Mark(_iconTiles[i], _iconSet[i] == m.Icon);
            // ICON COLOUR ("=" when there's no separate icon colour)
            var extra = MarkerStyle.Read(m.Description);
            Mark(_iconColors.Children[0], extra.IconColor == null);
            for (int i = 1; i < _iconColors.Children.Count; i++)
                Mark(_iconColors.Children[i], extra.IconColor is { } ic && MarkerStyle.SameColor(ic, MarkerStyle.Palette[i - 1].Color));
            // SIZE
            for (int i = 0; i < _sizes.Children.Count; i++)
                Mark(_sizes.Children[i], Math.Abs(MarkerStyle.Sizes[i].Scale - extra.Size) < 0.01f);
        }

        /// <summary>Outlines one tile in white (selected) or the normal thin outline.</summary>
        private void Mark(Control c, bool on)
        {
            if (c is Border b)
            {
                b.BorderBrush = on ? Selected : Outline;
                b.BorderThickness = new Thickness(on ? 2 : 1);
            }
        }

        /// <summary>
        /// Applies a click to the selected marker. The change is handed to the game thread (the
        /// only place game data may change). As a final safety check, it is only applied if the
        /// marker is still a personal, editable one at that moment.
        /// </summary>
        private void Apply(Action<GPSMarker> change)
        {
            if (_marker != null)
                ApplyTo(_marker, change);
        }

        /// <summary>The same as <see cref="Apply"/>, for a specific marker.</summary>
        private void ApplyTo(GPSMarker m, Action<GPSMarker> change)
        {
            Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => _feature.Run(() =>
            {
                if (MarkerRender.IsPersonal(m))
                    change(m);
            }));
        }
    }
}
