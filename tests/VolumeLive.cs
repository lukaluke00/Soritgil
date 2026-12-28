using System;
using System.Linq;
using System.Threading;
using Soritgil;

// Explicit --live-volume only. Do not print endpoint names, IDs or system errors.
internal static class VolumeLive
{
    public static void Run()
    {
        try { Test(); }
        catch (CheckFailure) { throw; }
        catch { throw new CheckFailure("Live volume preflight failed. No test changes requested."); }
    }

    private static void Test()
    {
        var audio = new WindowsAudio();
        var levels = new WindowsEndpointVolume();
        var original = audio.Read();
        if (!original.Route.Complete || !original.Route.Connected(original))
        {
            Console.WriteLine("SKIP live volume: incomplete defaults.");
            return;
        }
        var roles = Enum.GetValues<Role>();
        var initial = roles.Select(r => original[r]!).Distinct().ToDictionary(id => id, levels.ReadLevel);
        int ceiling = (int)Math.Floor(initial.Values.Min(v => v.Scalar) * 100);
        if (initial.Values.Any(v => v.Muted) || ceiling < 16)
        {
            Console.WriteLine("SKIP live volume: an active output is muted or too quiet.");
            return;
        }

        // Prefer a small reduction. Louder alternatives must be lowered by Limit
        // before the first route change. Never start by turning up a quiet device.
        var candidates = original.Devices.Where(d => !initial.ContainsKey(d.Id)).Select(d =>
        {
            EndpointLevel level;
            try { level = levels.ReadLevel(d.Id); }
            catch { level = default; }
            int reduced = (int)Math.Round(level.Scalar * 100) - 4;
            int safe = reduced <= Math.Min(ceiling, 65) ? reduced : Math.Min(ceiling, 35);
            return (Device: d, Level: level, Limit: safe, Reduction: level.Scalar * 100 - safe);
        }).Where(c => !c.Level.Muted && c.Limit >= 12 && c.Reduction >= 3)
            .OrderBy(c => c.Reduction > 5).ThenBy(c => c.Level.Scalar).ToArray();
        bool alternate = candidates.Length != 0;
        if (!alternate && original.Console != original.Media)
        {
            Console.WriteLine("SKIP live volume: no safe alternate for split defaults.");
            return;
        }
        var target = alternate ? candidates[0].Device : original.Find(original.Console)!;
        if (alternate) initial.Add(target.Id, candidates[0].Level);
        else Console.WriteLine("SKIP live routing: checking volume on the current output only.");
        var baseline = initial[target.Id];
        int limit = alternate ? candidates[0].Limit : (int)Math.Round(baseline.Scalar * 100) - 4;
        int exact = limit - 3;
        var calls = alternate ? target : original.Find(original.Calls)!;
        var expected = new OutputRoute(target.Id, target.Id, calls.Id);
        var probe = new VolumeProbe(levels, target.Id, baseline);
        bool OriginalState()
        {
            var now = audio.Read();
            return original.Route == now.Route && initial.All(pair => now.Find(pair.Key) != null &&
                Same(levels.ReadLevel(pair.Key), pair.Value));
        }
        void Verify(int percent)
        {
            Thread.Sleep(100);
            if (audio.Read().Route != expected || !At(levels.ReadLevel(target.Id), percent))
                throw new CheckFailure("Live volume profile verification failed.");
        }
        if (!OriginalState()) throw new CheckFailure("Live volume preflight changed. No changes made.");
        bool passed = false;
        try
        {
            // Keep the first undo while a second, volume-only profile is tested.
            // This requires just one round trip between physical outputs.
            var routing = new RouteHistory(probe);
            var adjusting = new RouteHistory(probe);
            var limited = routing.ApplyProfile(audio, original,
                new AudioProfile("Limit", target, calls, null, VolumeMode.Limit, limit));
            Verify(limit);
            adjusting.ApplyProfile(audio, limited, new AudioProfile("Set", target, calls, null, VolumeMode.Set, exact));
            Verify(exact);
            adjusting.Undo(audio);
            Verify(limit);
            routing.Undo(audio);
            Thread.Sleep(150);
            passed = OriginalState();
        }
        catch { /* Always verify and recover below, without logging system details. */ }
        finally
        {
            try
            {
                var current = audio.Read();
                // Leave changes to unrelated endpoints alone.
                if (current.Route != original.Route && roles.All(r =>
                    current[r] == null || current[r] == target.Id || initial.ContainsKey(current[r]!)))
                    Switcher.Restore(audio, original);
            }
            catch { /* Still try to recover the scalar independently. */ }
            try
            {
                var current = levels.ReadLevel(target.Id);
                // Do not raise an alternate's volume while it is still routed.
                if ((!alternate || audio.Read().Route == original.Route) && !Same(current, baseline) &&
                    !current.Muted && Same(current, probe.LastWrite))
                    levels.SetLevel(target.Id, baseline.Scalar);
            }
            catch { /* The final read below decides whether recovery succeeded. */ }
            bool restored;
            try { restored = OriginalState(); } catch { restored = false; }
            if (!restored) throw new CheckFailure("RESTORE NOT VERIFIED. Check Windows outputs, volume and mute.");
        }
        if (!passed) throw new CheckFailure("Live volume check failed. Original roles, volume and mute verified.");
        Console.WriteLine("Live Limit, Set and undo passed. Original roles, volume and mute verified.");
    }

    private static bool Same(EndpointLevel current, EndpointLevel initial) =>
        current.Muted == initial.Muted && Math.Abs(current.Scalar - initial.Scalar) < 0.0001f;

    private static bool At(EndpointLevel current, int percent) =>
        !current.Muted && Math.Abs(current.Scalar * 100 - percent) <= 0.51f;

    // Remember actual hardware steps so a failed verification can still be
    // recovered without overwriting a later adjustment made outside this test.
    private sealed class VolumeProbe(IEndpointVolume levels, string targetId, EndpointLevel initial) : IEndpointVolume
    {
        private readonly float ceiling = initial.Scalar;
        private readonly bool muted = initial.Muted;
        public EndpointLevel LastWrite { get; private set; } = initial;
        public EndpointLevel ReadLevel(string id) => levels.ReadLevel(id);

        public void SetLevel(string id, float scalar)
        {
            if (id != targetId || scalar > ceiling || !Same(ReadLevel(id), LastWrite))
                throw new InvalidOperationException();
            LastWrite = new(scalar, muted);
            levels.SetLevel(id, scalar);
            LastWrite = ReadLevel(id);
        }
    }
}
