using System;
using System.IO;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Controls;
using Soritgil;

internal static partial class Checks
{
    public static void Preview090Tests(string temp)
    {
        Output desk = new("desk", "USB mic"), headset = new("headset", "USB mic");
        var live = state with { Inputs = [desk, headset], InputRoute = new(desk.Id, desk.Id, desk.Id) };
        var split = live with { InputRoute = live.InputRoute with { Calls = headset.Id } };
        var current = new AudioProfile("Desk", a, null);
        var game = new AudioProfile("Game", b, c, VolumeMode: VolumeMode.Limit, VolumePercent: 32,
            Microphone: headset, LinkMicrophone: true);
        var voice = new AudioProfile("Voice", null, null, CallsMicrophone: headset);
        var prefs = p.WithAlias(desk.Id, "Studio").WithAlias(headset.Id, "Boom")
            with { Profiles = [current, game, voice], Language = UiLanguage.English };
        var same = live with { Inputs = [headset, desk] };
        Check(p.InputName(live, desk.Id) != p.InputName(live, headset.Id) &&
            p.InputName(live, desk.Id) == p.InputName(same, desk.Id), "duplicate microphone names stay distinct across enumeration order");
        var noOutputs = new Preferences { Profiles = [voice with { Hotkey = p.Cycle }] };
        var expanded = noOutputs.WithDevices([a]);
        Check(noOutputs.Bindings().Count == 1 && expanded.Bindings().Count == 3 && expanded.Cycle != p.Cycle &&
            expanded.Bindings()[p.Cycle].Profile == noOutputs.Profiles[0],
            "adding the first output preserves a profile using the dormant cycle key");
        Error(() => new Preferences().Bindings(), "reject saving a completely empty setup");
        var inputEditor = new ProfileDialog(noOutputs, live, -1);
        Check(inputEditor.PlaybackChoice.SelectedIndex == 0 && !inputEditor.VolumeChoice.IsEnabled,
            "an input-only setup does not silently add playback after a speaker reconnects");
        inputEditor.Close();
        var quieter = current with { VolumeMode = VolumeMode.Limit, VolumePercent = 32 };
        var byLevel = prefs with { Profiles = [quieter, game] };
        var levelCycle = new ProfileCycle();
        Check(levelCycle.Preview(byLevel, live, new(.25f, false)).Target == game &&
            levelCycle.Preview(byLevel, live, new(.55f, false)).Target == quieter,
            "a manual level change updates the next profile without changing any devices");
        foreach (var language in new[] { UiLanguage.Korean, UiLanguage.English })
        {
            Lang.Translate(language);
            Check(prefs.InputDetails(live).Single() == (Lang.T("BothMics"), "Studio") &&
                prefs.InputDetails(split).Select(pair => pair.Value).SequenceEqual(["Studio", "Boom"]),
                "combine microphones by ID and use separate aliases for different IDs");
            Check(prefs.InputDetails(state).Single().Value == Lang.T("NoInput") &&
                prefs.InputDetails(live with { InputReadFailed = true }).Single().Value == Lang.T("InputReadFailed"),
                "no microphone and an unavailable microphone list are different states");
            var cycle = new ProfileCycle();
            var next = cycle.Preview(prefs, live, null);
            Check(next.Target == game && next.Detail.Contains("Boom") && next.Detail.Contains("32%") &&
                next.Detail.Contains(prefs.Display(b)) && next == cycle.Preview(prefs, live, null),
                "preview lists the next devices and level without consuming the action");
            Check(cycle.Preview(prefs, live with { Devices = [a, x] }, null).Target == voice &&
                cycle.Preview(prefs, live with { Inputs = [desk] }, null).Target == null,
                "preview skips missing playback and capture devices");
            var partial = prefs with { Profiles = [current, current with { Name = "Other" }, game] };
            var main = new MainWindow(new Simulated(live), partial with { Language = language }, live, profileCycle: cycle);
            Check(main.NextProfile.Target == partial.Profiles[1] && main.CurrentInputs.Text == "Studio",
                "settings display the next matching profile and the current microphone alias");
            cycle.Applied(partial.Profiles[1]);
            main.UpdateState(live);
            Check(main.NextProfile == next, "preview advances even when applying an identical route");
            main.UpdateState(split);
            Check(main.CurrentInputs.Text.Contains("Studio") && main.CurrentInputs.Text.Contains("Boom"),
                "settings refresh a communications-only microphone change");
            main.Close();
            var only = prefs with { Profiles = [current], Language = language };
            main = new MainWindow(new Simulated(live), only, live);
            var menu = Flyout.Menu(only, live, _ => { }, () => { }, () => { }, _ => { }, cycleProfile: () => { });
            var button = NextButton(menu);
            Check(!main.ProfileCycleButton.IsEnabled && !button.IsEnabled &&
                main.ProfileCycleDetail.Text == Lang.T("AlreadyActive") &&
                AutomationProperties.GetHelpText(button) == main.ProfileCycleDetail.Text,
                "a sole active profile disables both buttons with the same explanation");
            main.UpdateState(live with { Console = b.Id, Media = b.Id });
            Check(main.ProfileCycleButton.IsEnabled && main.NextProfile.Target == current,
                "a sole profile becomes available again after an external switch");
            menu.Close();
            main.Close();
            var hover = Flyout.Hover(prefs, live);
            var labels = ToastLabels(hover);
            Check(labels.Contains("Studio") && labels.Contains(game.Name) &&
                hover.Body.Children.OfType<TextBlock>().Any(t => t.Text == next.Detail),
                "the hover card shows the current mic and actual next profile");
            hover.Close();
            var alert = Flyout.RouteAlert(prefs, split, voice.Name, true);
            Check(ToastLabels(alert).Contains("Boom") && ToastLabels(alert).Contains("Studio"),
                "notification uses both microphone aliases");
            alert.Close();
        }

        static Button NextButton(Flyout menu) => menu.Body.Children.OfType<Button>()
            .Single(b => AutomationProperties.GetName(b) == Lang.T("ProfileCycle"));
        var audio = new DuplexAudio(live);
        var store = new SettingsStore(Path.ChangeExtension(temp, "next.json"));
        store.Save(prefs);
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        using var controller = new Controller(audio, store, login);
        controller.Start();
        void CheckLinkedPreview(Preferences config, Snapshot before, Snapshot changed)
        {
            var cycle = new ProfileCycle();
            var seen = cycle.Preview(config, before, null);
            var now = cycle.Preview(config, changed, null);
            Check(seen.Target != null && seen.Text == now.Text && seen != now,
                "linked roles distinguish different devices with identical preview labels");
            audio.State = changed;
            controller.CycleProfile(config, seen);
            Check(audio.InputWrites.Count == 0 && audio.OutputWrites.Count == 0 &&
                ToastLabels(controller.Toast!).Contains(Lang.T("NextChanged")),
                "a same-label device swap requires a refreshed preview before any writes");
        }
        var callsMic = new Output("calls-mic", "Chat mic");
        var followMic = p with { Profiles = [new("Follow mic", null, null, LinkMicrophone: true)] };
        var firstMic = live with { Inputs = [desk, callsMic], InputRoute = new(desk.Id, desk.Id, callsMic.Id) };
        var secondMic = live with { Inputs = [headset, callsMic], InputRoute = new(headset.Id, headset.Id, callsMic.Id) };
        CheckLinkedPreview(followMic, firstMic, secondMic);
        var followOutput = p with { Profiles = [new("Follow playback", null, null, LinkPlayback: true)] };
        var display = live with { Devices = [a with { Name = "HDMI (Display 1)" }, b with { Name = "HDMI (Display 2)" }, x] };
        CheckLinkedPreview(followOutput, display, display with { Console = b.Id, Media = b.Id });
        Check(levelCycle.Preview(followMic, firstMic, null) ==
            levelCycle.Preview(followMic, firstMic with { Console = b.Id, Media = b.Id }, null),
            "an unrelated playback change does not invalidate a microphone-only preview");
        var playback = p with { Profiles = [current] };
        Check(levelCycle.Preview(playback, live with { Console = b.Id }, null) !=
            levelCycle.Preview(playback, live with { Media = b.Id }, null),
            "a preview distinguishes a console change from a media change with the same label");

        audio.State = live;
        controller.ShowMenu(new System.Drawing.Point(300, 360), prefs, live);
        var previous = NextButton(controller.Menu!);
        audio.State = live with { Devices = [a, x] };
        Click(previous);
        Check(audio.InputWrites.Count == 0 && audio.OutputWrites.Count == 0 &&
            ToastLabels(controller.Toast!).Contains(Lang.T("NextChanged")),
            "unplugging the previewed output does not silently run the next available microphone profile");
        controller.ShowMenu(new System.Drawing.Point(300, 360), prefs, audio.State);
        Click(NextButton(controller.Menu!));
        Check(audio.State.InputRoute == split.InputRoute && audio.OutputWrites.Count == 0,
            "the refreshed preview applies the new candidate");
        var panel = OpenSettings(controller);
        Check(panel.UndoPreview.Text.Contains("Studio") && !panel.UndoPreview.Text.Contains(desk.Name),
            "undo resolves the original input alias");
        panel.Close();
    }
}
