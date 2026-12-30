using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Automation;
using System.Windows.Controls;
using Soritgil;

internal static partial class Checks
{
    private sealed class FakeLevels(float start, bool muted = false) : IEndpointVolume
    {
        internal EndpointLevel Current = new(start, muted);
        internal readonly List<(string Id, float Value)> Writes = [];
        internal int Reads;
        internal bool ReadFails, WriteFails, Ignore, FailAfterWrite;
        internal Action? BeforeWrite;
        internal Func<float, float>? Quantize;
        public EndpointLevel ReadLevel(string id)
        {
            Reads++;
            if (ReadFails) throw new IOException("Simulated private detail");
            return Current;
        }
        public void SetLevel(string id, float scalar)
        {
            Writes.Add((id, scalar));
            BeforeWrite?.Invoke();
            if (WriteFails) throw new IOException("Simulated private detail");
            if (!Ignore) Current = Current with { Scalar = Quantize?.Invoke(scalar) ?? scalar };
            if (FailAfterWrite)
            {
                FailAfterWrite = false;
                throw new IOException("Simulated private detail");
            }
        }
    }

    private sealed class ChangeOnRoute(Simulated device, FakeLevels levels) : IAudio
    {
        public Snapshot Read() => device.Read();
        public void Set(Role role, string id)
        {
            device.Set(role, id);
            if (role == Role.Console && id == b.Id) levels.Current = new(.80f, false);
        }
    }

    private static void VolumeRecoveryConflicts()
    {
        var quiet = new AudioProfile("Quiet", a, x, null, VolumeMode.Limit, 30);
        foreach (var manual in new[] { new EndpointLevel(.10f, false), new EndpointLevel(.30f, true) })
        {
            var sim = new Simulated(state);
            var levels = new FakeLevels(.90f) { FailAfterWrite = true };
            // After the partial write, a manual adjustment lands during the
            // recovery check of the current playback defaults.
            levels.BeforeWrite = () => sim.OnRead = () => levels.Current = manual;
            Error(() => new RouteHistory(levels).ApplyProfile(sim, state, quiet),
                "partial write during concurrent volume recovery");
            Check(levels.Current == manual && levels.Writes.SequenceEqual([(a.Id, .30f)]),
                "a new level or mute during route verification prevents a recovery increase");
        }

        foreach (bool pair in new[] { false, true })
        {
            var sim = new Simulated(state);
            var levels = new FakeLevels(.20f);
            var history = new RouteHistory(levels);
            history.ApplyProfile(sim, state, new AudioProfile("Loud", b, x, null, VolumeMode.Set, 60));
            var external = sim.State with { Console = c.Id, Media = pair ? c.Id : b.Id };
            sim.Calls.Clear();
            levels.Writes.Clear();
            levels.BeforeWrite = () => sim.State = external;
            Error(() => history.Undo(sim), "an external default changed during the undo volume reduction");
            Check(sim.Calls.Count == 0 && sim.State.Route == external.Route &&
                levels.Writes.SequenceEqual([(b.Id, .20f)]) && levels.Current.Scalar == .20f,
                "undo preserves the external console and media selections without raising volume");
        }

        Output mic = new("mic", "Mic"), other = new("other", "Other mic");
        var initial = state with { Inputs = [mic, other], InputRoute = new(mic.Id, mic.Id, mic.Id) };
        var mixed = new DuplexAudio(initial);
        var volume = new FakeLevels(.90f);
        var changed = initial with { InputRoute = initial.InputRoute with { Calls = other.Id } };
        volume.BeforeWrite = () => mixed.State = changed;
        Error(() => new RouteHistory(volume).ApplyProfile(mixed, initial,
            quiet with { Playback = b, Microphone = other }), "a mic changed while lowering the target volume");
        Check(mixed.OutputWrites.Count == 0 && mixed.InputWrites.Count == 0 && mixed.State.Same(changed),
            "a changed microphone stops the mixed profile before it writes any defaults");
    }

