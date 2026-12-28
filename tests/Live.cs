using System;
using System.Threading;
using System.Linq;
using Soritgil;

internal static class Live
{
    internal static void ListOutputs()
    {
        var state = new WindowsAudio().Read();
        Describe("Defaults", state);
        foreach (var device in state.Devices) Console.WriteLine($"  {device.Label}  ({device.Name})");
    }

    static void Describe(string stage, Snapshot state) =>
        Console.WriteLine($"{stage}: general={state.Find(state.Console)?.Label}, media={state.Find(state.Media)?.Label}, calls={state.Find(state.Calls)?.Label}");

    static Output[] ResolveTargets(Snapshot before, params string[] names)
    {
        if (Enum.GetValues<Role>().Any(r => string.IsNullOrWhiteSpace(before[r]) || before.Find(before[r]) == null))
            throw new InvalidOperationException("An original default is unavailable. No changes made.");

        Output Resolve(string name)
        {
            var matches = before.Devices.Where(d => d.Label == name).ToArray();
            if (string.IsNullOrWhiteSpace(name) || matches.Length != 1 || string.IsNullOrWhiteSpace(matches[0].Id))
                throw new ArgumentException("Each label must match exactly one connected output. No changes made.");
            return matches[0];
        }
        var targets = names.Select(Resolve).ToArray();
        if (targets.Select(d => d.Id).Distinct().Count() != targets.Length)
            throw new ArgumentException("Select different outputs. No changes made.");
        return targets;
    }

    internal static Output[] CycleTargets(Snapshot before, string first, string second, string original)
    {
        var targets = ResolveTargets(before, first, second, original);
        if (before.Console != targets[2].Id || before.Media != targets[2].Id)
            throw new InvalidOperationException("The last label must be the current console and media default. No changes made.");
        return targets;
    }

    static void Restore(IAudio audio, Snapshot before)
    {
        Switcher.Restore(audio, before);
        Thread.Sleep(500);
        var restored = audio.Read();
        Describe("Restored", restored);
        if (Enum.GetValues<Role>().Any(r => restored[r] != before[r]))
            throw new InvalidOperationException("Original default endpoints did not persist after restoration.");
    }

    // Explicit opt-in only. Use named outputs, never a guessed fallback.
    internal static void Profiles(string first, string second)
    {
        var audio = new WindowsAudio();
        var before = audio.Read();
        Describe("Before", before);
        var targets = ResolveTargets(before, first, second);
        var a = targets[0];
        var b = targets[1];
        WindowsAudio.CheckPolicyInterface();
        void Apply(string name, Output playback, Output? calls)
        {
            var current = audio.Read();
            var expectedCalls = calls?.Id ?? current.Calls;
            var after = Switcher.ApplyProfile(audio, current, new AudioProfile(name, playback, calls));
            Verify(after, playback.Id, expectedCalls);
            Thread.Sleep(350);
            var settled = audio.Read();
            Describe(name, settled);
            Verify(settled, playback.Id, expectedCalls);
        }
        try
        {
            Apply("Separate", a, b);
            Apply("Together", b, b);
            Apply("Keep calls", a, null);
            Apply("Swap", b, a);
        }
        finally
        {
            Restore(audio, before);
        }
        Console.WriteLine("Live profiles passed. All three original endpoint IDs verified.");
    }

    internal static void Run(string first, string second, string original)
    {
        var audio = new WindowsAudio();
        var before = audio.Read();
        var targets = CycleTargets(before, first, second, original);
        var prefs = new Preferences().WithDevices([targets[2], targets[0], targets[1]]);
        WindowsAudio.CheckPolicyInterface();
        Describe("Before", before);
        Console.WriteLine($"Initial peak {Meter.Peak(targets[2].Id):F4}");
        var snap = audio.Read();
        if (!before.Same(snap)) throw new InvalidOperationException("Outputs changed before the test. No changes made.");
        try
        {
            foreach (var d in targets)
            {
                if (prefs.Next(snap) != d.Id) throw new Exception("Unexpected cycle order.");
                var after = Switcher.Change(audio, snap, d.Id, false);
                Verify(after, d.Id, before.Calls);
                Console.WriteLine($"{DateTime.Now:HH:mm:ss} {d.Name} - console + multimedia OK, calls unchanged");
                var peaks = new float?[3];
                for (int n = 0; n < 60; n++)
                {
                    Thread.Sleep(100);
                    if (n < 6) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        var v = Meter.Peak(targets[k].Id);
                        if (v.HasValue) peaks[k] = Math.Max(peaks[k] ?? 0, v.Value);
                    }
                }
                snap = audio.Read();
                Verify(snap, d.Id, before.Calls);
                Console.WriteLine($"Peaks A {peaks[0]:F4}, B {peaks[1]:F4}, original {peaks[2]:F4}");
            }
        }
        finally
        {
            Restore(audio, before);
        }
    }
    static void Verify(Snapshot state, string general, string? calls)
    {
        if (state.Console != general || state.Media != general || state.Calls != calls) throw new Exception("Role check failed");
    }
}
