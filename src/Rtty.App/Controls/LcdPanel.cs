// RTTY · FT-991A Edition · DA6NEL (übernommen aus CWKey FT-991A Edition 0.9.11) — Frequenzfeld als Funkgeräte-Display: Anzeigefelder oben, Frequenz oder Zustand groß,
// Gerätedaten bzw. Sendewerte unten, darüber ein feines Pixelraster
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Rtty.App.Controls
{
    public enum LcdMode { Offline, Connecting, Rx, Tx }

    /// <summary>Was das Display zeigt; berechnet im Hauptfenster (ShowLcd).</summary>
    public sealed record LcdState(LcdMode Mode, string Link, string ModeName, bool Rev, string Band, string B1, string B2, string B3, string B4, int Progress);

    public sealed class LcdPanel : Border
    {
        private sealed class LcdTag : Border
        {
            public readonly TextBlock T = new() { FontFamily = Ui.Mono, FontSize = 9, LetterSpacing = 0.8 };
            public LcdTag() { Child = T; CornerRadius = new CornerRadius(1.5); Padding = new Thickness(4, 1, 3, 1); }
            /// <summary>0 = blass (aus), 1 = an, 2 = hervorgehoben (invertiert)</summary>
            public void Set(string text, int state, IBrush ink, IBrush paper)
            {
                T.Text = text;
                Background = state == 2 ? ink : Brushes.Transparent;
                T.Foreground = state == 2 ? paper : ink;
                Opacity = state == 0 ? 0.16 : 1;
            }
        }

        /// <summary>Feines Raster über dem Feld, auf ganze Bildschirmpixel gerundet, damit es bei jedem Zoom gleichmäßig bleibt.</summary>
        private sealed class Raster : Control
        {
            public Color Color;
            public Raster() { IsHitTestVisible = false; }
            public override void Render(DrawingContext ctx) => DrawRaster(ctx, this, new Rect(Bounds.Size), Color);
        }

        /// <summary>Raster in ein Rechteck von <paramref name="on"/> zeichnen (auch für das S-Meter „Flachinstrument“).</summary>
        internal static void DrawRaster(DrawingContext ctx, Control on, Rect r, Color color)
        {
            var top = TopLevel.GetTopLevel(on);
            double scale = top?.RenderScaling ?? 1;
            if (top != null && on.TransformToVisual(top) is { } m) scale *= m.M11;
            if (scale <= 0) return;
            double px = 1 / scale, step = Math.Max(2, Math.Round(2 * scale)) * px;
            var b = new SolidColorBrush(color);
            for (double y = r.Y; y < r.Bottom; y += step) ctx.FillRectangle(b, new Rect(r.X, y, r.Width, px));
            for (double x = r.X; x < r.Right; x += step) ctx.FillRectangle(b, new Rect(x, r.Y, px, r.Height));
        }

        private readonly LcdTag[] _top = new LcdTag[6];
        private readonly TextBlock[] _bot = new TextBlock[4];
        private readonly Grid _topRow = new() { VerticalAlignment = VerticalAlignment.Top };
        private readonly Grid _botRow = new() { VerticalAlignment = VerticalAlignment.Bottom };
        private readonly Border _rule = new() { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 15), Opacity = 0.75 };
        private readonly TextBlock _word = new() { FontFamily = Ui.MonoLight, FontSize = 40, LetterSpacing = 1.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        private readonly StackPanel _blocks = new() { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 1, 2) };
        private readonly Grid _ink = new() { Margin = new Thickness(9, 6, 9, 5) };
        private readonly Raster _raster = new();
        private readonly Control _freq;
        private IBrush _i = Brushes.White, _paper = Brushes.Black, _bg = Brushes.Transparent, _bgTx = Brushes.Transparent;
        private LcdState? _shown;
        private readonly Lamp _lamp = new();

        /// <summary>Hinterleuchtung wie beim S-Meter-Zeigerinstrument: zwei Lampen oben, dazu ein Glanz auf dem Glas.</summary>
        private sealed class Lamp : Control
        {
            public bool On;
            public Lamp() { IsHitTestVisible = false; }
            public override void Render(DrawingContext ctx) { if (On) SMeter.DrawLamps(ctx, new Rect(Bounds.Size)); }
        }
        public bool Lit { set { _lamp.On = value; _lamp.InvalidateVisual(); } }

        public LcdPanel(Control freqRow)
        {
            _freq = freqRow;
            _freq.HorizontalAlignment = HorizontalAlignment.Right; _freq.VerticalAlignment = VerticalAlignment.Center; _freq.Margin = new Thickness(0, 0, 0, 7);
            for (int i = 0; i < _top.Length; i++) { _top[i] = new LcdTag(); }
            Spread(_topRow, _top);
            for (int i = 0; i < _bot.Length; i++) _bot[i] = new TextBlock { FontFamily = Ui.Mono, FontSize = 9, LetterSpacing = 0.8 };
            Spread(_botRow, _bot);
            for (int i = 0; i < 4; i++) _blocks.Children.Add(new Border { Width = 5, Height = 7, BorderThickness = new Thickness(1) });
            // feste Größe: das Feld springt nicht, egal was darin steht
            Width = 316; MinHeight = 86;
            CornerRadius = new CornerRadius(6); BorderThickness = new Thickness(1); ClipToBounds = true;
            BorderBrush = new SolidColorBrush(Color.Parse("#50000000")); BoxShadow = BoxShadows.Parse("inset 0 3 4 0 #66000000");
            _ink.Children.Add(_topRow); _ink.Children.Add(_word); _ink.Children.Add(_freq); _ink.Children.Add(_rule); _ink.Children.Add(_botRow); _ink.Children.Add(_blocks);
            var all = new Grid();
            all.Children.Add(_lamp); all.Children.Add(_ink); all.Children.Add(_raster);
            Child = all;
        }

        private static void Spread(Grid g, Control[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0) g.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
                g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
                Grid.SetColumn(items[i], i * 2);
                g.Children.Add(items[i]);
            }
        }

        public void SetLook(IBrush ink, IBrush paper, IBrush bg, IBrush bgTx, Color raster, IEffect? effect)
        {
            _i = ink; _paper = paper; _bg = bg; _bgTx = bgTx; _raster.Color = raster; _raster.InvalidateVisual();
            _word.Foreground = ink; _word.Effect = effect; _rule.Background = ink;
            _topRow.Effect = _botRow.Effect = effect;
            foreach (var t in _bot) t.Foreground = ink;
            var s = _shown; _shown = null;
            Background = bg;
            if (s != null) Show(s);
        }

        public void Show(LcdState s)
        {
            if (s == _shown) return;
            _shown = s;
            bool idle = s.Mode is LcdMode.Offline or LcdMode.Connecting, tx = s.Mode == LcdMode.Tx;
            Background = tx ? _bgTx : _bg;
            _word.IsVisible = idle; _freq.IsVisible = !idle;
            _word.Text = s.Mode == LcdMode.Connecting ? "CONNECTING" : "OFFLINE";
            void T(int i, string text, int st) => _top[i].Set(text, st, _i, _paper);
            if (idle)
            {
                T(0, s.Mode == LcdMode.Offline ? "NO LINK" : "LINK", s.Mode == LcdMode.Offline || s.Progress % 2 == 0 ? 2 : 0);
                T(1, s.Link, 0); T(2, "RX", 0); T(3, "TX", 0); T(4, "RTTY", 0); T(5, "REV", 0);
            }
            else
            {
                T(0, s.Link, 1); T(1, "RX", tx ? 0 : 2); T(2, "TX", tx ? 2 : 0); T(3, s.ModeName, 1); T(4, "REV", s.Rev ? 2 : 0); T(5, s.Band, 1);
            }
            _bot[0].Text = s.B1; _bot[1].Text = s.B2; _bot[2].Text = s.B3; _bot[3].Text = s.B4;
            _blocks.IsVisible = s.Mode == LcdMode.Connecting;
            for (int i = 0; i < 4; i++) { var b = (Border)_blocks.Children[i]; b.BorderBrush = _i; b.Background = i < s.Progress % 5 ? _i : Brushes.Transparent; }
        }
    }
}
