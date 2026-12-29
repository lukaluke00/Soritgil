using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    private sealed class DuplexAudio(Snapshot initial) : IAudio
    {
        private readonly Simulated playback = new(initial);
        internal Snapshot State { get => playback.State; set => playback.State = value; }
        internal List<Role> OutputWrites => playback.Calls;
        internal readonly List<Role> InputWrites = [];
        internal bool CoupleInputs;
        internal Action<Role, string>? BeforeInput;
        public Snapshot Read() => State;
        public void Set(Role role, string id) => playback.Set(role, id);
        public void SetInput(Role role, string id)
        {
            InputWrites.Add(role);
            BeforeInput?.Invoke(role, id);
            var route = State.InputRoute;
            State = State with
            {
                InputRoute = role switch
                {
                    Role.Console => route with { Console = id, Calls = CoupleInputs ? id : route.Calls },
                    Role.Multimedia => route with { Media = id },
                    _ => route with { Calls = id }
                }
            };
        }
    }

    private static Preferences InputSettings(string temp, AudioProfile legacy, AudioProfile mixed,
        AudioProfile micOnly, AudioProfile linked)
    {
        var path = Path.ChangeExtension(temp, "inputs.json");
        var store = new SettingsStore(path);
        var key = new Shortcut(ModifierKeys.Control | ModifierKeys.Shift, Key.F8);
        var oldGame = new AudioProfile("Old game", b, c, key, VolumeMode.Set, 40);
        store.Save(p.WithProfile(-1, legacy).WithProfile(-1, oldGame));
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        foreach (var old in json["Profiles"]!.AsArray())
            foreach (string field in new[] { "Microphone", "CallsMicrophone", "LinkMicrophone", "LinkPlayback" })
                old!.AsObject().Remove(field);
        File.WriteAllText(path, json.ToJsonString());
        var prefs = store.Load()!;
        Check(prefs.Profiles.SequenceEqual([legacy, oldGame]) && prefs.Bindings()[key].Profile == oldGame,
            "legacy profiles keep both microphones, calls policy, playback volume and shortcut");
        prefs = prefs.WithProfile(-1, mixed).WithProfile(-1, micOnly).WithProfile(-1, linked);
        store.Save(prefs);
        Check(store.Load()!.Profiles.SequenceEqual(prefs.Profiles),
            "old, split, microphone-only and linked profiles survive a settings rewrite");
        void Invalid(AudioProfile profile, string reason)
        {
            try { store.Save(p.WithProfile(-1, profile)); }
            catch (InvalidDataException) { Check(true, reason); return; }
            throw new CheckFailure("Missing error: " + reason);
        }
        Invalid(new AudioProfile("Empty", null, null), "a profile cannot leave every role unchanged");
        Invalid(micOnly with { VolumeMode = VolumeMode.Set, VolumePercent = 40 }, "volume needs an explicit playback target");
        Invalid(mixed with { LinkMicrophone = true }, "linked and explicit calls microphones are mutually exclusive");
        Invalid(mixed with { LinkPlayback = true }, "linked and explicit calls outputs are mutually exclusive");
        Invalid(mixed with { Microphone = new("", "Mic") }, "microphone needs an endpoint ID");
        Invalid(mixed with { CallsMicrophone = new("mic", "") }, "calls microphone needs a name");
        return prefs;
    }

    public static void InputRoutingTests(string temp)
    {
        Output desk = new("desk", "Desk mic"), media = new("media", "Studio mic"),
            chat = new("chat", "Headset mic"), usb = new("usb", "USB mic");
        var split = state with
        {
            Media = c.Id, Inputs = [desk, media, chat, usb], InputRoute = new(desk.Id, media.Id, chat.Id)
        };
        var mixed = new AudioProfile("Game", b, c, VolumeMode: VolumeMode.Limit, VolumePercent: 30,
            Microphone: usb with { Name = "Old USB name" }, CallsMicrophone: desk);
        var micOnly = new AudioProfile("Record", null, null, Microphone: usb);
        var linked = new AudioProfile("Together", b, null, Microphone: usb, LinkPlayback: true, LinkMicrophone: true);
        var legacy = new AudioProfile("Music", b, null);
        var prefs = InputSettings(temp, legacy, mixed, micOnly, linked);
        TrayInputTests(temp, split, usb, micOnly, linked);

        var device = new DuplexAudio(split);
        var levels = new FakeLevels(.72f, true);
        var history = new RouteHistory(levels);
        Check(mixed.Available(split) && !mixed.Matches(split), "renamed microphone is found by endpoint ID");
        var applied = history.ApplyProfile(device, split, mixed);
        Check(applied.Route == new OutputRoute(b.Id, b.Id, c.Id) &&
            applied.InputRoute == new OutputRoute(usb.Id, usb.Id, desk.Id) && mixed.Matches(applied) &&
            levels.Writes.SequenceEqual([(b.Id, .30f)]) && levels.Current.Muted,
            "game and calls outputs, separate microphones and playback-only volume apply together");
        Check(!mixed.Matches(applied with { InputRoute = applied.InputRoute with { Media = media.Id } }) &&
            !mixed.Matches(applied with { InputRoute = applied.InputRoute with { Calls = chat.Id } }),
            "the active profile checks multimedia and communications capture separately");
        device.InputWrites.Clear();
        device.OutputWrites.Clear();
        history.ApplyProfile(device, applied, mixed);
        Check(device.InputWrites.Count == 0 && device.OutputWrites.Count == 0 && levels.Writes.Count == 1,
            "reapplying an active mixed profile performs no writes");
        var restored = history.Undo(device);
        Check(restored.Route == split.Route && restored.InputRoute == split.InputRoute &&
            levels.Current == new EndpointLevel(.72f, true) && levels.Writes.Last() == (b.Id, .72f),
            "one undo restores both split routes, playback level and mute after a no-op");

        device = new(split) { CoupleInputs = true };
        history = new();
        applied = history.ApplyProfile(device, split, micOnly);
        Check(applied.InputRoute == new OutputRoute(usb.Id, usb.Id, chat.Id) && micOnly.Matches(applied) &&
            !history.VolumeOnly && !string.IsNullOrWhiteSpace(history.Preview(prefs, applied)),
            "microphone-only change preserves coupled calls input and has an undo preview");
        Check(history.Undo(device).InputRoute == split.InputRoute && device.OutputWrites.Count == 0,
            "microphone-only undo restores split input defaults without touching output");

        var noPlayback = split with { Devices = [], Console = null, Media = null, Calls = null };
        device = new(noPlayback);
        Check(!mixed.Available(noPlayback) && micOnly.Available(noPlayback) &&
            micOnly.Matches(history.ApplyProfile(device, noPlayback, micOnly)) &&
            history.Undo(device).InputRoute == split.InputRoute && device.OutputWrites.Count == 0,
            "an input-only profile and undo work without playback hardware");

        device = new(split);
        var callsOnly = new AudioProfile("Calls", null, b, CallsMicrophone: usb);
        applied = history.ApplyProfile(device, split, callsOnly);
        Check(applied.Route == (split.Route with { Calls = b.Id }) &&
            applied.InputRoute == (split.InputRoute with { Calls = usb.Id }) && callsOnly.Matches(applied) &&
            device.OutputWrites.SequenceEqual([Role.Communications]) && device.InputWrites.SequenceEqual([Role.Communications]),
            "a calls-only profile leaves all four general and multimedia defaults alone");

        foreach (var profile in new[] { linked, linked with { Playback = null, Microphone = null } })
        {
            device = new(split);
            applied = history.ApplyProfile(device, split, profile);
            OutputRoute outputs = profile.Playback == null ? split.Route with { Calls = a.Id } : new(b.Id, b.Id, b.Id);
            OutputRoute inputs = profile.Microphone == null ? split.InputRoute with { Calls = desk.Id } : new(usb.Id, usb.Id, usb.Id);
            Check(applied.Route == outputs && applied.InputRoute == inputs && profile.Matches(applied) && !profile.Matches(split),
                "linked calls follow the resulting general endpoints and preserve unselected media roles");
        }

        var unreadable = split with { InputReadFailed = true, Inputs = [], InputRoute = default };
        device = new(unreadable);
        applied = history.ApplyProfile(device, unreadable, legacy);
        Check(legacy.Available(unreadable) && legacy.Matches(applied) && applied.Calls == split.Calls,
            "legacy playback works without a readable capture device");
        device.State = applied with { InputReadFailed = false, Inputs = split.Inputs, InputRoute = split.InputRoute };
        restored = history.Undo(device);
        Check(restored.Route == split.Route && restored.InputRoute == split.InputRoute && device.InputWrites.Count == 0,
            "input availability changes cannot make a playback-only undo touch capture defaults");

        foreach (var broken in new[] {
            unreadable, split with { InputReadFailed = true },
            split with { Inputs = [desk, media, chat, usb with { Id = "replacement" }] },
            split with { InputRoute = split.InputRoute with { Console = null } },
            split with { InputRoute = split.InputRoute with { Media = null } },
            split with { InputRoute = split.InputRoute with { Calls = null } }
        })
        {
            device = new(broken);
            levels = new(.72f);
            history = new(levels);
            Error(() => history.ApplyProfile(device, broken, mixed), "capture preflight rejects an unsafe mixed switch");
            Check(!mixed.Available(broken) && device.InputWrites.Count == 0 && device.OutputWrites.Count == 0 &&
                levels.Writes.Count == 0, "unreadable, incomplete or missing microphones block all writes");
        }
        Check(!(mixed with { CallsMicrophone = b }).Available(split) &&
            !(mixed with { Playback = usb }).Available(split), "render and capture endpoint IDs cannot substitute for each other");

        device = new(split);
        levels = new(.72f);
        history = new(levels);
        applied = history.ApplyProfile(device, split, mixed);
        device.InputWrites.Clear();
        device.OutputWrites.Clear();
        foreach (var unavailable in new[] {
            applied with { InputReadFailed = true, Inputs = [], InputRoute = default },
            applied with { Inputs = [desk, chat, usb, media with { Id = "replacement" }] }
        })
        {
            device.State = unavailable;
            Error(() => history.Undo(device), "mixed undo waits for all original microphone IDs to be readable");
            Check(history.UnavailableReason(unavailable) != null && history.Preview(prefs, unavailable) == null &&
                device.InputWrites.Count == 0 && device.OutputWrites.Count == 0 && levels.Writes.Count == 1,
                "temporary input failure leaves output and volume untouched");
        }
        device.State = applied;
        Check(history.Undo(device).InputRoute == split.InputRoute && device.State.Route == split.Route,
            "reconnecting the original microphone allows a complete undo");

        applied = history.ApplyProfile(device, split, mixed);
        device.InputWrites.Clear();
        device.OutputWrites.Clear();
        int volumeWrites = levels.Writes.Count;
        device.State = applied with { InputRoute = applied.InputRoute with { Calls = media.Id } };
        Error(() => history.Undo(device), "mixed undo rechecks externally changed communications input");
        Check(device.InputWrites.Count == 0 && device.OutputWrites.Count == 0 && levels.Writes.Count == volumeWrites &&
            device.State.InputRoute.Calls == media.Id, "a manual microphone selection is never overwritten by undo");

        device = new(split);
        levels = new(.72f);
        history = new(levels);
        device.BeforeInput = (role, id) =>
        {
            if (role == Role.Multimedia && id == usb.Id) throw new IOException();
        };
        Error(() => history.ApplyProfile(device, split, mixed), "failure midway through capture changes is reported");
        Check(device.InputWrites.Contains(Role.Console) && device.State.InputRoute == split.InputRoute &&
            device.State.Route == split.Route && levels.Current == new EndpointLevel(.72f, false) &&
            history.UnavailableReason(device.State) != null, "capture failure restores prior routes and level without a new undo entry");

        device = new(split);
        device.BeforeInput = (role, id) =>
        {
            if (role != Role.Multimedia || id != usb.Id) return;
            device.State = device.State with { InputRoute = device.State.InputRoute with { Calls = media.Id } };
            throw new IOException();
        };
        Error(() => history.ApplyProfile(device, split, micOnly), "concurrent communications input change during a partial switch");
        Check(device.State.InputRoute == (split.InputRoute with { Calls = media.Id }) &&
            !device.InputWrites.Contains(Role.Communications), "recovery preserves another app's microphone selection");

        device = new(split);
        levels = new(.10f) { FailAfterWrite = true };
        history = new(levels);
        Error(() => history.ApplyProfile(device, split, mixed with { VolumeMode = VolumeMode.Set }),
            "a late volume error fails the entire profile");
        Check(device.InputWrites.Count > 0 && device.OutputWrites.Count > 0 &&
            device.State.InputRoute == split.InputRoute && device.State.Route == split.Route &&
            levels.Current == new EndpointLevel(.10f, false), "late volume failure rolls back capture and playback together");

        // Exercise the live command's write guard with simulated endpoints only.
        var outputTargets = LiveTargetsForFlow(split, false);
        var inputTargets = LiveTargetsForFlow(split, true);
        Check(outputTargets.Main == b && outputTargets.Calls != outputTargets.Main && outputTargets.Calls?.Id != split.Calls &&
            inputTargets.Main == usb && inputTargets.Calls?.Id != split.InputRoute.Calls,
            "the live check prefers unused endpoints and separate calls output");
        device = new(split) { CoupleInputs = true };
        var probe = new LiveRoutingProbe(device, split, mixed.OutputTarget(split), mixed.InputTarget(split));
        history = new();
        applied = history.ApplyProfile(probe, split, mixed with { VolumeMode = VolumeMode.Keep, VolumePercent = null });
        Check(probe.Matches(applied, true), "live guard accepts expected Windows coupling");
        device.InputWrites.Clear();
        device.State = applied with { InputRoute = applied.InputRoute with { Calls = media.Id } };
        probe.Recover(false);
        probe.Recover(true);
        Check(device.State.Route == split.Route && device.State.InputRoute.Calls == media.Id &&
            device.InputWrites.Count == 0 && !probe.Matches(device.State, false),
            "live recovery protects an unknown calls input from coupled writes while restoring output");
    }

    private static void TrayInputTests(string temp, Snapshot initial, Output mic, AudioProfile micOnly, AudioProfile linked)
    {
        var config = p with { Profiles = [micOnly, linked], Language = UiLanguage.English };
        var store = new SettingsStore(Path.ChangeExtension(temp, "tray-inputs.json"));
        store.Save(config);
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        var audio = new DuplexAudio(initial);
        using var controller = new Controller(audio, store, login);
        controller.Start();
        Button Item(string name)
        {
            controller.ShowMenu(new System.Drawing.Point(320, 360), config, audio.State);
            return controller.Menu!.Body.Children.OfType<Button>().Single(btn => AutomationProperties.GetName(btn) == name);
        }
        Click(Item(micOnly.Name));
        Check(audio.OutputWrites.Count == 0 && audio.State.InputRoute.Console == mic.Id &&
            ToastLabels(controller.Toast!).Contains(mic.Name), "tray announces the selected microphone");
        audio.State = audio.State with { Console = b.Id, Media = b.Id };
        Click(Item(Lang.T("UndoInputs")));
        Check(audio.State.InputRoute == initial.InputRoute && audio.State.Console == b.Id && audio.OutputWrites.Count == 0,
            "microphone-only undo keeps an external output selection");
        audio.State = initial;
        Click(Item(linked.Name));
        Check(linked.Matches(audio.State), "the tray applies linked calls roles for both flows");
        Click(Item(Lang.T("UndoAudio")));
        Check(audio.State.InputRoute == initial.InputRoute && audio.State.Route == initial.Route,
            "one tray action restores all six defaults");
        audio.State = initial with { Inputs = initial.Inputs.Where(d => d.Id != mic.Id).ToArray() };
        var disabled = Item(micOnly.Name + " (" + Lang.T("Offline") + ")");
        var help = AutomationProperties.GetHelpText(disabled);
        Check(!disabled.IsEnabled && help.Contains(mic.Name) && help.Contains(Lang.T("Microphone")),
            "a disconnected profile identifies the missing microphone and its role");
        controller.Menu!.Close();
        audio.State = initial;
        Click(Item(Lang.T("ProfileCycle")));
        Check(micOnly.Matches(audio.State) && audio.State.Route == initial.Route, "tray cycling starts on a reconnected profile");
    }
}
