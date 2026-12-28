namespace Soritgil;

// Store the exact device values, not rounded percentages, for a single undo.
internal readonly record struct VolumeChange(string Id, EndpointLevel Before, EndpointLevel After)
{
    internal static int Percent(float scalar) => (int)Math.Round(scalar * 100, MidpointRounding.AwayFromZero);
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
        Snapshot before, OutputRoute target, string id, EndpointLevel original, float scalar)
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
            if (actual.Muted != original.Muted || Math.Abs(actual.Scalar - scalar) > 0.005f ||
                (scalar < original.Scalar && actual.Scalar > original.Scalar))
                throw new InvalidOperationException(T("VolumeFailed"));
        }

        try
        {
            if (scalar < original.Scalar) Write();
            switching = true;
            var result = Switcher.Route(audio, before, target);
            switching = false;
            routed = result.Route != before.Route;
            if (scalar > original.Scalar) Write();
            else if (!Same(Read(volume, id), applied)) throw new InvalidOperationException(T("VolumeChanged"));
            return (result, new VolumeChange(id, original, applied));
        }
        catch (Exception ex)
        {
            // Switcher handles its own routing failures. A subsequent volume
            // failure must also roll back a completed route, unless it changed externally.
            bool routeOk = true, volumeOk = true;
            if (routed)
            {
                try
                {
                    if (audio.Read().Route == target) Switcher.Restore(audio, before);
                    else routeOk = false;
                }
                catch { routeOk = false; }
            }
            if (attempted)
            {
                try
                {
                    var current = Read(volume, id);
                    // An increase needs both the original routing and the requested level.
                    // A near match could be a concurrent reduction by another app.
                    if (!Same(current, original) && Same(current, applied) &&
                        (original.Scalar <= current.Scalar || (Same(current, requested) && audio.Read().Route == before.Route)))
                        volume.SetLevel(id, original.Scalar);
                    volumeOk = Same(Read(volume, id), original);
                }
                catch { volumeOk = false; }
            }
            string error = switching ? ex.Message : T("VolumeFailed");
            if (routed) error += " " + T(routeOk ? "FailedRestored" : "Failed");
            if (!volumeOk) error += " " + T("VolumeRecoveryFailed");
            throw new InvalidOperationException(error, ex);
        }
    }
}
