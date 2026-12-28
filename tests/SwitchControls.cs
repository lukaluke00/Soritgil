using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void SwitchControls(string temp)
    {
        var key = new Shortcut(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.F10);
        var config = p.WithAlias(a.Id, "Desk").WithAlias(x.Id, "Chat")
            with { Language = UiLanguage.English, UndoShortcut = key, Duration = NoticeLength.Long };
        var keys = config.Bindings();
        Check(keys[key].Undo && !keys[config.Cycle].Undo, "undo and cycling have distinct hotkey actions");
        Check(config.ChangeShortcut(-2, new(ModifierKeys.Alt, Key.D0)).UndoShortcut == key, "common modifiers leave undo alone");
        Error(() => (config with { UndoShortcut = config.Cycle }).Bindings(), "reject duplicate cycle and undo shortcuts");
        Error(() => config.WithProfile(-1, new("Duplicate", a, b, key)).Bindings(), "reject duplicate undo and profile shortcuts");
        Error(() => (config with { Duration = (NoticeLength)88 }).Bindings(), "reject invalid notification duration");
        var numbered = new Preferences { UndoShortcut = new(p.Common, Key.D1) }.WithDevices([a]);
        Check(numbered.Slots[0].Hotkey.Key == Key.D2, "new favorites skip the undo shortcut");
        Check(new Preferences().NotificationMs == 2500 && config.NotificationMs == 5000 &&
            (config with { Duration = NoticeLength.Short }).NotificationMs == 1100, "all three alert durations are distinct");

        var path = Path.ChangeExtension(temp, "shortcuts.json");
        var store = new SettingsStore(path);
        store.Save(config);
        var saved = File.ReadAllText(path);
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        var sim = new Simulated(state);
        using var controller = new Controller(sim, store, login);
        controller.Start();
        Button TrayUndo()
        {
            controller.ShowMenu(new System.Drawing.Point(320, 360), config, sim.State);
            return controller.Menu!.Body.Children.OfType<Button>().Single(btn => AutomationProperties.GetName(btn) == Lang.T("Undo"));
        }
        var undo = TrayUndo();
        Check(!undo.IsEnabled && (string)undo.ToolTip == Lang.T("UndoEmpty"), "undo starts disabled with a reason");
        controller.Menu!.Close();
        controller.Switch(null, config);
        Check(sim.State.Console == b.Id && ToastLabels(controller.Toast!).Contains("Chat"), "cycle notification includes actual calls");
        Click(TrayUndo());
        Check(sim.State.Route == state.Route && controller.Menu == null, "tray undo restores the exact route");
        controller.ApplyProfile(new("Together", b, b), config);
        Check(controller.Toast!.Body.Children.Count == 1 && ToastLabels(controller.Toast!).Last().Contains("Together"),
            "shared playback and calls fit one notification row");
        SendMessage(controller.HotkeyWindow, 0x312, (IntPtr)502, IntPtr.Zero);
        Check(sim.State.Route == state.Route && ToastLabels(controller.Toast!).Contains("Desk"), "undo hotkey restores both outputs");
        controller.Switch(b.Id, config);
        undo = TrayUndo();
        sim.State = sim.State with { Calls = c.Id };
        sim.Calls.Clear();
        Click(undo);
        Check(sim.Calls.Count == 0 && ToastLabels(controller.Toast!).Contains(Lang.T("UndoChanged")),
            "stale tray actions cannot overwrite external changes");
        controller.Switch(a.Id, config);
        var main = OpenSettings(controller);
        Check(main.Restore.IsEnabled && main.Duration.SelectedIndex == (int)NoticeLength.Long &&
            main.Draft.UndoShortcut == key, "restore and duration settings reload correctly");
        Click(main.Restore);
        Check(!main.Restore.IsEnabled && sim.State.Console == b.Id && sim.State.Calls == c.Id, "settings undo is single-use");
        Check(File.ReadAllText(path) == saved, "routing and undo never write switch history to disk");
        main.Alerts.SelectedIndex = (int)Notice.Off;
        Check(!main.Duration.IsEnabled && !main.Preview.IsEnabled, "turning notifications off disables duration and preview");
        main.Alerts.SelectedIndex = (int)Notice.BottomRight;
        main.Duration.SelectedIndex = (int)NoticeLength.Short;
        WithEditor<ShortcutDialog>(main, main.UndoKey, dialog =>
        {
            dialog.Capture(config.Cycle);
            Check(!dialog.Accept.IsEnabled, "undo editor detects conflicting shortcuts");
            dialog.Assign.IsChecked = false;
            dialog.Assign.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Click(dialog.Accept);
        });
        Check(main.Draft.UndoShortcut == null && store.Load()!.UndoShortcut == key, "removing undo shortcut edits only the draft");
        WithEditor<ShortcutDialog>(main, main.UndoKey, dialog =>
        {
            dialog.Capture(key);
            Check(dialog.Assign.IsChecked == true && dialog.Result.UndoShortcut == key, "keyboard capture enables undo assignment");
            dialog.Close();
        });
        Click(main.Save);
        Check(controller.Main == null && store.Load() is { UndoShortcut: null, Duration: NoticeLength.Short }, "save keeps duration and removes undo binding");
        sim.Calls.Clear();
        SendMessage(controller.HotkeyWindow, 0x312, (IntPtr)502, IntPtr.Zero);
        Check(sim.Calls.Count == 0, "removed undo shortcut no longer handles messages");
        var quiet = config with { Notification = Notice.Off };
        controller.Switch("unplugged", quiet);
        controller.ShowHover(new System.Drawing.Point(320, 360));
        bool HoverHasError() => controller.Hover!.Body.Children.OfType<TextBlock>()
            .Any(t => t.Text.Contains(Lang.T("NotConnected")));
        Check(controller.Toast == null && HoverHasError(), "silent mode reports failures in the tray card without opening a popup");
        controller.Switch(a.Id, quiet);
        Check(!HoverHasError() && controller.Toast == null, "successful switch clears the previous error without a notification");
        var history = new RouteHistory();
        history.Record(state, state with { Console = b.Id, Media = b.Id });
        var failedRead = new MainWindow(sim, quiet, Snapshot.Empty, history: history);
        Check(!failedRead.Restore.IsEnabled && history.UnavailableReason(state with { Console = b.Id, Media = b.Id }) == null,
            "failed initial settings read does not erase a valid return route");
        failedRead.Close();
    }
}
