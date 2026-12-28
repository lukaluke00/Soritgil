using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Soritgil;

internal static partial class Checks
{
    private static Button StartupButton(MainWindow window, string id) =>
        window.StartupMessages.Children.OfType<Button>()
            .Concat(window.StartupMessages.Children.OfType<WrapPanel>().SelectMany(panel => panel.Children.OfType<Button>()))
            .Single(button => AutomationProperties.GetAutomationId(button) == id);

    public static void StartupIntegrationTests(string temp)
    {
        Check(PackageCheck.Open(["--startup"]) == null, "ordinary sign-in does not enter package test mode");
        Error(() => PackageCheck.Open(["--startup", "--package-check", "settings.json"]),
            "package tests reject an arbitrary settings path");
        Error(() => PackageCheck.Open(["--startup", "--package-check", Guid.NewGuid().ToString("N")]),
            "package tests require the isolated copy of the executable");
        var path = Path.ChangeExtension(temp, "startup.json");
        var store = new SettingsStore(path);
        var loginKey = PackageCheck.Subkey(Guid.NewGuid());
        var login = new LoginStart(@"C:\Demo\Soritgil.exe", loginKey);
        var prefs = p.WithAlias(b.Id, "Night") with { Notification = Notice.Off, Language = UiLanguage.English };
        var sim = new Simulated(state);
        store.Save(prefs);
        store.Save(p);
        var previous = File.ReadAllText(path + ".bak");
        File.WriteAllText(path, "{");
        using (var controller = new Controller(sim, store, login))
        {
            controller.Start();
            var window = OpenSettings(controller);
            window.Width = 545;
            window.Height = 460;
            Visual.Snapshot(window, "recovery-en");
            Check(!window.Save.IsEnabled && !window.Tray.IsEnabled, "damaged settings require a recovery choice");
            window.LanguageChoice.SelectedIndex = (int)UiLanguage.Korean;
            Check((string)StartupButton(window, "RestoreBackup").Content == Lang.T("RestoreBackup") &&
                !window.Save.IsEnabled, "translating recovery choices keeps the editor locked");
            Click(StartupButton(window, "RestoreBackup"));
            Check(window.Save.IsEnabled && window.Draft.Display(b) == "Night" &&
                File.ReadAllText(path) == "{" && File.ReadAllText(path + ".bak") == previous,
                "loading the backup is a preview until Save");
        }
        using (var controller = new Controller(sim, store, login))
        {
            controller.Start();
            var window = OpenSettings(controller);
            Click(StartupButton(window, "StartFresh"));
            Check(window.Draft.Display(b) != "Night" && window.Save.IsEnabled && File.ReadAllText(path) == "{",
                "starting fresh uses suggested devices without deleting settings");
        }
        using (var controller = new Controller(sim, store, login))
        {
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                controller.Start();
                var locked = OpenSettings(controller);
                Check(!locked.Save.IsEnabled && StartupButton(locked, "RetryRead").IsEnabled,
                    "an inaccessible primary offers retry instead of reset");
            }
            Click(StartupButton(controller.Main!, "RetryRead"));
            var window = OpenSettings(controller);
            Click(StartupButton(window, "RestoreBackup"));
            Click(window.Save);
            Check(controller.Main == null && store.Load()!.Display(b) == "Night" &&
                File.ReadAllText(path + ".bak") == previous && sim.Calls.Count == 0,
                "retry, restore and save preserve the backup without switching audio");
        }
        try
        {
            login.Save(login.Read(), true, () => { });
            var other = new LoginStart(@"C:\Other\Soritgil.exe", loginKey);
            Error(() => other.DisableCurrent(other.Read()), "a different executable cannot disable the current registration");
            var owner = login.Read();
            other.Save(other.Read(), true, () => { });
            Error(() => login.DisableCurrent(owner), "immediate opt-out rechecks the current registry owner");
            Check(other.Read().Status == LoginStatus.On, "another installation's startup entry survives");
            login.Save(login.Read(), true, () => { });
            var blocker = p.WithDevices([b]) with { Cycle = new(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.F8) };
            using var controller = new Controller(sim, store, login);
            var before = File.ReadAllText(path);
            using (var holder = new Hotkeys())
            {
                holder.Install(blocker);
                controller.Start();
                var window = OpenSettings(controller);
                window.Width = 545;
                window.Height = 460;
                Visual.Snapshot(window, "shortcut-conflict-en");
                var retry = StartupButton(window, "RetryHotkeys");
                Check(window.StartupMessages.Children.OfType<TextBlock>().Any(t => t.Text.Contains(p.Slots[1].Hotkey.ToString())),
                    "one blocked shortcut is named in settings");
                void Dispatch(int id) => SendMessage(controller.HotkeyWindow, 0x312, (IntPtr)id, IntPtr.Zero);
                Dispatch(504);
                Check(sim.State.Console == c.Id, "a device after the blocked shortcut still works");
                Dispatch(503);
                Check(sim.State.Console == c.Id, "an unregistered shortcut cannot dispatch");
                Dispatch(502);
                Check(sim.State.Console == a.Id, "a device before the blocked shortcut still works");
                controller.ShowMenu(new System.Drawing.Point(300, 250), prefs, sim.State);
                var item = controller.Menu!.Body.Children.OfType<Button>().Single(btn => AutomationProperties.GetName(btn) == "Night");
                Check(item.IsEnabled && AutomationProperties.GetHelpText(item).Contains(p.Slots[1].Hotkey.ToString()),
                    "tray distinguishes an inactive key from the clickable output");
                controller.Menu.Close();
                Click(retry);
                Check(window.Message.Text.Contains(p.Slots[1].Hotkey.ToString()), "retry explains a persistent conflict");
                window.Login.IsChecked = false;
                Click(window.Save);
                Check(controller.Main == window && File.ReadAllText(path) == before && login.Read().Status == LoginStatus.On,
                    "a failed save preserves sign-in and the saved bindings");
                Click(window.DisableLoginOnly);
                Check(login.Read().Status == LoginStatus.Off && File.ReadAllText(path) == before &&
                    File.ReadAllText(path + ".bak") == previous, "immediate opt-out bypasses conflicting keys and leaves both files intact");
                Click(window.Cancel);
                using var probe = new Hotkeys();
                Error(() => probe.Install(blocker), "cancel and opt-out leave the conflicting owner registered");
                Dispatch(504);
                Check(sim.State.Console == c.Id && login.Read().Status == LoginStatus.Off,
                    "cancel after a failed save keeps working shortcuts active and startup disabled");
            }
            var reopened = OpenSettings(controller);
            Click(StartupButton(reopened, "RetryHotkeys"));
            Check(reopened.StartupMessages.Children.Count == 0 && reopened.Message.Text == Lang.T("KeysRestored") &&
                File.ReadAllText(path) == before, "retry after release needs no save");
            for (int id = 505; id < 510; id++)
                SendMessage(controller.HotkeyWindow, 0x312, (IntPtr)id, IntPtr.Zero);
            Check(sim.State.Console == b.Id, "the recovered shortcut targets its original output");
            Click(reopened.Cancel);
        }
        finally { Registry.CurrentUser.DeleteSubKey(loginKey, false); }

