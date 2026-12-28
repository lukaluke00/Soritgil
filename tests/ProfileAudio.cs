using System.Linq;
using Soritgil;

internal static partial class Checks
{
    public static void ProfileAudio()
    {
        var profile = new AudioProfile("Game", b with { Name = "Old playback name" }, c with { Name = "Old calls name" });
        var sim = new Simulated(state) { Couple = true };
        var after = Switcher.ApplyProfile(sim, state, profile);
        Check(after.Console == b.Id && after.Media == b.Id && after.Calls == c.Id,
            "profile routes playback and calls by ID despite renamed devices and coupled roles");
        sim.Calls.Clear();
        Switcher.ApplyProfile(sim, after, profile);
        Check(sim.Calls.Count == 0, "reapplying an active profile makes no writes");

        after = Switcher.ApplyProfile(sim, after, profile with { Calls = b });
        Check(after.Calls == b.Id && sim.Calls.SequenceEqual([Role.Communications]),
            "profile can share the playback device and change only calls");
        after = Switcher.ApplyProfile(sim, after, new AudioProfile("Desk", a, null));
        Check(after.Console == a.Id && after.Media == a.Id && after.Calls == b.Id,
            "keep calls restores the previous communications endpoint on coupled systems");

        sim = new Simulated(state);
        var offline = profile with { Calls = c with { Id = "missing" } };
        Error(() => Switcher.ApplyProfile(sim, state, offline), "profile rejects offline calls even when the name matches");
        Check(sim.Calls.Count == 0, "offline calls block playback writes");
        offline = profile with { Playback = b with { Id = "missing" } };
        Error(() => Switcher.ApplyProfile(sim, state, offline), "profile rejects offline playback");
        Check(sim.Calls.Count == 0, "offline playback blocks calls writes");

        sim = new Simulated(state) { Couple = true, Fail = true };
        Error(() => Switcher.ApplyProfile(sim, state, profile), "profile reports a partial playback failure");
        Check(sim.State.Same(state) && sim.Calls.Contains(Role.Communications),
            "profile rollback restores calls changed implicitly by Windows");

        sim = new Simulated(state);
        Error(() => Switcher.ApplyProfile(new IgnoredCalls(sim), state, profile), "profile detects unconfirmed calls changes");
        Check(sim.State.Same(state) && sim.Calls.Contains(Role.Multimedia),
            "failed communications verification rolls back both playback roles");

        foreach (bool coupled in new[] { false, true })
        {
            sim = new Simulated(state) { Couple = coupled };
            Error(() => Switcher.Change(new ConcurrentCalls(sim), state, b.Id, false),
                "a partial failure after an external calls change is reported");
            Check(sim.State.Route == (state with { Calls = c.Id }).Route &&
                (coupled || !sim.Calls.Contains(Role.Communications)),
                "recovery restores playback while preserving an external calls selection");
        }
    }

    private sealed class ConcurrentCalls(Simulated audio) : IAudio
    {
        public Snapshot Read() => audio.Read();
        public void Set(Role role, string id)
        {
            if (role == Role.Multimedia)
            {
                audio.State = audio.State with { Calls = c.Id };
                throw new System.IO.IOException();
            }
            audio.Set(role, id);
        }
    }

    private sealed class IgnoredCalls(Simulated audio) : IAudio
    {
        public Snapshot Read() => audio.Read();
        public void Set(Role role, string id)
        {
            if (role != Role.Communications) audio.Set(role, id);
        }
    }
}