    private static void VolumeStepBoundaries()
    {
        foreach (var (percent, actual, display) in new[] { (30, .305f, 30.5), (30, .295f, 29.5), (0, .005f, .5) })
        {
            var sim = new Simulated(state);
            var levels = new FakeLevels(.90f) { Quantize = _ => actual };
            var quiet = new AudioProfile("Quiet", a, x, null, VolumeMode.Limit, percent);
            var history = new RouteHistory(levels);
            history.ApplyProfile(sim, state, quiet);
            var cycle = new ProfileCycle();
            cycle.Applied(quiet);
            Check(VolumeChange.Percent(levels.Current.Scalar) == display &&
                quiet.VolumeMatches(levels.Current) && (quiet with { VolumeMode = VolumeMode.Set }).VolumeMatches(levels.Current) &&
                cycle.Next(p.WithProfile(-1, quiet), sim.State, levels.Current) == null,
                "half-point hardware steps display their actual value and count as active after a verified write");
        }
        var target = new AudioProfile("Set", a, x, null, VolumeMode.Set, 30);
        Check(!target.VolumeMatches(new EndpointLevel(.2949f, false)) &&
            !(target with { VolumeMode = VolumeMode.Limit }).VolumeMatches(new EndpointLevel(.3051f, false)),
            "values just outside the half-point tolerance stay distinct");
    }

