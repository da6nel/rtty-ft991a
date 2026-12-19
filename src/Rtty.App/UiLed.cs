// Tasten im Frontplatten-Stil mit LED-Strich, übernommen aus CWKey FT-991A Edition 0.9.9 (Ui.cs)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Styling;

namespace Rtty.App
{
    public static partial class Ui
    {
        public static readonly Color FieldLineHover = Color.FromRgb(0x3E, 0x47, 0x57);
        /// <summary>LED-Strich auf Tasten: an (Bernstein) und aus (dunkel).</summary>
        public static readonly Color LedOn = Color.FromRgb(0xFF, 0xA0, 0x40);
        public static readonly Color LedOff = Color.FromRgb(0x3A, 0x3F, 0x48);
        /// <summary>Taste im Frontplatten-Stil (Entwurf .btn): Verlauf #262D39 → #1B212A, Rand #353D4A.</summary>
        public static readonly IBrush BtnFace = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromRgb(0x33, 0x3C, 0x4B), 0), new GradientStop(Color.FromRgb(0x23, 0x29, 0x34), 0.5), new GradientStop(Color.FromRgb(0x17, 0x1C, 0x24), 1) },
        };
        /// <summary>Gedrückte Taste: Verlauf umgekehrt (oben dunkel), wirkt eingedrückt.</summary>
        public static readonly IBrush BtnFacePressed = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromRgb(0x13, 0x17, 0x1E), 0), new GradientStop(Color.FromRgb(0x22, 0x28, 0x32), 1) },
        };
        public static readonly IBrush BtnFaceHover = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.FromRgb(0x3B, 0x45, 0x55), 0), new GradientStop(Color.FromRgb(0x29, 0x30, 0x3C), 0.5), new GradientStop(Color.FromRgb(0x1B, 0x21, 0x2A), 1) },
        };
        public static readonly Color BtnEdge = Color.FromRgb(0x35, 0x3D, 0x4A);
        /// <summary>Gravierte Gruppentitel auf dem Rahmen.</summary>
        public static readonly Color Engrave = Color.FromRgb(0x9A, 0xA3, 0xB2);
        /// <summary>Log QSO und Stop im Frontplatten-Stil: Schrift, Rand und LED grün bzw. rot.</summary>
        public static readonly Color LogText = Color.FromRgb(0x7E, 0xE7, 0x87), LogEdge = Color.FromRgb(0x2E, 0x6B, 0x3D), LogLed = Color.FromRgb(0x3F, 0xCF, 0x6B);
        public static readonly Color StopText = Color.FromRgb(0xFF, 0x8A, 0x80), StopEdge = Color.FromRgb(0x7A, 0x33, 0x30), StopLed = Color.FromRgb(0xFF, 0x5A, 0x4F);

        /// <summary>
        /// Tasten mit LED-Strich (Klasse „led“): oben ein kurzer Strich, der leuchtet, wenn die Funktion an ist.
        /// ToggleButton: an = gedrückt (:checked). Button: an = Klasse „on“ (siehe <see cref="SetLed"/>).
        /// Die Fläche bleibt dunkel, nur der Strich und die Schrift zeigen den Zustand.
        /// </summary>
        public static void AddStyles(Styles st)
        {
            st.Add(new Style(x => x.OfType<Button>().Class("led")) { Setters = { new Setter(TemplatedControl.TemplateProperty, LedTemplate<Button>()) } });
            st.Add(new Style(x => x.OfType<ToggleButton>().Class("led")) { Setters = { new Setter(TemplatedControl.TemplateProperty, LedTemplate<ToggleButton>()) } });
            static Selector Presenter(Selector x) => x.Template().OfType<ContentPresenter>().Name("PART_ContentPresenter");
            static Selector Led(Selector x) => x.Template().OfType<Avalonia.Controls.Border>().Name("PART_Led");
            // Tasten mit LED wie im Entwurf (.btn): DA6NEL Mono fett, Verlauf, Rand #353D4A
            foreach (var sel in new Func<Selector?, Selector>[] { x => x.OfType<Button>().Class("led"), x => x.OfType<ToggleButton>().Class("led") })
            {
                st.Add(new Style(x => sel(x))
                {
                    Setters =
                    {
                        new Setter(TemplatedControl.FontFamilyProperty, Mono), new Setter(TemplatedControl.FontWeightProperty, FontWeight.Bold),
                        new Setter(TemplatedControl.BackgroundProperty, BtnFace), new Setter(TemplatedControl.BorderBrushProperty, B(BtnEdge)),
                    },
                });
                st.Add(new Style(x => Presenter(sel(x).Class(":pointerover"))) { Setters = { new Setter(ContentPresenter.BackgroundProperty, BtnFaceHover), new Setter(ContentPresenter.BorderBrushProperty, B(FieldLineHover)) } });
                // gedrückt: eingedrückt (Verlauf umgekehrt, Inhalt 1 px tiefer)
                st.Add(new Style(x => Presenter(sel(x).Class(":pressed"))) { Setters = { new Setter(ContentPresenter.BackgroundProperty, BtnFacePressed), new Setter(Visual.RenderTransformProperty, new TranslateTransform(0, 1)) } });
                // gesperrt (z. B. beim Senden): gleiche Fläche und Schrift, nur abgedunkelt
                st.Add(new Style(x => Presenter(sel(x).Class(":disabled"))) { Setters = { new Setter(ContentPresenter.BackgroundProperty, BtnFace), new Setter(ContentPresenter.BorderBrushProperty, B(BtnEdge)) } });
                st.Add(new Style(x => sel(x).Class(":disabled")) { Setters = { new Setter(Visual.OpacityProperty, 0.6) } });
            }
            // gedrückter Umschalter mit LED: dunkle Fläche statt Bernstein-Füllung
            st.Add(new Style(x => Presenter(x.OfType<ToggleButton>().Class("led").Class(":checked")))
            {
                Setters = { new Setter(ContentPresenter.BackgroundProperty, BtnFace), new Setter(ContentPresenter.BorderBrushProperty, B(BtnEdge)), new Setter(ContentPresenter.ForegroundProperty, B(Colors.White)) },
            });
            st.Add(new Style(x => Presenter(x.OfType<ToggleButton>().Class("led").Class(":checked").Class(":pointerover")))
            {
                Setters = { new Setter(ContentPresenter.BackgroundProperty, BtnFaceHover), new Setter(ContentPresenter.BorderBrushProperty, B(FieldLineHover)), new Setter(ContentPresenter.ForegroundProperty, B(Colors.White)) },
            });
            // LED aus: als Stil, nicht als lokaler Wert, sonst kommt der Stil für „an“ nicht durch
            st.Add(new Style(x => Led(x.OfType<Button>().Class("led"))) { Setters = { new Setter(Avalonia.Controls.Border.BackgroundProperty, B(LedOff)) } });
            st.Add(new Style(x => Led(x.OfType<ToggleButton>().Class("led"))) { Setters = { new Setter(Avalonia.Controls.Border.BackgroundProperty, B(LedOff)) } });
            var glow = new BoxShadows(new BoxShadow { Blur = 6, Color = LedOn }, new[] { new BoxShadow { Blur = 2, Color = LedOn } });
            foreach (var on in new Func<Selector?, Selector>[] { x => x.OfType<ToggleButton>().Class("led").Class(":checked"), x => x.OfType<Button>().Class("led").Class("on") })
                st.Add(new Style(x => Led(on(x))) { Setters = { new Setter(Avalonia.Controls.Border.BackgroundProperty, B(LedOn)), new Setter(Avalonia.Controls.Border.BoxShadowProperty, glow) } });
            // Log QSO (grün) und Stop (rot): Rand leicht getönt, LED in eigener Farbe (Entwurf 37, Variante B)
            foreach (var (cls, edge, led) in new[] { ("green", LogEdge, LogLed), ("red", StopEdge, StopLed) })
            {
                st.Add(new Style(x => x.OfType<Button>().Class("led").Class(cls)) { Setters = { new Setter(TemplatedControl.BorderBrushProperty, B(edge)) } });
                var g = new BoxShadows(new BoxShadow { Blur = 6, Color = led }, new[] { new BoxShadow { Blur = 2, Color = led } });
                st.Add(new Style(x => Led(x.OfType<Button>().Class("led").Class(cls).Class("on"))) { Setters = { new Setter(Avalonia.Controls.Border.BackgroundProperty, B(led)), new Setter(Avalonia.Controls.Border.BoxShadowProperty, g) } });
            }
        }

        private static FuncControlTemplate<T> LedTemplate<T>() where T : ContentControl => new((_, ns) =>
        {
            var cp = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [~ContentPresenter.BackgroundProperty] = new TemplateBinding(TemplatedControl.BackgroundProperty),
                [~ContentPresenter.BorderBrushProperty] = new TemplateBinding(TemplatedControl.BorderBrushProperty),
                [~ContentPresenter.BorderThicknessProperty] = new TemplateBinding(TemplatedControl.BorderThicknessProperty),
                [~ContentPresenter.CornerRadiusProperty] = new TemplateBinding(TemplatedControl.CornerRadiusProperty),
                [~ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
                [~ContentPresenter.ContentTemplateProperty] = new TemplateBinding(ContentControl.ContentTemplateProperty),
                [~ContentPresenter.PaddingProperty] = new TemplateBinding(TemplatedControl.PaddingProperty),
                [~ContentPresenter.HorizontalContentAlignmentProperty] = new TemplateBinding(ContentControl.HorizontalContentAlignmentProperty),
                [~ContentPresenter.VerticalContentAlignmentProperty] = new TemplateBinding(ContentControl.VerticalContentAlignmentProperty),
            }.RegisterInNameScope(ns);
            var led = new Avalonia.Controls.Border
            {
                Name = "PART_Led", Width = 22, Height = 3, CornerRadius = new CornerRadius(2),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0), IsHitTestVisible = false,
            }.RegisterInNameScope(ns);
            // 3D: Schlagschatten 3 px tiefer, heller Glanzstrich oben innen, dunkle Kante unten innen
            var shadow = new Avalonia.Controls.Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x90, 0, 0, 0)), Margin = new Thickness(1, 2, 1, -2), IsHitTestVisible = false,
                [~Avalonia.Controls.Border.CornerRadiusProperty] = new TemplateBinding(TemplatedControl.CornerRadiusProperty),
            };
            var gloss = new Avalonia.Controls.Border
            {
                // Glanz und Kante enden vor der Rundung (Radius 6 px), damit oben und unten die Ecken gleich rund wirken
                Height = 1, Margin = new Thickness(7, 1, 7, 0), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, IsHitTestVisible = false,
                Background = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)),
            };
            var lower = new Avalonia.Controls.Border
            {
                Height = 1, Margin = new Thickness(7, 0, 7, 1), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom, IsHitTestVisible = false,
                Background = new SolidColorBrush(Color.FromArgb(0x50, 0, 0, 0)),
            };
            return new Panel { Children = { shadow, cp, gloss, lower, led } };
        });

        /// <summary>LED einer normalen Taste (Klasse „led“) an- oder ausschalten.</summary>
        public static void SetLed(Button b, bool on) => b.Classes.Set("on", on);
    }
}
