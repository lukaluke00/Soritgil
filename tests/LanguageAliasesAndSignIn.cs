using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using Soritgil;

internal static partial class Checks
{
    public static void LanguageAliasesAndSignIn(string temp)
    {
        var ko = CultureInfo.GetCultureInfo("ko-KR");
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        Check(Lang.UsesKorean(UiLanguage.System, ko) && !Lang.UsesKorean(UiLanguage.System, fr), "system language and English fallback");
        Check(!Lang.UsesKorean(UiLanguage.English, ko) && Lang.UsesKorean(UiLanguage.Korean, fr), "explicit language overrides system");
        var store = new SettingsStore(temp);
        store.Save(p);
        var old = JsonNode.Parse(File.ReadAllText(temp))!.AsObject();
        old.Remove("Language");
        old.Remove("Aliases");
        File.WriteAllText(temp, old.ToJsonString());
        var legacy = store.Load()!;
        Check(legacy.Language == UiLanguage.System && legacy.Aliases.Count == 0 &&
            legacy.Slots.SequenceEqual(p.Slots) && legacy.Cycle == p.Cycle, "settings without language or aliases keep existing bindings");

        var names = legacy.WithAlias("b", "  게임 🎧  ").WithAlias("a", "Desk").WithAlias("x", "Voice");
        Check(names.Display(b) == "게임 🎧" && legacy.Display(b) == b.Label && b.Name == "Test Headset - Game", "names trimmed, originals untouched");
        Check(names.Display(b with { Name = "New driver name" }) == "게임 🎧" &&
            names.Display(b with { Id = "different" }) == b.Label, "alias belongs to endpoint ID");
        Check(names.WithDevices([a]).WithDevices([a, b]).Display(b) == "게임 🎧", "deselect and reselect retains alias");
        Check(names.WithAlias("b", "  ").Display(b) == b.Label, "blank alias resets");
        Check(names.WithAlias("b", new string('가', Output.AliasLimit)).Display(b).Length == Output.AliasLimit, "maximum alias length");
        Error(() => names.WithAlias("b", new string('A', Output.AliasLimit + 1)), "long alias rejected");
        Error(() => names.WithAlias("b", "a\nb"), "multiline alias rejected");
        Error(() => (names with { Aliases = null! }).Bindings(), "missing alias map rejected");
        Error(() => (names with { Language = (UiLanguage)77 }).Bindings(), "unknown language rejected");
        Check(OutputOrder.Next([], null, state.Devices) == null &&
            OutputOrder.Suggest([], null).Count == 0, "empty audio endpoint list");
        Check(OutputOrder.Suggest([a, new("h", "Headphones (Studio)")], "a").Last().Label == "Studio", "headphone fallback");
        store.Save(names with { Language = UiLanguage.Korean });
        var roundtrip = store.Load()!;
        Check(roundtrip.Display(b) == "게임 🎧" && roundtrip.Language == UiLanguage.Korean &&
            roundtrip.Bindings().SequenceEqual(legacy.Bindings()), "language and aliases round trip without changing shortcuts");

        string keyPath = @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N");
        try
        {
            var login = new LoginStart(@"C:\Program Files\소릿길\Soritgil.exe", keyPath);
            SignIn(login, keyPath);
            SaveLanguageAndAliases(store, login);

            // Simulate restarts with fresh controllers sharing only test settings and a temporary HKCU key.
            const string movedPath = @"C:\Apps\새 폴더\Soritgil.exe";
            ResaveMovedLogin(new SettingsStore(temp), new LoginStart(movedPath, keyPath), login.Command);
            ReopenLanguageAndAliases(new SettingsStore(temp), new LoginStart(movedPath, keyPath));
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            Check(key?.GetValue(LoginStart.Entry) == null, "opt-out removes the relocated command from the test key");
        }
        finally { Registry.CurrentUser.DeleteSubKey(keyPath, false); }
    }

