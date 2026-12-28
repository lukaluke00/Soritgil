namespace Soritgil;

// One verified change per running instance. Endpoint names are resolved on demand.
internal sealed class RouteHistory(IEndpointVolume? volume = null)
{
    private (OutputRoute Before, OutputRoute After, VolumeChange? Level)? last;
    private string emptyReason = "UndoEmpty";
    internal bool VolumeOnly => last is { } entry && entry.Before == entry.After;
    internal EndpointLevel? AppliedLevel { get; private set; }
    internal bool KeptManualLevel { get; private set; }

    private void Clear(string reason)
    {
        last = null;
        emptyReason = reason;
    }

    internal void Record(Snapshot before, Snapshot after, VolumeChange? level = null)
    {
        if (before.Route == after.Route && level == null)
        {
            Observe(after);
            return;
        }
        // Windows cannot restore an unassigned role by calling SetDefaultEndpoint.
        if (before.Route != after.Route && (!before.Route.Complete || !after.Route.Complete)) Clear("UndoUnavailable");
        else last = (before.Route, after.Route, level);
    }

    internal Snapshot ApplyProfile(IAudio audio, Snapshot before, AudioProfile profile)
    {
        AppliedLevel = null;
        Observe(before);
        profile.ValidateVolume();
        string id = profile.Playback.Id;
        var target = new OutputRoute(id, id, profile.Calls?.Id ?? before.Calls);
        if (!target.Connected(before)) throw new InvalidOperationException(T("NotConnected"));
        if (profile.VolumePercent is { } percent)
        {
            var prior = VolumeChange.Read(volume, id);
            float desired = percent / 100f;
            if (profile.VolumeMode == VolumeMode.Limit) desired = Math.Min(desired, prior.Scalar);
            // Even if no write is needed, switching devices can reset their levels.
            if (Math.Abs(desired - prior.Scalar) < 0.0001f) desired = prior.Scalar;
            var (state, change) = VolumeChange.Apply(audio, volume!, before, target, id, prior, desired);
            AppliedLevel = change.After;
            Record(before, state, VolumeChange.Same(prior, change.After) ? null : change);
            return state;
        }
        var result = Switcher.Route(audio, before, target);
        Record(before, result);
        return result;
    }

    internal EndpointLevel? MatchingLevel(Preferences prefs, Snapshot state) =>
        prefs.Profiles.Any(p => p.VolumeMode != VolumeMode.Keep && p.Matches(state)) ? TryLevel(state.Console) : null;

    private EndpointLevel? TryLevel(string? id)
    {
        if (id == null || volume == null) return null;
        try { return VolumeChange.Read(volume, id); }
        catch (InvalidOperationException) { return null; }
    }

    internal void Observe(Snapshot current)
    {
        if (last is { } entry && entry.After != current.Route) Clear("UndoChanged");
    }

    internal string? UnavailableReason(Snapshot current)
    {
        Observe(current);
        if (last is not { } entry) return T(emptyReason);
        if (!entry.Before.Connected(current) || !entry.After.Connected(current)) return T("UndoUnavailable");
        if (entry.Level is { } change)
        {
            if (TryLevel(change.Id) is not { } currentLevel) return T("VolumeReadFailed");
            if (VolumeOnly && !VolumeChange.Same(currentLevel, change.After)) return T("VolumeChanged");
        }
        return null;
    }

    internal string? Preview(Preferences prefs, Snapshot current)
    {
        if (last is not { } entry || entry.After != current.Route || !entry.Before.Connected(current)) return null;
        string Name(string? id) => current.Find(id) is { } device ? prefs.Display(device) : T("None");
        List<string> parts = [];
        if (!VolumeOnly)
        {
            parts.Add(T("ProfileSummary", Name(entry.Before.Console), Name(entry.Before.Calls)));
            if (entry.Before.Media != entry.Before.Console) parts.Add(T("Media") + " · " + Name(entry.Before.Media));
        }
        if (entry.Level is { } change)
        {
            if (TryLevel(change.Id) is not { } level) return null;
            parts.Add(VolumeChange.Same(level, change.After)
                ? T("VolumeUndo", Name(change.Id), VolumeChange.Percent(change.Before.Scalar)) : T("VolumeRetained"));
        }
        return string.Join("\n", parts);
    }

    internal Snapshot Undo(IAudio audio)
    {
        KeptManualLevel = false;
        AppliedLevel = null;
        // The tray menu can stay open while Windows changes the defaults.
        Snapshot current;
        try { current = audio.Read(); }
        catch (Exception ex) { throw new InvalidOperationException(T("RefreshError"), ex); }
        if (UnavailableReason(current) is { } reason) throw new InvalidOperationException(reason);
        try
        {
            var entry = last!.Value;
            Snapshot result;
            if (entry.Level is { } change && VolumeChange.Same(VolumeChange.Read(volume, change.Id), change.After))
            {
                var restored = VolumeChange.Apply(audio, volume!, current, entry.Before, change.Id, change.After, change.Before.Scalar);
                result = restored.State;
                if (change.Id == result.Console) AppliedLevel = restored.Change.After;
            }
            else
            {
                if (VolumeOnly) throw new InvalidOperationException(T("VolumeChanged"));
                KeptManualLevel = entry.Level.HasValue;
                result = Switcher.Route(audio, current, entry.Before);
            }
            Clear("UndoEmpty");
            return result;
        }
        catch
        {
            // Retry only when the failed attempt left the applied route intact.
            try { Observe(audio.Read()); } catch { Clear("UndoUnavailable"); }
            throw;
        }
    }
}
