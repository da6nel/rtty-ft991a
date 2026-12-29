// QSO-Assistent (DA6NEL) — Gegenstation, Rapport, Name, QTH und Locator fürs Log, letzte QSOs
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Gemeinsamer Baustein für CWKey und das RTTY-Programm (rtty-ft991a): Das Aussehen kommt aus AssistLook, der Text aus
// QsoFacts, die Werte liefert das Programm. Beim Übernehmen unverändert kopieren, nur AssistLook anpassen.
// Gegenüber CWKey 0.9.13-test: Ein Klick auf eine Zeile in „Letzte QSOs“ übernimmt das Rufzeichen (CallPicked), und die Zeile
// „Zuletzt …“ wird je Station neu angelegt (sonst Abbruch bei der zweiten schon gearbeiteten Station).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace QsoAssist
{
    /// <summary>Woher ein Feld seinen Wert hat; ein höherer Wert ersetzt einen niedrigeren.</summary>
    public enum FieldSource { None, Qrz, Log, Heard, Manual }

    /// <summary>
    /// Rechte Spalte neben dem dekodierten Text: oben die Gegenstation (Rufzeichen, Land, Name, QTH, Locator,
    /// Entfernung und Richtung, schon gearbeitet), Rapport, Name und QTH für das Log; darunter die letzten QSOs mit dem
    /// Ergebnis der Uploads.
    /// </summary>
    public sealed class QsoAssistant : Grid
    {
        private static readonly IBrush Muted = AssistLook.Muted, AutoLine = AssistLook.Good, FieldLine = AssistLook.FieldLine;
        private static readonly IBrush HeardText = new SolidColorBrush(Color.FromRgb(0x6F, 0xDB, 0x88));
        private static readonly IBrush StoredText = new SolidColorBrush(Color.FromRgb(0x8C, 0xC4, 0xFF)), StoredLine = new SolidColorBrush(Color.FromRgb(0x4F, 0x8F, 0xCB));
        private static readonly IBrush NewBg = new SolidColorBrush(Color.FromRgb(0x3D, 0x2A, 0x14));
        private static readonly IBrush NewFg = new SolidColorBrush(Color.FromRgb(0xFF, 0xA6, 0x57));

        private readonly TextBlock _title = AssistLook.Title(new TextBlock());
        private readonly TextBlock _call = new() { FontFamily = AssistLook.Mono, FontSize = 25, FontWeight = FontWeight.Bold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _entity = new() { FontSize = 11, Foreground = AssistLook.Text, VerticalAlignment = VerticalAlignment.Center };
        private readonly Border _entityBox;
        private readonly WrapPanel _badges = new() { Orientation = Orientation.Horizontal };
        // „Schon gearbeitet“: roter Balken über die ganze Breite mit weißer Schrift, damit man es sofort sieht
        private static readonly IBrush WorkedRed = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));
        private static readonly IBrush WorkedRedLine = new SolidColorBrush(Color.FromRgb(0xE5, 0x4B, 0x4B));
        private readonly Border _workedBar = new()
        {
            Background = WorkedRed, BorderBrush = WorkedRedLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5),
            Margin = new Thickness(0, 0, 0, 4), IsVisible = false, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        private readonly TextBlock _name = Value(), _qth = Value(), _grid = Value(), _dist = Value();
        private readonly TextBlock _hint = new() { FontSize = 11, Foreground = AssistLook.Muted, TextWrapping = TextWrapping.Wrap };
        private readonly StackPanel _details = new() { Spacing = 7 };
        // letzte QSOs in zwei Spalten: links die neueren, rechts die älteren; immer zwei Zeilen (4 QSOs), mehr im Logbuch
        public const int RecentMax = 10;
        private readonly Grid _recentRows = new();
        private Button _recentLink = null!;
        private readonly TextBlock _recentEmpty;
        private readonly Entry _sent, _rcvd, _opName, _opQth, _opGrid;
        private readonly Grid _contestInfo;
        private readonly TextBlock _country = new() { FontSize = 10.5, Foreground = AssistLook.Muted, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 0, 0) };
        private readonly StackPanel _wayPanel = new() { Spacing = 3 };
        private readonly TextBlock _way = new() { Text = "—", FontFamily = AssistLook.Mono, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = AssistLook.Text, Height = 26, Padding = new Thickness(0, 6, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        // Vorschlag für den eigenen Rapport: gilt nur für diese Station, danach steht wieder der gewohnte Wert da
        private readonly Button _suggest;
        private string? _suggested, _usualRst;
        private bool _suggestDone;
        // Erinnerung ans Loggen nach 73 oder SK
        private readonly Border _remind;
        private readonly TextBlock _remindText = new() { FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0xF5, 0xC4)), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        private bool _modeChanged;

        /// <summary>Knopf „QRZ.com ↗“ oder Rechtsklick auf das Rufzeichen: Seite des Rufzeichens im Browser öffnen.</summary>
        public event Action<string>? OpenQrz;
        /// <summary>„alle im Logbuch ›“: Logbuch öffnen.</summary>
        public event Action? OpenLog;
        /// <summary>Klick auf eine Zeile in „Letzte QSOs“: Rufzeichen übernehmen.</summary>
        public event Action<string>? CallPicked;
        /// <summary>„alle 3 ›“ unter „Schon gearbeitet“: Logbuch mit diesem Rufzeichen öffnen.</summary>
        public event Action<string>? OpenLogFor;
        /// <summary>LOG QSO in der Erinnerung.</summary>
        public event Action? LogRequested;
        /// <summary>Der Locator hat sich geändert: Entfernung neu berechnen und mit <see cref="SetWay"/> anzeigen.</summary>
        public event Action? GridChanged;
        private readonly TextBlock _qrzStatus = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        private readonly Button _qrzButton;
        private readonly Border _dupe;
        private readonly Grid _fields = new();
        private bool _contest;

        public TextBox RstSent { get; }
        public TextBox RstRcvd { get; }
        public TextBox OpName { get; }
        /// <summary>QTH der Gegenstation fürs Log (ADIF-Feld QTH).</summary>
        public TextBox OpQth { get; }

        /// <summary>Locator der Gegenstation fürs Log (ADIF-Feld GRIDSQUARE).</summary>
        public TextBox OpGrid { get; }

        /// <summary>Ein Feld mit seiner Herkunft: Rand und kleiner Text darüber zeigen, woher der Wert kommt.</summary>
        private sealed class Entry
        {
            public readonly TextBox Box;
            public readonly TextBlock Label = new() { FontSize = 10, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis };
            public readonly TextBlock Tag = new() { FontSize = 9.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(4, 0, 0, 0) };
            public readonly Rectangle Dash = new() { Stroke = AutoLine, StrokeThickness = 1, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 }, RadiusX = 6, RadiusY = 6, IsHitTestVisible = false, IsVisible = false };
            public readonly StackPanel Panel = new() { Spacing = 3 };
            private readonly string _empty;
            private string _auto;
            public FieldSource Source { get; private set; }
            private int _count;
            public Action? Changed;

            public Entry(string label, string empty)
            {
                _empty = _auto = empty;
                Box = new TextBox
                {
                    Text = empty, FontFamily = AssistLook.Mono, Padding = new Thickness(6, 3), MinHeight = 26,
                    HorizontalAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
                };
                Label.Text = label;
                var head = new DockPanel();
                DockPanel.SetDock(Tag, Dock.Right);
                head.Children.Add(Tag); head.Children.Add(Label);
                var stack = new Grid();
                stack.Children.Add(Box); stack.Children.Add(Dash);
                Panel.Children.Add(head); Panel.Children.Add(stack);
                // TextChanged kommt in Avalonia erst nach dem Setzen: von Hand ist nur, was vom automatischen Wert abweicht
                Box.TextChanged += (_, _) =>
                {
                    if (Box.Text != _auto && Source != FieldSource.Manual) { Source = FieldSource.Manual; Show(); }
                    Changed?.Invoke();
                };
                Show();
            }

            public bool Manual => Source == FieldSource.Manual;

            public void Reset(string? value = null)
            {
                Source = FieldSource.None; _count = 0;
                _auto = value ?? _empty; Box.Text = _auto;
                Show();
            }

            /// <summary>Wert eintragen, wenn die Quelle mindestens so gut ist wie die bisherige. Von Hand Geschriebenes bleibt immer.</summary>
            public void Fill(FieldSource source, string? value, int count = 0)
            {
                value = (value ?? "").Trim();
                if (value.Length == 0 || Manual || source < Source) return;
                // „Peter“ aus dem Log und „PETER“ gehört: dasselbe, Schreibweise lassen
                if (!string.Equals(Box.Text, value, StringComparison.OrdinalIgnoreCase)) { _auto = value; Box.Text = value; }
                Source = source; _count = count;
                Show();
            }

            private void Show()
            {
                bool once = Source == FieldSource.Heard && _count <= 1;
                Dash.IsVisible = once;
                Box.BorderBrush = Source switch { FieldSource.Heard => once ? Brushes.Transparent : AutoLine, FieldSource.Log or FieldSource.Qrz => StoredLine, _ => FieldLine };
                Tag.Foreground = Source == FieldSource.Heard ? HeardText : StoredText;
                Tag.Text = Source switch
                {
                    FieldSource.Heard => Lang.T($"sentito {_count}×", $"heard {_count}×", $"gehört {_count}×", $"lu {_count}×"),
                    FieldSource.Log => Lang.T("dal log", "from log", "aus Log", "du carnet"),
                    FieldSource.Qrz => "QRZ.com",
                    _ => "",
                };
                ToolTip.SetTip(Tag, Source switch
                {
                    FieldSource.Heard when once => Lang.T("Sentito una volta sola nel testo decodificato: meglio controllare", "Heard only once in the decoded text: better check it", "Erst einmal im dekodierten Text gelesen: lieber noch prüfen", "Lu une seule fois dans le texte décodé : à vérifier"),
                    FieldSource.Heard => Lang.T("Letto più volte uguale nel testo decodificato", "Read the same several times in the decoded text", "Mehrfach gleich im dekodierten Text gelesen", "Lu plusieurs fois à l’identique dans le texte décodé"),
                    FieldSource.Log => Lang.T("Da un QSO precedente nel tuo log", "From an earlier QSO in your logbook", "Aus einem früheren QSO in deinem Logbuch", "D’un QSO précédent de votre carnet"),
                    _ => null,
                });
            }
        }

        public QsoAssistant()
        {
            // oben der Assistent mit dem Platz, der übrig bleibt (bei Bedarf zum Rollen), darunter immer die letzten QSOs
            // in fester Höhe: so verschwindet die Liste nie, auch nicht bei niedrigen Fenstern
            RowDefinitions = new RowDefinitions("*,Auto");
            Width = 300;

            _entityBox = new Border { Child = _entity, Background = AssistLook.Btn, BorderBrush = FieldLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), IsVisible = false };
            _qrzButton = new Button
            {
                Content = "QRZ.com ↗", FontSize = 11, Padding = new Thickness(7, 1), MinHeight = 0, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Foreground = AssistLook.AccentText, Background = Brushes.Transparent, BorderBrush = AssistLook.Accent, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), IsVisible = false,
            };
            ToolTip.SetTip(_qrzButton, Lang.T("Apre la pagina del nominativo su qrz.com nel browser", "Opens the callsign page on qrz.com in the browser", "Öffnet die Seite des Rufzeichens auf qrz.com im Browser", "Ouvre la page de l’indicatif sur qrz.com dans le navigateur"));
            _qrzButton.Click += (_, _) => { if (CurrentCall.Length > 0) OpenQrz?.Invoke(CurrentCall); };
            _call.PointerPressed += (_, e) =>
            {
                if (CurrentCall.Length > 0 && e.GetCurrentPoint(_call).Properties.IsRightButtonPressed) { OpenQrz?.Invoke(CurrentCall); e.Handled = true; }
            };
            ToolTip.SetTip(_call, Lang.T("Clic destro: apre qrz.com", "Right-click: opens qrz.com", "Rechtsklick: öffnet qrz.com", "Clic droit : ouvre qrz.com"));
            _dupe = new Border
            {
                Child = new TextBlock { Text = Lang.T("DOPPIO", "DUPE", "DOPPELT", "DOUBLON"), FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
                Background = AssistLook.BadFill, CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 2), Margin = new Thickness(0, 0, 6, 4), IsVisible = false,
            };
            var callRow = new DockPanel();
            DockPanel.SetDock(_entityBox, Dock.Right);
            DockPanel.SetDock(_qrzButton, Dock.Right);
            callRow.Children.Add(_entityBox); callRow.Children.Add(_qrzButton); callRow.Children.Add(_call);

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto") };
            void Cell(string label, TextBlock v, int r, int c)
            {
                var p = new StackPanel { Spacing = 1, Margin = new Thickness(0, 0, 8, 5) };
                p.Children.Add(new TextBlock { Text = label, FontSize = 10, Foreground = Muted });
                p.Children.Add(v);
                Grid.SetRow(p, r); Grid.SetColumn(p, c);
                grid.Children.Add(p);
            }
            Cell(Lang.T("Nome", "Name", "Name", "Prénom"), _name, 0, 0);
            Cell("QTH", _qth, 0, 1);
            Cell("Locator", _grid, 1, 0);
            Cell(Lang.T("Distanza · direzione", "Distance · bearing", "Entfernung · Richtung", "Distance · azimut"), _dist, 1, 1);
            _grid.FontFamily = AssistLook.Mono; _dist.FontFamily = AssistLook.Mono;

            // zwei Spalten, drei Zeilen: Rapporte; Name und QTH; Locator und Entfernung. Im Contest eine Zeile wie bisher:
            // RST gesendet · RST erhalten · Austausch, darüber Name, QTH, Locator und Entfernung nur zur Anzeige
            _contestInfo = grid;
            _sent = new Entry(Lang.T("RST dato", "RST sent", "RST gesendet", "RST envoyé"), "599");
            _rcvd = new Entry(Lang.T("RST ricevuto", "RST rcvd", "RST erhalten", "RST reçu"), "599");
            _opName = new Entry(Lang.T("Nome", "Name", "Name", "Prénom"), "");
            _opQth = new Entry("QTH", "");
            _opGrid = new Entry("Locator", "");
            RstSent = _sent.Box; RstRcvd = _rcvd.Box; OpName = _opName.Box; OpQth = _opQth.Box; OpGrid = _opGrid.Box;
            _opGrid.Changed = () => GridChanged?.Invoke();
            _wayPanel.Children.Add(new TextBlock { Text = Lang.T("Distanza · direzione", "Distance · bearing", "Entfernung · Richtung", "Distance · azimut"), FontSize = 10, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis });
            _wayPanel.Children.Add(_way);
            // Vorschlag „579?“ rechts im Feld „RST gesendet“
            _suggest = new Button
            {
                FontFamily = AssistLook.Mono, FontSize = 11, FontWeight = FontWeight.Bold, Padding = new Thickness(6, 0), MinHeight = 0, Height = 19, Margin = new Thickness(0, 0, 4, 0),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Background = AssistLook.Accent, Foreground = AssistLook.OnAccent, BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(4), IsVisible = false,
            };
            foreach (var k in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) _suggest.Resources[k] = AssistLook.AccentHover;
            foreach (var k in new[] { "ButtonForegroundPointerOver", "ButtonForegroundPressed" }) _suggest.Resources[k] = AssistLook.OnAccent;
            _suggest.Click += (_, _) => AcceptSuggestion();
            ((Grid)_sent.Panel.Children[1]).Children.Add(_suggest);
            _sent.Changed = ShowSuggestion;
            foreach (var c in new Control[] { _sent.Panel, _rcvd.Panel, _opName.Panel, _opQth.Panel, _opGrid.Panel, _wayPanel }) _fields.Children.Add(c);
            LayoutFields();
            ToolTip.SetTip(OpGrid, Lang.T("Locator della stazione, va nel log (campo ADIF GRIDSQUARE)", "Station's locator, goes into the log (ADIF field GRIDSQUARE)", "Locator der Gegenstation, geht ins Log (ADIF-Feld GRIDSQUARE)", "Locator de la station, enregistré dans le carnet (champ ADIF GRIDSQUARE)"));
            ToolTip.SetTip(OpQth, Lang.T("QTH della stazione, va nel log (campo ADIF QTH)", "Station's QTH, goes into the log (ADIF field QTH)", "QTH der Gegenstation, geht ins Log (ADIF-Feld QTH)", "QTH de la station, va dans le carnet (champ ADIF QTH)"));
            ToolTip.SetTip(RstSent, Lang.T("Il rapporto che dai ({RST} nelle macro)", "The report you give ({RST} in the macros)", "Der Rapport, den du gibst ({RST} in den Makros)", "Le report que vous donnez ({RST} dans les macros)"));

            _details.Children.AddRange(new Control[] { callRow, _badges, _workedBar, grid, _fields, _hint, _qrzStatus });
            var top = new StackPanel { Spacing = 7 };
            var titleRow = new DockPanel();
            DockPanel.SetDock(_title, Dock.Left);
            titleRow.Children.Add(_title); titleRow.Children.Add(_country);
            top.Children.Add(titleRow);
            top.Children.Add(_details);
            // Letzte QSOs: keine eigene Kachel mehr, sondern ein Textlink unten im Assistenten, der ein Popup öffnet
            // (der Assistent bekommt die ganze Höhe)
            _recentLink = new Button
            {
                FontSize = 11, Padding = new Thickness(0, 4, 0, 0), MinHeight = 0, HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = AssistLook.AccentText,
            };
            foreach (var k in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) _recentLink.Resources[k] = Brushes.Transparent;
            _recentLink.Resources["ButtonForegroundPointerOver"] = AssistLook.AccentHover;
            ToolTip.SetTip(_recentLink, Lang.T("Mostra gli ultimi QSO", "Shows the recent QSOs", "Zeigt die letzten QSOs", "Affiche les derniers QSO"));
            var linkRow = new Border { Child = _recentLink, BorderBrush = AssistLook.Line, BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 6, 0, 0) };
            var topDock = new DockPanel();
            DockPanel.SetDock(linkRow, Dock.Bottom);
            topDock.Children.Add(linkRow);
            // Erinnerung ans Loggen: grüne Zeile über dem Link, nur optisch
            var logNow = new Button
            {
                Content = "LOG QSO", FontFamily = AssistLook.Mono, FontSize = 11, FontWeight = FontWeight.Bold, Padding = new Thickness(9, 0), MinHeight = 0, Height = 22, VerticalContentAlignment = VerticalAlignment.Center,
                Background = AssistLook.Log, Foreground = new SolidColorBrush(Color.FromRgb(0x06, 0x21, 0x0E)), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(5), Margin = new Thickness(6, 0, 0, 0),
            };
            foreach (var k in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) logNow.Resources[k] = HeardText;
            foreach (var k in new[] { "ButtonForegroundPointerOver", "ButtonForegroundPressed" }) logNow.Resources[k] = logNow.Foreground;
            logNow.Click += (_, _) => LogRequested?.Invoke();
            var remindRow = new DockPanel();
            DockPanel.SetDock(logNow, Dock.Right);
            remindRow.Children.Add(logNow); remindRow.Children.Add(_remindText);
            _remind = new Border
            {
                Child = remindRow, Background = new SolidColorBrush(Color.FromRgb(0x12, 0x30, 0x1C)), BorderBrush = AssistLook.Log, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 4, 5, 4), Margin = new Thickness(0, 6, 0, 0), IsVisible = false,
            };
            DockPanel.SetDock(_remind, Dock.Bottom);
            topDock.Children.Add(_remind);
            topDock.Children.Add(new ScrollViewer { Content = top, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
            var topCard = Card(topDock);
            topCard.Padding = new Thickness(14, 10, 14, 8);
            Grid.SetRowSpan(topCard, 2);
            Children.Add(topCard);

            _recentEmpty = new TextBlock { Text = Lang.T("Nessun QSO registrato", "No QSOs logged yet", "Noch keine QSOs geloggt", "Aucun QSO enregistré"), FontSize = 11, Foreground = Muted };
            var recentTitle = AssistLook.Title(new TextBlock { Text = Lang.T("ULTIMI QSO", "RECENT QSOS", "LETZTE QSOs", "DERNIERS QSO"), VerticalAlignment = VerticalAlignment.Center });
            var allLink = new Button
            {
                Content = AssistLook.Plain(Lang.T("tutti nel log ›", "all in the logbook ›", "alle im Logbuch ›", "tous dans le carnet ›")), FontSize = 11, Padding = new Thickness(4, 0), MinHeight = 0,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = AssistLook.AccentText, VerticalAlignment = VerticalAlignment.Center,
            };
            ToolTip.SetTip(allLink, Lang.T("Apre il log: tutti i QSO, modificare, controllare, esportare (Ctrl + L)", "Opens the logbook: all QSOs, edit, check, export (Ctrl + L)", "Öffnet das Logbuch: alle QSOs, bearbeiten, prüfen, exportieren (Strg + L)", "Ouvre le carnet de trafic : tous les QSO, modifier, vérifier, exporter (Ctrl + L)"));
            var recentHead = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(allLink, Dock.Right);
            recentHead.Children.Add(allLink); recentHead.Children.Add(recentTitle);
            var pop = new StackPanel { Width = 300 };
            pop.Children.Add(recentHead);
            pop.Children.Add(_recentRows);
            pop.Children.Add(_recentEmpty);
            var flyout = new Flyout { Content = new Border { Child = pop, Padding = new Thickness(4, 2) }, Placement = PlacementMode.TopEdgeAlignedLeft };
            _recentLink.Flyout = flyout;
            allLink.Click += (_, _) => { flyout.Hide(); OpenLog?.Invoke(); };
            SetRecent(Array.Empty<(DateTime, string, string, string, bool)>());

            Clear(qrzActive: false);
        }

        private string CurrentCall => _call.Text is { Length: > 2 } c && c != "—" ? c : "";

        /// <summary>Contest-Ebene: drittes Feld = erhaltener Austausch statt Name.</summary>
        public void SetContestMode(bool on)
        {
            if (_contest == on) return;
            _contest = on;
            _modeChanged = true;
            _opName.Label.Text = on ? Lang.T("Ricevuto", "Received", "Erhalten", "Reçu") : Lang.T("Nome", "Name", "Name", "Prénom");
            ToolTip.SetTip(OpName, on ? Lang.T("Scambio ricevuto (numero, DOK …), preso dal testo", "Received exchange (number, DOK …), taken from the text", "Erhaltener Austausch (Nummer, DOK …), aus dem Text übernommen", "Échange reçu (numéro, DOK …), relevé dans le texte") : null);
            LayoutFields();
        }

        /// <summary>Felder anordnen: normal 2 × 3 mit Locator und Entfernung, im Contest 3 in einer Zeile ohne QTH und Locator.</summary>
        private void LayoutFields()
        {
            _contestInfo.IsVisible = _contest;
            _opQth.Panel.IsVisible = _opGrid.Panel.IsVisible = _wayPanel.IsVisible = !_contest;
            // im Contest sind die Felder schmal: nur der farbige Rand zeigt die Herkunft
            foreach (var e in new[] { _sent, _rcvd, _opName }) e.Tag.IsVisible = !_contest;
            int cols = _contest ? 3 : 2;
            _fields.ColumnDefinitions = new ColumnDefinitions(_contest ? "*,*,*" : "*,*");
            _fields.RowDefinitions = new RowDefinitions(_contest ? "Auto" : "Auto,Auto,Auto");
            for (int i = 0; i < _fields.Children.Count; i++)
            {
                var p = _fields.Children[i];
                if (_contest && i > 2) continue;
                int r = i / cols, c = i % cols;
                Grid.SetRow(p, r); Grid.SetColumn(p, c);
                p.Margin = new Thickness(c == 0 ? 0 : 4, r == 0 ? 0 : 6, c == cols - 1 ? 0 : 4, 0);
            }
            ShowSuggestion();
        }

        /// <summary>Warnung „doppelt“ (Station schon im Contest-Log auf diesem Band).</summary>
        public void SetDupe(bool on) => _dupe.IsVisible = on;

        /// <summary>Statuszeile für QRZ.com: grün, wenn Daten geladen; gelb mit Grund, wenn nicht; null = ausblenden.</summary>
        public void SetQrzStatus(string? text, bool ok)
        {
            _qrzStatus.IsVisible = !string.IsNullOrEmpty(text);
            _qrzStatus.Text = text ?? "";
            _qrzStatus.Foreground = ok ? AssistLook.Good : new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41));
        }

        private static TextBlock Value() => new() { FontSize = 12, Foreground = AssistLook.Text, TextTrimming = TextTrimming.CharacterEllipsis, Text = "—" };

        private static Border Card(Control child) => new()
        {
            Child = child, Background = AssistLook.Card, BorderBrush = AssistLook.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12),
        };

        /// <summary>Kein Rufzeichen: leere Karte mit Hinweis.</summary>
        public void Clear(bool qrzActive)
        {
            _title.Text = qrzActive ? Lang.T("ASSISTENTE QSO · QRZ.COM", "QSO ASSISTANT · QRZ.COM", "QSO-ASSISTENT · QRZ.COM", "ASSISTANT QSO · QRZ.COM") : Lang.T("ASSISTENTE QSO", "QSO ASSISTANT", "QSO-ASSISTENT", "ASSISTANT QSO");
            _call.Text = "—";
            _call.Foreground = Muted;
            _qrzButton.IsVisible = false;
            _dupe.IsVisible = false;
            _qrzStatus.IsVisible = false;
            _entityBox.IsVisible = false;
            _badges.Children.Clear();
            _workedBar.IsVisible = false; _workedBar.Child = null;
            _name.Text = _qth.Text = _grid.Text = _dist.Text = "—";
            foreach (var e in new[] { _rcvd, _opName, _opQth, _opGrid }) e.Reset();
            _country.Text = "";
            _way.Text = "—";
            _modeChanged = false;
            // der Vorschlag galt nur für die vorige Station
            if (_usualRst != null) _sent.Reset(_usualRst); else _sent.Reset(RstSent.Text);
            _usualRst = null; _suggested = null; _suggestDone = false;
            _sent.Tag.Text = "";
            ShowSuggestion();
            Remind(null);
            _hint.IsVisible = true;
            _hint.Text = Lang.T("Nominativo → nome, QTH, QSO precedenti", "Callsign → name, QTH, earlier QSOs", "Rufzeichen eingeben → Name, QTH, frühere QSOs", "Indicatif → prénom, QTH, QSO précédents");
            ToolTip.SetTip(_hint, Lang.T("Scrivi o scegli un nominativo: qui compaiono nome, QTH, distanza e i QSO già fatti", "Type or pick a callsign: name, QTH, distance and earlier QSOs appear here", "Rufzeichen eingeben oder übernehmen: hier erscheinen Name, QTH, Entfernung und frühere QSOs", "Saisir ou choisir un indicatif : prénom, QTH, distance et QSO précédents s’affichent ici"));
        }

        /// <summary>Neues Rufzeichen: Land aus cty.dat, frühere QSOs; die QRZ-Daten kommen mit <see cref="SetDetails"/>.</summary>
        public void SetCall(string call, string? entity, bool qrzActive, IReadOnlyList<string> workedBands, string? band, string? country = null, DateTime? lastUtc = null, string? lastBand = null)
        {
            // dieselbe Station (z. B. nach dem Wechsel der Makro-Ebene): Eingetragenes behalten
            if (call != CurrentCall || _modeChanged) Clear(qrzActive);
            _country.Text = country ?? "";
            ToolTip.SetTip(_country, country);
            _call.Text = call;
            _call.Foreground = Brushes.White;
            _qrzButton.IsVisible = true;
            _entityBox.IsVisible = entity != null;
            _entity.Text = entity ?? "";
            _hint.IsVisible = false;
            _badges.Children.Clear();
            _badges.Children.Add(_dupe);
            bool onBand = band != null && workedBands.Contains(band);
            if (band != null && !onBand)
                _badges.Children.Add(Badge(Lang.T($"Nuovo su {band}", $"New on {band}", $"Neu auf {band}", $"Nouveau sur {band}"), NewBg, NewFg, null));
            if (workedBands.Count > 0)
            {
                var bands = new List<string>();
                foreach (var b in workedBands) if (!bands.Contains(b)) bands.Add(b);
                string txt = Lang.T($"Già collegato: {workedBands.Count}× ({string.Join(", ", bands)})", $"Worked before: {workedBands.Count}× ({string.Join(", ", bands)})", $"Schon gearbeitet: {workedBands.Count}× ({string.Join(", ", bands)})", $"Déjà contacté : {workedBands.Count}× ({string.Join(", ", bands)})");
                var worked = new TextBlock { Text = "⚠  " + txt, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brushes.White, LetterSpacing = 0.3, TextTrimming = TextTrimming.CharacterEllipsis };
                worked.Margin = new Thickness(10, 5);
                var bar = new StackPanel();
                bar.Children.Add(worked);
                if (lastUtc is { } utc && utc > DateTime.MinValue)
                {
                    string day = utc.ToString(Lang.T("dd/MM/yy", "yyyy-MM-dd", "dd.MM.yy", "dd/MM/yy"), CultureInfo.InvariantCulture), on = lastBand ?? "";
                    var lastRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(10, 5) };   // jedes Mal neu: ein Element darf nur einen Platz haben
                    lastRow.Children.Add(new TextBlock { Text = Lang.T($"Ultimo {day} su {on}", $"Last {day} on {on}", $"Zuletzt {day} auf {on}", $"Dernier {day} sur {on}"), FontSize = 11.5, Foreground = AssistLook.Text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                    var all = new Button { Content = AssistLook.Plain(workedBands.Count == 1 ? Lang.T("nel log ›", "in the log ›", "im Log ›", "au carnet ›") : Lang.T($"tutti {workedBands.Count} ›", $"all {workedBands.Count} ›", $"alle {workedBands.Count} ›", $"les {workedBands.Count} ›")), FontSize = 11.5, Padding = new Thickness(6, 0, 0, 0), MinHeight = 0, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = AssistLook.AccentText };
                    foreach (var k in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) all.Resources[k] = Brushes.Transparent;
                    all.Click += (_, _) => { if (CurrentCall.Length > 0) OpenLogFor?.Invoke(CurrentCall); };
                    ToolTip.SetTip(all, Lang.T("Mostra questi QSO nel log", "Shows these QSOs in the logbook", "Zeigt diese QSOs im Logbuch", "Affiche ces QSO dans le carnet"));
                    Grid.SetColumn(all, 1);
                    lastRow.Children.Add(all);
                    bar.Children.Add(new Border { Child = lastRow, Background = AssistLook.Field, CornerRadius = new CornerRadius(0, 0, 4, 4) });
                }
                _workedBar.Child = bar;
                _workedBar.IsVisible = true;
            }
            else
                _badges.Children.Add(Badge(Lang.T("Primo QSO", "First QSO", "Erstes QSO", "Premier QSO"), AssistLook.Btn, AssistLook.Text, FieldLine));
        }

        private static Border Badge(string text, IBrush bg, IBrush fg, IBrush? line) => new()
        {
            Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = fg },
            Background = bg, BorderBrush = line, BorderThickness = new Thickness(line == null ? 0 : 1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 2), Margin = new Thickness(0, 0, 6, 4),
        };

        /// <summary>Name, QTH, Locator, Entfernung · Richtung (leere Werte = «—»).</summary>
        public void SetDetails(string? name, string? qth, string? grid, string? dist)
        {
            _name.Text = string.IsNullOrWhiteSpace(name) ? "—" : name;
            _qth.Text = string.IsNullOrWhiteSpace(qth) ? "—" : qth;
            _grid.Text = string.IsNullOrWhiteSpace(grid) ? "—" : grid;
            _dist.Text = string.IsNullOrWhiteSpace(dist) ? "—" : dist;
        }

        /// <summary>Entfernung und Richtung neben dem Locator.</summary>
        public void SetWay(string? way) => _way.Text = string.IsNullOrWhiteSpace(way) ? "—" : way;

        /// <summary>Name, QTH und Locator aus dem eigenen Log oder von QRZ.com. Gehörtes und von Hand Geschriebenes hat Vorrang.</summary>
        public void Fill(FieldSource source, string? name, string? qth, string? grid)
        {
            if (_contest) return;
            _opName.Fill(source, name); _opQth.Fill(source, qth); _opGrid.Fill(source, grid?.ToUpperInvariant());
        }

        /// <summary>Aus dem Text gelesen: Rapport, Name (im Contest der Austausch), QTH und Locator.</summary>
        public void FillHeard(Heard? rst, Heard? name, Heard? qth = null, Heard? grid = null)
        {
            void Put(Entry e, Heard? h) { if (h is { } x) e.Fill(FieldSource.Heard, x.Value, x.Count); }
            Put(_rcvd, rst); Put(_opName, name);
            if (_contest) return;
            Put(_opQth, qth); Put(_opGrid, grid);
        }

        /// <summary>
        /// Vorschlag für den eigenen Rapport aus den Messwerten. Er steht nur als Knopf im Feld; eingetragen wird er erst mit einem Klick.
        /// Kleine Schwankungen um eine S-Stufe ändern einen gezeigten Vorschlag nicht mehr.
        /// </summary>
        public void Suggest((string Rst, int S)? s)
        {
            if (s is not { } x || _contest || _suggestDone || CurrentCall.Length == 0) return;
            if (_suggested is { Length: 3 } old && old[0] == x.Rst[0] && Math.Abs(old[1] - x.Rst[1]) < 2) return;
            _suggested = x.Rst;
            _sent.Tag.Text = "S" + x.S.ToString(CultureInfo.InvariantCulture);
            _sent.Tag.Foreground = Muted;
            ToolTip.SetTip(_sent.Tag, Lang.T("Forza del segnale dallo S-meter", "Signal strength from the S-meter", "Signalstärke vom S-Meter", "Force du signal d’après le S-mètre"));
            ShowSuggestion();
        }

        /// <summary>Der Rapport ist gegeben: keinen neuen mehr vorschlagen.</summary>
        public void EndSuggestion() { _suggestDone = true; ShowSuggestion(); }

        private void AcceptSuggestion()
        {
            if (_suggested == null) return;
            _usualRst ??= RstSent.Text;
            _suggestDone = true;
            string s = _sent.Tag.Text ?? "";
            _sent.Reset(_suggested);
            _sent.Tag.Text = s; _sent.Tag.Foreground = Muted;
            ShowSuggestion();
        }

        private void ShowSuggestion()
        {
            if (_suggest == null) return;
            // wer den Rapport selbst geschrieben hat, bekommt keinen Vorschlag mehr
            _suggest.IsVisible = !_contest && !_suggestDone && !_sent.Manual && _suggested != null && CurrentCall.Length > 0 && _suggested != RstSent.Text;
            _suggest.Content = AssistLook.Plain(_suggested + "?");
            ToolTip.SetTip(_suggest, Lang.T($"Proposta da S-meter e rapporto segnale/rumore. Clic: dai {_suggested}", $"Suggested from S-meter and signal-to-noise. Click: give {_suggested}", $"Vorschlag aus S-Meter und Rauschabstand. Klick: {_suggested} geben", $"Proposition d’après le S-mètre et le rapport signal/bruit. Clic : donner {_suggested}"));
        }

        /// <summary>Erinnerung ans Loggen: true = 73 gehört, false = 73 selbst gegeben, null = ausblenden.</summary>
        public void Remind(bool? heard)
        {
            _remind.IsVisible = heard != null;
            _remindText.Text = heard == false ? Lang.T("73 dato, non ancora nel log", "73 sent, not logged yet", "73 gegeben, noch nicht im Log", "73 envoyé, pas encore au carnet")
                : Lang.T("73 sentito, non ancora nel log", "73 heard, not logged yet", "73 gehört, noch nicht im Log", "73 reçu, pas encore au carnet");
        }

        /// <summary>Letzte QSOs (im Popup hinter dem Textlink): Uhrzeit, Rufzeichen, Band; ein Punkt zeigt das Ergebnis
        /// der Uploads (grün alles gut, orange etwas fehlgeschlagen; Einzelheiten als Hinweis beim Überfahren).</summary>
        public void SetRecent(IEnumerable<(DateTime utc, string call, string band, string status, bool ok)> rows)
        {
            _recentRows.Children.Clear();
            _recentRows.RowDefinitions.Clear();
            var list = rows.Take(RecentMax).ToList();
            for (int r = 0; r < list.Count; r++) _recentRows.RowDefinitions.Add(new RowDefinition(new GridLength(22)));
            _recentLink.Content = AssistLook.Plain(list.Count == 0 ? Lang.T("Ultimi QSO ›", "Recent QSOs ›", "Letzte QSOs ›", "Derniers QSO ›")
                : Lang.T($"Ultimi QSO ({list.Count}) · {list[0].call} ›", $"Recent QSOs ({list.Count}) · {list[0].call} ›", $"Letzte QSOs ({list.Count}) · zuletzt {list[0].call} ›", $"Derniers QSO ({list.Count}) · {list[0].call} ›"));
            for (int i = 0; i < list.Count; i++)
            {
                var (utc, call, band, status, ok) = list[i];
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("32,*,Auto,Auto"), VerticalAlignment = VerticalAlignment.Center };
                var t = new TextBlock { Text = utc == DateTime.MinValue ? "" : utc.ToString("HH:mm", CultureInfo.InvariantCulture), FontFamily = AssistLook.Mono, FontSize = 11, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
                var c = new TextBlock { Text = call, FontFamily = AssistLook.Mono, FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
                var b = new TextBlock { Text = band.Replace(" ", ""), FontFamily = AssistLook.Mono, FontSize = 11, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(c, 1); Grid.SetColumn(b, 2);
                g.Children.AddRange(new Control[] { t, c, b });
                if (status.Length > 0)
                {
                    var dot = new TextBlock { Text = "●", FontSize = 8, Foreground = ok ? AssistLook.Good : NewFg, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
                    ToolTip.SetTip(dot, status);
                    Grid.SetColumn(dot, 3);
                    g.Children.Add(dot);
                }
                var cell = new Border { Child = g, BorderBrush = AssistLook.Line, BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.Transparent, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
                cell.PointerPressed += (_, _) => { _recentLink.Flyout?.Hide(); CallPicked?.Invoke(call); };
                ToolTip.SetTip(cell, Lang.T("Clic: usa il nominativo", "Click: use this callsign", "Klick: Rufzeichen übernehmen", "Clic : reprendre l’indicatif"));
                Grid.SetRow(cell, i);
                _recentRows.Children.Add(cell);
            }
            _recentEmpty.IsVisible = list.Count == 0;
        }
    }
}
