using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace ZHAtlas.App;

internal sealed class ColorSpectrum : Grid
{
    readonly Channel plane, hue;
    readonly Action<string> changed;
    SpectrumColor color;
    string hex = "";

    public ColorSpectrum(string initialHex, Action<string> onChange)
    {
        changed = onChange;
        Height = 148;
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
        plane = new Channel(this, false);
        hue = new Channel(this, true);
        SetRow(hue, 1);
        Children.Add(plane);
        Children.Add(hue);
        SetColor(initialHex);
    }

    // A text field can echo the picked hex immediately. Never round-trip that
    // echo through 8-bit RGB, which would jump the cursor on very dark colors.
    public void SetColor(string value)
    {
        if (!string.Equals(value, hex, StringComparison.OrdinalIgnoreCase))
            Update(SpectrumColor.FromHex(value, color), false);
    }

    void Update(SpectrumColor next, bool notify = true)
    {
        bool first = hex.Length == 0;
        if (!first && color == next) return;
        bool newHue = first || next.Hue != color.Hue;
        color = next;
        if (newHue)
        {
            var (r, g, b) = new SpectrumColor(next.Hue, 1, 1).ToRgb();
            plane.PureHue = new SolidColorBrush(Color.FromRgb(r, g, b));
            AutomationProperties.SetItemStatus(hue, $"{next.Hue:0}°");
            hue.InvalidateVisual();
        }
        AutomationProperties.SetItemStatus(plane, $"{next.Saturation:P0} · {next.Value:P0}");
        plane.InvalidateVisual();
        string result = next.Hex;
        if (hex == result) return;
        hex = result;
        if (notify) changed(result);
    }

    sealed class Channel : FrameworkElement
    {
        readonly ColorSpectrum picker;
        readonly bool isHue;
        public SolidColorBrush PureHue { get; set; } = Brushes.Red;
        static readonly LinearGradientBrush Rainbow = Gradient(false, Colors.Red, Colors.Yellow, Colors.Lime,
            Colors.Cyan, Colors.Blue, Colors.Magenta, Colors.Red);
        static readonly LinearGradientBrush Tint = Gradient(false, Colors.White, Color.FromArgb(0, 255, 255, 255));
        static readonly LinearGradientBrush Shade = Gradient(true, Color.FromArgb(0, 0, 0, 0), Colors.Black);
        static readonly Pen Dark = new(Brushes.Black, 4), Light = new(Brushes.White, 2);
        readonly Pen FocusRing = new(Brush(Accent), 2);

        static LinearGradientBrush Gradient(bool vertical, params Color[] colors)
        {
            var brush = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = vertical ? new(0, 1) : new(1, 0) };
            for (int i = 0; i < colors.Length; i++) brush.GradientStops.Add(new(colors[i], (double)i / (colors.Length - 1)));
            brush.Freeze();
            return brush;
        }

        public Channel(ColorSpectrum owner, bool hue)
        {
            picker = owner;
            isHue = hue;
            Name = hue ? "SpectrumHue" : "SpectrumSV";
            Cursor = hue ? Cursors.Hand : Cursors.Cross;
            Focusable = true;
            KeyboardNavigation.SetIsTabStop(this, true);
            IsKeyboardFocusedChanged += (_, _) => InvalidateVisual();
            IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : .5;
            string name = hue ? L("Teinte", "Hue") : L("Saturation et luminosité", "Saturation and brightness");
            string help = hue ? L("Flèches pour changer la teinte. Maj pour avancer par 10°.",
                "Arrow keys change hue. Hold Shift for 10° steps.")
                : L("Gauche et droite ajustent la saturation. Haut et bas ajustent la luminosité. Maj pour avancer par 10 %.",
                    "Left and right adjust saturation. Up and down adjust brightness. Hold Shift for 10% steps.");
            AutomationProperties.SetName(this, name);
            AutomationProperties.SetHelpText(this, help);
            ToolTip = name + "\n" + help;
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

        Rect Track => new(8, 7, Math.Max(1, ActualWidth - 16), Math.Max(1, ActualHeight - 14));

        protected override void OnRender(DrawingContext dc)
        {
            var track = Track;
            var current = picker.color;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            if (IsKeyboardFocused) dc.DrawRoundedRectangle(null, FocusRing, Rect.Inflate(track, 3, 3), 6, 6);
            if (isHue)
            {
                dc.DrawRoundedRectangle(Rainbow, null, track, 4, 4);
                double x = track.Left + track.Width * current.Hue / 360;
                var thumb = new Rect(x - 4, track.Top - 3, 8, track.Height + 6);
                dc.DrawRoundedRectangle(null, Dark, thumb, 3, 3);
                dc.DrawRoundedRectangle(null, Light, thumb, 3, 3);
                return;
            }
            dc.DrawRoundedRectangle(PureHue, null, track, 4, 4);
            dc.DrawRoundedRectangle(Tint, null, track, 4, 4);
            dc.DrawRoundedRectangle(Shade, null, track, 4, 4);
            var pos = new Point(track.Left + track.Width * current.Saturation, track.Bottom - track.Height * current.Value);
            dc.DrawEllipse(null, Dark, pos, 5, 5);
            dc.DrawEllipse(null, Light, pos, 5, 5);
        }

        void Pick(Point position)
        {
            var track = Track;
            double x = Math.Clamp((position.X - track.Left) / track.Width, 0, 1);
            double y = Math.Clamp((track.Bottom - position.Y) / track.Height, 0, 1);
            picker.Update(isHue ? picker.color with { Hue = x * 360 } : picker.color with { Saturation = x, Value = y });
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            Focus();
            CaptureMouse();
            Pick(e.GetPosition(this));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!IsMouseCaptured) return;
            if (e.LeftButton == MouseButtonState.Pressed) Pick(e.GetPosition(this));
            else ReleaseMouseCapture();
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!IsMouseCaptured) return;
            ReleaseMouseCapture();
            e.Handled = true;
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down)) return;
            double step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
            if (e.Key is Key.Left or Key.Down) step = -step;
            var c = picker.color;
            picker.Update(isHue ? c with { Hue = Math.Clamp(c.Hue + step, 0, 360) }
                : e.Key is Key.Left or Key.Right ? c with { Saturation = Math.Clamp(c.Saturation + step / 100, 0, 1) }
                : c with { Value = Math.Clamp(c.Value + step / 100, 0, 1) });
            e.Handled = true;
        }
    }
}
