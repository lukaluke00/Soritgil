using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Soritgil;

// Render README artwork with the production tray card, logo and fictional devices.
internal static class Showcase
{
    private static Color ColorOf(string color) => (Color)ColorConverter.ConvertFromString(color);
    private static SolidColorBrush Brush(string color) => new(ColorOf(color));

    internal static void Draw(Flyout card, bool ko, string name)
    {
        const int width = 920, height = 352;
        var root = new DrawingVisual();
        using (var dc = root.RenderOpen())
        {
            var bounds = new Rect(0, 0, width, height);
            dc.PushClip(new RectangleGeometry(bounds, 18, 18));
            var background = new LinearGradientBrush(ColorOf("#10172C"), ColorOf("#151437"), 24);
            dc.DrawRectangle(background, null, bounds);
            var glow = new RadialGradientBrush(ColorOf("#953C67EB"), ColorOf("#003C67EB"));
            dc.DrawEllipse(glow, null, new Point(660, 210), 470, 365);
            var aqua = new RadialGradientBrush(ColorOf("#6539EAD9"), ColorOf("#0039EAD9"));
            dc.DrawEllipse(aqua, null, new Point(950, 8), 350, 290);
            var stroke = new LinearGradientBrush(ColorOf("#7086FF"), ColorOf("#76FFE2"), 0);
            for (int i = 0; i < 22; i++)
            {
                var wave = new StreamGeometry();
                using (var path = wave.Open())
                {
                    path.BeginFigure(new Point(-15, 242 + i * 4), false, false);
                    path.BezierTo(new Point(200, 210 + i * 3), new Point(282, 393 - i * 4), new Point(448, 166 + i * 3), true, true);
                    path.BezierTo(new Point(588, -32 + i * 10), new Point(734, 156 + i * 6), new Point(945, -35 + i * 7), true, true);
                }
                dc.PushOpacity(.12 + i * .009);
                dc.DrawGeometry(null, new Pen(stroke, 1.1), wave);
                dc.Pop();
            }
            void Label(string text, int size, int x, int y, FontWeight weight, string color)
            {
                var face = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI, Malgun Gothic"), FontStyles.Normal, weight, FontStretches.Normal);
                var line = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brush(color), 2);
                dc.DrawText(line, new Point(x, y));
            }
            dc.DrawImage(Theme.Mark, new Rect(52, 105, 62, 62));
            Label(Lang.T("App"), ko ? 46 : 49, 130, ko ? 101 : 100, FontWeights.SemiBold, "#FFFFFF");
            Label(ko ? "단축키 하나로 출력과 마이크를 바꾸세요." : "Switch outputs and mics with one shortcut.", 19, 53, 191, FontWeights.Medium, "#EDF3FF");
            Label("Windows 11   /   x64", 14, 54, 227, FontWeights.Normal, "#B4C9FF");
            double x = width - 52 - card.ActualWidth, y = (height - card.ActualHeight) / 2;
            var target = new Rect(x, y, card.ActualWidth, card.ActualHeight);
            for (int i = 20; i > 0; i--)
            {
                var shadow = target;
                shadow.Inflate(i, i);
                shadow.Offset(0, 7);
                dc.DrawRoundedRectangle(Brush("#06040A1C"), null, shadow, 12 + i, 12 + i);
            }
            dc.DrawRectangle(new VisualBrush((FrameworkElement)card.Content), null, target);
            dc.Pop();
        }
        Visual.Save(root, width, height, name, 2);
    }
}
