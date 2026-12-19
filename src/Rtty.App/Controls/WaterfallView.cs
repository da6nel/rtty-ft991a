// RTTY · FT-991A Edition · DA6NEL — Wasserfall über die ganze Bandbreite, darunter Buchstaben und Baudot-Bits
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Rtty.Decoding;

namespace Rtty.App.Controls
{
    /// <summary>
    /// Oben die Frequenzskala (Audio-Hz, bei bekannter Frequenz auch kHz am Funkgerät) und das Spektrum, darunter der
    /// Wasserfall: Frequenz waagrecht über die ganze Bandbreite, neue Zeilen kommen oben hinzu und laufen nach unten.
    /// Mark (bernstein) und Space (cyan) als senkrechte Linien. Unten eine Leiste mit den Buchstaben von Decoder A und
    /// je Zeichen Startbit, 5 Datenbits und Stoppbit (die Zeit läuft dort nach rechts). Ein Klick rastet auf das
    /// nächste RTTY-Signal ein (Mark und Space mit der eingestellten Shift).
    /// </summary>
    public sealed class WaterfallView : Control
    {
        private const double ScaleH = 18, SpecH = 44, LetterH = 22, BitsH = 28;
        private const int Cap = 600;                       // Zeilen ≈ 28 s
        private readonly List<float[]> _rows = new();     // neueste zuletzt
        private readonly List<DecodedChar> _chars = new();
        private float[]? _avg;                             // geglättetes Spektrum
        private WriteableBitmap? _bmp;
        private bool _dirty = true;
        private double _floor = -60, _top = -20;
        private readonly int[] _pal = Palette();

        public double Mark { get; set; } = 2125;
        public double Space { get; set; } = 2295;
        public double BinHz { get; set; } = 11025.0 / 2048;
        /// <summary>Sichtbare Breite (Hz), Mausrad zoomt.</summary>
        public double Span { get; set; } = 1000;
        /// <summary>Mitte des Ausschnitts; NaN = folgt dem Signal (Mitte zwischen Mark und Space). Ziehen verschiebt, Doppelklick zentriert.</summary>
        public double Center { get; set; } = double.NaN;
        public const double MinHz = 100, MaxHz = 3300;
        public double LoHz { get; private set; } = 200;
        public double HiHz { get; private set; } = 3000;
        public event Action<double>? SpanChanged;

        private void UpdateView()
        {
            double span = Math.Clamp(Span, 300, MaxHz - MinHz);
            double c = double.IsNaN(Center) ? (Mark + Space) / 2 : Center;
            double lo = Math.Clamp(c - span / 2, MinHz, MaxHz - span);
            if (Math.Abs(lo - LoHz) > 0.01 || Math.Abs(lo + span - HiHz) > 0.01) { LoHz = lo; HiHz = lo + span; _dirty = true; }
        }
        /// <summary>Sekunden in der Bit-Leiste.</summary>
        public double Seconds { get; set; } = 7.0;
        public double Now { get; set; }
        public double Baud { get; set; } = 45.45;
        public bool Transmitting { get; set; }
        /// <summary>Frequenz am Funkgerät (Hz) für die kHz-Skala, 0 = unbekannt. DATA-LSB: HF = Anzeige − Audio.</summary>
        public long DialHz { get; set; }
        public bool Lsb { get; set; } = true;

        /// <summary>Klick: neue Mark-Frequenz (Hz), schon auf das Signal eingerastet.</summary>
        public event Action<double>? MarkClicked;

        /// <summary>DX-Cluster-Spots als (Tonfrequenz in Hz, Rufzeichen): hellblau ◆ oben im Wasserfall, Klick stimmt darauf ab.</summary>
        public List<(double Hz, string Call)> Spots { get; set; } = new();
        /// <summary>Kurzer Cluster-Zustand unten rechts im Wasserfall (leer = nichts zeigen).</summary>
        public string SpotInfo { get; set; } = "";
        private readonly List<(Rect R, double Hz)> _spotRects = new();
        private static readonly Color ClusterColor = Color.FromRgb(90, 210, 255);

