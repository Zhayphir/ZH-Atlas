global using System.IO;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Input;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using ZHAtlas.Core;
global using ZHAtlas.Editor;
global using ZHAtlas.Storage;
global using ZHAtlas.Export;
global using ZHAtlas.Generation;
global using ZHAtlas.Rendering;
global using static ZHAtlas.App.Ui;
global using Microsoft.Win32;
global using System.Text.Json;

namespace ZHAtlas.App;

internal static partial class Ui
{
    public static string Root => AppContext.BaseDirectory;
    public static string Library => Path.Combine(Root, "assets", "stamps");
    public static string Data => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZH Entertainment", "ZH Atlas");
    public static bool En;
    public static string L(string fr, string en) => En ? en : fr;
    public static TextBlock Txt(string s, double size = 13, string color = Ink, bool bold = false) => new()
    {
        Text = s,
        FontSize = size,
        Foreground = Brush(color),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        Margin = new(4, 4, 4, 4),
        VerticalAlignment = VerticalAlignment.Center
    };
    public static TextBlock Head(string s)
    {
        var t = Txt(s.ToUpperInvariant(), 11, Accent, true); t.Margin = new(4, 15, 0, 6); return t;
    }
    public static TextBox Field(string value = "", int max = 256) => new() { Text = value, MaxLength = max };
    public static Button Btn(object caption, Action click, bool primary = false, string? tip = null)
    {
        Button b = new() { Content = caption, ToolTip = tip };
        if (!string.IsNullOrEmpty(tip) && caption is not string { Length: > 0 })
            System.Windows.Automation.AutomationProperties.SetName(b, tip);
        if (primary) { b.Foreground = Brushes.White; b.Background = Brush(ActionFill); b.BorderBrush = Brush(Trim); b.FontWeight = FontWeights.SemiBold; }
        b.Click += (_, _) => Safe(click); return b;
    }
    public static void Error(Exception e) => MessageBox.Show(e.Message, "ZH Atlas", MessageBoxButton.OK, MessageBoxImage.Error);
    public static void Safe(Action action) { try { action(); } catch (Exception e) { Error(e); } }
    public static Panel Add(this Panel p, params UIElement[] nodes) { foreach (var n in nodes) p.Children.Add(n); return p; }
    public static StackPanel Col(params UIElement[] elements) => (StackPanel)new StackPanel().Add(elements);
    public static WrapPanel Row(params UIElement[] elements) => (WrapPanel)new WrapPanel().Add(elements);
    public static Border Box(UIElement child, string color = Bar, double padding = 10, double radius = 0) => new() { Child = child, Background = Brush(color), Padding = new(padding), CornerRadius = new(radius) };
    public static ScrollViewer Scroll(UIElement child) => new() { Content = child, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    public static T DockAt<T>(this T node, Dock dock) where T : UIElement { DockPanel.SetDock(node, dock); return node; }
    public static DockPanel Docked(params UIElement[] items) => (DockPanel)new DockPanel().Add(items);
    public static ComboBox Choice(IEnumerable<string> options, int index, Action<int>? change = null)
    {
        var c = new ComboBox { ItemsSource = options.ToList(), SelectedIndex = index };
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0 && change != null) Safe(() => change(c.SelectedIndex)); }; return c;
    }
    public static CheckBox Check(string label, bool value, Action<bool>? action = null)
    {
        CheckBox c = new() { Content = label, IsChecked = value }; c.Click += (_, _) => { if (action != null) Safe(() => action(c.IsChecked == true)); }; return c;
    }
    public static Slider Range(double value, double min, double max, double step = 1) => new()
    {
        Minimum = min,
        Maximum = max,
        Value = value,
        TickFrequency = step,
        IsSnapToTickEnabled = true,
        Margin = new(4, 4, 4, 8),
        IsMoveToPointEnabled = true,
        SmallChange = step,
        LargeChange = step * 5
    };
    public static StackPanel ScaleField(string label, Slider slider, Action<double>? changed = null)
    {
        System.Windows.Automation.AutomationProperties.SetName(slider, label);
        var num = Txt(slider.Value.ToString("0.##"), 12, Accent, true);
        slider.ValueChanged += (_, _) => { num.Text = slider.Value.ToString("0.##"); changed?.Invoke(slider.Value); };
        return Col(Docked(num.DockAt(Dock.Right), Txt(label, 12)), slider);
    }
    public static BitmapSource Decode(byte[] data, int width = 0)
    {
        using var stream = new MemoryStream(data, false);
        var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad;
        if (width > 0) b.DecodePixelWidth = width;
        b.StreamSource = stream; b.EndInit(); b.Freeze(); return b;
    }
    public static Image Pic(ImageSource source, double width, double height, Stretch mode = Stretch.Uniform) => new() { Source = source, Width = width, Height = height, Stretch = mode };
    // Decode once at up to 4× the largest on-screen dimensions. Each parent needs its own Image.
    static readonly Lazy<BitmapSource> Emblem = new(() => Decode(File.ReadAllBytes(Path.Combine(Root, "assets", "atlas.png")), 256));
    static readonly Lazy<BitmapSource> Wordmark = new(() => Decode(File.ReadAllBytes(Path.Combine(Root, "assets", "atlas-logo.png")), 768));

    public static Image Logo(double height, bool horizontal = false)
    {
        var image = Pic(horizontal ? Wordmark.Value : Emblem.Value, horizontal ? height * 3 : height, height);
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        // A dark cartouche keeps the original light wordmark legible on paper.
        if (horizontal && PaperMode)
        {
            var art = new DrawingGroup();
            using (var dc = art.Open())
            {
                dc.DrawRoundedRectangle(Brush("#29211E"), null, new Rect(0, 0, 192, 64), 5, 5);
                dc.DrawImage(Wordmark.Value, new Rect(9, 3, 174, 58));
            }
            art.Freeze();
            image.Source = new DrawingImage(art);
        }
        System.Windows.Automation.AutomationProperties.SetName(image, "ZH Atlas");
        return image;
    }
    public static bool Dialog(Window owner, string title, UIElement content, Action accept, string? action = null, double width = 425, Action<Button>? configureApply = null)
    {
        var w = new Window
        {
            Owner = owner,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.CanResizeWithGrip,
            MaxHeight = SystemParameters.WorkArea.Height - 30,
            Title = title,
            Background = Brush(Bar),
            Foreground = Brush(Ink),
            FontSize = 13
        };
        var yes = Btn(action ?? L("Valider", "Apply"), () => { accept(); w.DialogResult = true; }, true);
        yes.IsDefault = true;
        configureApply?.Invoke(yes);
        var cancel = Btn(L("Annuler", "Cancel"), () => w.DialogResult = false); cancel.IsCancel = true;
        var actions = Row(cancel, yes); actions.HorizontalAlignment = HorizontalAlignment.Right; actions.Margin = new(0, 15, 0, 0);
        var heading = Txt(title, 21, Accent);
        heading.FontFamily = DisplayFace;
        w.Content = Box(Docked(heading.DockAt(Dock.Top), actions.DockAt(Dock.Bottom), Scroll(content)), Bar, 18);
        return w.ShowDialog() == true;
    }
    public static string? Ask(Window owner, string title, string value, int max = 256)
    {
        var text = Field(value, max); text.Loaded += (_, _) => { text.Focus(); text.SelectAll(); };
        return Dialog(owner, title, text, () => Nonempty(text)) ? text.Text.Trim() : null;
    }
    public static string Nonempty(TextBox box) => string.IsNullOrWhiteSpace(box.Text) ? throw new InvalidDataException(L("Saisis un nom.", "Enter a name.")) : box.Text.Trim();
    public static int Number(TextBox box, int min = 64, int max = 16384) => int.TryParse(box.Text, out var x) && x >= min && x <= max ? x : throw new InvalidDataException($"{min} … {max}");
    public static string Hex(TextBox box) => System.Text.RegularExpressions.Regex.IsMatch(box.Text, "^#[0-9a-fA-F]{6}$") ? box.Text : throw new InvalidDataException("#RRGGBB");
}
