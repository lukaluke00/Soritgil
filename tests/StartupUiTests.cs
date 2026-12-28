using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void StartupUiTests()
    {
        var devices = Enumerable.Range(1, 9).Select(i => new Output($"s{i}", $"Speaker {i}")).ToArray();
        var outputs = new Snapshot(devices, "s1", "s1", "s2");
        var prefs = new Preferences().WithDevices(devices);
        foreach (var language in new[] { UiLanguage.Korean, UiLanguage.English })
        foreach (var compact in new[] { false, true })
        {
            var sim = new Simulated(outputs);
            var main = new MainWindow(sim, prefs with { Language = language, Compact = compact }, outputs)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                ShowActivated = false, ShowInTaskbar = false, Left = -9000, Top = -9000,
                Width = 545, Height = 460
            };
            int writes = 0;
            main.OnSave = _ => writes++;
            main.OnDisableLoginOnly = () => { writes++; return default; };
            main.Show();
            Visual.Pump();
            bool InView(FrameworkElement item)
            {
                var scroll = main.SettingsScroll;
                var pos = item.TranslatePoint(new Point(), scroll);
                return item.IsVisible && item.ActualHeight > 0 && pos.Y >= -1 && pos.X >= -1 &&
                    pos.Y + item.ActualHeight <= scroll.ViewportHeight + 1 && pos.X + item.ActualWidth <= scroll.ViewportWidth + 1;
            }
            Check(main.Draft.Slots.Count == 9 && InView(main.LoginJump) && !InView(main.Login) &&
                main.LoginSummary.Text == Lang.T("LoginStatus", Lang.T("Off")) &&
                AutomationProperties.GetName(main.LoginJump) == main.LoginSummary.Text,
                $"startup status fits the first 545 x 460 view with nine outputs ({language}, compact={compact})");
            Check(main.LoginJump.IsTabStop && main.LoginJump.TabIndex == 0 && main.LoginJump.Focusable &&
                AutomationProperties.GetHelpText(main.LoginJump) == Lang.T("LoginJump"),
                "startup shortcut is first in the tab order with a localized action");
            main.LoginJump.Focus();
            main.LoginJump.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(main.LoginJump)!, Environment.TickCount, Key.Enter)
            { RoutedEvent = Keyboard.KeyDownEvent });
            Visual.Pump();
            Check(InView(main.Login) && FocusManager.GetFocusedElement(main) == main.Login &&
                main.Login.IsChecked == false, "Enter scrolls to the startup switch and focuses it without toggling");
            main.Login.IsChecked = true;
            var pending = Lang.T("LoginPending", Lang.T("Off"), Lang.T("On"));
            Check(main.LoginSummary.Text == Lang.T("LoginStatus", pending) && main.LoginHint.Text == pending && main.LoginHint.IsVisible &&
                AutomationProperties.GetHelpText(main.Login) == main.LoginSummary.Text && writes == 0,
                "startup summary distinguishes the registered state from the unsaved switch");
            main.SetEditingEnabled(false);
            main.LayoutChoice.SelectedIndex = compact ? 0 : 1;
            Check(!main.Login.IsEnabled && !main.Save.IsEnabled && !main.Tray.IsEnabled && !main.LoginJump.IsEnabled &&
                main.StartupMessages.IsEnabled && main.Cancel.IsEnabled, "recovery lock survives settings refresh");
            main.SetEditingEnabled(true);
            Click(main.Cancel);
            Check(writes == 0 && sim.Calls.Count == 0, "canceling a startup draft does not save or switch devices");
        }

        foreach (var status in Enum.GetValues<LoginStatus>())
        {
            var main = new MainWindow(new Simulated(state), p, state, loginState: new LoginState(status));
            Check((main.DisableLoginOnly.Visibility == Visibility.Visible) == (status == LoginStatus.On),
                "immediate opt-out is offered only for this executable's registration");
            if (status == LoginStatus.On)
            {
                main.OnDisableLoginOnly = () => throw new IOException("Private system details");
                Click(main.DisableLoginOnly);
                Check(main.Login.IsChecked == true && main.Message.Text == Lang.T("LoginWrite"),
                    "a failed immediate opt-out keeps the current switch and hides system details");
                main.OnDisableLoginOnly = () => new LoginState(LoginStatus.Off);
                Click(main.DisableLoginOnly);
                Check(main.DisableLoginOnly.Visibility == Visibility.Collapsed && main.Login.IsChecked == false &&
                    main.LoginSummary.Text == Lang.T("LoginStatus", Lang.T("Off")) && main.Message.Text == Lang.T("LoginDisabled"),
                    "immediate opt-out updates the registered baseline and removes the action");
            }
            main.Close();
        }
        foreach (var language in new[] { UiLanguage.Korean, UiLanguage.English })
        {
            var levels = new FakeLevels(.35f);
            var history = new RouteHistory(levels);
            var after = state with { Console = b.Id, Media = b.Id };
            history.Record(state, after);
            var main = new MainWindow(new Simulated(after), p with { Language = language }, after, history: history);
            bool Explained(string key) => !main.Restore.IsEnabled && main.UndoReason.Visibility == Visibility.Visible &&
                main.UndoReason.Text == Lang.T(key) && main.UndoReason.TextWrapping == TextWrapping.Wrap &&
                main.UndoReason.Focusable && KeyboardNavigation.GetIsTabStop(main.UndoReason) &&
                AutomationProperties.GetName(main.UndoReason).Contains(Lang.T(key)) &&
                AutomationProperties.GetHelpText(main.UndoKey) == Lang.T(key);
            main.UpdateState(after with { Devices = [b, c, x] });
            Check(Explained("UndoUnavailable"), "disconnected undo has a visible, keyboard-accessible explanation");
            main.UpdateState(after);
            Check(main.Restore.IsEnabled && main.UndoReason.Visibility == Visibility.Collapsed &&
                main.UndoPreview.Text.Length > 0, "reconnection restores the preview and removes the warning");
            history.Record(after, after, new VolumeChange(b.Id, new(.60f, false), new(.35f, false)));
            levels.ReadFails = true;
            main.UpdateState(after);
            Check(Explained("VolumeReadFailed"), "volume read failure is visible in the settings undo row");
            levels.ReadFails = false;
            levels.Current = new(.30f, false);
            main.UpdateState(after);
            Check(Explained("VolumeChanged") && levels.Writes.Count == 0,
                "a manual adjustment has a distinct accessible undo reason without volume writes");
            main.Close();
        }
    }
}
