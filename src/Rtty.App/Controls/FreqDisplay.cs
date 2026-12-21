// RTTY · FT-991A Edition · DA6NEL (übernommen aus CWKey FT-991A Edition 0.9.11) — große Frequenzanzeige mit Abstimmen per Mausrad auf jeder Ziffer
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Rtty.App.Controls
{
    /// <summary>
    /// Frequenz in großen Ziffern («7.025.000»). Das Mausrad über einer Ziffer ändert genau diese Stelle (über der
    /// Tausenderstelle in 1-kHz-Schritten); die Ziffer unter der Maus ist unterstrichen. <see cref="Tune"/> meldet die
    /// gewünschte neue Frequenz.
    /// LCD-Stil: mit <see cref="Mask"/> (z. B. «888.888.888») steht hinter jeder Stelle blass das Maskenzeichen,
    /// auch vor der Zahl, wie bei einer LCD-Anzeige.
    /// </summary>
    /// <summary>Stil der Frequenzanzeige (⚙ › Anzeige): ändert nur Farben, Hintergrund und Schatten, nie Größen.</summary>
    public enum FreqLook { NachtGlas, BernsteinLcd, BernsteinVfd, HellLcd }

    public sealed class FreqDisplay : StackPanel
    {
        private readonly List<(TextBlock tb, Border line, long step)> _cells = new();
        private readonly List<Border> _stepBars = new();
        private long _tuneStep = 100;
        private IBrush _stepBrush = Ui.B(Ui.Mark);
        private IBrush _ghostBrush = Brushes.White;

        /// <summary>Abstimmschritt (Klick auf eine Ziffer); ein Strich unter der Ziffer zeigt ihn dauerhaft.</summary>
        public long TuneStep { get => _tuneStep; set { _tuneStep = value; UpdateStepBars(); } }
        public IBrush StepBrush { get => _stepBrush; set { _stepBrush = value; foreach (var b in _stepBars) b.Background = value; } }
        private Avalonia.Media.IEffect? _digitEffect;
        /// <summary>Effekt nur für die Ziffern (Glühen, Schatten), nicht für die Geister-Ziffern dahinter.</summary>
        public Avalonia.Media.IEffect? DigitEffect { get => _digitEffect; set { _digitEffect = value; foreach (var c in _cells) c.tb.Effect = value; } }
        public IBrush GhostBrush { get => _ghostBrush; set { _ghostBrush = value; foreach (var g in _ghosts) g.Foreground = value; } }

        private void UpdateStepBars()
        {
            for (int i = 0; i < _stepBars.Count && i < _cells.Count; i++)
                _stepBars[i].Opacity = _cells[i].step == _tuneStep && _tuneStep > 0 ? 1 : 0;
        }
        private readonly List<TextBlock> _ghosts = new();
        private double _ghostOpacity = 0.07;
        private string _text = "";
        private IBrush _fg = Brushes.White;
        private long _hz;

        /// <summary>Neue Frequenz in Hz (aktuelle Frequenz ± Schritt der Ziffer).</summary>
        public event Action<long>? Tune;
        /// <summary>Abstimmen erlaubt (Gerät verbunden, nicht beim Senden).</summary>
        public bool CanTune { get; set; }

        public FontFamily DigitFont { get; init; } = FontFamily.Default;
        public double DigitSize { get; init; } = 46;
        /// <summary>LCD-Hintergrund: Zeichen hinter jeder Stelle («8», Punkt, Doppelpunkt); leer = ohne.</summary>
        public string Mask { get; init; } = "";

        /// <summary>Deckkraft der blassen Maskenzeichen (Empfang 0,07, beim Senden 0,12).</summary>
        public double GhostOpacity
        {
            get => _ghostOpacity;
            set { _ghostOpacity = value; foreach (var g in _ghosts) g.Opacity = value; }
        }

        public FreqDisplay()
        {
            Orientation = Orientation.Horizontal;
            Background = Brushes.Transparent;
        }

        public IBrush DigitBrush
        {
            get => _fg;
            set { _fg = value; foreach (var c in _cells) c.tb.Foreground = value; }
        }

        /// <summary>Um den gewählten Abstimmschritt hoch (+1) oder runter (−1) – Mausrad neben den Ziffern.</summary>
        public void Nudge(int dir)
        {
            if (!CanTune || _hz <= 0 || _tuneStep <= 0) return;
            long nhz = _hz + dir * _tuneStep;
            if (nhz <= 0) return;
            _hz = nhz; Tune?.Invoke(nhz);
        }

        /// <summary>Frequenz anzeigen; 0 oder weniger = «-.---.---».</summary>
        public void Show(long hz, string text)
        {
            _hz = hz;
            if (Mask.Length > text.Length) text = text.PadLeft(Mask.Length);
            if (text == _text) return;
            _text = text;
            if (_cells.Count != text.Length) Build(text.Length);
            // Schritt jeder Stelle: von rechts 1, 10, 100 … Hz; Punkte haben keinen
            long step = 1;
            for (int i = text.Length - 1; i >= 0; i--)
            {
                var c = _cells[i];
                c.tb.Text = text[i].ToString();
                // mit Maske zählen auch die leeren Stellen vor der Zahl (Mausrad dort: 10 MHz, 100 MHz)
                bool digit = Mask.Length == text.Length ? Mask[i] == '8' : char.IsDigit(text[i]) || text[i] == '-';
                _cells[i] = (c.tb, c.line, digit ? step : 0);
                if (digit) step *= 10;
            }
            UpdateStepBars();
        }

        private void Build(int n)
        {
            Children.Clear();
            _cells.Clear();
            _ghosts.Clear();
            _stepBars.Clear();
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var tb = new TextBlock { FontFamily = DigitFont, FontSize = DigitSize, Foreground = _fg, LineHeight = DigitSize * 1.09, Effect = _digitEffect };
                var line = new Border { Height = 2, Background = Ui.B(Ui.Mark), Opacity = 0, Margin = new Thickness(1, -4, 1, 0) };
                var cell = new StackPanel { Background = Brushes.Transparent };
                if (Mask.Length == n)
                {
                    // blasse 8 genau hinter der Ziffer: beide Zeichen übereinander in einer Zelle
                    var ghost = new TextBlock { FontFamily = DigitFont, FontSize = DigitSize, Foreground = _ghostBrush, Opacity = _ghostOpacity, LineHeight = DigitSize * 1.09, Text = Mask[i].ToString() };
                    _ghosts.Add(ghost);
                    var stack = new Grid();
                    stack.Children.Add(ghost); stack.Children.Add(tb);
                    cell.Children.Add(stack);
                }
                else cell.Children.Add(tb);
                cell.Children.Add(line);
                var bar = new Border { Height = 3, Background = _stepBrush, Opacity = 0, Margin = new Thickness(3, 0, 3, 0), CornerRadius = new CornerRadius(1) };
                _stepBars.Add(bar);
                cell.Children.Add(bar);
                // Klick: Abstimmschritt hierher; Rechtsklick: ab dieser Stelle runden (3.541.270 → 3.541.000)
                cell.PointerPressed += (_, e) =>
                {
                    long st = _cells[idx].step;
                    if (st <= 0) return;
                    var pp = e.GetCurrentPoint(cell).Properties;
                    if (pp.IsLeftButtonPressed) { TuneStep = st; e.Handled = true; }
                    else if (pp.IsRightButtonPressed && CanTune && _hz > 0)
                    {
                        long nhz = _hz - _hz % st;
                        e.Handled = true;
                        if (nhz > 0 && nhz != _hz) { _hz = nhz; Tune?.Invoke(nhz); }
                    }
                };
                cell.PointerEntered += (_, _) => { if (_cells[idx].step > 0 && CanTune) line.Opacity = 1; };
                cell.PointerExited += (_, _) => line.Opacity = 0;
                cell.PointerWheelChanged += (_, e) =>
                {
                    long st = _cells[idx].step;
                    if (st <= 0 || !CanTune || _hz <= 0) return;
                    double d = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X;
                    if (d == 0) return;
                    long nhz = _hz + (d > 0 ? st : -st);
                    e.Handled = true;
                    if (nhz <= 0) return;
                    _hz = nhz;
                    Tune?.Invoke(nhz);
                };
                _cells.Add((tb, line, 0));
                Children.Add(cell);
            }
        }
    }
}
