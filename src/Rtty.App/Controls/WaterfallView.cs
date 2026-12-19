// RTTY · FT-991A Edition · DA6NEL — Variante A: Wasserfall, Buchstaben und die 5 Baudot-Bits auf einer Zeitachse
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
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
    /// Die Zeit läuft von links nach rechts (rechts = jetzt), die Frequenz senkrecht um Mark (bernstein) und Space (cyan).
    /// Unter dem Wasserfall stehen die Buchstaben von Decoder A an ihrer Stelle, darunter je Zeichen Startbit, die fünf
    /// Datenbits (Mark unten, Space oben, Helligkeit = Sicherheit des Bits) und das Stoppbit. Ein Klick setzt Mark.
    /// </summary>
    public sealed class WaterfallView : Control
    {
        private const double LetterH = 24, BitsH = 30;
        private const int Cap = 900;                      // Spalten ≈ 10 s
        private readonly List<(double t, float[] col)> _cols = new();
        private readonly List<DecodedChar> _chars = new();
        private WriteableBitmap? _bmp;
        private bool _dirty = true;
        private double _floor = -60, _top = -20;
        private readonly int[] _pal = Palette();

        public double Mark { get; set; } = 2125;
        public double Space { get; set; } = 2295;
        public double BinHz { get; set; } = 11025.0 / 512;
        /// <summary>Sekunden, die der Wasserfall zeigt.</summary>
        public double Seconds { get; set; } = 7.0;
        public double Now { get; set; }
        public double Baud { get; set; } = 45.45;
        public bool Transmitting { get; set; }

        /// <summary>Klick: neue Mark-Frequenz (Hz).</summary>
        public event Action<double>? MarkClicked;

        public double LoHz => Math.Min(Mark, Space) - 170;
        public double HiHz => Math.Max(Mark, Space) + 170;
        public double WaterH => Math.Max(20, Bounds.Height - LetterH - BitsH);

        public void AddColumns(List<(double t, float[] db)> cols)
        {
            if (cols.Count == 0) return;
            int b0 = Math.Max(0, (int)(LoHz / BinHz)), b1 = (int)Math.Ceiling(HiHz / BinHz);
            foreach (var (t, db) in cols)
            {
                var c = new float[b1 - b0 + 1];
                for (int i = 0; i < c.Length && b0 + i < db.Length; i++) c[i] = db[b0 + i];
                _cols.Add((t, c));
                // Rauschboden und Spitze langsam nachführen
                var sorted = (float[])c.Clone();
                Array.Sort(sorted);
                _floor += 0.02 * (sorted[sorted.Length / 3] - _floor);
                _top += 0.02 * (Math.Max(sorted[^1], (float)_floor + 25) - _top);
            }
            if (_cols.Count > Cap) _cols.RemoveRange(0, _cols.Count - Cap);
            _dirty = true;
            InvalidateVisual();
        }

        public void AddChars(IEnumerable<DecodedChar> chars)
        {
            _chars.AddRange(chars);
            _chars.RemoveAll(c => c.T < Now - Seconds - 2);
            InvalidateVisual();
        }

        public void ClearColumns() { _cols.Clear(); _dirty = true; InvalidateVisual(); }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            var p = e.GetPosition(this);
            if (p.Y > WaterH) return;
            double hz = HiHz - p.Y / WaterH * (HiHz - LoHz);
            MarkClicked?.Invoke(hz);
        }

        private double X(double t) => Bounds.Width - (Now - t) / Seconds * Bounds.Width;
        public double Y(double hz) => (HiHz - hz) / (HiHz - LoHz) * WaterH;

        public override void Render(DrawingContext ctx)
        {
            var w = Bounds.Width;
            var h = WaterH;
            ctx.FillRectangle(Ui.B(Color.Parse("#080B12")), new Rect(0, 0, w, Bounds.Height));
            if (w < 10) return;
            DrawWater(ctx, w, h);
            // Raster je Sekunde
            var grid = new Pen(new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)), 1);
            for (double t = Math.Floor(Now); t > Now - Seconds; t -= 1) ctx.DrawLine(grid, new Point(X(t), 0), new Point(X(t), h));
            var penM = new Pen(new SolidColorBrush(Ui.Mark, 0.55), 1);
            var penS = new Pen(new SolidColorBrush(Ui.Space, 0.55), 1);
            ctx.DrawLine(penM, new Point(0, Y(Mark)), new Point(w, Y(Mark)));
            ctx.DrawLine(penS, new Point(0, Y(Space)), new Point(w, Y(Space)));
            if (Transmitting)
            {
                var ft = Text("SENDEN", 13, Ui.OnAir, true);
                ctx.DrawText(ft, new Point(8, 6));
            }
            DrawLetters(ctx, w, h);
        }

        private void DrawWater(DrawingContext ctx, double w, double h)
        {
            int pw = Math.Max(1, (int)w), ph = Math.Max(1, (int)h);
            if (_bmp == null || _bmp.PixelSize.Width != pw || _bmp.PixelSize.Height != ph) { _bmp?.Dispose(); _bmp = new WriteableBitmap(new PixelSize(pw, ph), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul); _dirty = true; }
            if (_dirty && _cols.Count > 0)
            {
                using var fb = _bmp.Lock();
                var px = new int[pw * ph];
                double span = Math.Max(10, _top - _floor);
                double bins = _cols[^1].col.Length;
                double lo = Math.Max(0, (int)(LoHz / BinHz)) * BinHz;
                // Spalte für Spalte von rechts (jetzt) nach links
                int ci = _cols.Count - 1;
                for (int x = pw - 1; x >= 0 && ci >= 0; x--)
                {
                    double t = Now - (pw - 1 - x) / (double)pw * Seconds;
                    while (ci > 0 && _cols[ci].t > t) ci--;
                    var col = _cols[ci].col;
                    if (Math.Abs(_cols[ci].t - t) > 0.1) continue;
                    for (int y = 0; y < ph; y++)
                    {
                        double hz = HiHz - (y + 0.5) / ph * (HiHz - LoHz);
                        double fb2 = (hz - lo) / BinHz;
                        int k = (int)fb2;
                        if (k < 0 || k + 1 >= col.Length) continue;
                        double v = col[k] + (fb2 - k) * (col[k + 1] - col[k]);
                        int idx = (int)Math.Clamp((v - _floor) / span * 255, 0, 255);
                        px[y * pw + x] = _pal[idx];
                    }
                }
                Marshal.Copy(px, 0, fb.Address, px.Length);
                _dirty = false;
            }
            ctx.DrawImage(_bmp, new Rect(0, 0, pw, ph));
        }

        private void DrawLetters(DrawingContext ctx, double w, double h)
        {
            double bit = 1.0 / Math.Max(20, Baud);
            double charT = 7.5 * bit;
            double yL = h + 2, yB = h + LetterH + 2;
            foreach (var c in _chars)
            {
                // Zeitstempel = Ende des Stoppbits: das Zeichen beginnt 7,5 Bit davor
                double t0 = c.T - charT;
                double x0 = X(t0), x1 = X(c.T);
                if (x1 < 0 || x0 > w) continue;
                string s = c.C == ' ' ? "␣" : c.C == '\r' ? "↵" : c.C == '\n' ? "" : c.C.ToString();
                if (s.Length > 0)
                {
                    var col = c.C == ' ' ? Ui.Faint : Ui.Text;
                    var ft = Text(s, 17, Color.FromArgb((byte)(100 + c.Conf * 155 / 255), col.R, col.G, col.B), true);
                    ctx.DrawText(ft, new Point((x0 + x1) / 2 - ft.Width / 2, yL));
                }
                double bw = Math.Max(1.5, (x1 - x0) / 7.5 - 0.8);
                // Startbit (Space), 5 Datenbits, Stoppbit (Mark)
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
                    var colr = mark ? Ui.Mark : Ui.Space;
                    var br = new SolidColorBrush(colr, k is 0 or 6 ? 0.35 : conf);
                    ctx.FillRectangle(br, new Rect(x, mark ? yB + 14 : yB, bw, 11));
                }
            }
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
