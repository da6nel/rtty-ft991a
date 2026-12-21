// RTTY · FT-991A Edition · DA6NEL — Frequenzanzeige und S-Meter wählbar (⚙ › Anzeige), wie CWKey FT-991A Edition 0.9.11 (Frequenzfeld als Funkgeräte-Display)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.App.Controls;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private Border _freqCard = null!;
        /// <summary>Platz des Displays in der Kopfzeile.</summary>
        private readonly Border _freqHost = new();
        private readonly FreqDisplay _freqBig = new() { DigitFont = Ui.MonoLight, DigitSize = 40, Mask = "888.888.888", GhostOpacity = 0, VerticalAlignment = VerticalAlignment.Bottom };
        private readonly TextBlock _freqUnit = new() { Text = "Hz", FontFamily = Ui.MonoLight, FontSize = 14, Margin = new Thickness(5, 0, 0, 9), VerticalAlignment = VerticalAlignment.Bottom };
        private LcdPanel? _freqPanel;
        private IBrush _freqDigit = Brushes.White;

        private readonly SMeter _sMeter = new();
        private Border _meterCard = null!;
        private Grid? _headerGrid;
        private Viewbox _meterBox = null!;

        private Control BuildMeterCard()
        {
            // Viewbox: das Instrument wird so skaliert, dass es oben und unten bündig mit dem Frequenzfeld steht (FitMeter)
            _meterBox = new Viewbox { Child = _sMeter, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch };
            _meterCard = Ui.Card(_meterBox, new Thickness(0));
            _freqHost.SizeChanged += (_, _) => FitMeter();
            _meterCard.Margin = new Thickness(8, 0, 0, 0);
            ToolTip.SetTip(_meterCard, "S-Meter vom FT-991A (SM0); beim Senden Leistung, SWR und ALC. Aussehen: ⚙ › Anzeige");
            return _meterCard;
        }

        /// <summary>Stil von Frequenzanzeige und S-Meter aus den Einstellungen übernehmen (sofort, ohne Neustart).</summary>
        private void ApplyLooks()
        {
            if (_freqPanel == null)
            {
                _freqBig.Tune += hz => { if (_st.Rig.Ready && !_st.Rig.Trx) _ = _st.Rig.SetFreqAsync(hz); };
                _freqBig.TuneStep = 100;
                _freqBig.Show(0, NoFreq);
                _freqPanel = new LcdPanel(new StackPanel { Orientation = Orientation.Horizontal, Children = { _freqBig, _freqUnit } }) { Margin = new Thickness(0, 3, 0, 0) };
                _freqHost.Child = _freqPanel;
                ToolTip.SetTip(_freqCard, "Klick auf eine Ziffer: Abstimmschritt (Strich). Mausrad über einer Ziffer: in dieser Stelle, daneben: im gewählten Schritt. Rechtsklick auf eine Ziffer: ab dort runden");
            }
            ApplyFreqLook((FreqLook)Math.Clamp(_s.FreqLook, 0, 3));
            int ml = Math.Clamp(_s.MeterLook, 0, 3);
            _sMeter.Look = ml switch { 1 => MeterLook.Zeiger, 2 => MeterLook.Lcd, _ => MeterLook.Standard };
            FitMeter();
            Avalonia.Threading.Dispatcher.UIThread.Post(FitMeter, Avalonia.Threading.DispatcherPriority.Background);   // nach dem Layout erneut
            UpdateRig();
        }

        /// <summary>
        /// Das S-Meter ist immer so hoch wie das Frequenzfeld (oben und unten bündig) und bis 300 px breit, solange oben rechts
        /// genug Platz für Verbinden, Logbuch und ⚙ bleibt. Bei weniger Platz wird es schmaler (Daniel: 1920 px mit ~130 %
        /// Windows-Skalierung), erst unter etwa 1430 px Fensterbreite blendet es sich aus; die Einstellung bleibt erhalten.
        /// </summary>
        private void FitMeter()
        {
            if (_meterCard == null) return;
            bool want = Math.Clamp(_s.MeterLook, 0, 3) > 0;
            // Breite der Kopfzeile selbst (die Fenstergröße kommt bei Vollbild nicht zuverlässig an); vor dem ersten Layout: Fenster − 16
            double hw = _headerGrid != null && _headerGrid.Bounds.Width > 0 ? _headerGrid.Bounds.Width : (ClientSize.Width > 0 ? ClientSize.Width : Width) - 16;
            // feste Kacheln 1086; rechts mindestens 175 für Verbinden, Logbuch und ⚙ (der Name kürzt sich); 8 Abstand
            double avail = hw - 1086 - 175 - 8;
            bool show = want && avail >= 150;
            if (show != _meterCard.IsVisible && want) Program.LogToFile($"S-Meter {(show ? "sichtbar" : "ausgeblendet")}: Kopfzeile {hw:0} px, Platz {avail:0} px");
            _meterCard.IsVisible = show;
            double cw = Math.Min(300, Math.Max(150, avail));
            _meterCard.Width = cw;
            // Höhe und Lage des Frequenzfeldes (Bernstein-Feld bzw. bisherige Ziffern) in der Kopfzeile
            double top = 30, fh = 78;
            if (_headerGrid != null && _freqHost.Bounds.Height > 10 && _freqHost.TranslatePoint(new Point(0, 0), _headerGrid) is { } pt)
            {
                var inner = _freqHost.Child is Control c && c.Bounds.Height > 10 ? c : _freqHost;
                var pi = inner.TranslatePoint(new Point(0, 0), _headerGrid) ?? pt;
                top = pi.Y; fh = inner.Bounds.Height;
            }
            // Das Instrument zeichnet seine Fassung von y = 3 bis Höhe − 3 (bei 100 Einheiten Höhe): diese Fassung genau auf das Feld legen
            const double nat = 100, inset = 3;
            double scale = fh / (nat - 2 * inset);
            double boxH = nat * scale, boxW = cw - 2;   // 1 px Rahmen der Karte je Seite
            _sMeter.Height = nat;
            _sMeter.Width = Math.Max(200, boxW / scale);
            _meterBox.Height = boxH; _meterBox.Width = boxW;
            _meterBox.Margin = new Thickness(0, top - inset * scale - 1, 0, 0);   // − 1: Rahmen der Karte
        }

        /// <summary>Farben, Hintergrund und Schatten des Displays; Größen bleiben gleich, damit nichts springt.</summary>
        private void ApplyFreqLook(FreqLook look)
        {
            static IBrush V(string top, string bottom) => new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse(top), 0), new GradientStop(Color.Parse(bottom), 1) },
            };
            static IEffect Shadow(string c) => new DropShadowEffect { OffsetX = 1, OffsetY = 1.5, BlurRadius = 0, Color = Color.Parse(c), Opacity = 1 };
            static IEffect Glow() => new DropShadowEffect { OffsetX = 0, OffsetY = 0, BlurRadius = 9, Color = Color.Parse("#FF9A2E"), Opacity = 0.8 };
            // Farbe der Zeichen, Schrift in hervorgehobenen Feldern, Hintergrund beim Empfang und beim Senden, Raster, Schatten/Glühen
            var (ink, paper, bg, bgTx, raster, effect) = look switch
            {
                FreqLook.BernsteinLcd => ("#2A1604", "#F0993A", V("#F7A94C", "#E58322"), V("#FF8D4A", "#DF5A22"), "#1F783C00", Shadow("#2A000000")),
                FreqLook.BernsteinVfd => ("#FFB862", "#0C0805", V("#0C0805", "#120B06"), V("#260803", "#180502"), "#2C000000", Glow()),
                FreqLook.HellLcd => ("#151008", "#F4D9A0", V("#F8E3B4", "#EFCF8C"), V("#FFC9A0", "#F3A473"), "#1A785A14", Shadow("#20000000")),
                _ => ("#E9EEF5", "#0D1218", V("#10161F", "#0B1016"), V("#2B1014", "#1A090C"), "#26000000", (IEffect?)null),
            };
            var digit = Ui.B(Color.Parse(ink));
            _freqBig.DigitBrush = digit; _freqBig.StepBrush = digit; _freqUnit.Foreground = digit;
            _freqBig.DigitEffect = effect;
            _freqPanel!.SetLook(digit, Ui.B(Color.Parse(paper)), bg, bgTx, Color.Parse(raster), effect);
        }

        private const string NoFreq = "-.---.---";
        private Rtty.Rig.IRig? _linkSeen;
        /// <summary>„Trennen“ gedrückt: sofort OFFLINE statt CONNECTING.</summary>
        private bool _linkOff, _linkWasReady;
        private DateTime _linkSince, _lcdTxStart, _lcdTxLast;

        /// <summary>
        /// Display: OFFLINE, CONNECTING (die ersten Sekunden eines Verbindungsversuchs), Empfang oder Senden. Antwortet das Gerät
        /// nicht (aus, falsche Schnittstelle), steht danach OFFLINE; das Programm versucht es im Hintergrund weiter.
        /// </summary>
        private void ShowLcd()
        {
            if (_freqPanel == null) return;
            var r = _st.Rig;
            var now = DateTime.UtcNow;
            bool ready = r.Ready, audio = r is Rtty.Rig.AudioOnlyRig, tx = r.Trx || _st.Transmitting;
            if (!ReferenceEquals(r, _linkSeen) || (_linkWasReady && !ready)) _linkSince = now;
            _linkSeen = r; _linkWasReady = ready;
            double wait = (now - _linkSince).TotalSeconds;
            var mode = ready ? (tx ? LcdMode.Tx : LcdMode.Rx) : !_linkOff && wait < 8 ? LcdMode.Connecting : LcdMode.Offline;
            long hz = r.FreqA;
            if (ready) _freqBig.Show(hz, hz > 0 ? hz.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.') : NoFreq);
            _freqBig.CanTune = hz > 0 && ready && !tx && !audio;

            var (link, port, rate) = _s.Link switch
            {
                Rtty.Settings.CatLink.Rigctld => ("RIGCTL", "TCP", _s.RigctldPort.ToString(CultureInfo.InvariantCulture)),
                Rtty.Settings.CatLink.None => ("AUDIO", "USB", "AUDIO"),
                _ => ("CAT", _s.CatPort.ToUpperInvariant(), _s.CatBaud.ToString(CultureInfo.InvariantCulture) + " BD"),
            };
            string b1 = "FT-991A", b2 = port, b3 = rate, b4 = "";
            int progress = 0;
            if (mode == LcdMode.Tx)
            {
                if ((now - _lcdTxLast).TotalSeconds > 3) _lcdTxStart = now;   // kurze Pausen zählen zur selben Sendung
                _lcdTxLast = now;
                var el = now - _lcdTxStart;
                b1 = "ON AIR";
                b2 = double.IsNaN(r.TxPowerW) ? "" : $"{r.TxPowerW:0} W";
                b3 = double.IsNaN(r.TxSwr) || r.TxSwr < 1 ? "" : "SWR " + r.TxSwr.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');
                b4 = $"{(int)el.TotalMinutes:00}:{el.Seconds:00}";
            }
            else if (mode == LcdMode.Rx)
            {
                long st = _freqBig.TuneStep;
                b4 = st <= 0 || audio ? "" : st >= 1_000_000 ? $"STEP {st / 1_000_000} MHz" : st >= 1000 ? $"STEP {st / 1000} kHz" : $"STEP {st} Hz";
            }
            else if (mode == LcdMode.Offline) b4 = "--- Hz";
            else progress = (int)(wait / 0.5) % 20;
            _freqCard.BorderBrush = mode == LcdMode.Tx ? Ui.B(Color.FromRgb(0xFF, 0x4D, 0x3D)) : Ui.B(Ui.Border);
            _freqPanel.Show(new LcdState(mode, link, audio ? "RTTY" : r.ModeName, _s.Reverse, PrettyBand(Rtty.Logging.Adif.Band(hz)), b1, b2, b3, b4, progress));
        }

        /// <summary>S-Meter: beim Empfang die Signalstärke (SM0), beim Senden Leistung, SWR und ALC (RM5, RM6, RM4).</summary>
        private void UpdateSMeter()
        {
            if (!_meterCard.IsVisible) return;
            var r = _st.Rig;
            if (r.Trx || _st.Transmitting)
            {
                int max = r.MaxPowerW > 0 ? r.MaxPowerW : 100;
                _sMeter.SetTx(r.TxPowerW, r.TxSwr, r.TxAlc, max, 3);
                return;
            }
            _sMeter.Set(r.Ready ? r.RxDbm : double.NaN);
        }
    }
}
