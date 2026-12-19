// RTTY · FT-991A Edition · DA6NEL — Vergleich der drei Decoder, Spektrum und Abstimmkreuz
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Rtty.Decoding;

namespace Rtty.App.Controls
{
    /// <summary>Die letzten Stellen, wie jeder Decoder sie las; rot hinterlegt: von der Abstimmung überstimmt.</summary>
    public sealed class CompareView : Control
    {
        private readonly List<VotedChar> _v = new();
        private static readonly (DecoderId d, string tag, string name)[] Rows =
        {
            (DecoderId.C, "KI", "DeepRTTY"), (DecoderId.A, "ML", "Einzelton"), (DecoderId.B, "ATC", "Bayes"),
        };
        private readonly Typeface _tf = new(Ui.Mono);
        private readonly Typeface _sans = new(Ui.Sans);

        public void Add(IEnumerable<VotedChar> v)
        {
            foreach (var c in v)
            {
                if (c.C == '\r' || c.C == '\n') { _v.Add(new VotedChar { C = ' ', Votes = new DecodedChar?[3] }); continue; }
                _v.Add(c);
            }
            if (_v.Count > 300) _v.RemoveRange(0, _v.Count - 300);
            InvalidateVisual();
        }

        public void Clear() { _v.Clear(); InvalidateVisual(); }

        public override void Render(DrawingContext ctx)
        {
            double rowH = Math.Floor(Bounds.Height / 3);
            const double fs = 15;
            var probe = new FormattedText("M", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _tf, fs, Brushes.White);
            double cw = probe.WidthIncludingTrailingWhitespace;
            double x0 = 118;
            int n = Math.Max(1, (int)((Bounds.Width - x0 - 4) / cw));
            var tail = _v.Skip(Math.Max(0, _v.Count - n)).ToList();
            for (int r = 0; r < Rows.Length; r++)
            {
                var (d, tag, name) = Rows[r];
                double y = r * rowH;
                ctx.DrawText(new FormattedText(tag, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Mono, FontStyle.Normal, FontWeight.Bold), 13, new SolidColorBrush(Ui.Accent)), new Point(0, y + 3));
                ctx.DrawText(new FormattedText(name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _sans, 12, new SolidColorBrush(Ui.Dim)), new Point(40, y + 4));
                for (int i = 0; i < tail.Count; i++)
                {
                    var v = tail[i];
                    var dc = v.Votes[(int)d];
                    char c = dc?.C ?? (v.C == ' ' ? ' ' : '·');
                    if (c is '\r' or '\n') c = ' ';
                    double x = x0 + i * cw;
                    bool over = v.Overruled(d);
                    if (over) ctx.FillRectangle(new SolidColorBrush(Ui.BadFill), new Rect(x, y + 2, cw, rowH - 4), 3);
                    var col = over ? Ui.Bad : dc == null ? Ui.Faint : Ui.Text;
                    ctx.DrawText(new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _tf, fs, new SolidColorBrush(col)), new Point(x, y + 1));
                }
            }
        }
    }

    /// <summary>Spektrum senkrecht neben dem Wasserfall (gleiche Frequenzachse), mit Mark- und Space-Linie.</summary>
    public sealed class SpectrumView : Control
    {
        private float[]? _col;
        private double _lo, _hi, _bin;
        public double Mark { get; set; }
        public double Space { get; set; }

        public void Set(float[] db, double binHz, double lo, double hi)
        {
            _col = db; _bin = binHz; _lo = lo; _hi = hi;
            InvalidateVisual();
        }

        public override void Render(DrawingContext ctx)
        {
            var w = Bounds.Width; var h = Bounds.Height;
            ctx.FillRectangle(new SolidColorBrush(Color.Parse("#0A0E16")), new Rect(0, 0, w, h));
            if (_col == null || _hi <= _lo) return;
            int k0 = (int)(_lo / _bin), k1 = Math.Min(_col.Length - 1, (int)(_hi / _bin) + 1);
            var vals = _col.Skip(k0).Take(k1 - k0 + 1).ToArray();
            if (vals.Length < 2) return;
            float min = vals.OrderBy(v => v).ElementAt(vals.Length / 4), max = Math.Max(vals.Max(), min + 20);
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(0, 0), true);
                for (int k = k0; k <= k1; k++)
                {
                    double y = (_hi - k * _bin) / (_hi - _lo) * h;
                    double x = Math.Clamp((_col[k] - min) / (max - min), 0, 1) * w;
                    g.LineTo(new Point(x, Math.Clamp(y, 0, h)));
                }
                g.LineTo(new Point(0, h));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(new SolidColorBrush(Ui.Accent, 0.2), new Pen(new SolidColorBrush(Ui.Accent), 1.3), geo);
            double yM = (_hi - Mark) / (_hi - _lo) * h, yS = (_hi - Space) / (_hi - _lo) * h;
            ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Mark), 1), new Point(0, yM), new Point(w, yM));
            ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Space), 1), new Point(0, yS), new Point(w, yS));
        }
    }

    /// <summary>
    /// Abstimmkreuz wie bei MMTTY: senkrechter Balken = Mark-Pegel, waagerechter = Space-Pegel. Sitzt der Sender genau,
    /// stehen beide Balken rechtwinklig und gleich lang.
    /// </summary>
    public sealed class TuneView : Control
    {
        private readonly Queue<(double m, double s)> _hist = new();
        public void Push(double mark, double space)
        {
            _hist.Enqueue((mark, space));
            while (_hist.Count > 120) _hist.Dequeue();
            InvalidateVisual();
        }

        public override void Render(DrawingContext ctx)
        {
            double d = Math.Min(Bounds.Width, Bounds.Height);
            var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
            double r = d / 2 - 1;
            ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#080B12")), new Pen(new SolidColorBrush(Ui.Border2), 1), c, r, r);
            ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Color.Parse("#222936")), 1), c, r / 2, r / 2);
            var gp = new Pen(new SolidColorBrush(Color.Parse("#222936")), 1);
            ctx.DrawLine(gp, new Point(c.X, c.Y - r), new Point(c.X, c.Y + r));
            ctx.DrawLine(gp, new Point(c.X - r, c.Y), new Point(c.X + r, c.Y));
            int i = 0, n = _hist.Count;
            foreach (var (m, s) in _hist)
            {
                double a = (i + 1.0) / n;
                i++;
                double lm = Math.Clamp(m, 0, 1) * (r - 4), ls = Math.Clamp(s, 0, 1) * (r - 4);
                ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Mark, 0.15 + 0.6 * a), 2), new Point(c.X, c.Y - lm), new Point(c.X, c.Y + lm));
                ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Space, 0.15 + 0.6 * a), 2), new Point(c.X - ls, c.Y), new Point(c.X + ls, c.Y));
            }
        }
    }
}
