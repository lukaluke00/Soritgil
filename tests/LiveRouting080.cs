using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Soritgil;

internal static partial class Checks
{
    // Only invoked by the explicit live command. No volume service, endpoint labels or system error details.
    public static void LiveRouting080()
    {
        try { RunLiveRouting(new WindowsAudio()); }
        catch (CheckFailure) { throw; }
        catch { throw new CheckFailure("Live routing preflight failed. No changes requested."); }
    }

    private static (Output? Main, Output? Calls) LiveTargetsForFlow(Snapshot before, bool input)
    {
        string flow = input ? "input" : "output";
        var route = input ? before.InputRoute : before.Route;
        var devices = input ? before.Inputs : before.Devices;
        if (input && before.InputReadFailed || !route.Complete ||
            Enum.GetValues<Role>().Any(r => !devices.Any(d => d.Id == route[r])))
        {
            Console.WriteLine($"SKIP {flow} routing: incomplete or unreadable defaults.");
            return default;
        }
        if (devices.Any(d => string.IsNullOrWhiteSpace(d.Id)) || devices.Select(d => d.Id).Distinct().Count() != devices.Length)
        {
            Console.WriteLine($"SKIP {flow} routing: ambiguous endpoints.");
            return default;
        }
        var main = devices.Where(d => d.Id != route.Console)
            .OrderBy(d => d.Id == route.Media).ThenBy(d => d.Id == route.Calls).FirstOrDefault();
        if (main == null)
        {
            Console.WriteLine($"SKIP {flow} routing: no alternate endpoint.");
            return default;
        }
        // Exercise separate playback and calls. When only one alternate mic exists,
        // use it for both capture roles so the communications input also changes.
        var calls = devices.Where(d => d.Id != main.Id || input)
            .OrderBy(d => d.Id == route.Calls).ThenBy(d => d.Id == main.Id).First();
        return (main, calls);
    }

    private static void RunLiveRouting(IAudio audio)
    {
        var before = audio.Read();
        var outputs = LiveTargetsForFlow(before, false);
        var inputs = LiveTargetsForFlow(before, true);
        if (outputs.Main == null && inputs.Main == null) return;
        WindowsAudio.CheckPolicyInterface();
        var profile = new AudioProfile("Live", outputs.Main, outputs.Calls,
            Microphone: inputs.Main, CallsMicrophone: inputs.Calls);
        var probe = new LiveRoutingProbe(audio, before,
            outputs.Main == null ? null : new OutputRoute(outputs.Main.Id, outputs.Main.Id, outputs.Calls!.Id),
            inputs.Main == null ? null : new OutputRoute(inputs.Main.Id, inputs.Main.Id, inputs.Calls!.Id));
        var current = probe.Read();
        if (!probe.Matches(current, false) || !profile.Available(current))
            throw new CheckFailure("Live routing preflight changed. No changes requested.");

        bool passed = false;
        try
        {
            var history = new RouteHistory();
            var applied = history.ApplyProfile(probe, current, profile);
            Thread.Sleep(350);
            if (probe.Matches(applied, true) && probe.Matches(probe.Read(), true))
            {
                var undone = history.Undo(probe);
                Thread.Sleep(350);
                passed = probe.Matches(undone, false) && probe.Matches(probe.Read(), false);
            }
        }
        catch { /* Verify and recover below without disclosing device details. */ }
        finally
        {
            probe.Recover(false);
            probe.Recover(true);
            bool restored;
            try { Thread.Sleep(350); restored = probe.Matches(probe.Read(), false); }
            catch { restored = false; }
            if (!restored)
                throw new CheckFailure("RESTORE NOT VERIFIED. Check Windows playback and microphone defaults. External changes may remain.");
        }
        if (!passed) throw new CheckFailure("Live routing check failed. Original tested defaults verified.");
        if (outputs.Main != null) Console.WriteLine("PASS output routing: split playback and calls, undo and restoration verified.");
        if (inputs.Main != null) Console.WriteLine("PASS input routing: microphone and calls, undo and restoration verified.");
    }

    private sealed class LiveRoutingProbe(IAudio source, Snapshot before, OutputRoute? output, OutputRoute? input) : IAudio
    {
        private readonly HashSet<(bool Input, Role Role, string Id)> requested = [];
        public Snapshot Read() => source.Read();
        public void Set(Role role, string id) => Write(false, role, id);
        public void SetInput(Role role, string id) => Write(true, role, id);

        internal bool Matches(Snapshot state, bool applied) =>
            (output == null || state.Route == (applied ? output.Value : before.Route) &&
                Enum.GetValues<Role>().All(r => state.Find(state.Route[r]) != null)) &&
            (input == null || !state.InputReadFailed && state.InputRoute == (applied ? input.Value : before.InputRoute) &&
                Enum.GetValues<Role>().All(r => state.FindInput(state.InputRoute[r]) != null));

        private void Write(bool capture, Role role, string id)
        {
            var original = capture ? before.InputRoute : before.Route;
            var target = capture ? input : output;
            if (target == null || id != original[role] && id != target.Value[role]) throw new InvalidOperationException();
            var state = Read();
            var route = capture ? state.InputRoute : state.Route;
            var devices = capture ? state.Inputs : state.Devices;
            // A console write may move other roles. Stop the entire flow if any
            // role now belongs to another app, including during automatic rollback.
            if (capture && state.InputReadFailed || !devices.Any(d => d.Id == id) ||
                Enum.GetValues<Role>().Any(r => route[r] == null || route[r] != original[r] &&
                    !requested.Contains((capture, r, route[r]!)) && !requested.Contains((capture, Role.Console, route[r]!))))
                throw new InvalidOperationException();
            requested.Add((capture, role, id));
            if (capture) source.SetInput(role, id);
            else source.Set(role, id);
        }

        internal void Recover(bool capture)
        {
            if ((capture ? input : output) == null) return;
            var original = capture ? before.InputRoute : before.Route;
            foreach (var role in Enum.GetValues<Role>())
            {
                try
                {
                    var current = Read();
                    var route = capture ? current.InputRoute : current.Route;
                    if (route[role] != original[role]) Write(capture, role, original[role]!);
                }
                catch { /* Other roles may still be recoverable. The final read is mandatory. */ }
            }
        }
    }
}