        private double WaterTop => ScaleH + SpecH;
        private double StripH => LetterH + BitsH + 4;
        public double WaterH => Math.Max(20, Bounds.Height - WaterTop - StripH);
        private double X(double hz) => (hz - LoHz) / (HiHz - LoHz) * Bounds.Width;
        private double Hz(double x) => LoHz + x / Math.Max(1, Bounds.Width) * (HiHz - LoHz);

        public void AddColumns(List<(double t, float[] db)> cols)
        {
            if (cols.Count == 0) return;
            UpdateView();
            foreach (var (_, db) in cols)
            {
                _rows.Add(db);
                if (_avg == null || _avg.Length != db.Length) _avg = (float[])db.Clone();
                else for (int i = 0; i < db.Length; i++) _avg[i] += 0.25f * (db[i] - _avg[i]);
                int b0 = (int)(LoHz / BinHz), b1 = Math.Min(db.Length - 1, (int)(HiHz / BinHz));
                if (b1 > b0 + 10)
                {
                    var band = new float[b1 - b0];
                    Array.Copy(db, b0, band, 0, band.Length);
                    Array.Sort(band);
                    _floor += 0.03 * (band[band.Length / 3] - _floor);
                    _top += 0.03 * (Math.Max(band[^1], (float)_floor + 25) - _top);
                }
            }
            if (_rows.Count > Cap) _rows.RemoveRange(0, _rows.Count - Cap);
            _dirty = true;
            InvalidateVisual();
        }

        public void AddChars(IEnumerable<DecodedChar> chars)
        {
            _chars.AddRange(chars);
            _chars.RemoveAll(c => c.T < Now - Seconds - 2);
            InvalidateVisual();
        }

        public void ClearColumns() { _chars.Clear(); InvalidateVisual(); }

        private Point? _down;
        private double _downCenter;
        private bool _panning;

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            var p = e.GetPosition(this);
            if (p.Y > WaterTop + WaterH) return;
            if (e.ClickCount == 2) { Center = double.NaN; _down = null; UpdateView(); InvalidateVisual(); return; }
            _down = p; _downCenter = (LoHz + HiHz) / 2; _panning = false;
            e.Pointer.Capture(this);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (_down is not { } d) return;
            var p = e.GetPosition(this);
            if (!_panning && Math.Abs(p.X - d.X) < 5) return;
            _panning = true;
            Cursor = new Cursor(StandardCursorType.SizeWestEast);
            Center = _downCenter - (p.X - d.X) / Math.Max(1, Bounds.Width) * (HiHz - LoHz);
            UpdateView();
            InvalidateVisual();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (_down is { } d && !_panning)
            {
                // Klick auf ein Cluster-Schild: auf das Signal dort abstimmen (Mark/Space-Paar in der Nähe suchen)
                var hit = _spotRects.FirstOrDefault(r => r.R.Contains(d));
                MarkClicked?.Invoke(hit.R.Width > 0 ? Snap(hit.Hz) : Snap(Hz(d.X)));
            }
            _down = null; _panning = false;
            Cursor = Cursor.Default;
            e.Pointer.Capture(null);
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            var p = e.GetPosition(this);
            double f = Hz(p.X), frac = p.X / Math.Max(1, Bounds.Width);
            double span = Math.Clamp((HiHz - LoHz) * (e.Delta.Y > 0 ? 0.8 : 1.25), 300, MaxHz - MinHz);
            Span = span;
            Center = f - frac * span + span / 2;   // die Frequenz unter der Maus bleibt stehen
            UpdateView();
            SpanChanged?.Invoke(Span);
            InvalidateVisual();
            e.Handled = true;
        }

