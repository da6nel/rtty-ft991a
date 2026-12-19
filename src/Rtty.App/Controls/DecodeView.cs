// RTTY · FT-991A Edition · DA6NEL — Textfenster: abgestimmter, geprüfter Text mit Markierungen
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Rtty.Decoding;

namespace Rtty.App.Controls
{
    /// <summary>
    /// Zeigt den Text zeilenweise in DA6NEL Mono. Rufzeichen in Orange, unsichere Zeichen gedimmt, korrigierte Zeichen
    /// unterstrichen (Maus darüber: was gelesen wurde und warum korrigiert), gesendeter Text in Blau. Ein Klick auf ein
    /// Rufzeichen übernimmt es.
    /// </summary>
    public sealed class DecodeView : Control
    {
        private sealed record Cell(char C, Color Color, bool Underline, string Tip, string Word, bool Call);

        private readonly List<List<Cell>> _lines = new() { new() };
        private const int MaxLines = 500;
        private double _cw = 10, _lh = 26;
        private int _scroll;                 // Zeilen vom Ende nach oben
        private Typeface _tf = new(Ui.Mono);
        public double FontSize { get; set; } = 18;

        public event Action<string>? CallClicked;

        public DecodeView()
        {
            ClipToBounds = true;
            Cursor = new Cursor(StandardCursorType.Ibeam);
        }

        public void Clear() { _lines.Clear(); _lines.Add(new()); _scroll = 0; InvalidateVisual(); }

        public void AddShown(IEnumerable<ShownChar> chars)
        {
            var list = chars.ToList();
            // Wörter zusammensetzen, damit ein Klick das ganze Rufzeichen findet
            int i = 0;
            while (i < list.Count)
            {
                int j = i;
                while (j < list.Count && !Ita2.ShiftFree(list[j].C)) j++;
                string word = new string(list.Skip(i).Take(j - i).Select(c => c.C).ToArray());
                for (int k = i; k < j; k++)
                {
                    var c = list[k];
                    var col = c.InCall ? Ui.Call : c.Uncertain ? Ui.Faint : Ui.Text;
                    Put(new Cell(c.C, col, c.Corrected, c.Note, word, c.InCall));
                }
                if (j < list.Count) Put(new Cell(list[j].C, Ui.Text, false, "", "", false));
                i = j + 1;
            }
            InvalidateVisual();
        }

        /// <summary>Gesendeter Text (Echo).</summary>
        public void AddSent(string s)
        {
            foreach (char c in s) Put(new Cell(char.ToUpperInvariant(c), Ui.Accent, false, "gesendet", "", false));
            InvalidateVisual();
        }

        public void AddInfo(string s)
        {
            if (_lines[^1].Count > 0) NewLine();
            foreach (char c in s) Put(new Cell(c, Ui.Dim, false, "", "", false));
            NewLine();
            InvalidateVisual();
        }

        private bool _lastCr;

        private void Put(Cell c)
        {
            if (c.C == '\r') { NewLine(); _lastCr = true; return; }
            if (c.C == '\n') { if (!_lastCr && _lines[^1].Count > 0) NewLine(); _lastCr = false; return; }
            _lastCr = false;
            if (c.C == ' ' && _lines[^1].Count == 0) return;
            int max = Math.Max(10, (int)(Bounds.Width / _cw) - 1);
            if (_lines[^1].Count >= max)
            {
                // am letzten Leerzeichen umbrechen
                var line = _lines[^1];
                int sp = line.FindLastIndex(x => x.C == ' ');
                if (sp > max / 3 && c.C != ' ')
                {
                    var rest = line.Skip(sp + 1).ToList();
                    line.RemoveRange(sp, line.Count - sp);
                    NewLine();
                    _lines[^1].AddRange(rest);
                }
                else NewLine();
                if (c.C == ' ') return;
            }
            _lines[^1].Add(c);
        }

        private void NewLine()
        {
            _lines.Add(new());
            if (_lines.Count > MaxLines) _lines.RemoveRange(0, _lines.Count - MaxLines);
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            _scroll = Math.Clamp(_scroll + (e.Delta.Y > 0 ? 3 : -3), 0, Math.Max(0, _lines.Count - 1));
            InvalidateVisual();
        }

        private Cell? Hit(Point p)
        {
            int rows = Math.Max(1, (int)((Bounds.Height - 8) / _lh));
            int first = Math.Max(0, _lines.Count - rows - _scroll);
            int r = first + (int)((p.Y - 4) / _lh);
            int c = (int)((p.X - 8) / _cw);
            if (r < 0 || r >= _lines.Count || c < 0 || c >= _lines[r].Count) return null;
            return _lines[r][c];
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            var cell = Hit(e.GetPosition(this));
            string tip = cell == null ? "" : cell.Tip.Length > 0 ? cell.Tip : cell.Call ? $"{cell.Word}: Klick übernimmt das Rufzeichen" : "";
            ToolTip.SetTip(this, tip.Length > 0 ? tip : null);
            ToolTip.SetIsOpen(this, tip.Length > 0);
            Cursor = new Cursor(cell?.Call == true ? StandardCursorType.Hand : StandardCursorType.Ibeam);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            var cell = Hit(e.GetPosition(this));
            if (cell != null && cell.Word.Length >= 3) CallClicked?.Invoke(cell.Word);
        }

        public override void Render(DrawingContext ctx)
        {
            var probe = new FormattedText("M", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _tf, FontSize, Brushes.White);
            _cw = probe.WidthIncludingTrailingWhitespace;
            _lh = Math.Round(FontSize * 1.45);
            ctx.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            int rows = Math.Max(1, (int)((Bounds.Height - 8) / _lh));
            int first = Math.Max(0, _lines.Count - rows - _scroll);
            for (int r = 0; r < rows && first + r < _lines.Count; r++)
            {
                var line = _lines[first + r];
                double y = 4 + r * _lh;
                for (int k = 0; k < line.Count; k++)
                {
                    var c = line[k];
                    double x = 8 + k * _cw;
                    var ft = new FormattedText(c.C.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _tf, FontSize, new SolidColorBrush(c.Color));
                    ctx.DrawText(ft, new Point(x, y));
                    if (c.Underline)
                        ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Accent), 1, new DashStyle(new double[] { 2, 2 }, 0)), new Point(x, y + _lh - 4), new Point(x + _cw, y + _lh - 4));
                }
            }
            // Schreibmarke
            if (_scroll == 0)
            {
                int lastRow = Math.Min(rows - 1, _lines.Count - 1 - first);
                double cx = 8 + _lines[^1].Count * _cw + 3, cy = 4 + lastRow * _lh + 3;
                ctx.FillRectangle(new SolidColorBrush(Ui.Text, 0.85), new Rect(cx, cy, _cw * 0.55, _lh - 8));
            }
        }
    }
}
