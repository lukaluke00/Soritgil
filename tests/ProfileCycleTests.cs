using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void ProfileCycleTests(string temp)
    {
        var direct = new Shortcut(p.Common | ModifierKeys.Shift, Key.F7);
        var key = direct with { Key = Key.F8 };
        var desk = new AudioProfile("Desk", a, null);
        var studio = new AudioProfile("Studio", a, null, direct);
        var game = new AudioProfile("Game", b, c);
        var mic = new Output("mic", "Desk mic");
        var voice = new AudioProfile("Voice", null, null, Microphone: mic);
        var prefs = p with { Profiles = [desk, voice, studio, game], Language = UiLanguage.English };
        var cycle = new ProfileCycle();
        Check(cycle.Next(p, state, null) == null && cycle.Next(prefs, Snapshot.Empty, null) == null,
            "no profile is selected for an empty list or disconnected devices");
        Check(cycle.Next(prefs, state, null) == studio && cycle.Next(prefs, state, null) == studio,
            "skip a missing microphone and keep the next profile until apply succeeds");
        cycle.Applied(studio);
        Check(cycle.Next(prefs, state, null) == game,
            "two profiles with identical endpoints retain their own positions");
        Check(cycle.Next(prefs with { Profiles = [game, studio, desk] }, state, null) == desk,
            "the last applied profile follows reordering");
        var playing = state with { Console = b.Id, Media = b.Id, Calls = c.Id };
        Check(cycle.Next(prefs, playing, null) == desk,
            "an external switch overrides the cursor and wraps from the matching profile");
        cycle.Reset();
        Check(cycle.Next(prefs, state, null) == studio, "after reset use the first match");
        var alone = p with { Profiles = [voice, game] };
        var other = new Output("other", "Headset mic");
        var noChat = state with { Devices = [a, b, x], Inputs = [mic, other], InputRoute = new(mic.Id, mic.Id, mic.Id) };
        Check(cycle.Next(alone, noChat, null) == null &&
            cycle.Next(alone, noChat with { InputRoute = new(other.Id, other.Id, mic.Id) }, null) == voice,
            "a sole connected microphone profile runs only when its input differs");
        var limit = desk with { VolumeMode = VolumeMode.Limit, VolumePercent = 35 };
        var exact = desk with { Name = "Quiet", VolumeMode = VolumeMode.Set, VolumePercent = 20 };
        var volumes = p with { Profiles = [limit, exact, game] };
        cycle.Applied(exact);
        Check(cycle.Next(volumes, state, new(.2f, false)) == game &&
            cycle.Next(volumes, state, new(.3f, false)) == exact &&
            cycle.Next(volumes, state, new(.5f, true)) == limit &&
            cycle.Next(p with { Profiles = [limit] }, state, new(.2f, true)) == null,
            "set and limit profiles use the current volume and skip a satisfied sole limit");

        var assigned = prefs with { ProfileCycleShortcut = key };
        Check(prefs.ProfileCycleShortcut == null && assigned.Bindings()[key].CycleProfiles &&
            assigned.ChangeShortcut(-2, new(ModifierKeys.Alt, Key.D0)).ProfileCycleShortcut == key,
            "profile cycling is opt-in and independent of output shortcut modifiers");
        foreach (var reserved in new[] { prefs.Cycle, prefs.Slots[0].Hotkey, direct })
            Error(() => (prefs with { ProfileCycleShortcut = reserved }).Bindings(), "reject conflicting profile cycle shortcuts");
        Error(() => (assigned with { UndoShortcut = key }).Bindings(), "undo and profile cycle cannot share a shortcut");
        var numbered = new Preferences { ProfileCycleShortcut = new(p.Common, Key.D1) }.WithDevices([a]);
        Check(numbered.Slots.Single().Hotkey.Key == Key.D2, "automatic output shortcuts reserve the profile cycle key");

        var single = p.WithDevices([a]) with { Profiles = [desk], ProfileCycleShortcut = key };
        var dormant = single.WithoutProfile(0);
        Check(dormant.ProfileCycleShortcut == key && !dormant.Bindings().ContainsKey(key) &&
            dormant.WithProfile(-1, voice).Bindings()[key].CycleProfiles,
            "deleting the last profile suspends its cycle key until another profile is added");
        Error(() => (dormant with { ProfileCycleShortcut = key with { Key = Key.F12 } }).Bindings(),
            "a suspended cycle shortcut must still be valid");
        Error(() => dormant.ChangeShortcut(0, key).Bindings(), "a device shortcut cannot reuse a configured profile cycle key");
        Error(() => dormant.WithProfile(-1, desk with { Hotkey = key }).Bindings(),
            "adding the first profile cannot bind its direct shortcut to the cycle key");
        var editor = new ProfileDialog(dormant with { ProfileCycleShortcut = new(p.Common, Key.F1) }, state, -1);
        Check(Shortcut.Keys[editor.KeyList.SelectedIndex] == Key.F2,
            "the first profile's suggested shortcut skips the suspended cycle key");
        editor.Close();

        var suspendedStore = new SettingsStore(Path.ChangeExtension(temp, "profile-cycle-suspended.json"));
        using (var holder = new Hotkeys())
        {
            using (var live = new Hotkeys())
            {
                live.Install(single);
                live.Install(dormant, () => suspendedStore.Save(dormant));
                // A separate owner can acquire the released key while the saved outputs remain active.
                holder.Install(new Preferences { Profiles = [voice with { Hotkey = key }] });
            }
            var loaded = suspendedStore.Load()!;
            using var restart = new Hotkeys();
            restart.RegisterAvailable(loaded);
            Check(loaded.ProfileCycleShortcut == key && restart.Unavailable.Count == 0,
                "a busy suspended key does not cause a startup conflict");
            restart.Install(loaded);
            Error(() => restart.Install(loaded.WithProfile(-1, desk)),
                "the busy key is checked again when reactivating profile cycling");
        }

        var sim = new Simulated(state);
        var store = new SettingsStore(Path.ChangeExtension(temp, "profile-cycle.json"));
        store.Save(prefs);
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        using var controller = new Controller(sim, store, login);
        controller.Start();
        var main = OpenSettings(controller);
        Check(main.ProfileCycleButton.IsEnabled && (string)main.ProfileCycleKey.Content == Lang.T("NoShortcut"),
            "settings can cycle profiles without assigning a global key");
        WithEditor<ShortcutDialog>(main, main.ProfileCycleKey, dialog =>
        {
            Check(dialog.Assign.IsChecked == false, "the profile cycle editor starts unassigned");
            dialog.Capture(direct);
            Check(!dialog.Accept.IsEnabled, "the cycle editor detects a direct profile shortcut");
            dialog.Capture(key);
            Check(dialog.Assign.IsChecked == true && dialog.Accept.IsEnabled, "capturing a free key enables profile cycling");
            Click(dialog.Accept);
        });
        Check(main.Draft.ProfileCycleShortcut == key && store.Load()!.ProfileCycleShortcut == null && sim.Calls.Count == 0,
            "editing the cycle key only changes the draft");
        Click(main.Save);
        Check(controller.Main == null && store.Load()!.ProfileCycleShortcut == key, "save persists the cycle key");

        // Existing shortcut IDs are retained on save. The newly assigned key is registered last.
        var initial = prefs.Bindings().Keys.ToArray();
        void Trigger(int index) => SendMessage(controller.HotkeyWindow, 0x312, (IntPtr)(501 + index), IntPtr.Zero);
        Trigger(Array.IndexOf(initial, direct));
        Trigger(initial.Length);
        Check(sim.State.Route == playing.Route, "the cycle shortcut advances from the directly applied duplicate");
        main = OpenSettings(controller);
        main.Width = 545;
        main.Height = 460;
        main.LayoutChoice.SelectedIndex = 1;
        main.LanguageChoice.SelectedIndex = (int)UiLanguage.Korean;
        Visual.Pump();
        Check(main.ProfileCycleLabel.Text == Lang.T("ProfileCycle") &&
            AutomationProperties.GetName(main.ProfileCycleKey).Contains(key.ToString()) &&
            main.ProfileCycleLabel.ActualWidth > 0 && main.ProfileCycleIcon.Visibility == Visibility.Collapsed,
            "compact settings retain the translated cycle action and shortcut at the minimum width");
        Click(main.ProfileCycleButton);
        Check(sim.State.Console == a.Id && sim.State.Media == a.Id && sim.State.Calls == c.Id,
            "the settings action wraps to the first profile and preserves calls");
        WithEditor<ShortcutDialog>(main, main.ProfileCycleKey, dialog =>
        {
            dialog.Assign.IsChecked = false;
            dialog.Assign.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Click(dialog.Accept);
        });
        Click(main.Save);
        sim.State = playing;
        sim.Calls.Clear();
        Trigger(initial.Length);
        Check(store.Load()!.ProfileCycleShortcut == null && sim.Calls.Count == 0,
            "clearing the profile cycle shortcut unregisters it on save");
    }
}