        /// <summary>
        /// Das Paar (Mark, Mark+Shift) mit dem stärksten schwächeren Ton im Umkreis des Klicks; geklickt werden darf auf
        /// Mark, Space oder dazwischen. Ohne deutliches Signal gilt der Klick selbst als Mark.
        /// </summary>
        public double Snap(double hz)
        {
            double shift = Math.Abs(Space - Mark);
            if (_avg == null || shift < 20) return hz;
            double Lvl(double f)
            {
                int k = (int)Math.Round(f / BinHz);
                if (k < 1 || k + 1 >= _avg.Length) return -200;
                return Math.Max(_avg[k], Math.Max(_avg[k - 1], _avg[k + 1]));
            }
            double best = double.NegativeInfinity, bestM = hz;
            for (double m = hz - shift - 40; m <= hz + 40; m += 1)
            {
                double v = Math.Min(Lvl(m), Lvl(m + shift)) - 0.02 * Math.Abs(m + shift / 2 - hz);
                if (v > best) { best = v; bestM = m; }
            }
            return best > _floor + 8 ? Math.Round(bestM) : Math.Round(hz);
        }

        public override void Render(DrawingContext ctx)
        {
            double w = Bounds.Width, h = WaterH;
            UpdateView();
            ctx.FillRectangle(Ui.B(Color.Parse("#080B12")), new Rect(0, 0, w, Bounds.Height));
            if (w < 10) return;
            DrawScale(ctx, w);
            DrawSpectrum(ctx, w);
            DrawWater(ctx, w, h);
            double y0 = ScaleH, y1 = WaterTop + h;
            // Signalbereich hervorheben, Linien für Mark und Space
            double xm = X(Mark), xs = X(Space);
            ctx.FillRectangle(new SolidColorBrush(Colors.White, 0.05), new Rect(Math.Min(xm, xs), y0, Math.Abs(xs - xm), y1 - y0));
            ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Mark, 0.8), 1.2), new Point(xm, y0), new Point(xm, y1));
            ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Space, 0.8), 1.2), new Point(xs, y0), new Point(xs, y1));
            if (Transmitting) ctx.DrawText(Text("SENDEN", 13, Ui.OnAir, true), new Point(8, WaterTop + 6));
            DrawSpots(ctx, w);
            DrawLetters(ctx, w, y1 + 2);
        }

        private void DrawScale(DrawingContext ctx, double w)
        {
            var tick = new Pen(new SolidColorBrush(Ui.Faint, 0.6), 1);
            var grid = new Pen(new SolidColorBrush(Colors.White, 0.06), 1);
            int minor = HiHz - LoHz > 1600 ? 100 : 50, majorStep = HiHz - LoHz > 1600 ? 500 : 200;
            for (int f = (int)Math.Ceiling(LoHz / minor) * minor; f <= HiHz; f += minor)
            {
                double x = X(f);
                bool major = f % majorStep == 0;
                ctx.DrawLine(tick, new Point(x, ScaleH - (major ? 6 : 3)), new Point(x, ScaleH));
                if (major) ctx.DrawLine(grid, new Point(x, ScaleH), new Point(x, WaterTop + WaterH));
                if (!major) continue;
                string s = DialHz > 0 ? ((DialHz + (Lsb ? -f : f)) / 1000.0).ToString("0.00", Lang.De) : f.ToString();
                var ft = Text(s, 11, Ui.Dim, false);
                ctx.DrawText(ft, new Point(Math.Clamp(x - ft.Width / 2, 0, w - ft.Width), 1));
            }
            // Mark/Space beschriften
            var fm = Text($"M {Mark:0}", 11, Ui.Mark, true);
            var fs = Text($"S {Space:0}", 11, Ui.Space, true);
            double xm = X(Mark), xs = X(Space);
            bool spaceRight = xs >= xm;
            ctx.FillRectangle(Ui.B(Color.Parse("#080B12")), new Rect((spaceRight ? xm - fm.Width - 4 : xm + 2), ScaleH + 1, fm.Width + 2, 14));
            ctx.DrawText(fm, new Point(spaceRight ? xm - fm.Width - 3 : xm + 3, ScaleH + 1));
            ctx.DrawText(fs, new Point(spaceRight ? xs + 3 : xs - fs.Width - 3, ScaleH + 1));
        }

        private void DrawSpectrum(DrawingContext ctx, double w)
        {
            if (_avg == null) return;
            double span = Math.Max(10, _top - _floor + 6);
            double yb = WaterTop - 2;
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(0, yb), true);
                for (int x = 0; x < (int)w; x += 2)
                {
                    double f0 = Hz(x), f1 = Hz(x + 2);
                    int k0 = Math.Max(0, (int)(f0 / BinHz)), k1 = Math.Min(_avg.Length - 1, (int)(f1 / BinHz));
                    double v = -200;
                    for (int k = k0; k <= Math.Max(k0, k1); k++) v = Math.Max(v, _avg[k]);
                    double y = yb - Math.Clamp((v - _floor + 3) / span, 0, 1) * (SpecH - 6);
                    g.LineTo(new Point(x, y));
                }
                g.LineTo(new Point(w, yb));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(new SolidColorBrush(Ui.AccentBorder, 0.35), new Pen(new SolidColorBrush(Ui.Accent, 0.9), 1), geo);
        }

        private void DrawWater(DrawingContext ctx, double w, double h)
        {
            int pw = Math.Max(1, (int)w), ph = Math.Max(1, (int)h);
            if (_bmp == null || _bmp.PixelSize.Width != pw || _bmp.PixelSize.Height != ph)
            {
                _bmp?.Dispose();
                _bmp = new WriteableBitmap(new PixelSize(pw, ph), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
                _dirty = true;
            }
            if (_dirty)
            {
                using var fb = _bmp.Lock();
                var px = new int[pw * ph];
                Array.Fill(px, _pal[0]);
                double span = Math.Max(10, _top - _floor);
                // Bin je Bildspalte einmal berechnen
                var k0 = new int[pw]; var fr = new double[pw];
                for (int x = 0; x < pw; x++) { double b = Hz(x + 0.5) / BinHz; k0[x] = (int)b; fr[x] = b - k0[x]; }
                // oben die neueste Zeile, eine Bildzeile je FFT-Zeile
                for (int y = 0; y < ph && y < _rows.Count; y++)
                {
                    var row = _rows[_rows.Count - 1 - y];
                    int o = y * pw;
                    for (int x = 0; x < pw; x++)
                    {
                        int k = k0[x];
                        if (k < 0 || k + 1 >= row.Length) continue;
                        double v = row[k] + fr[x] * (row[k + 1] - row[k]);
                        px[o + x] = _pal[(int)Math.Clamp((v - _floor) / span * 255, 0, 255)];
                    }
                }
                Marshal.Copy(px, 0, fb.Address, px.Length);
                _dirty = false;
            }
            ctx.DrawImage(_bmp, new Rect(0, WaterTop, pw, ph));
        }

        private void DrawSpots(DrawingContext ctx, double w)
        {
            _spotRects.Clear();
            if (SpotInfo.Length > 0)
            {
                var it = Text(SpotInfo, 10, ClusterColor, false);
                double iy = WaterTop + WaterH - it.Height - 4, ix = w - it.Width - 6;
                ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), new Rect(ix - 4, iy - 1, it.Width + 8, it.Height + 2), 3);
                ctx.DrawText(it, new Point(ix, iy));
            }
            if (Spots.Count == 0) return;
            var brush = new SolidColorBrush(ClusterColor);
            var shade = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0));
            var rowEnd = new double[3] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            foreach (var (hz, call) in Spots.OrderBy(sp => X(sp.Hz)))
            {
                double x = X(hz);
                if (x < 0 || x > w) continue;
                var ft = Text("◆" + call, 11, ClusterColor, true);
                double lx = Math.Clamp(x - 5, 0, Math.Max(0, w - ft.Width - 2));
                int row = Array.FindIndex(rowEnd, e => lx > e + 4);
                if (row < 0) continue;   // kein Platz: lieber weglassen als überlappen
                rowEnd[row] = lx + ft.Width;
                double y = WaterTop + 4 + row * (ft.Height + 2);
                var r = new Rect(lx - 2, y, ft.Width + 4, ft.Height);
                ctx.FillRectangle(shade, r);
                ctx.DrawText(ft, new Point(lx, y));
                ctx.DrawLine(new Pen(brush, 1), new Point(x, WaterTop), new Point(x, y));
                _spotRects.Add((r, hz));
            }
        }

        private void DrawLetters(DrawingContext ctx, double w, double top)
        {
            double charT = 7.5 / Math.Max(20, Baud);
            double yL = top, yB = top + LetterH;
            double XT(double t) => w - (Now - t) / Seconds * w;
            var lbl = Text("Baudot", 10, Ui.Faint, false);
            foreach (var c in _chars)
            {
                double x0 = XT(c.T - charT), x1 = XT(c.T);   // Zeitstempel = Ende des Stoppbits
                if (x1 < 0 || x0 > w) continue;
                string s = c.C == ' ' ? "␣" : c.C == '\r' ? "↵" : c.C == '\n' ? "" : c.C.ToString();
                if (s.Length > 0)
                {
                    var col = c.C == ' ' ? Ui.Faint : Ui.Text;
                    var ft = Text(s, 16, Color.FromArgb((byte)(100 + c.Conf * 155 / 255), col.R, col.G, col.B), true);
                    ctx.DrawText(ft, new Point((x0 + x1) / 2 - ft.Width / 2, yL));
                }
                double bw = Math.Max(1.5, (x1 - x0) / 7.5 - 0.8);
                for (int k = 0; k < 7; k++)
                {
                    bool mark; double conf;
                    if (k == 0) { mark = false; conf = 1; }
                    else if (k == 6) { mark = true; conf = 1; }
                    else
                    {
                        float l = c.Llr.Length >= 5 ? c.Llr[k - 1] : 0;
                        mark = c.Llr.Length >= 5 && Math.Abs(l) > 0.01 ? l > 0 : ((c.Code >> (k - 1)) & 1) == 1;
                        conf = c.Llr.Length >= 5 ? Math.Clamp(Math.Abs(l) / 6.0, 0.25, 1) : 0.7;
                    }
                    double x = x0 + k * (x1 - x0) / 7.5;
                    var br = new SolidColorBrush(mark ? Ui.Mark : Ui.Space, k is 0 or 6 ? 0.35 : conf);
                    ctx.FillRectangle(br, new Rect(x, mark ? yB + 13 : yB, bw, 10));
                }
            }
            // Beschriftung auf eigenem Grund, damit links hinauslaufende Zeichen sie nicht überdecken
            ctx.FillRectangle(new SolidColorBrush(Ui.Panel), new Rect(0, yL, lbl.Width + 10, yB + 24 - yL));
            ctx.DrawText(lbl, new Point(4, yB + 6));
        }

        private static FormattedText Text(string s, double size, Color c, bool bold) =>
            new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Mono, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal), size, new SolidColorBrush(c));

        /// <summary>Dunkelblau → blau → cyan → weiß (wie CWKey).</summary>
        private static int[] Palette()
        {
            var stops = new (double p, Color c)[]
            {
                (0, Color.Parse("#080B12")), (0.35, Color.Parse("#0D2A5C")), (0.6, Color.Parse("#1E74D0")),
                (0.8, Color.Parse("#8EC5FF")), (1, Color.Parse("#FFFFFF")),
            };
            var pal = new int[256];
            for (int i = 0; i < 256; i++)
            {
                double p = i / 255.0;
                int k = 1;
                while (k < stops.Length - 1 && p > stops[k].p) k++;
                var (p0, c0) = stops[k - 1];
                var (p1, c1) = stops[k];
                double f = Math.Clamp((p - p0) / (p1 - p0), 0, 1);
                byte r = (byte)(c0.R + f * (c1.R - c0.R)), g = (byte)(c0.G + f * (c1.G - c0.G)), b = (byte)(c0.B + f * (c1.B - c0.B));
                pal[i] = unchecked((int)(0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | b));
            }
            return pal;
        }
    }
}
