namespace Soritgil;

internal static partial class Switcher
{
    // Reuse role-by-role verification and coupled-default recovery for capture endpoints.
    private sealed class Capture(IAudio audio) : IAudio
    {
        public Snapshot Read()
        {
            var state = audio.Read();
            if (ReferenceEquals(state, Snapshot.Empty) || state.InputReadFailed)
                throw new InvalidOperationException(T("InputReadFailed"));
            return state.ForInput();
        }

        public void Set(Role role, string id) => audio.SetInput(role, id);
    }

    internal static Snapshot RouteBoth(IAudio audio, Snapshot before, OutputRoute outputs, OutputRoute? inputs,
        bool trackOutputs = true)
    {
        if (inputs is not { } target) return Route(audio, before, outputs);
        var capture = before.ForInput();
        if (before.InputReadFailed || !capture.Route.Complete || !capture.Route.Connected(capture) ||
            !target.Complete || !target.Connected(capture))
            throw new InvalidOperationException(T("InputUnavailable"));

        bool switchOutputs = outputs != before.Route;
        if (switchOutputs) Route(audio, before, outputs);
        bool captureComplete = false;
        try
        {
            var current = audio.Read();
            if (current.InputReadFailed || current.InputRoute != before.InputRoute ||
                !before.InputRoute.Connected(current.ForInput()) ||
                (trackOutputs && (current.Route != outputs || !outputs.Connected(current))))
                throw new InvalidOperationException();
            Route(new Capture(audio), current.ForInput(), target);
            captureComplete = true;
            var after = audio.Read();
            if (after.InputReadFailed || after.InputRoute != target || !target.Connected(after.ForInput()) ||
                (trackOutputs && (after.Route != outputs || !outputs.Connected(after))))
                throw new InvalidOperationException();
            return after;
        }
        catch (Exception ex)
        {
            // A failed single-flow switch has already tried its own rollback.
            var recovery = RecoverProfile(audio, before, outputs, target, captureComplete, trackOutputs);
            throw new InvalidOperationException(T("InputFailed") + " " + recovery, ex);
        }
    }

    internal static string RecoverProfile(IAudio audio, Snapshot before, OutputRoute outputs, OutputRoute? inputs,
        bool captureComplete = true, bool trackOutputs = true)
    {
        static void Recover(IAudio device, Snapshot original, OutputRoute expected)
        {
            if (original.Route == expected) return;
            try
            {
                Restore(device, original, (role, value) => value != original[role] && value != expected[role]);
            }
            catch { /* still recover the other flow and check both together below */ }
        }

        if (captureComplete && inputs is { } target) Recover(new Capture(audio), before.ForInput(), target);
        if (trackOutputs) Recover(audio, before, outputs);
        Snapshot final;
        try { final = audio.Read(); }
        catch { return T("RecoveryUnverified"); }
        if (ReferenceEquals(final, Snapshot.Empty) || inputs != null && final.InputReadFailed)
            return T("RecoveryUnverified");
        if (trackOutputs && (final.Route != before.Route || !before.Route.Connected(final)) ||
            inputs != null && (final.InputRoute != before.InputRoute || !before.InputRoute.Connected(final.ForInput())))
            return T("Failed");
        return T(inputs == null ? "FailedRestored" : "AudioRetained");
    }
}
