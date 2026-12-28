using Microsoft.Win32;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace Soritgil;

internal static class Theme
{
    public static bool IsDark { get; private set; }
    public static ImageSource Mark { get; private set; } = null!;
    public static void Init()
    {
        Mark = (ImageSource)Application.LoadComponent(new Uri("/Soritgil;component/SoritgilMark.xaml", UriKind.Relative));
        Mark.Freeze();
        Application.Current.Resources["SoritgilMark"] = Mark;
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Soritgil;component/Look.xaml")
        });
    }
    public static void Apply(Preferences p)
    {
        var app = Application.Current;
        bool high = SystemParameters.HighContrast;
        var isLight = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
        IsDark = high ? SystemColors.WindowColor.R < 128 : p.Mode == UiMode.Dark || p.Mode == UiMode.System && isLight is 0;
#pragma warning disable WPF0001
        var theme = p.Mode switch { UiMode.Light => ThemeMode.Light, UiMode.Dark => ThemeMode.Dark, _ => ThemeMode.System };
        if (app.ThemeMode != theme) app.ThemeMode = theme;
#pragma warning restore WPF0001
        static Color Hex(string str) => (Color)ColorConverter.ConvertFromString(str);
        void Put(string key, Color color)
        {
            var brush = new SolidColorBrush(color); brush.Freeze(); app.Resources[key] = brush;
        }
        void Set(string key, string light, string dark, Color contrast) => Put(key, high ? contrast : Hex(IsDark ? dark : light));
        Set("Surface", "#F3F3F3", "#202020", SystemColors.WindowColor);
        Set("Tile", "#FBFBFB", "#2B2B2B", SystemColors.WindowColor);
        Set("Ink", "#1B1B1B", "#F6F6F6", SystemColors.WindowTextColor);
        Set("Sub", "#5B5B5B", "#C5C5C5", SystemColors.WindowTextColor);
        Set("Line", "#E3E3E3", "#393939", SystemColors.WindowTextColor);
        Set("Fill", "#FFFFFF", "#383838", SystemColors.WindowColor);
        Set("Rim", "#D9D9D9", "#494949", SystemColors.WindowTextColor);
        Set("Hover", "#0D000000", "#16FFFFFF", Colors.Transparent);
        Set("Danger", "#A51E1E", "#FFB4AC", SystemColors.WindowTextColor);
        Set("OnTone", "#FFFFFF", "#151515", SystemColors.HighlightTextColor);
        switch (p.Accent)
        {
            case Tint.Blue: Set("Tone", "#0067C0", "#60CDFF", SystemColors.HighlightColor); break;
            case Tint.Mint: Set("Tone", "#006C60", "#64E0C3", SystemColors.HighlightColor); break;
            case Tint.Violet: Set("Tone", "#6744AC", "#C9B3FF", SystemColors.HighlightColor); break;
            default:
                var color = SystemColors.AccentColor;
                color.A = 255;
                for (int i = 0; i < 12; i++)
                {
                    var l = .2126 * color.R + .7152 * color.G + .0722 * color.B;
                    if (IsDark ? l >= 174 : l <= 100) break;
                    byte Mix(byte b) => (byte)(b * .82 + (IsDark ? 45.9 : 0));
                    color = Color.FromRgb(Mix(color.R), Mix(color.G), Mix(color.B));
                }
                Put("Tone", high ? SystemColors.HighlightColor : color); break;
        }
        foreach (Window w in app.Windows) ApplyTitle(w);
    }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int size);
    static void ApplyTitle(Window w)
    {
        var handle = new WindowInteropHelper(w).Handle;
        int dark = IsDark ? 1 : 0;
        if (handle != IntPtr.Zero) DwmSetWindowAttribute(handle, 20, ref dark, 4);
    }
    public static void Setup(Window w)
    {
        w.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Malgun Gothic");
        w.FontSize = 13;
        w.UseLayoutRounding = true;
        w.SetResourceReference(Control.ForegroundProperty, "Ink");
        w.SetResourceReference(Control.BackgroundProperty, "Surface");
        w.SourceInitialized += (_, _) => ApplyTitle(w);
    }
    public static TextBlock Text(string value, string color = "Ink", double size = 13, bool bold = false)
    {
        var t = new TextBlock
        {
            Text = value,
            FontSize = size,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        return t;
    }
    public static TextBlock Icon(string code, string color = "Ink", double size = 19)
    {
        var t = Text(code, color, size);
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        return t;
    }
    public static string Glyph(Output d) => d.IsHeadset ? "\uE7F6" : d.Name.Contains("스피커") || d.Name.Contains("Speaker") ? "\uE767" :
        d.Name.Contains("Voicemeeter") ? "\uE9D9" : "\uE7F4";
    public static Button Button(string text, Action click, string? style = null)
    {
        var b = new Button { Content = text };
        if (style != null) b.SetResourceReference(FrameworkElement.StyleProperty, style);
        b.Click += (_, _) => click();
        return b;
    }
    public static void Right(DockPanel panel, UIElement child)
    {
        DockPanel.SetDock(child, Dock.Right); panel.Children.Add(child);
    }
}
