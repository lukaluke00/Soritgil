using System;
using System.IO;
using System.Linq;
using Soritgil;

internal static partial class Checks
{
    private sealed class InterruptedCapture(DuplexAudio audio) : IAudio
    {
        internal int Failures;
        internal int FailedReads;
        internal bool ThrowOnFailure;
        internal Action? DuringFailure;

        public Snapshot Read()
        {
            if (Failures == 0) return audio.Read();
            FailedReads++;
            if (--Failures == 0) DuringFailure?.Invoke();
            if (ThrowOnFailure) throw new IOException("Simulated private detail");
            return audio.State with { InputReadFailed = true, Inputs = [], InputRoute = default };
        }

        public void Set(Role role, string id) => audio.Set(role, id);
        public void SetInput(Role role, string id) => audio.SetInput(role, id);
    }

    public static void Recovery090Tests()
    {
        static string Failure(Action action)
        {
            try { action(); }
            catch (InvalidOperationException ex) { return ex.Message; }
            throw new CheckFailure("Expected a simulated audio failure.");
        }

        Output desktop = new("desk", "Desk mic"), headset = new("headset", "Headset mic"),
            other = new("other", "External mic");
        var initial = state with
        {
            Inputs = [desktop, headset, other], InputRoute = new(desktop.Id, desktop.Id, desktop.Id)
        };
        var mic = new AudioProfile("Voice", null, null, Microphone: headset);
        string Message(string status) => Lang.T("InputFailed") + " " + Lang.T(status);
        foreach (int count in new[] { 1, 2, 3, 4 })
        {
            var device = new DuplexAudio(initial);
            var fault = new InterruptedCapture(device) { ThrowOnFailure = count == 4 };
            device.BeforeInput = (_, id) => { if (id == headset.Id) fault.Failures = count; };
            string error = Failure(() => Switcher.ApplyProfile(fault, initial, mic));
            Check(error == Message("AudioRetained") && device.State.Same(initial) &&
                device.InputWrites.SequenceEqual([Role.Console, Role.Console]) && device.OutputWrites.Count == 0,
                $"after {count} failed reads, restore the changed mic once and verify all roles");
        }

        foreach (bool externalDefault in new[] { true, false })
        {
            var device = new DuplexAudio(initial) { CoupleInputs = !externalDefault };
            var fault = new InterruptedCapture(device);
            device.BeforeInput = (_, id) => { if (id == headset.Id) fault.Failures = 3; };
            fault.DuringFailure = () => device.State = device.State with
            {
                InputRoute = externalDefault ? device.State.InputRoute with { Console = other.Id } :
                    device.State.InputRoute with { Calls = other.Id }
            };
            string error = Failure(() => Switcher.ApplyProfile(fault, initial, mic));
            var expected = externalDefault ? initial.InputRoute with { Console = other.Id } :
                initial.InputRoute with { Calls = other.Id };
            Check(error == Message("Failed") && device.State.InputRoute == expected &&
                (!externalDefault || device.InputWrites.Count == 1),
                "recovery preserves external choices, including coupled communications");
        }

        var mixed = mic with { Playback = b };
        var sim = new DuplexAudio(initial);
        var blocked = new InterruptedCapture(sim);
        sim.BeforeInput = (_, _) => blocked.Failures = int.MaxValue;
        string message = Failure(() => Switcher.ApplyProfile(blocked, initial, mixed));
        Check(message == Message("RecoveryUnverified") && blocked.FailedReads < 20 &&
            sim.InputWrites.Count == 1 && sim.State.Route == initial.Route,
            "persistent capture read failure stops blind mic writes, restores outputs and reports uncertainty");

        var levels = new FakeLevels(.10f) { FailAfterWrite = true };
        sim = new DuplexAudio(initial);
        blocked = new InterruptedCapture(sim);
        levels.BeforeWrite = () => blocked.Failures = int.MaxValue;
        var loud = mixed with { VolumeMode = VolumeMode.Set, VolumePercent = 20 };
        message = Failure(() => new RouteHistory(levels).ApplyProfile(blocked, initial, loud));
        Check(message.Contains(Lang.T("RecoveryUnverified")) && !message.Contains(Lang.T("AudioRetained")) &&
            sim.State.Route == initial.Route && levels.Current == new EndpointLevel(.10f, false),
            "a late volume failure cannot report complete recovery while microphones are unreadable");

        var history = new RouteHistory();
        sim = new DuplexAudio(initial);
        var applied = history.ApplyProfile(sim, initial, mixed);
        Check(history.Preview(p, Snapshot.Empty) == null &&
            history.UnavailableReason(Snapshot.Empty) == Lang.T("RefreshError"),
            "tray preview reports a refresh failure without showing stale defaults");
        history.Observe(Snapshot.Empty);
        Check(history.Preview(p, applied) != null && history.Undo(sim).Same(initial),
            "after the next confirmed read the original mixed undo still works");

        applied = history.ApplyProfile(sim, initial, mixed);
        _ = history.Preview(p, Snapshot.Empty);
        sim.State = applied with { Calls = c.Id };
        sim.InputWrites.Clear();
        sim.OutputWrites.Clear();
        Check(Failure(() => history.Undo(sim)) == Lang.T("UndoChanged") &&
            sim.InputWrites.Count == 0 && sim.OutputWrites.Count == 0,
            "a confirmed external change after a failed refresh still expires undo");
    }
}
