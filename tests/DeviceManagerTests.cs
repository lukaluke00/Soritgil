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
    public static void DeviceManagerTests(string temp)
    {
        var oldOutput = new Output("old-playback", b.Name);
        var desk = new Output("desk", "USB mic");
        var other = desk with { Id = "second" };
        var oldMic = desk with { Id = "previous" };
        var live = state with { Inputs = [desk, other], InputRoute = new(desk.Id, desk.Id, other.Id) };
        var key = new Shortcut(ModifierKeys.Alt | ModifierKeys.Control, Key.F5);
        var gaming = new AudioProfile("Play", oldOutput, null, key, VolumeMode.Limit, 35,
            Microphone: oldMic, LinkMicrophone: true, LinkPlayback: true);
        var voice = new AudioProfile("Voice", a, oldOutput, null, VolumeMode.Set, 25,
            Microphone: desk, CallsMicrophone: oldMic);
        var prefs = new Preferences { Language = UiLanguage.English, Profiles = [gaming, voice] }
            .WithDevices([oldOutput, a]).WithAlias(oldOutput.Id, "Favorite").WithAlias(oldMic.Id, "Mixer");
        var slot = prefs.Slots.First();
        var output = new DeviceReplacement(oldOutput, false);
        var mic = new DeviceReplacement(oldMic, true);
        Check(DeviceReplacement.Missing(prefs, live).SequenceEqual([output, mic]),
            "missing devices from slots and multiple profile roles are listed once by direction and ID");

        foreach (var language in new[] { UiLanguage.Korean, UiLanguage.English })
        {
            Lang.Translate(language);
            var (updated, preview) = output.Apply(prefs, live, b.Id);
            Check(updated.Slots.SequenceEqual([slot with { Device = b }, prefs.Slots.Last()]) &&
                updated.Bindings()[slot.Hotkey].DeviceId == b.Id && updated.Bindings()[key].Profile == updated.Profiles.First() &&
                updated.Aliases[b.Id] == "Favorite" && !updated.Aliases.ContainsKey(oldOutput.Id),
                "output replacement preserves favorite order, alias and all shortcut actions");
            Check(updated.Profiles.First() == (gaming with { Playback = b, VolumeMode = VolumeMode.Keep, VolumePercent = null }) &&
                updated.Profiles.Last() == (voice with { Calls = b }),
                "a changed playback output loses its volume rule but a calls-only edit keeps the playback level");
            Check(new[] { slot.Hotkey.ToString(), key.ToString(), "Favorite", "Play", "Voice", Lang.T("ProfilePlayback"),
                Lang.T("ProfileCalls"), Lang.T("ManagerVolumeReset") }.All(s => preview.Contains(s)),
                "the replacement preview identifies all affected profiles, output roles, keys, alias and cleared volume");
            var (relinked, inputPreview) = mic.Apply(prefs, live, other.Id);
            Check(relinked.Profiles.First() == (gaming with { Microphone = other }) &&
                relinked.Profiles.Last() == (voice with { CallsMicrophone = other }) &&
                relinked.InputName(live, other.Id) == "Mixer" && relinked.Slots.SequenceEqual(prefs.Slots) &&
                inputPreview.Contains(Lang.T("Microphone")) && inputPreview.Contains(Lang.T("CallsMicrophone")) &&
                !inputPreview.Contains(Lang.T("ManagerVolumeReset")), "microphone replacement keeps output roles and level rules");
        }

        Error(() => output.Apply(prefs, live, desk.Id), "a playback role cannot target a capture endpoint");
        Error(() => mic.Apply(prefs, live, b.Id), "a microphone role cannot target a playback endpoint");
        Error(() => output.Apply(prefs, live, a.Id), "a replacement cannot merge two favorite shortcuts");
        Error(() => mic.Apply(prefs.WithAlias(desk.Id, "Studio"), live, desk.Id), "a different destination alias cannot be overwritten");
        Error(() => mic.Apply(prefs, live with { InputReadFailed = true }, other.Id), "an unreadable mic list prevents replacement");
        var unknown = live with { InputReadFailed = true, Inputs = [], InputRoute = default };
        Check(DeviceReplacement.Missing(prefs, unknown).SequenceEqual([output]),
            "an input read failure does not classify every saved microphone as disconnected");

        var first = new DeviceManagerDialog(new Preferences(), live with { Devices = [] });
        first.AliasBoxes[desk.Id].Text = "  USB  ";
        Check(first.Accept.IsEnabled && first.Result.Aliases[desk.Id] == "USB" && first.Result.Slots.Count == 0,
            "first-run mic aliases can be edited before an input-only profile exists");
        first.Close();

        var third = desk with { Id = "third" };
        var three = live with { Inputs = [third, desk, other] };
        var aliased = prefs.WithAlias(desk.Id, "Studio");
        var manager = new DeviceManagerDialog(aliased, three);
        manager.SavedDevice.SelectedValue = oldMic.Id;
        var editor = new ProfileDialog(aliased, three, 1);
        static string Choice(ComboBox picker, Output endpoint) => (string)picker.Items.OfType<ComboBoxItem>()
            .Single(item => item.Tag is string id && id == endpoint.Id).Content;
        Check(aliased.InputName(three, other.Id) == "USB mic (1)" &&
            aliased.InputName(three, third.Id) == "USB mic (2)" &&
            three.Inputs.All(d =>
            {
                var label = Choice(editor.MicrophoneChoice, d);
                return label.Contains(aliased.InputName(three, d.Id)) &&
                    label == Choice(manager.NewDevice, d) &&
                    AutomationProperties.GetName(manager.AliasBoxes[d.Id]) == Lang.T("AliasFor", label);
            }), "one alias among three identical mics keeps the same numbering in all pickers and alias fields");
        manager.Close();
        editor.Close();

        var disconnected = p with { Profiles = [new("Offline", null, null, Microphone: other, CallsMicrophone: desk)] };
        manager = new DeviceManagerDialog(disconnected, state);
        editor = new ProfileDialog(disconnected, state, 0);
        Check(new[] { desk, other }.All(d =>
        {
            var label = disconnected.InputName(state, d.Id, d);
            return label == (d == desk ? "USB mic (1)" : "USB mic (2)") &&
                Choice(manager.SavedDevice, d).Contains(label) && Choice(editor.MicrophoneChoice, d).Contains(label);
        }), "two offline microphones with the same name retain distinct labels in both dialogs");
        manager.Close();
        editor.Close();

        var path = Path.ChangeExtension(temp, "device-manager.json");
        var store = new SettingsStore(path);
        store.Save(prefs);
        var original = File.ReadAllText(path);
        var sim = new Simulated(live);
        var main = new MainWindow(sim, prefs, live)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowInTaskbar = false, ShowActivated = false, Left = -9000, Top = -9000
        };
        main.Show();
        try
        {
            WithEditor<DeviceManagerDialog>(main, main.ManageDevices, dialog =>
            {
                var boxes = dialog.AliasBoxes;
                Check(boxes.Count == 3 && boxes[oldMic.Id].Text == "Mixer" &&
                    AutomationProperties.GetName(boxes[desk.Id]).Contains(prefs.InputName(live, desk.Id)) &&
                    AutomationProperties.GetName(boxes[other.Id]).Contains(prefs.InputName(live, other.Id)),
                    "active same-name mics and saved offline mics have separate labeled alias fields");
                dialog.SavedDevice.SelectedValue = oldMic.Id;
                Check(dialog.Replacing && !dialog.Accept.IsEnabled && dialog.NewDevice.SelectedIndex == 0 &&
                    dialog.NewDevice.Items.OfType<ComboBoxItem>().Select(item => item.Tag).OfType<string>()
                        .SequenceEqual([desk.Id, other.Id]), "matching names do not auto-select a replacement");
                dialog.NewDevice.SelectedValue = other.Id;
                Check(dialog.Accept.IsEnabled && dialog.Impact.Text.Contains("Voice"), "choosing a microphone shows the affected profiles");
                Error(() => dialog.Confirm(live with { Inputs = [desk] }), "a vanished target blocks confirmation");
                Error(() => dialog.Confirm(live with { Inputs = [oldMic, desk, other] }), "reconnecting the original blocks confirmation");
                boxes[desk.Id].Text = "Temporary";
                dialog.Close();
            });
            Check(main.Draft.Profiles.SequenceEqual(prefs.Profiles) && !main.Draft.Aliases.ContainsKey(desk.Id),
                "canceling device management discards both alias and replacement edits");
            WithEditor<DeviceManagerDialog>(main, main.ManageDevices, dialog =>
            {
                dialog.SavedDevice.SelectedValue = oldMic.Id;
                dialog.NewDevice.SelectedValue = other.Id;
                sim.State = live with { Inputs = [desk, other, oldMic] };
                Click(dialog.Accept);
            });
            Check(main.Draft.Profiles.SequenceEqual(prefs.Profiles) && sim.Calls.Count == 0,
                "settings recheck connections after confirmation before replacing device IDs");
            sim.State = live;
            WithEditor<DeviceManagerDialog>(main, main.ManageDevices, dialog =>
            {
                dialog.SavedDevice.SelectedValue = oldOutput.Id;
                dialog.NewDevice.SelectedValue = a.Id;
                Check(!dialog.Accept.IsEnabled, "a duplicate favorite disables Apply");
                dialog.NewDevice.SelectedValue = b.Id;
                dialog.AliasBoxes[other.Id].Text = "  Headset  ";
                Click(dialog.Accept);
            });
            Check(main.Draft.Slots.First().Device == b && main.Draft.Aliases[other.Id] == "Headset" &&
                File.ReadAllText(path) == original && sim.Calls.Count == 0 && sim.State == live,
                "device management only updates the draft and never invokes an audio switch");
            main.OnSave = store.Save;
            Click(main.Save);
            var saved = store.Load()!;
            Check(saved.Aliases[other.Id] == "Headset" && saved.Slots.First() == (slot with { Device = b }) &&
                saved.Profiles.SequenceEqual(main.Draft.Profiles) && File.ReadAllText(path + ".bak") == original,
                "explicit save persists replacement and aliases with the original settings backed up");
        }
        finally { main.Close(); }
    }
}
