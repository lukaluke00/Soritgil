using Soritgil;
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Input;

internal static class Visual
{
    public static void Pump(int ms = 60)
    {
        var frame = new DispatcherFrame();
        var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (_, _) => { t.Stop(); frame.Continue = false; };
        t.Start(); Dispatcher.PushFrame(frame);
    }
    public static void Snapshot(Window w, string name)
    {
        if (!w.IsVisible) { w.WindowStartupLocation = WindowStartupLocation.Manual; w.ShowActivated = false; w.ShowInTaskbar = false; w.Left = -9000; w.Top = -9000; w.Show(); }
        Pump(110); w.UpdateLayout();
        var content = (FrameworkElement)VisualTreeHelper.GetChild(w, 0);
        var root = new DrawingVisual();
        int width = (int)Math.Ceiling(content.ActualWidth), height = (int)Math.Ceiling(content.ActualHeight);
        using (var dc = root.RenderOpen())
        {
            dc.DrawRectangle(w.Background, null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new VisualBrush(content) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height) }, null, new Rect(0, 0, width, height));
        }
        Save(root, width, height, name);
    }
    internal static void Save(DrawingVisual root, int width, int height, string name, int scale = 1)
    {
        var image = new RenderTargetBitmap(width * scale, height * scale, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        image.Render(root);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory("test-output");
        using var f = File.Create("test-output/" + name + ".png");
        encoder.Save(f);
    }
    // Use the same fictional devices on every machine, including ones without a connected endpoint.
    public static void Run()
    {
        foreach (var language in new[] { UiLanguage.Korean, UiLanguage.English })
        {
            bool ko = language == UiLanguage.Korean;
            string suffix = ko ? "" : "-en";
            var state = new Snapshot([
                new Output("speaker", ko ? "스피커(USB Audio)" : "Speakers (USB Audio)"),
                new Output("game", ko ? "헤드폰(무선 헤드셋 - Game)" : "Headphones (Wireless Headset - Game)"),
                new Output("chat", ko ? "헤드셋 이어폰(무선 헤드셋 - Chat)" : "Headset Earphone (Wireless Headset - Chat)")
            ], "speaker", "speaker", "chat")
            {
                Inputs = [new("desk", "USB Microphone"), new("headset", ko ? "헤드셋 마이크" : "Headset mic")],
                InputRoute = new("headset", "headset", "headset")
            };
            var p = Preferences.Suggest(state)
                .WithAlias("speaker", ko ? "데스크 스피커" : "Desk speakers")
                .WithAlias("game", ko ? "게이밍 헤드셋" : "Gaming headset")
                .WithAlias("chat", ko ? "음성 채팅" : "Voice chat")
                .WithAlias("desk", ko ? "탁상 마이크" : "Desk mic")
                with
            { Language = language, Mode = UiMode.Dark, Accent = Tint.Blue,
                UndoShortcut = new(ModifierKeys.Control | ModifierKeys.Alt, Key.Z) };
            p = p.WithProfile(-1, new(ko ? "게임" : "Gaming", state.Devices[1], state.Devices[2],
                    new(p.Common, System.Windows.Input.Key.F1), VolumeMode.Limit, 35, state.Inputs[0], LinkMicrophone: true))
                .WithProfile(-1, new(ko ? "업무" : "Work", state.Devices[0], state.Devices[2],
                    new(p.Common, System.Windows.Input.Key.F2)));
            Theme.Apply(p);
            var game = state with { Console = "game", Media = "game", InputRoute = new("desk", "desk", "desk") };
            var history = new RouteHistory();
            history.Record(game, state);
            var main = new MainWindow(new Simulated(state), p, state, history: history)
            {
                // Render a full offscreen settings example even on a short display.
                MaxHeight = 1060, Height = 1060
            };
            Snapshot(main, "main" + suffix);
            if (main.LayoutChoice.SelectedItem as string != (ko ? "표준" : "Standard"))
                throw new InvalidOperationException("The standard layout label does not match the selected language.");
            if (main.Title != (ko ? "소릿길" : "Soritgil") || main.Wave.Source != Theme.Mark || main.Icon == null)
                throw new InvalidOperationException("Soritgil window branding is incomplete.");
            var dlg = new DeviceDialog(p, state);
            Snapshot(dlg, "devices" + suffix); dlg.Close();
            var key = new ShortcutDialog(p, 0);
            Snapshot(key, "keys" + suffix); key.Close();
            var alias = new AliasDialog(p, state.Devices[0]);
            Snapshot(alias, "alias" + suffix); alias.Close();
            var profile = new ProfileDialog(p, state, 0);
            Snapshot(profile, "profile" + suffix); profile.Close();
            var capture = ProfileDialog.FromCurrent(p, state);
            capture.NameInput.Text = ko ? "통화" : "Calls";
            capture.IncludeMicrophones!.IsChecked = true;
            Snapshot(capture, "capture" + suffix); capture.Close();
            var disconnected = state with { Devices = [state.Devices[0], state.Devices[2],
                new("replacement", ko ? "새 무선 헤드셋 - Game" : "New wireless headset - Game")] };
            var manager = new DeviceManagerDialog(p, disconnected);
            manager.SavedDevice.SelectedValue = "game";
            manager.NewDevice.SelectedValue = "replacement";
            Snapshot(manager, "manager" + suffix); manager.Close();
            var hover = Flyout.Hover(p, state);
            Snapshot(hover, "hover" + suffix);
            Showcase.Draw(hover, ko, "showcase" + suffix);
            hover.Close();
            var menu = Flyout.Menu(p, state, _ => { }, () => { }, () => { }, _ => { }, () => { },
                history.UnavailableReason(state), history.Preview(p, state), cycleProfile: () => { });
            Snapshot(menu, "menu" + suffix); menu.Close();
            var osd = Flyout.RouteAlert(p, game, p.Profiles[0].Name + " · " + Lang.T("SetPercent", 35), inputs: true);
            Snapshot(osd, "alert" + suffix); osd.Close();
            main.ModeChoice.SelectedIndex = 1;
            main.LayoutChoice.SelectedIndex = 1;
            main.ColorChoice.SelectedIndex = 2;
            main.Width = 580;
            main.Height = 890;
            Snapshot(main, "compact" + suffix);
            if (main.LayoutChoice.SelectedItem as string != (ko ? "간결" : "Compact"))
                throw new InvalidOperationException("The compact layout label does not match the selected language.");
            main.Close();
        }
    }
}
