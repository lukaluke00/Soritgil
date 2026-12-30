using System;
using System.IO;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void ProfileUI(string temp)
    {
        FirstRunProfiles(temp);
        var sim = new Simulated(state);
        var store = new SettingsStore(Path.ChangeExtension(temp, "profile-ui.json"));
        store.Save(p.WithAlias(b.Id, "Headphones") with { Language = UiLanguage.English, LinkCalls = true });
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        using var controller = new Controller(sim, store, login);
        controller.Start();
        MainWindow Open()
        {
            controller.Settings();
            var window = controller.Main!;
            window.Left = window.Top = -8000;
            return window;
        }
        var main = Open();
        Button ActionButton(string prefix) => main.ProfileList.Children.OfType<DockPanel>()
            .SelectMany(r => r.Children.OfType<Button>())
            .Single(btn => AutomationProperties.GetName(btn).StartsWith(prefix, StringComparison.Ordinal));
        WithEditor<ProfileDialog>(main, main.AddProfile, dialog =>
        {
            Check(!dialog.Accept.IsEnabled && dialog.CallsChoice.SelectedIndex == 0 &&
                dialog.UseShortcut.IsChecked == false, "new profile starts unnamed with keep calls and no shortcut");
            dialog.NameInput.Text = "Game";
            dialog.PlaybackChoice.SelectedValue = b.Id;
            dialog.CallsChoice.SelectedValue = c.Id;
            dialog.UseShortcut.IsChecked = true;
            dialog.KeyList.SelectedIndex = Array.IndexOf(Shortcut.Keys, Key.D1);
            Check(!dialog.Accept.IsEnabled, "profile editor catches a device shortcut collision");
            dialog.UseShortcut.IsChecked = false;
            Check(dialog.Accept.IsEnabled && dialog.Result.Profiles.Single() == new AudioProfile("Game", b, c),
                "clearing the shortcut leaves a runnable profile");
            dialog.UseShortcut.IsChecked = true;
            dialog.KeyList.Focus();
            var shortcut = new Shortcut(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.F7);
            Check(dialog.Capture(shortcut) && dialog.Accept.IsEnabled && dialog.Result.Profiles.Single().Hotkey == shortcut,
                "profile editor captures an optional shortcut");
            Click(dialog.Accept);
        });
        Check(main.Draft.Profiles.Count == 1 && store.Load()!.Profiles.Count == 0 && sim.Calls.Count == 0,
            "applying an editor does not write settings or switch sound");
        Click(main.Save);
        Check(controller.Main == null && store.Load()!.Profiles.Single().Name == "Game" && sim.Calls.Count == 0,
            "saving a profile never changes playback");
        // Hotkeys registers cycle, each saved device, then the newly added profile.
        void Trigger() => SendMessage(controller.HotkeyWindow, 0x312, (IntPtr)(502 + p.Slots.Count), IntPtr.Zero);
        Trigger();
        Check(sim.State.Console == b.Id && sim.State.Media == b.Id && sim.State.Calls == c.Id,
            "saved profile shortcut switches both playback roles and the calls output");
        sim.State = state;

        main = Open();
        WithEditor<ProfileDialog>(main, ActionButton("Edit profile"), dialog =>
        {
            Check((string)dialog.PlaybackChoice.SelectedValue == b.Id && (string)dialog.CallsChoice.SelectedValue == c.Id,
                "profile editor restores both endpoints");
            dialog.NameInput.Text = "Work";
            dialog.CallsChoice.SelectedIndex = 0;
            Click(dialog.Accept);
        });
        Check(main.Draft.Profiles.Single().Calls == null && main.Draft.Profiles.Single().Name == "Work",
            "edit accepts keep calls and a new name");
        Click(main.Cancel);
        main = Open();
        Check(main.Draft.Profiles.Single().Name == "Game" && main.Draft.Profiles.Single().Calls == c,
            "cancel settings restores saved profile targets");
        var run = ActionButton("Activate Game");
        Check(((string)run.ToolTip).Contains("Headphones"), "profile summary uses the current device alias");
        Click(run);
        Check(sim.State.Console == b.Id && sim.State.Calls == c.Id && main.Current.Text.Contains(c.Label),
            "settings activation overrides link calls and refreshes current devices");
        Click(main.Cancel);

        Button TrayGame()
        {
            var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
            controller.ShowMenu(new System.Drawing.Point(work.Right - 8, work.Bottom), store.Load()!, sim.Read());
            return controller.Menu!.Body.Children.OfType<Button>().Single(btn =>
                AutomationProperties.GetName(btn).StartsWith("Game", StringComparison.Ordinal));
        }
        sim.State = state with { Devices = [a, b, x] };
        sim.Calls.Clear();
        Trigger();
        Check(sim.Calls.Count == 0 && sim.State.Console == a.Id && sim.State.Calls == x.Id,
            "profile shortcut cannot partially switch when the calls device is missing");
        var disconnected = TrayGame();
        Check(!disconnected.IsEnabled && AutomationProperties.GetName(disconnected).Contains("Disconnected"),
            "tray disables profiles with a missing calls endpoint");
        controller.Menu!.Close();
        main = Open();
        Check(!ActionButton("Activate Game").IsEnabled && ActionButton("Edit profile").IsEnabled,
            "disconnected profiles remain editable");
        WithEditor<ProfileDialog>(main, ActionButton("Edit profile"), dialog =>
        {
            Check((string)dialog.CallsChoice.SelectedValue == c.Id &&
                ((string)((ComboBoxItem)dialog.CallsChoice.SelectedItem).Content).Contains("Disconnected"),
                "offline profile retains the missing endpoint");
            dialog.Close();
        });
        Click(main.Cancel);
        sim.State = state;
        Click(TrayGame());
        Check(controller.Menu == null && sim.State.Console == b.Id && sim.State.Media == b.Id && sim.State.Calls == c.Id,
            "reconnected tray profile routes both outputs");
        var message = ToastLabels(controller.Toast!);
        Check(message.Contains("Game") && message.Contains("Headphones") && message.Contains(c.Label), "profile toast names the profile, alias and calls output");
        main = Open();
        main.LanguageChoice.SelectedIndex = (int)UiLanguage.Korean;
        Check((string)main.AddProfile.Content == "프로필 추가", "profile controls follow language changes");
        WithEditor<RemoveProfileDialog>(main, ActionButton("삭제"), dialog => Click(dialog.Accept));
        Check(main.Draft.Profiles.Count == 0 && store.Load()!.Profiles.Count == 1, "confirmed deletion stays in the draft");
        Click(main.Cancel);
        main = Open();
        WithEditor<RemoveProfileDialog>(main, ActionButton("Delete"), dialog => Click(dialog.Accept));
        Click(main.Save);
        Check(controller.Main == null && store.Load()!.Profiles.Count == 0, "profile deletion is persisted only by Save");
        sim.State = state;
        sim.Calls.Clear();
        Trigger();
        Check(sim.Calls.Count == 0, "deleting a profile removes its shortcut from the controller");
    }

    private static void FirstRunProfiles(string temp)
    {
        var sim = new Simulated(state);
        var store = new SettingsStore(Path.ChangeExtension(temp, "first-profile.json"));
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        using var controller = new Controller(sim, store, login);
        controller.Start();
        var main = controller.Main!;
        main.Left = main.Top = -8000;
        WithEditor<ProfileDialog>(main, main.AddProfile, dialog =>
        {
            dialog.NameInput.Text = "First run";
            dialog.PlaybackChoice.SelectedValue = b.Id;
            Click(dialog.Accept);
        });
        bool HasProfile() => controller.Menu!.Body.Children.OfType<Button>()
            .Any(button => AutomationProperties.GetName(button) == "First run");
        Click(main.Tray);
        Check(HasProfile(), "first-run settings tray preview shows the draft profile");
        controller.Menu!.Close();
        void OpenTray()
        {
            SendMessage(controller.Tray.Handle, 0x8001, IntPtr.Zero, (IntPtr)0x10400);
            Visual.Pump(120);
        }
        controller.ShowHover(new System.Drawing.Point(320, 360));
        var before = ToastLabels(controller.Hover!);
        Check(!before.Contains("First run") && !before.Any(t => t.Contains(main.Draft.Cycle.ToString())),
            "first-run hover omits unsaved profiles and unregistered shortcuts");
        OpenTray();
        Check(!HasProfile() && store.Load() == null, "first-run system tray hides unsaved profiles");
        controller.Menu!.Close();
        Click(main.Save);
        controller.ShowHover(new System.Drawing.Point(320, 360));
        var after = ToastLabels(controller.Hover!);
        Check(after.Contains("First run") && after.Any(t => t.Contains(main.Draft.Cycle.ToString())),
            "first save makes profiles and the registered shortcut visible on hover");
        OpenTray();
        Check(HasProfile() && sim.Calls.Count == 0, "first save adds the profile to the tray without changing playback");
    }
}
