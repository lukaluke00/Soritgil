using System;
using System.Linq;
using Soritgil;

internal static partial class Checks
{
    public static void RouteHistoryTests()
    {
        static void ExpectFailure(Action command, string message, string description)
        {
            try { command(); }
            catch (InvalidOperationException ex) { Check(ex.Message == message, description); return; }
            throw new CheckFailure("Missing error: " + description);
        }

        var history = new RouteHistory();
        var split = state with { Media = c.Id };
        var sim = new Simulated(split) { Couple = true };
        ExpectFailure(() => history.Undo(sim), Lang.T("UndoEmpty"), "fresh session has no undo operation");
        var applied = Switcher.ApplyProfile(sim, split, new AudioProfile("Game", b, c));
        history.Record(split, applied);
        history.Record(applied, Switcher.Change(sim, applied, b.Id, false));
        sim.State = applied with { Devices = [x, c, b, a with { Name = "Renamed" }] };
        Check(history.UnavailableReason(sim.State) == null, "no-op and device rename preserve the last real switch");
        sim.Calls.Clear();
        Check(history.Undo(sim).Route == split.Route &&
            sim.Calls.SequenceEqual([Role.Console, Role.Multimedia, Role.Communications]),
            "undo restores split playback and independent calls despite Windows coupling");
        sim.Calls.Clear();
        ExpectFailure(() => history.Undo(sim), Lang.T("UndoEmpty"), "undo is consumed once");
        Check(sim.Calls.Count == 0, "repeated undo makes no writes");

        var callsOnly = applied with { Calls = a.Id };
        sim = new Simulated(callsOnly);
        history.Record(state, applied);
        history.Record(applied, callsOnly);
        Check(history.Undo(sim).Route == applied.Route && sim.Calls.SequenceEqual([Role.Communications]),
            "only the latest change is restored, including a calls-only profile");

        foreach (var external in new[] { applied with { Console = a.Id }, applied with { Media = a.Id }, callsOnly })
        {
            history.Record(state, applied);
            Check(history.UnavailableReason(applied) == null, "undo is available when the menu opens");
            sim = new Simulated(external);
            ExpectFailure(() => history.Undo(sim), Lang.T("UndoChanged"), "undo rechecks each role after opening the menu");
            Check(sim.Calls.Count == 0 && history.UnavailableReason(applied) != null,
                "external changes expire undo even if the defaults later match again");
        }

        history.Record(state, applied);
        sim = new Simulated(applied with { Devices = [a, b, c, x with { Id = "replacement" }] });
        ExpectFailure(() => history.Undo(sim), Lang.T("UndoUnavailable"), "same name cannot replace a disconnected calls ID");
        sim.State = applied with { Devices = [a, c, x] };
        ExpectFailure(() => history.Undo(sim), Lang.T("UndoUnavailable"), "missing current endpoint blocks an unsafe rollback");
        Check(sim.Calls.Count == 0, "all required endpoints are checked before writing");
        sim.State = applied;
        Check(history.Undo(sim).Route == state.Route, "reconnecting the original endpoint allows undo");
        history.Record(state, applied);
        history.Record(applied with { Calls = null }, state);
        Check(history.UnavailableReason(state) == Lang.T("UndoUnavailable"), "incomplete defaults cannot reuse stale undo");

        history.Record(state, applied);
        ExpectFailure(() => history.Undo(new UnreadableAudio()), Lang.T("RefreshError"),
            "failed preflight read hides system exception details");
        sim = new Simulated(applied) { Couple = true, Fail = true };
        ExpectFailure(() => history.Undo(sim), Lang.T("WindowsSwitchFailed") + " " + Lang.T("FailedRestored"),
            "failed undo reports the switch failure and successful recovery");
        Check(sim.State.Same(applied), "failed undo restores all applied roles");
        sim.Fail = false;
        Check(history.Undo(sim).Route == state.Route, "recovered undo can be retried");

        history.Record(state, applied);
        sim = new Simulated(applied);
        ExpectFailure(() => history.Undo(new IgnoredCalls(sim)), Lang.T("VerifyFailed") + " " + Lang.T("FailedRestored"),
            "unconfirmed undo is detected and rolled back");
        Check(sim.State.Same(applied), "ignored calls write does not leave playback half restored");
        ExpectFailure(() => history.Undo(new UnplugDuringSwitch(sim, [a, b, c])),
            Lang.T("LostDevice") + " " + Lang.T("FailedRestored"), "missing undo target triggers recovery");
        Check(sim.State.Route == applied.Route, "restore applied route after a disconnect during undo");
        sim.State = applied;
        ExpectFailure(() => history.Undo(new UnplugDuringSwitch(sim, [a, c])),
            Lang.T("LostDevice") + " " + Lang.T("Failed"), "missing target and rollback device report recovery failure");
        Check(history.UnavailableReason(applied) != null, "incomplete recovery invalidates history");
    }

    private sealed class UnreadableAudio : IAudio
    {
        public Snapshot Read() => throw new InvalidOperationException("Simulated private system detail");
        public void Set(Role role, string id) => throw new CheckFailure("Unexpected write after failed read");
    }

    private sealed class UnplugDuringSwitch(Simulated audio, Output[] remaining) : IAudio
    {
        public Snapshot Read() => audio.Read();
        public void Set(Role role, string id)
        {
            audio.Set(role, id);
            audio.State = audio.State with { Devices = remaining };
        }
    }
}
