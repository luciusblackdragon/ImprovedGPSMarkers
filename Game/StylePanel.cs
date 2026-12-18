// =====================================================================================
// Game\StylePanel.cs - the style picker on the GPS screen
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   When you open the map and go to the GPS tab, the game shows a detail panel for the
//   selected marker (its name and coordinates). This file adds a "style" section under
//   it with four rows of clickable tiles:
//       TEXT COLOUR  - 12 colours for the marker's name and distance
//       ICON COLOUR  - "=" (same as the text) or one of the 12 colours, for the icon
//       ICON         - the icons the game has (see Game\IconCatalog.cs)
//       SIZE         - S, M, L, XL, or AUTO (by distance)
//   The tile matching the marker's current style has a white outline.
//
//   The section only appears for YOUR PERSONAL markers. Mission and system markers
//   can't be edited, so for those it stays hidden.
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

    /// <summary>Adds the style section as a new bottom row of the game's panel layout.</summary>
    private static void Attach(GPSMarkerDetail detail)
    {
        if (detail.Content is not Grid grid)
        {
            Log.Write("GPSMarkerDetail layout changed (no root Grid) - style panel not added.");
            return;
        }
        var view = new View(detail);
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.Height = double.NaN; // the game fixed the panel's height; let it grow to fit the new row
        Grid.SetRow(view.Root, grid.RowDefinitions.Count - 1);
        grid.Children.Add(view.Root);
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
        public readonly StackPanel Root;            // the whole section, rows stacked top to bottom
        private readonly GPSMarkerDetail _detail;   // the game's panel it sits in
        private readonly WrapPanel _colors = new() { Orientation = Orientation.Horizontal };     // TEXT COLOUR row
        private readonly WrapPanel _iconColors = new() { Orientation = Orientation.Horizontal }; // ICON COLOUR row ([0] is "=")
        private readonly WrapPanel _icons = new() { Orientation = Orientation.Horizontal };      // ICON row
        private readonly StackPanel _sizes = new() { Orientation = Orientation.Horizontal };     // SIZE row

        // ---- What it's currently showing.
        private GPSViewModel? _vm;        // the game's GPS screen data (which marker is selected, etc.)
        private GPSMarker? _marker;       // the selected marker, if it's a personal one
        private IReadOnlyList<ResourceHandle<TextureAsset>> _iconSet = Array.Empty<ResourceHandle<TextureAsset>>(); // icons in the ICON row, in order
        private bool _attached;           // is the panel on screen right now?
        private readonly List<TextBlock> _headers = new();

        /// <summary>Builds all the rows and tiles, and starts following the selected marker.</summary>
        public View(GPSMarkerDetail detail)
        {
            _detail = detail;
            Root = new StackPanel { Margin = new Thickness(8, 4, 8, 8), Spacing = 4, IsVisible = false };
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
                tile.Width = scale == MarkerStyle.AutoSize ? 56 : 40; // "AUTO" needs a wider button
                _sizes.Children.Add(tile);
            }

            // (The ICON row is filled in later, by BuildIcons, once the game's icon list is known.)

            // Only follow the game's data while the panel is on screen. Markers live longer than
            // the GPS screen, so staying connected to them would keep this panel in memory forever.
            detail.DataContextChanged += (_, _) => _feature.Run(() => { if (_attached) BindVm(_detail.DataContext as GPSViewModel); });
            detail.AttachedToVisualTree += (_, _) => _feature.Run(() =>
            {
                _attached = true;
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
                Width = 30, Height = 30, Margin = new Thickness(0, 0, 4, 4), CornerRadius = new CornerRadius(3),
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
        /// hides it otherwise. Listens for changes to that marker so the outlines stay correct.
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
            }
            Root.IsVisible = _marker != null;
            Highlight();
        }

        /// <summary>The marker changed (this arrives on the game thread): refresh the outlines on the UI thread.</summary>
        private void OnMarkerChanged(object? sender, PropertyChangedEventArgs e)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => _feature.Run(Highlight));
        }

        /// <summary>
        /// Fills the ICON row. Each icon's picture is loaded first; any icon whose picture can't be
        /// loaded is left out, so every icon offered is one the game can really draw.
        /// </summary>
        private void BuildIcons(GPSMarkersConfiguration? config)
        {
            var candidates = IconCatalog.Build(config);
            var shown = new List<ResourceHandle<TextureAsset>>();
            _icons.Children.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                var handle = candidates[i];
                IImage? img = null;
                try { img = MarkupImageConvert.Convert(handle) as IImage; }
                catch (Exception ex) { Log.Write($"Icon {handle}: no preview ({ex.Message}) - not offered."); }
                if (img == null)
                    continue;
                string tip = IconCatalog.NameOf(i);
                shown.Add(handle);
                _icons.Children.Add(Tile(new Image { Source = img, Width = 22, Height = 22 }, tip, () => Apply(m => m.Icon = handle)));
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
            for (int i = 0; i < _icons.Children.Count && i < _iconSet.Count; i++)
                Mark(_icons.Children[i], _iconSet[i] == m.Icon);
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
            var m = _marker;
            if (m == null)
                return;
            Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() => _feature.Run(() =>
            {
                if (MarkerRender.IsPersonal(m))
                    change(m);
            }));
        }
    }
}