        foreach (var language in new[] { UiLanguage.Korean, UiLanguage.English })
        {
            Lang.Translate(language);
            foreach (string key in new[] { "UndoUnavailable", "VolumeChanged", "VolumeReadFailed" })
            {
                var reason = Lang.T(key);
                var menu = Flyout.Menu(p, state, _ => { }, () => { }, () => { }, _ => { }, () => { }, reason);
                var info = menu.Body.Children.OfType<TextBlock>().Single(t => AutomationProperties.GetAutomationId(t) == "UndoReason");
                Check(info.Text == reason && info.TextWrapping == TextWrapping.Wrap && info.Focusable &&
                    AutomationProperties.GetName(info) == reason, "tray exposes a localized keyboard-accessible restore reason");
                menu.Close();
            }
        }
        PreviewChanges(path, login);
    }

    private static void PreviewChanges(string path, LoginStart login)
    {
        var store = new SettingsStore(path);
        var prefs = p.WithProfile(-1, new("Saved", b, c, null, VolumeMode.Limit, 35)) with { Notification = Notice.Off, Language = UiLanguage.English };
        store.Save(prefs);
        var before = File.ReadAllText(path);
        var sim = new Simulated(state);
        var levels = new FakeLevels(.55f);
        using var controller = new Controller(sim, store, login, levels);
        controller.Start();
        var window = OpenSettings(controller);
        var edit = window.ProfileList.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<Button>())
            .Single(btn => AutomationProperties.GetName(btn).StartsWith("Edit profile", StringComparison.Ordinal));
        WithEditor<ProfileDialog>(window, edit, dialog =>
        {
            dialog.NameInput.Text = "Draft";
            Click(dialog.Accept);
        });
        Click(window.Tray);
        Visual.Snapshot(controller.Menu!, "draft-en");
        Check(controller.Menu!.Body.Children.OfType<TextBlock>().Any(line => line.Text == Lang.T("DraftMenu")),
            "draft tray warns about immediately applying audio changes");
        Click(controller.Menu.Body.Children.OfType<Button>().Single(btn => AutomationProperties.GetName(btn) == "Draft"));
        Click(window.Cancel);
        Check(sim.State.Console == b.Id && sim.State.Calls == c.Id && levels.Current.Scalar == .35f && File.ReadAllText(path) == before,
            "cancel preserves live preview effects and leaves saved profiles intact");
        SendMessage(controller.Tray.Handle, 0x8001, IntPtr.Zero, (IntPtr)0x10400);
        Visual.Pump();
        Check(controller.Menu!.Body.Children.OfType<Button>().Any(btn => AutomationProperties.GetName(btn) == "Saved") &&
            !controller.Menu.Body.Children.OfType<TextBlock>().Any(line => line.Text == Lang.T("DraftMenu")),
            "the system tray still shows the saved profile without a draft banner");
    }
}
