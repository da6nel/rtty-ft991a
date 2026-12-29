// RTTY · FT-991A Edition · DA6NEL (übernommen aus CWKey FT-991A Edition 0.9.10) — S-Meter mit Zeiger im Kopfbereich (Nachtthema, Dez. 2026)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Rtty.App.Controls
{
    /// <summary>
    /// Zeigerinstrument für die Empfangsstärke: Skala S1 … S9 hell, +20 … +60 dB in Bernstein.
    /// Wert in dBm (S9 = −73 dBm, 6 dB je S-Stufe), wie das Gerät ihn per CAT (SM0;) meldet.
    /// Beim Senden zeigt es die Ausgangsleistung (PO) mit SWR und ALC.
    /// Der Zeiger steigt schnell und fällt langsam, wie bei einem echten Instrument.
    /// </summary>
    /// <summary>Aussehen des S-Meters (⚙ › Anzeige).</summary>
    public enum MeterLook { Standard, Zeiger, Lcd, Flach }

    public sealed class SMeter : Control
    {
        /// <summary>Standard = Nacht-Glas wie bisher, Zeiger = hinterleuchtetes Rundinstrument, Lcd = Segmentbalken mit Spitzenwert.</summary>
        private MeterLook _look = MeterLook.Standard;
        /// <summary>Beim Zeiger-Instrument etwas größer (mehr Platz für die SWR-Skala beim Senden).</summary>
        public MeterLook Look
        {
            get => _look;
            set { _look = value; bool big = value is MeterLook.Zeiger or MeterLook.Flach; Width = big ? 262 : 210; Height = big ? 100 : 92; InvalidateVisual(); }
        }
        private double _dbm = double.NaN, _powerW = double.NaN, _swrV = double.NaN, _alcV = double.NaN;
        private int _peakSeg = -1; private DateTime _peakAt;
        private const double S9Dbm = -73, S0Dbm = S9Dbm - 9 * 6, TopDbm = S9Dbm + 60;
        /// <summary>Anteil der Skala bis S9; der Rest gehört +10 … +60 dB.</summary>
        private const double S9Pos = 0.62;
        private const double Sweep = 104;   // Grad, symmetrisch um die Senkrechte

        private double _pos;          // 0 … 1, geglättet
        // Senden: Zeiger zeigt die Leistung (PO), unten SWR und ALC wie bisher in der Sendeanzeige
        private bool _tx;
        private double _maxW = 100, _swrLimit = 3;
        private string _swr = "—", _alc = "—";
        private bool _swrHigh;
        private double _target;
        private bool _valid;
        private string _read = "—";

        private static readonly IBrush ScaleBrush = new SolidColorBrush(Color.FromRgb(0xC9, 0xCF, 0xD8));
        private static readonly IBrush OverBrush = Ui.B(Ui.Mark);
        private static readonly IBrush NeedleBrush = new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF7));
        private static readonly IBrush Faint = Ui.B(Ui.Faint);
        private static readonly IBrush Face = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromRgb(0x16, 0x1B, 0x24), 0), new GradientStop(Color.FromRgb(0x0C, 0x0F, 0x15), 1) },
        };

        public SMeter()
        {
            Width = 210; Height = 92;
            ClipToBounds = true;
        }

        /// <summary>Neuer Messwert beim Empfang; NaN = keiner (nicht verbunden).</summary>
        public void Set(double dbm)
        {
            if (_tx) { _tx = false; InvalidateVisual(); }
            _valid = !double.IsNaN(dbm);
            _target = _valid ? Pos(dbm) : 0;
            _read = !_valid ? "—" : Reading(dbm);
            if (dbm != _dbm && Look == MeterLook.Flach) InvalidateVisual();
            _dbm = dbm;
            if (Look == MeterLook.Lcd) { int seg = _valid ? Seg(dbm) : -1; if (seg >= _peakSeg || (DateTime.UtcNow - _peakAt).TotalSeconds > 2) { if (seg != _peakSeg) InvalidateVisual(); _peakSeg = seg; _peakAt = DateTime.UtcNow; } }
            Move();
        }

        /// <summary>
        /// Beim Senden: Zeiger = Ausgangsleistung (0 … <paramref name="maxW"/>), dazu SWR und ALC
        /// (dieselben Werte wie in der Sendeanzeige; SWR rot über der Grenze aus ⚙).
        /// </summary>
        public void SetTx(double powerW, double swr, double alc, double maxW, double swrLimit)
        {
            if (!_tx) { _tx = true; InvalidateVisual(); }
            _maxW = maxW > 0 ? maxW : 100; _swrLimit = swrLimit > 1 ? swrLimit : 3;
            _valid = !double.IsNaN(powerW);
            _target = _valid ? Math.Clamp(powerW / _maxW, 0, 1) : 0;
            _read = _valid ? $"{powerW:0} W" : "— W";
            if (powerW != _powerW || swr != _swrV || alc != _alcV) { _powerW = powerW; _swrV = swr; _alcV = alc; if (Look is MeterLook.Lcd or MeterLook.Flach) InvalidateVisual(); }
            string swrNew = double.IsNaN(swr) ? "—" : swr.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');
            string alcNew = double.IsNaN(alc) ? "—" : alc < 0.5 ? "OK" : $"{alc * 100:0} %";
            bool high = !double.IsNaN(swr) && swr >= _swrLimit;
            if (swrNew != _swr || alcNew != _alc || high != _swrHigh) { _swr = swrNew; _alc = alcNew; _swrHigh = high; InvalidateVisual(); }
            Move();
        }

        private void Move()
        {
            // schnell hoch, langsam herunter
            double k = _target > _pos ? 0.55 : 0.18;
            double next = _pos + (_target - _pos) * k;
            if (Math.Abs(next - _pos) > 0.001 || Math.Abs(_target - _pos) > 0.001) { _pos = next; InvalidateVisual(); }
        }

        private static double Pos(double dbm)
        {
            dbm = Math.Clamp(dbm, S0Dbm, TopDbm);
            return dbm <= S9Dbm ? (dbm - S0Dbm) / (S9Dbm - S0Dbm) * S9Pos : S9Pos + (dbm - S9Dbm) / (TopDbm - S9Dbm) * (1 - S9Pos);
        }

        private static string Reading(double dbm)
        {
            if (dbm <= S9Dbm + 2) return "S" + Math.Clamp((int)Math.Round((dbm - S0Dbm) / 6), 0, 9).ToString(CultureInfo.InvariantCulture);
            return "S9+" + ((int)Math.Round((dbm - S9Dbm) / 10) * 10).ToString(CultureInfo.InvariantCulture);
        }

        public override void Render(DrawingContext ctx)
        {
            if (Look == MeterLook.Zeiger) { RenderLamp(ctx); return; }
            if (Look == MeterLook.Lcd) { RenderLcd(ctx); return; }
            if (Look == MeterLook.Flach) { RenderEdge(ctx); return; }
            double w = Bounds.Width, h = Bounds.Height;
            ctx.DrawRectangle(Face, null, new RoundedRect(new Rect(6, 4, w - 12, h - 8), 5));
            var c = new Point(w / 2, h + 4);   // Drehpunkt knapp unter dem Rand
            double r = h - 4;
            Point At(double p, double rr)
            {
                double a = (-Sweep / 2 + p * Sweep) * Math.PI / 180;
                return new Point(c.X + rr * Math.Sin(a), c.Y - rr * Math.Cos(a));
            }
            var tf = new Typeface(Ui.Mono);
            // Skalenbogen
            var arcLow = new Pen(ScaleBrush, 1.4); var arcHigh = new Pen(OverBrush, 2.2);
            for (int i = 0; i < 60; i++)
            {
                double p0 = i / 60.0, p1 = (i + 1) / 60.0;
                ctx.DrawLine(p1 <= S9Pos + 1e-6 ? arcLow : arcHigh, At(p0, r - 16), At(p1, r - 16));
            }
            if (_tx) { DrawTxScale(); goto Needle; }
            // Striche und Zahlen: S1, 3, 5, 7, 9 und +20, +40, +60
            for (int s = 1; s <= 9; s++)
            {
                double p = s / 9.0 * S9Pos;
                bool big = s % 2 == 1;
                ctx.DrawLine(new Pen(ScaleBrush, big ? 1.6 : 1), At(p, r - 16), At(p, r - (big ? 24 : 21)));
                if (big) Label(s.ToString(CultureInfo.InvariantCulture), p, ScaleBrush);
            }
            for (int db = 10; db <= 60; db += 10)
            {
                double p = S9Pos + db / 60.0 * (1 - S9Pos);
                bool big = db % 20 == 0;
                ctx.DrawLine(new Pen(OverBrush, big ? 1.8 : 1.2), At(p, r - 16), At(p, r - (big ? 24 : 21)));
                if (big) Label("+" + db.ToString(CultureInfo.InvariantCulture), p, OverBrush);
            }
            void Label(string text, double p, IBrush b)
            {
                var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9.5, b);
                var at = At(p, r - 5);
                ctx.DrawText(ft, new Point(at.X - ft.Width / 2, at.Y - ft.Height / 2));
            }
            void DrawTxScale()
            {
                // Leistung: 0 … max in fünf Schritten, alles in Bernstein; über 90 % kräftiger
                for (int i = 0; i <= 10; i++)
                {
                    double p = i / 10.0;
                    bool big = i % 2 == 0;
                    ctx.DrawLine(new Pen(OverBrush, big ? 1.8 : 1.2), At(p, r - 16), At(p, r - (big ? 24 : 21)));
                    if (i % 5 == 0 || i == 2 || i == 8 ) Label((_maxW * p).ToString("0", CultureInfo.InvariantCulture), p, OverBrush);
                }
            }
            Needle:
            // Zeiger mit leichtem Schatten
            var tip = At(_pos, r - 12);
            var foot = At(_pos, 22);
            ctx.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(0x70, 0, 0, 0)), 3, lineCap: PenLineCap.Round), foot + new Point(1.5, 1.5), tip + new Point(1.5, 1.5));
            ctx.DrawLine(new Pen(_valid ? NeedleBrush : Faint, 1.6, lineCap: PenLineCap.Round), foot, tip);
            // Ecken: Einheit (oder beim Senden SWR und ALC) links, Ablesung rechts
            if (_tx)
            {
                var bold = new Typeface(Ui.Mono, FontStyle.Normal, FontWeight.Bold);
                var swrT = new FormattedText("SWR " + _swr, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold, 11, _swrHigh ? Ui.B(Ui.Bad) : ScaleBrush);
                var alcT = new FormattedText("ALC " + _alc, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9, Faint);
                ctx.DrawText(alcT, new Point(13, h - swrT.Height - alcT.Height - 6));
                ctx.DrawText(swrT, new Point(13, h - swrT.Height - 6));
            }
            else
            {
                var sL = new FormattedText("S", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9, Faint);
                ctx.DrawText(sL, new Point(13, h - sL.Height - 7));
            }
            var rd = new FormattedText(_read, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Mono, FontStyle.Normal, FontWeight.Bold), 12,
                _tx ? OverBrush : _valid && _pos > S9Pos ? OverBrush : _valid ? ScaleBrush : Faint);
            ctx.DrawText(rd, new Point(w - rd.Width - 13, h - rd.Height - 6));
        }

        // ───────────── Zeiger: hinterleuchtetes Rundinstrument „SIGNAL LEVEL“ (Bernstein) ─────────────
        private static readonly IBrush LampFace = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#F4B458"), 0), new GradientStop(Color.Parse("#D57419"), 1) },
        };
        private static IBrush Spot(double x) => new RadialGradientBrush
        {
            Center = new RelativePoint(x, 0.05, RelativeUnit.Relative), GradientOrigin = new RelativePoint(x, 0.05, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.38, RelativeUnit.Relative), RadiusY = new RelativeScalar(0.75, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#B0FFE6A6"), 0), new GradientStop(Color.Parse("#00FFE6A6"), 1) },
        };
        private static readonly IBrush SpotL = Spot(0.22), SpotR = Spot(0.78);
        private static readonly IBrush Gloss = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.25, 0.4, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromArgb(0x3B, 0xFF, 0xFF, 0xFF), 0), new GradientStop(Color.FromArgb(0, 0xFF, 0xFF, 0xFF), 1) },
        };
        private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#2A1604"));
        private static readonly IBrush RedInk = new SolidColorBrush(Color.Parse("#8A1209"));
        private static readonly IBrush NeedleRed = new SolidColorBrush(Color.Parse("#B0101C"));
        private static readonly IBrush Cover = new SolidColorBrush(Color.Parse("#17110A"));

        private void RenderLamp(DrawingContext ctx)
        {
            double w = Bounds.Width, h = Bounds.Height;
            var face = new Rect(6, 4, w - 12, h - 8);
            ctx.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x0B, 0x0E, 0x13)), null, new RoundedRect(face.Inflate(1), 6));
            var dial = new RoundedRect(face.Deflate(3), 4);
            ctx.DrawRectangle(LampFace, null, dial);
            using (ctx.PushClip(dial))
            {
                ctx.DrawRectangle(SpotL, null, dial.Rect); ctx.DrawRectangle(SpotR, null, dial.Rect);
                ctx.DrawRectangle(Gloss, null, dial.Rect);
                // Innenschatten oben
                ctx.DrawRectangle(new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Color.FromArgb(0x55, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) },
                }, null, new Rect(dial.Rect.X, dial.Rect.Y, dial.Rect.Width, 5));
            }
            // flacher, breiter Bogen: Drehpunkt weit unter dem Sichtfeld (verdeckt)
            // Halbmesser 140, bei schmalem Instrument kleiner, damit „+60“ und „100“ nicht am Rand abgeschnitten werden (RTTY: schmale Fenster)
            const double lampSweep = 86;
            double outerR = Math.Clamp((w - 70) / (2 * Math.Sin(lampSweep / 2 * Math.PI / 180)), 100, 140);
            var c = new Point(w / 2, face.Y + 36 + outerR);
            Point At(double p, double rr) { double a = (-lampSweep / 2 + p * lampSweep) * Math.PI / 180; return new Point(c.X + rr * Math.Sin(a), c.Y - rr * Math.Cos(a)); }
            var tf = new Typeface(Ui.Mono, FontStyle.Normal, FontWeight.Bold);
            void Arc(double from, double to, double rr, IPen pen) { for (int i = 0; i < 40; i++) ctx.DrawLine(pen, At(from + (to - from) * i / 40.0, rr), At(from + (to - from) * (i + 1) / 40.0, rr)); }
            void Lbl(string t, double p, double rr, IBrush b, double size = 9.5)
            {
                var ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, size, b);
                var at = At(p, rr); ctx.DrawText(ft, new Point(at.X - ft.Width / 2, at.Y - ft.Height / 2));
            }
            void Title(string t)
            {
                // Zeichenabstand 3 px: jedes Zeichen einzeln setzen
                var ft = new FormattedText(string.Join(" ", t.Split(' ').Select(wd => string.Join("\u2009", wd.ToCharArray()))).Replace(" ", "\u2003"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 7.5, Ink);
                ctx.DrawText(ft, new Point(w / 2 - ft.Width / 2, face.Y + 5));
            }
            double outer = outerR;
            // feine Haarlinien-Skala 12 px innerhalb der Hauptskala
            Arc(0.02, 0.98, outer - 12, new Pen(Ink, 0.6));
            for (int i = 0; i <= 10; i++) { double p = 0.02 + 0.96 * i / 10; ctx.DrawLine(new Pen(Ink, 0.6), At(p, outer - 12), At(p, outer - 9)); }
            if (!_tx)
            {
                Title("SIGNAL LEVEL");
                Arc(0, S9Pos, outer, new Pen(Ink, 1.3));
                Arc(S9Pos, 1, outer + 1.5, new Pen(RedInk, 5));
                for (int s = 1; s <= 9; s++)
                {
                    double p = s / 9.0 * S9Pos; bool big = s % 2 == 1;
                    ctx.DrawLine(new Pen(Ink, big ? 1.6 : 1), At(p, outer), At(p, outer + (big ? 7 : 4)));
                    if (big) Lbl(s.ToString(CultureInfo.InvariantCulture), p, outer + 14, Ink);
                }
                for (int db = 10; db <= 60; db += 10)
                {
                    double p = S9Pos + db / 60.0 * (1 - S9Pos); bool big = db % 20 == 0;
                    ctx.DrawLine(new Pen(RedInk, big ? 1.8 : 1.2), At(p, outer + 3), At(p, outer + (big ? 9 : 6)));
                    if (big) Lbl("+" + db.ToString(CultureInfo.InvariantCulture), p, outer + 16, RedInk);
                }
                // eingerahmtes „S“ unten links
                var sT = new FormattedText("S", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 9, Ink);
                var sR = new Rect(face.X + 9, face.Bottom - sT.Height - 9, sT.Width + 6, sT.Height + 2);
                ctx.DrawRectangle(null, new Pen(Ink, 1), new RoundedRect(sR, 2));
                ctx.DrawText(sT, new Point(sR.X + 3, sR.Y + 1));
            }
            else
            {
                Title("PO · SWR");
                // außen PO 0 … max, innen SWR 1 … ∞ (rot ab der Grenze aus ⚙)
                Arc(0, 1, outer, new Pen(Ink, 1.3));
                for (int i = 0; i <= 8; i++)
                {
                    double p = i / 8.0; bool big = i % 2 == 0;
                    ctx.DrawLine(new Pen(Ink, big ? 1.6 : 1), At(p, outer), At(p, outer + (big ? 7 : 4)));
                    if (big) Lbl((_maxW * p).ToString("0", CultureInfo.InvariantCulture), p, outer + 14, Ink, 8.5);
                }
                double inner = outer - 17;
                double SwrPos(double v) => v >= 99 ? 0.92 : Math.Clamp((1 - 1 / v) / (1 - 1 / 10.0), 0, 1) * 0.92;
                double lim = SwrPos(_swrLimit);
                Arc(0.08, 0.08 + lim * 0.84, inner, new Pen(Ink, 1.1));
                Arc(0.08 + lim * 0.84, 0.08 + 0.92 * 0.84, inner, new Pen(RedInk, 2.6));
                foreach (var (v, t) in new[] { (1.0, "1"), (1.5, "1.5"), (2.0, "2"), (3.0, "3"), (99.0, "∞") })
                {
                    double p = 0.08 + SwrPos(v) * 0.84;
                    ctx.DrawLine(new Pen(v >= _swrLimit ? RedInk : Ink, 1.2), At(p, inner), At(p, inner - 4));
                    Lbl(t, p, inner - 9, v >= _swrLimit ? RedInk : Ink, 7.5);
                }
                if (!double.IsNaN(_swrV) && _swrV >= 1)
                {
                    var tri = At(0.08 + SwrPos(_swrV) * 0.84, inner + 3);
                    ctx.DrawGeometry(_swrHigh ? RedInk : Ink, null, new PolylineGeometry(new[] { tri + new Point(0, -4), tri + new Point(-4, 3), tri + new Point(4, 3) }, true));
                }
                var cap = new FormattedText("W", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 8, Ink);
                ctx.DrawText(cap, new Point(face.X + 10, face.Bottom - cap.Height - 7));
            }
            // Zeiger mit Schatten, Drehpunkt unter der dunklen Abdeckung
            var tip = At(_pos, outer + 5); var foot = At(_pos, outer - 60);
            using (ctx.PushClip(dial))   // an den Anschlägen nicht über das Zifferblatt hinaus
            {
                ctx.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(0x40, 0, 0, 0)), 2.2, lineCap: PenLineCap.Round), foot + new Point(3, 3), tip + new Point(3, 3));
                ctx.DrawLine(new Pen(_valid ? NeedleRed : Faint, 2.2, lineCap: PenLineCap.Round), foot, tip);
            }
            ctx.DrawEllipse(Cover, null, new Point(w / 2, face.Bottom + 8), 36, 17);
            var rd = new FormattedText(_read, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 11, _tx || (_valid && _pos > S9Pos) ? RedInk : Ink);
            ctx.DrawText(rd, new Point(face.Right - rd.Width - 10, face.Bottom - rd.Height - 6));
        }

        /// <summary>Licht der beiden Lampen und Glanz (auch für die Frequenzanzeige und das Flachinstrument).</summary>
        internal static void DrawLamps(DrawingContext ctx, Rect r)
        {
            ctx.DrawRectangle(SpotL, null, r); ctx.DrawRectangle(SpotR, null, r); ctx.DrawRectangle(Gloss, null, r);
        }

        // ───────────── Flachinstrument (Edgewise): waagerechte Skala, der Zeiger wandert seitlich ─────────────
        private static readonly IBrush EdgeShadow = new SolidColorBrush(Color.FromArgb(0x2A, 0, 0, 0));
        private IBrush _eInk = Ink, _eBg = LampFace, _eBgTx = LampFace, _eRed = RedInk, _eNeedle = NeedleRed;
        private Color _eRaster;
        private bool _eLight = true, _eLit = true;

        /// <summary>Farben der Frequenzanzeige übernehmen (Schrift, Hintergrund beim Empfang und beim Senden, Raster).</summary>
        public void SetDisplay(IBrush ink, IBrush bg, IBrush bgTx, Color raster, bool light, bool lit)
        {
            _eInk = ink; _eBg = bg; _eBgTx = bgTx; _eRaster = raster; _eLight = light; _eLit = lit;
            _eRed = light ? RedInk : new SolidColorBrush(Color.Parse("#FF6A55"));
            _eNeedle = light ? NeedleRed : new SolidColorBrush(Color.Parse("#FF4433"));
            InvalidateVisual();
        }

        private void RenderEdge(DrawingContext ctx)
        {
            double w = Bounds.Width, h = Bounds.Height;
            IBrush ink = _eInk, red = _eRed;
            // Feld wie die Frequenzanzeige: Rundung, Hintergrund, Innenschatten und Raster; Rand 3 wie die Fassung des Zeigerinstruments (FitMeter)
            var dial = new RoundedRect(new Rect(3, 3, w - 6, h - 6), 6);
            var d = dial.Rect;
            ctx.DrawRectangle(_tx ? _eBgTx : _eBg, null, dial, BoxShadows.Parse("inset 0 3 4 0 #66000000"));
            if (_eLit) using (ctx.PushClip(dial)) DrawLamps(ctx, d);
            double x0 = d.X + 15, x1 = d.Right - 17, line = d.Y + 27;
            double X(double p) => Math.Round(x0 + Math.Clamp(p, 0, 1) * (x1 - x0)) + 0.5;
            var bold = new Typeface(Ui.Mono, FontStyle.Normal, FontWeight.Bold);
            FormattedText Ft(string t, IBrush b, double size) => new(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold, size, b);
            void Put(string t, double x, double y, IBrush b, double size)
            {
                if (_eLight) ctx.DrawText(Ft(t, EdgeShadow, size), new Point(x + 1, y + 1.5));   // Schatten wie bei den LCD-Ziffern
                ctx.DrawText(Ft(t, b, size), new Point(x, y));
            }
            void Lbl(string t, double p, double top, IBrush b, double size) => Put(t, X(p) - Ft(t, b, size).Width / 2, top, b, size);
            void Tick(double p, double y, double len, IBrush b, double wd) => ctx.DrawLine(new Pen(b, wd), new Point(X(p), y), new Point(X(p), y + len));

            // Zeiger zuerst: die Zahlen bleiben auch darunter lesbar
            double nx = X(_pos), nEnd = d.Y + (_tx ? 34 : 50);
            ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)), null, new Rect(nx + 1.5, d.Y + 3, 2, nEnd - d.Y - 1));
            ctx.DrawRectangle(_valid ? _eNeedle : Faint, null, new Rect(nx - 1.1, d.Y + 1, 2.2, nEnd - d.Y - 1));

            ctx.DrawLine(new Pen(ink, 1.2), new Point(X(0), line), new Point(X(1), line));
            if (!_tx)
            {
                ctx.DrawRectangle(red, null, new Rect(X(S9Pos), line + 2, X(1) - X(S9Pos), 3.5));
                for (int s = 1; s <= 9; s++)
                {
                    double p = s / 9.0 * S9Pos; bool big = s % 2 == 1;
                    Tick(p, line - (big ? 7 : 4), big ? 7 : 4, ink, big ? 1.6 : 1);
                    if (big) Lbl(s.ToString(CultureInfo.InvariantCulture), p, d.Y + 7, ink, 10);
                }
                for (int db = 10; db <= 60; db += 10)
                {
                    double p = S9Pos + db / 60.0 * (1 - S9Pos); bool big = db % 20 == 0;
                    Tick(p, line - (big ? 7 : 4), big ? 7 : 4, red, big ? 1.6 : 1);
                    if (big) Lbl("+" + db.ToString(CultureInfo.InvariantCulture), p, d.Y + 7, red, 10);
                }
            }
            else
            {
                // oben PO 0 … max, darunter SWR 1 … ∞ mit Dreieck (rot ab der Grenze aus ⚙)
                for (int i = 0; i <= 8; i++)
                {
                    double p = i / 8.0; bool big = i % 2 == 0;
                    Tick(p, line - (big ? 7 : 4), big ? 7 : 4, ink, big ? 1.6 : 1);
                    if (big) Lbl((_maxW * p).ToString("0", CultureInfo.InvariantCulture), p, d.Y + 7, ink, 10);
                }
                double SwrPos(double v) => v >= 99 ? 1 : Math.Clamp((1 - 1 / v) / (1 - 1 / 10.0), 0, 1) * 0.94;
                foreach (var (v, t) in new[] { (1.0, "1"), (1.5, "1.5"), (2.0, "2"), (3.0, "3"), (99.0, "∞") })
                {
                    var b = v >= _swrLimit ? red : ink;
                    Tick(SwrPos(v), line + 4, 5, b, 1.4);
                    Lbl(t, SwrPos(v), line + 10, b, 9);
                }
                if (!double.IsNaN(_swrV) && _swrV >= 1)
                {
                    var tri = new Point(X(SwrPos(_swrV)), line + 23);
                    ctx.DrawGeometry(_swrHigh ? red : ink, null, new PolylineGeometry(new[] { tri, tri + new Point(-4.5, 7), tri + new Point(4.5, 7) }, true));
                }
            }
            // unterste Zeile: Ablesung links, Einzelheiten rechts
            var rd = Ft(_read, !_tx && _valid && _pos > S9Pos ? red : ink, 12);
            Put(_read, d.X + 9, d.Bottom - rd.Height - 4, !_tx && _valid && _pos > S9Pos ? red : ink, 12);
            string right = _tx ? "SWR " + _swr + "  ALC " + _alc : _valid ? $"≈ {_dbm:0} dBm".Replace('-', '−') : "";
            var rt = Ft(right, _tx && _swrHigh ? red : ink, 9.5);
            Put(right, d.Right - rt.Width - 9, d.Bottom - rt.Height - 5, _tx && _swrHigh ? red : ink, 9.5);
            using (ctx.PushClip(dial)) LcdPanel.DrawRaster(ctx, this, d, _eRaster);
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse("#50000000")), 1), new RoundedRect(d.Deflate(0.5), 5.5));
        }

        // ───────────── LCD: 15 Segmente (S1 … S9, +10 … +60), Spitzenwert hält 2 s; beim Senden PO / SWR / ALC ─────────────
        private static int Seg(double dbm)
        {
            if (dbm < S0Dbm + 3) return -1;
            if (dbm <= S9Dbm + 4) return Math.Clamp((int)Math.Round((dbm - S0Dbm) / 6) - 1, 0, 8);
            return Math.Clamp(8 + (int)Math.Round((dbm - S9Dbm) / 10), 9, 14);
        }

        private static readonly IBrush SegOn = new SolidColorBrush(Color.FromRgb(0xF5, 0xA0, 0x3C));
        private static readonly IBrush SegOff = new SolidColorBrush(Color.FromRgb(0x2A, 0x1F, 0x14));
        private static readonly IBrush SegOffHi = new SolidColorBrush(Color.FromRgb(0x33, 0x16, 0x14));
        private static readonly IBrush SegGlow = new SolidColorBrush(Color.FromArgb(0x40, 0xF5, 0xA0, 0x3C));
        private static readonly IBrush Well = new SolidColorBrush(Color.FromRgb(0x09, 0x0B, 0x0F));

        private void RenderLcd(DrawingContext ctx)
        {
            double w = Bounds.Width, h = Bounds.Height;
            ctx.DrawRectangle(Face, null, new RoundedRect(new Rect(6, 4, w - 12, h - 8), 5));
            var tf = new Typeface(Ui.Mono);
            var bold = new Typeface(Ui.Mono, FontStyle.Normal, FontWeight.Bold);
            void Text(string t, double x, double y, IBrush b, double size, bool right = false, Typeface? f = null)
            {
                var ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, f ?? tf, size, b);
                ctx.DrawText(ft, new Point(right ? x - ft.Width : x, y));
            }
            void Bar(double x, double y, double bw, double bh, int n, int lit, int peak, int hiFrom)
            {
                ctx.DrawRectangle(Well, null, new RoundedRect(new Rect(x - 2, y - 2, bw + 4, bh + 4), 3));
                double gap = 2, sw = (bw - gap * (n - 1)) / n;
                for (int i = 0; i < n; i++)
                {
                    var rc = new Rect(x + i * (sw + gap), y, sw, bh);
                    bool on = i <= lit;
                    if (on) ctx.DrawRectangle(SegGlow, null, new RoundedRect(rc.Inflate(1.5), 2.5));
                    ctx.DrawRectangle(on ? SegOn : i >= hiFrom ? SegOffHi : SegOff, null, new RoundedRect(rc, 2));
                    if (!on && i == peak) ctx.DrawRectangle(null, new Pen(SegOn, 1.2), new RoundedRect(rc.Deflate(0.6), 2));
                }
            }
            if (!_tx)
            {
                double x = 16, bw = w - 32, y = 14, bh = 22;
                int lit = _valid ? Seg(_dbm) : -1;
                Bar(x, y, bw, bh, 15, lit, _peakSeg, 9);
                double sw = (bw - 2 * 14) / 15;
                foreach (var (i, t) in new[] { (0, "1"), (2, "3"), (4, "5"), (6, "7"), (8, "9"), (10, "+20"), (12, "+40"), (14, "+60") })
                {
                    var ft = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 8.5, i >= 9 ? OverBrush : Faint);
                    ctx.DrawText(ft, new Point(x + i * (sw + 2) + sw / 2 - ft.Width / 2, y + bh + 4));
                }
                string dbmT = _valid ? $" · ≈ {_dbm:0} dBm".Replace('-', '−') : "";
                Text(_read, 14, h - 22, _valid ? (_pos > S9Pos ? OverBrush : SegOn) : Faint, 11.5, f: bold);
                var rdW = new FormattedText(_read, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold, 11.5, SegOn).Width;
                Text(dbmT, 14 + rdW, h - 21, ScaleBrush, 10);
                if (_peakSeg >= 0) Text("Spitze " + (_peakSeg <= 8 ? "S" + (_peakSeg + 1) : "S9+" + (_peakSeg - 8) * 10), w - 14, h - 21, Faint, 10, right: true);
            }
            else
            {
                double x = 46, bw = w - 46 - 52, bh = 12;
                int po = double.IsNaN(_powerW) ? -1 : (int)Math.Ceiling(Math.Clamp(_powerW / _maxW, 0, 1) * 10) - 1;
                int sw = double.IsNaN(_swrV) ? -1 : (int)Math.Ceiling(Math.Clamp((_swrV - 1) / 2.0, 0, 1) * 10) - 1;
                int al = double.IsNaN(_alcV) ? -1 : (int)Math.Ceiling(Math.Clamp(_alcV, 0, 1) * 10) - 1;
                int swHi = (int)Math.Round(Math.Clamp((_swrLimit - 1) / 2.0, 0, 1) * 10);
                var rows = new[] { ("PO", po, 10, _read), ("SWR", sw, swHi, _swr), ("ALC", al, 6, _alc) };
                for (int i = 0; i < 3; i++)
                {
                    double y = 14 + i * 22;
                    var (name, lit, hi, val) = rows[i];
                    Text(name, 14, y - 1, ScaleBrush, 9.5, f: bold);
                    Bar(x, y, bw, bh, 10, lit, -1, hi);
                    Text(val, w - 14, y - 2, i == 1 && _swrHigh ? Ui.B(Ui.Bad) : SegOn, 10.5, right: true, f: bold);
                }
            }
        }
    }
}