    public static void ProfileVolumeTests(string temp)
    {
        VolumeRecoveryConflicts();
        VolumeStepBoundaries();
        var keep = new AudioProfile("Gaming", b, c);
        var limit = keep with { VolumeMode = VolumeMode.Limit, VolumePercent = 35 };
        var exact = limit with { Name = "Movie", VolumeMode = VolumeMode.Set, VolumePercent = 60 };
        var prefs = p.WithAlias(a.Id, "Desk").WithAlias(b.Id, "Headphones").WithAlias(x.Id, "Voice")
            .WithProfile(-1, limit).WithProfile(-1, exact) with { Language = UiLanguage.English };
        var path = Path.ChangeExtension(temp, "volume.json");
        var store = new SettingsStore(path);
        store.Save(prefs);
        var saved = File.ReadAllText(path);
        Check(store.Load()!.Profiles.SequenceEqual(prefs.Profiles) && !saved.Contains("VolumeLabel"),
            "volume modes and values round-trip without localized labels");
        var json = JsonNode.Parse(saved)!.AsObject();
        foreach (var item in json["Profiles"]!.AsArray())
        {
            item!.AsObject().Remove("VolumeMode");
            item.AsObject().Remove("VolumePercent");
        }
        File.WriteAllText(path, json.ToJsonString());
        Check(store.Load()!.Profiles.All(profile => profile.VolumeMode == VolumeMode.Keep && profile.VolumePercent == null),
            "profiles from earlier versions never opt in to volume changes");
        foreach (var bad in new[] { keep with { VolumePercent = 50 }, limit with { VolumePercent = null },
            limit with { VolumePercent = -1 }, exact with { VolumePercent = 101 }, exact with { VolumeMode = (VolumeMode)77 } })
            Error(() => store.Save(p.WithProfile(-1, bad)), "malformed profile volume rejected before saving");
        store.Save(prefs);

        var sim = new Simulated(state);
        var levels = new FakeLevels(.72f, true);
        var history = new RouteHistory(levels);
        var after = history.ApplyProfile(sim, state, keep);
        Check(levels.Reads == 0 && levels.Writes.Count == 0, "keep mode never reads or writes endpoint volume");
        Check(history.Preview(prefs, after) is { } summary && summary.Contains("Desk") && summary.Contains("Voice"),
            "undo preview uses current aliases for the previous playback and calls outputs");
        history.Undo(sim);
        bool loweredBeforeRouting = false;
        levels.BeforeWrite = () => loweredBeforeRouting = sim.State.Route == state.Route;
        after = history.ApplyProfile(sim, state, limit);
        Check(loweredBeforeRouting && levels.Writes.SequenceEqual([(b.Id, .35f)]) && levels.Current.Muted,
            "limit lowers only playback before switching, with mute preserved");
        Check(history.Preview(prefs, after) is { } combo && combo.Contains("Headphones") && combo.Contains("72%"),
            "combined undo names the device whose volume will be restored");
        levels.ReadFails = true;
        sim.Calls.Clear();
        Check(history.UnavailableReason(after) == Lang.T("VolumeReadFailed") && history.Preview(prefs, after) == null,
            "temporary volume read failure is distinct from manual volume changes");
        Error(() => history.Undo(sim), "combined undo pauses when volume cannot be read");
        Check(sim.Calls.Count == 0 && levels.Writes.Count == 1, "unreadable level leaves both devices and undo untouched");
        levels.ReadFails = false;
        history.Undo(sim);
        Check(sim.State.Route == state.Route && levels.Current == new EndpointLevel(.72f, true) && loweredBeforeRouting,
            "undo restores the previous route before increasing the old destination level");
        levels.Current = new(.24f, false);
        levels.Writes.Clear();
        after = history.ApplyProfile(sim, state, limit);
        Check(levels.Writes.Count == 0 && levels.Current.Scalar == .24f, "limit never increases a quieter device");
        history.ApplyProfile(sim, after, limit);
        Check(history.Undo(sim).Route == state.Route, "unchanged route and level do not overwrite undo");
        after = history.ApplyProfile(sim, state, exact);
        Check(!loweredBeforeRouting && levels.Current.Scalar == .60f, "explicit volume can increase only after routing succeeds");
        levels.Current = new(.27f, false);
        history.Undo(sim);
        Check(history.KeptManualLevel && levels.Current.Scalar == .27f && sim.State.Route == state.Route,
            "manual volume change wins over undo while outputs are restored");
        after = history.ApplyProfile(sim, state, exact);
        levels.Current = new(.60f, true);
        history.Undo(sim);
        Check(levels.Current == new EndpointLevel(.60f, true) && history.KeptManualLevel, "manual mute change is preserved");

        sim.State = after;
        var only = history.ApplyProfile(sim, after, limit);
        Check(history.VolumeOnly && only.Route == after.Route && levels.Current.Scalar == .35f,
            "another profile on the same outputs can change volume alone");
        levels.ReadFails = true;
        Check(history.UnavailableReason(only) == Lang.T("VolumeReadFailed"), "volume-only read failure can be retried");
        levels.ReadFails = false;
        Check(history.Undo(sim).Route == after.Route && levels.Current.Scalar == .60f,
            "volume-only undo restores the previous level");
        history.ApplyProfile(sim, after, limit);
        levels.Current = new(.31f, false);
        Error(() => history.Undo(sim), "volume-only undo blocked after external adjustment");
        Check(levels.Current.Scalar == .31f, "blocked undo never writes over the manual adjustment");
        Check(limit.VolumeMatches(levels.Current) && !exact.VolumeMatches(levels.Current),
            "active profile indicators account for set and limit levels");
        var split = state with { Media = c.Id };
        history.Record(split, after);
        Check(history.Preview(prefs, after)!.Contains(c.Label), "preview includes a distinct multimedia endpoint");
        Check(history.Preview(prefs, state) == null, "no stale preview after external routing changes");

        sim = new Simulated(state);
        levels = new FakeLevels(.63f) { ReadFails = true };
        history = new RouteHistory(levels);
        Error(() => history.ApplyProfile(sim, state, limit), "missing volume control blocks profile before routing");
        Check(sim.Calls.Count == 0 && levels.Writes.Count == 0, "volume read failure changes nothing");
        levels.ReadFails = false;
        Error(() => history.ApplyProfile(sim, state, limit with { Calls = new("missing", "Chat") }), "offline calls rejected before changing volume");
        Check(levels.Writes.Count == 0, "offline profile makes no volume writes");
        levels.Ignore = true;
        Error(() => history.ApplyProfile(sim, state, limit), "unconfirmed reduction blocks routing");
        Check(sim.Calls.Count == 0, "no switch to unexpectedly loud device");
        levels.Ignore = false;
        sim.Fail = true;
        Error(() => history.ApplyProfile(sim, state, limit), "route failure after reducing volume is detected");
        Check(sim.State.Route == state.Route && levels.Current.Scalar == .63f, "route failure restores level and all outputs");
        sim.Fail = false;
        levels.Current = new(.22f, false);
        levels.WriteFails = true;
        Error(() => history.ApplyProfile(sim, state, exact), "volume error after routing is detected");
        Check(sim.State.Route == state.Route && levels.Current.Scalar == .22f, "volume error rolls back the route");
        levels.WriteFails = false;
        levels.FailAfterWrite = true;
        Error(() => history.ApplyProfile(sim, state, exact), "partially applied volume detected");
        Check(sim.State.Route == state.Route && levels.Current.Scalar == .22f, "restore a partial write without disturbing mute");
        levels.Quantize = scalar => scalar == .59f ? .60f : scalar;
        Error(() => history.ApplyProfile(sim, state, exact with { VolumePercent = 59 }), "detect an out-of-range hardware step");
        Check(sim.State.Route == state.Route && levels.Current.Scalar == .22f, "roll back a hardware step using confirmed readback");
        levels.Writes.Clear();
        levels.Current = new(.90f, false);
        levels.Quantize = scalar => scalar == .30f ? .29f : scalar;
        Error(() => history.ApplyProfile(sim, state, new AudioProfile("Quiet", a, x, null, VolumeMode.Limit, 30)),
            "ambiguous reduction just after a level write rejects the profile");
        Check(levels.Current.Scalar == .29f && levels.Writes.SequenceEqual([(a.Id, .30f)]),
            "failure recovery never raises a concurrent 29 percent change back to 90 percent");
        levels.Current = new(.22f, false);
        levels.Quantize = null;
        levels.Writes.Clear();
        Error(() => history.ApplyProfile(new ChangeOnRoute(sim, levels), state, limit), "detect external volume reset while routing to a quiet device");
        Check(sim.State.Route == state.Route && levels.Writes.Count == 0 && levels.Current.Scalar == .80f,
            "roll back the route without writing over external volume");
        levels.Current = new(.22f, false);
        foreach (var percent in new[] { 0, 100 })
        {
            history.ApplyProfile(sim, state, exact with { VolumePercent = percent });
            Check(levels.Current == new EndpointLevel(percent / 100f, false), "zero and full scale preserve mute state");
            history.Undo(sim);
        }

        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        using var controller = new Controller(sim, store, login, levels);
        controller.Start();
        controller.ApplyProfile(exact, prefs);
        Check(ToastLabels(controller.Toast!).Any(t => t.Contains("60%")), "notification shows the confirmed playback level");
        var main = OpenSettings(controller);
        Check(main.UndoPreview.Text.Contains("Desk") && main.UndoPreview.Text.Contains("22%"), "settings preview shows outputs and volume");
        controller.ShowMenu(new System.Drawing.Point(300, 250), prefs, sim.State);
        var undo = controller.Menu!.Body.Children.OfType<Button>().Single(b => AutomationProperties.GetName(b) == Lang.T("Undo"));
        Check(AutomationProperties.GetHelpText(undo) == main.UndoPreview.Text, "tray and settings expose identical undo details");
        Click(undo);
        Check(sim.State.Route == state.Route && levels.Current.Scalar == .22f && main.UndoPreview.Text == "",
            "tray undo consumes the combined preview");
        Check(File.ReadAllText(path) == saved, "profile activation never persists volume or route history");
        Click(main.Cancel);
    }
}