    private static void SignIn(LoginStart login, string path)
    {
        Check(login.Read().Status == LoginStatus.Off, "sign-in defaults to off");
        bool saved = false;
        login.Save(login.Read(), false, () => saved = true);
        using var absent = Registry.CurrentUser.OpenSubKey(path);
        Check(saved && absent == null, "saving with sign-in off leaves registry untouched");
        Error(() => login.Save(login.Read(), true, () => throw new IOException()), "failed settings write after sign-in opt-in");
        Check(login.Read().Status == LoginStatus.Off, "failed opt-in rolled back");
        login.Save(login.Read(), true, () => { });
        Check(login.Read() == new LoginState(LoginStatus.On, "\"C:\\Program Files\\소릿길\\Soritgil.exe\" --startup"), "quoted startup command");
        Error(() => login.Save(login.Read(), false, () => throw new IOException()), "failed settings write after opt-out");
        Check(login.Read().Status == LoginStatus.On, "failed opt-out restored the original command");
        var moved = new LoginStart(@"C:\Apps\Soritgil.exe", path);
        Check(moved.Read().Status == LoginStatus.Moved && moved.Read().Enabled, "recognize a previous app location");
        moved.Save(moved.Read(), true, () => { });
        Check(moved.Read().Command == moved.Command && moved.Read().Status == LoginStatus.On, "repair path on save");
        using var key = Registry.CurrentUser.OpenSubKey(path, true)!;
        var original = moved.Read();
        key.SetValue(LoginStart.Entry, "another app");
        Error(() => moved.Save(original, false, () => { }), "external change detected");
        var foreign = moved.Read();
        moved.Save(foreign, false, () => { });
        Check(foreign.Status == LoginStatus.Conflict && !foreign.Editable &&
            (string?)key.GetValue(LoginStart.Entry) == "another app", "leave unrelated sign-in entry alone");
        key.SetValue(LoginStart.Entry, login.Command);
        Error(() => login.Save(login.Read(), false, () =>
        {
            key.SetValue(LoginStart.Entry, "new owner");
            throw new IOException();
        }), "external write during rollback reported");
        Check((string?)key.GetValue(LoginStart.Entry) == "new owner", "rollback respects a new registry owner");
        key.DeleteValue(LoginStart.Entry);
        var tooLong = new LoginStart(@"C:\" + new string('a', 245) + @"\Soritgil.exe", path);
        Error(() => tooLong.Save(tooLong.Read(), true, () => { }), "overlong startup command rejected");
        Check(!new LoginStart(@"C:\dotnet.exe", path).Read().Editable, "framework host cannot register as the app");
    }

    private static void EditFirstAlias(MainWindow main, string value, bool apply)
    {
        var row = main.List.Children.OfType<DockPanel>().First();
        var button = row.Children.OfType<Button>().Single(b => Equals(b.Content, Lang.T("Alias")));
        WithEditor<AliasDialog>(main, button, dialog =>
        {
            dialog.Input.Text = value;
            var footer = (Panel)dialog.Accept.Parent;
            Click(apply ? dialog.Accept : footer.Children.OfType<Button>().Single(b => b.IsCancel));
        });
    }

    private static MainWindow OpenSettings(Controller controller)
    {
        controller.Settings();
        var window = controller.Main!;
        window.Left = window.Top = -8000;
        return window;
    }

    private static void SaveLanguageAndAliases(SettingsStore store, LoginStart login)
    {
        var sim = new Simulated(state);
        using var controller = new Controller(sim, store, login);
        controller.Start();
        var main = OpenSettings(controller);
        Check(main.Title == "소릿길" && main.Current.Text.Contains("Desk") && main.Current.Text.Contains("Voice"), "localized window with output and call aliases");
        EditFirstAlias(main, "취소할 별명", apply: false);
        Check(main.Draft.Display(a) == "Desk" && main.Current.Text.Contains("Desk"), "cancel alias editor keeps the original draft");
        EditFirstAlias(main, "작업실", apply: true);
        Check(main.Current.Text.Contains("작업실") && store.Load()!.Display(a) == "Desk", "apply alias updates only the settings preview");
        main.LanguageChoice.SelectedIndex = (int)UiLanguage.English;
        main.Login.IsChecked = true;
        Visual.Pump();
        Check(main.Title == "Soritgil" && (string)main.Save.Content == "Save to tray" &&
            AutomationProperties.GetName(main.Login) == "Start at sign-in" && main.ModeChoice.SelectedIndex == 0, "live language preview in controls");
        Check(login.Read().Status == LoginStatus.Off, "preview never registers sign-in");
        Click(main.Cancel);
        Check(Lang.T("App") == "소릿길" && store.Load()!.Language == UiLanguage.Korean && !login.Read().Enabled, "cancel restores language and sign-in");
        main = OpenSettings(controller);
        Check(main.Draft.Display(a) == "Desk" && store.Load()!.Display(a) == "Desk", "cancel settings discards the applied alias");
        main.LanguageChoice.SelectedIndex = (int)UiLanguage.English;
        EditFirstAlias(main, "Studio", apply: true);
        main.Login.IsChecked = true;
        Click(main.Save);
        Check(store.Load()!.Language == UiLanguage.English && login.Read().Status == LoginStatus.On &&
            controller.Main == null && sim.Calls.Count == 0, "save language and enable sign-in without switching audio");
    }

    private static void ResaveMovedLogin(SettingsStore store, LoginStart login, string oldCommand)
    {
        var sim = new Simulated(state);
        using var controller = new Controller(sim, store, login);
        controller.Start();
        Check(controller.Main == null && controller.Tray.Handle != IntPtr.Zero &&
            login.Read() == new LoginState(LoginStatus.Moved, oldCommand), "restart in tray leaves the previous sign-in path intact");
        var main = OpenSettings(controller);
        Check(main.Login.IsEnabled && main.Login.IsChecked == true && main.LoginHint.Text == Lang.T("LoginMoved"),
            "settings show the pending sign-in path update");
        Click(main.Cancel);
        Check(login.Read().Command == oldCommand, "cancel keeps the previous sign-in path");
        main = OpenSettings(controller);
        main.LayoutChoice.SelectedIndex = 1;
        Click(main.Save);
        Check(controller.Main == null && login.Read() == new LoginState(LoginStatus.On, login.Command) &&
            sim.Calls.Count == 0, "settings save repairs the sign-in path without toggling or switching audio");
    }

    private static void ReopenLanguageAndAliases(SettingsStore store, LoginStart login)
    {
        var sim = new Simulated(state);
        using var controller = new Controller(sim, store, login);
        controller.Start();
        Check(controller.Main == null && login.Read().Status == LoginStatus.On, "controller restart recognizes the new path");
        var main = OpenSettings(controller);
        Check(main.Title == "Soritgil" && main.Draft.Compact && main.Login.IsChecked == true &&
            main.LoginHint.Text == Lang.T("LoginHint"), "restart restores saved settings and clears the path warning");
        Check(main.Current.Text.Contains("Studio") && store.Load()!.Display(a) == "Studio", "saved alias survives reopening settings");
        main.Login.IsChecked = false;
        Click(main.Save);
        Check(controller.Main == null && login.Read().Status == LoginStatus.Off && sim.Calls.Count == 0,
            "save opt-out never changes playback");

        var config = store.Load()!;
        var alias = new AliasDialog(config, b);
        Visual.Snapshot(alias, "alias-edit");
        Check(alias.Title == "Device alias" && alias.Input.Text == "게임 🎧", "edit preloads the saved alias");
        alias.Input.Text = "Studio";
        Check(alias.Accept.IsEnabled && alias.Result.Display(b) == "Studio" && config.Display(b) != "Studio", "alias editor makes an independent draft");
        Click(alias.Reset);
        Check(alias.Input.Text == "" && alias.Result.Display(b) == b.Label && !alias.Reset.IsEnabled, "restore original name button");
        alias.Close();

        var picker = new DeviceDialog(config, state with { Devices = [a, c, x] });
        var label = ((TextBlock)((CheckBox)picker.Choices.Children[1]).Content).Text;
        Check(label.Contains(config.Display(b)) && label.Contains(b.Name) && label.Contains("Disconnected"), "picker shows original and offline alias");
        picker.Close();
        var menu = Flyout.Menu(config, state, _ => { }, () => { }, () => { }, _ => { });
        var button = (Button)menu.Body.Children[1];
        Check((string)button.ToolTip == b.Name && AutomationProperties.GetName(button) == config.Display(b), "tray menu uses alias and native tooltip");
        menu.Close();
        var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        controller.ShowHover(new System.Drawing.Point(work.Right - 5, work.Bottom));
        var hover = controller.Hover!;
        var details = hover.Body.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<TextBlock>()).Select(t => t.Text).ToArray();
        Check(details.Contains("Current output") && details.Contains("Studio") && details.Contains("Voice") &&
            details.Contains(config.Display(b)), "tray hover shows saved aliases with English labels");
        var handle = new WindowInteropHelper(hover).Handle;
        GetWindowRect(handle, out var before);
        hover.SetHover(config.WithAlias("a", new string('가', Output.AliasLimit)), state);
        Visual.Pump();
        GetWindowRect(handle, out var after);
        Check(after.Right <= work.Right && after.Bottom <= work.Bottom && Math.Abs(before.Bottom - after.Bottom) < 3,
            "wrapped aliases keep hover inside the work area");
        controller.Switch(b.Id, config);
        var message = (TextBlock)((DockPanel)controller.Toast!.Body.Children[0]).Children[1];
        Check(message.Text == config.Display(b) && sim.State.Console == b.Id, "switch by ID and notify by alias");
    }
}
