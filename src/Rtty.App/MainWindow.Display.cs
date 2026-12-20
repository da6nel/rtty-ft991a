// RTTY · FT-991A Edition · DA6NEL — Frequenzanzeige und S-Meter wählbar (⚙ › Anzeige), wie CWKey FT-991A Edition 0.9.10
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
        /// <summary>Platz der großen Frequenz: bisherige Textzeile oder das Bernstein-Feld.</summary>
        private readonly Border _freqHost = new();
        private readonly FreqDisplay _freqBig = new() { DigitFont = Ui.MonoLight, DigitSize = 38, Mask = "888.888.888", GhostOpacity = 0.07, VerticalAlignment = VerticalAlignment.Bottom };
        private readonly TextBlock _freqUnit = new() { Text = "Hz", FontFamily = Ui.MonoLight, FontSize = 14, Margin = new Thickness(6, 0, 0, 8), VerticalAlignment = VerticalAlignment.Bottom };
        private Border? _freqPanel;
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
            int fl = Math.Clamp(_s.FreqLook, 0, 3);
            if (fl == 0)
            {
                _freqHost.Child = _freq;
                ToolTip.SetTip(_freqCard, "Mausrad: ±10 Hz, mit Umschalt ±100 Hz");
            }
            else
            {
                if (_freqPanel == null)
                {
                    _freqBig.Tune += hz => { if (_st.Rig.Ready && !_st.Rig.Trx) _ = _st.Rig.SetFreqAsync(hz); };
                    _freqBig.TuneStep = 100;
                    var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { _freqBig, _freqUnit } };
                    _freqPanel = new Border { Child = row, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 3, 0, 0), Padding = new Thickness(8, 0, 8, 2) };
                }
                ApplyFreqLook((FreqLook)fl);
                _freqHost.Child = _freqPanel;
                ToolTip.SetTip(_freqCard, "Klick auf eine Ziffer: Abstimmschritt (Strich). Mausrad über einer Ziffer: in dieser Stelle, daneben: im gewählten Schritt. Rechtsklick auf eine Ziffer: ab dort runden");
            }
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

        /// <summary>Farben, Hintergrund und Schatten des Bernstein-Feldes; Größen bleiben gleich, damit nichts springt.</summary>
        private void ApplyFreqLook(FreqLook look)
        {
            static IBrush V(string top, string bottom) => new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0.5, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.5, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse(top), 0), new GradientStop(Color.Parse(bottom), 1) },
            };
            var p = _freqPanel!;
            _freqBig.DigitEffect = null;
            double ghost;
            switch (look)
            {
                case FreqLook.BernsteinVfd:
                    p.Background = V("#0C0805", "#120B06");
                    _freqDigit = Ui.B(Color.Parse("#FFB862")); _freqBig.GhostBrush = Ui.B(Color.Parse("#3A2410")); ghost = 0.9;
                    _freqBig.DigitEffect = new DropShadowEffect { OffsetX = 0, OffsetY = 0, BlurRadius = 12, Color = Color.Parse("#FF9A2E"), Opacity = 0.85 };
                    _freqUnit.Foreground = Ui.B(Color.Parse("#C98A40"));
                    break;
                case FreqLook.HellLcd:
                    p.Background = V("#F8E3B4", "#EFCF8C");
                    _freqDigit = Ui.B(Color.Parse("#151008")); _freqBig.GhostBrush = _freqDigit; ghost = 0.10;
                    _freqUnit.Foreground = Ui.B(Color.Parse("#6B5530"));
                    break;
                default:   // Bernstein-LCD
                    p.Background = V("#F7A94C", "#E58322");
                    _freqDigit = Ui.B(Color.Parse("#2A1604")); _freqBig.GhostBrush = _freqDigit; ghost = 0.12;
                    _freqBig.DigitEffect = new DropShadowEffect { OffsetX = 1, OffsetY = 2, BlurRadius = 0, Color = Color.Parse("#2A000000"), Opacity = 1 };
                    _freqUnit.Foreground = Ui.B(Color.Parse("#5A3410"));
                    break;
            }
            _freqBig.StepBrush = _freqDigit;
            p.BorderThickness = new Thickness(1); p.BorderBrush = Ui.B(Color.Parse("#50000000"));
            p.BoxShadow = BoxShadows.Parse("inset 0 3 4 0 #66000000");
            _freqBig.GhostOpacity = ghost; _freqBig.DigitBrush = _freqDigit;
        }

        /// <summary>Frequenz im Bernstein-Feld (nur wenn gewählt).</summary>
        private void ShowFreqBig(Rtty.Rig.IRig r)
        {
            if (_s.FreqLook <= 0) return;
            long hz = r.FreqA;
            _freqBig.Show(hz, hz > 0 ? hz.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.') : "-.---.---");
            _freqBig.DigitBrush = hz > 0 ? _freqDigit : _freqUnit.Foreground ?? _freqDigit;
            _freqBig.CanTune = hz > 0 && r.Ready && !r.Trx && r is not Rtty.Rig.AudioOnlyRig;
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
