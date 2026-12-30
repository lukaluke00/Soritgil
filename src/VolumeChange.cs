namespace Soritgil;

// Store the exact device values, not rounded percentages, for a single undo.
internal readonly record struct VolumeChange(string Id, EndpointLevel Before, EndpointLevel After)
{
    internal static double Percent(float scalar) => Math.Round(scalar * 100, 1, MidpointRounding.AwayFromZero);
    // Use the same half-percentage-point device tolerance for writes and active
    // profiles. Allow for float representation at either edge of the interval.
    internal static bool WithinStep(float actual, float requested) => Math.Abs(actual - requested) <= 0.0050001f;
    internal static bool Same(EndpointLevel a, EndpointLevel b) =>
        a.Muted == b.Muted && Math.Abs(a.Scalar - b.Scalar) < 0.0001f;

    internal static EndpointLevel Read(IEndpointVolume? volume, string id)
    {
        try
        {
            if (volume?.ReadLevel(id) is { Scalar: >= 0 and <= 1 } level) return level;
        }
        catch (Exception ex) { throw new InvalidOperationException(T("VolumeReadFailed"), ex); }
        throw new InvalidOperationException(T("VolumeReadFailed"));
    }

    // Lower the destination before routing sound to it. Raise it only once
    // routing succeeds. Undo can target the device we are switching away from.
    internal static (Snapshot State, VolumeChange Change) Apply(IAudio audio, IEndpointVolume volume,
        Snapshot before, OutputRoute target, string id, EndpointLevel original, float scalar, OutputRoute? inputs = null)
    {
        if (!target.Connected(before) || before.Find(id) == null)
            throw new InvalidOperationException(T("NotConnected"));

        var requested = new EndpointLevel(scalar, original.Muted);
        EndpointLevel applied = requested;
        bool attempted = false;
        bool routed = false;
        bool switching = false;

        void Write()
        {
            if (!Same(Read(volume, id), original)) throw new InvalidOperationException(T("VolumeChanged"));
            attempted = true;
            volume.SetLevel(id, scalar);
            var actual = Read(volume, id);
            // Retain the immediate readback for rollback on small hardware step
            // adjustments. Larger deviations may be a concurrent external change.
            if (actual.Muted == original.Muted && Math.Abs(actual.Scalar - scalar) <= 0.01001f)
                applied = actual;
            if (actual.Muted != original.Muted || !WithinStep(actual.Scalar, scalar) ||
                (scalar < original.Scalar && actual.Scalar > original.Scalar))
                throw new InvalidOperationException(T("VolumeFailed"));
        }

        bool PriorOutputs(Snapshot state) => state.Route == before.Route && state.Find(id) != null;

        bool CanRaiseForRecovery(EndpointLevel current)
        {
            // Enumerating endpoints can take long enough for another app to
            // change the level or mute. Recheck both after that read.
            if (!Same(current, requested)) return false;
            var state = audio.Read();
            return PriorOutputs(state) && before.Route.Connected(state) && Same(Read(volume, id), current);
        }

        try
        {
            if (scalar < original.Scalar) Write();
            // Even querying or lowering a level can outlive the original
            // snapshot. Stop before issuing the first default-device write.
            var current = audio.Read();
            switching = true;
            if (!PriorOutputs(current)) throw new InvalidOperationException(T("OutputUnavailable"));
            if (inputs != null && (current.InputReadFailed || current.InputRoute != before.InputRoute))
                throw new InvalidOperationException(T("InputUnavailable"));
            var result = Switcher.RouteBoth(audio, current, target, inputs);
            switching = false;
            routed = result.Route != before.Route || inputs != null && result.InputRoute != before.InputRoute;
            if (scalar > original.Scalar) Write();
            else if (!Same(Read(volume, id), applied)) throw new InvalidOperationException(T("VolumeChanged"));
            return (result, new VolumeChange(id, original, applied));
        }
        catch (Exception ex)
        {
            // Switcher handles its own routing failures. A subsequent volume
            // failure must also roll back a completed route, unless it changed externally.
            var recovery = routed ? Switcher.RecoverProfile(audio, before, target, inputs) : null;
            bool volumeOk = true;
            if (attempted)
            {
                try
                {
                    var current = Read(volume, id);
                    // An increase needs both the original routing and the requested level.
                    // A near match could be a concurrent reduction by another app.
                    if (!Same(current, original) && Same(current, applied) &&
                        (original.Scalar <= current.Scalar || CanRaiseForRecovery(current)))
                        volume.SetLevel(id, original.Scalar);
                    volumeOk = Same(Read(volume, id), original);
                }
                catch { volumeOk = false; }
            }
            string error = switching ? ex.Message : T("VolumeFailed");
            if (recovery != null) error += " " + recovery;
            if (!volumeOk) error += " " + T("VolumeRecoveryFailed");
            throw new InvalidOperationException(error, ex);
        }
    }
}
