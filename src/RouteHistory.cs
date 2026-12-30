namespace Soritgil;

// One verified change per running instance. Endpoint names are resolved on demand.
internal sealed class RouteHistory(IEndpointVolume? volume = null)
{
    private readonly record struct Entry(OutputRoute Before, OutputRoute After, VolumeChange? Level,
        OutputRoute? BeforeInputs, OutputRoute? AfterInputs)
    {
        internal bool TracksOutputs => Before != After || Level != null;
    }
    private Entry? last;
    // An open tray menu can outlive the undo entry it describes.
    internal long Revision { get; private set; }
    private string emptyReason = "UndoEmpty";
    internal bool HasInputs => last?.BeforeInputs != null;
    internal bool VolumeOnly => last is { } entry && !HasInputs && entry.Before == entry.After;
    internal string UndoLabel => T(VolumeOnly ? "UndoVolume" : !HasInputs ? "Undo" :
        last is { TracksOutputs: true } ? "UndoAudio" : "UndoInputs");
    internal EndpointLevel? AppliedLevel { get; private set; }
    internal bool KeptManualLevel { get; private set; }

    private void Clear(string reason)
    {
        if (last != null) Revision++;
        last = null;
        emptyReason = reason;
    }

    internal void Record(Snapshot before, Snapshot after, VolumeChange? level = null, bool includeInputs = false)
    {
        bool inputs = includeInputs && before.InputRoute != after.InputRoute;
        if (before.Route == after.Route && level == null && !inputs)
        {
            Observe(after);
            return;
        }
        // Windows cannot restore an unassigned role by calling SetDefaultEndpoint.
        if (before.Route != after.Route && (!before.Route.Complete || !after.Route.Complete)) Clear("UndoUnavailable");
        else
        {
            last = new(before.Route, after.Route, level,
                inputs ? before.InputRoute : null, inputs ? after.InputRoute : null);
            Revision++;
        }
    }

    internal Snapshot ApplyProfile(IAudio audio, Snapshot before, AudioProfile profile)
    {
        AppliedLevel = null;
        Observe(before);
        profile.Validate();
        if (profile.UnavailableReason(before) is { } reason) throw new InvalidOperationException(reason);
        var target = profile.OutputTarget(before);
        OutputRoute? inputs = profile.UsesInputs ? profile.InputTarget(before) : null;
        if (profile.VolumePercent is { } percent)
        {
            string id = profile.Playback!.Id;
            var prior = VolumeChange.Read(volume, id);
            float desired = percent / 100f;
            if (profile.VolumeMode == VolumeMode.Limit) desired = Math.Min(desired, prior.Scalar);
            // Even if no write is needed, switching devices can reset their levels.
            if (Math.Abs(desired - prior.Scalar) < 0.0001f) desired = prior.Scalar;
            var (state, change) = VolumeChange.Apply(audio, volume!, before, target, id, prior, desired, inputs);
            AppliedLevel = change.After;
            Record(before, state, VolumeChange.Same(prior, change.After) ? null : change, profile.UsesInputs);
            return state;
        }
        var result = Switcher.RouteBoth(audio, before, target, inputs, profile.UsesOutputs);
        // A microphone-only operation must never claim a concurrent playback change.
        Record(profile.UsesOutputs ? before : result with { InputRoute = before.InputRoute }, result,
            includeInputs: profile.UsesInputs);
        return result;
    }

    internal EndpointLevel? MatchingLevel(Preferences prefs, Snapshot state) =>
        ProfileCycle.NeedsLevel(prefs, state) ? TryLevel(state.Console) : null;

    private EndpointLevel? TryLevel(string? id)
    {
        if (id == null || volume == null) return null;
        try { return VolumeChange.Read(volume, id); }
        catch (InvalidOperationException) { return null; }
    }

    internal void Observe(Snapshot current)
    {
        if (ReferenceEquals(current, Snapshot.Empty) || last is not { } entry) return;
        if (entry.TracksOutputs && entry.After != current.Route ||
            entry.AfterInputs is { } applied && !current.InputReadFailed && current.InputRoute.Complete &&
            applied != current.InputRoute) Clear("UndoChanged");
    }

    internal string? UnavailableReason(Snapshot current)
    {
        if (ReferenceEquals(current, Snapshot.Empty)) return T("RefreshError");
        Observe(current);
        if (last is not { } entry) return T(emptyReason);
        if (entry.TracksOutputs && (!entry.Before.Connected(current) || !entry.After.Connected(current))) return T("UndoUnavailable");
        if (entry.BeforeInputs is { } original)
        {
            if (current.InputReadFailed) return T("InputReadFailed");
            var inputs = current.ForInput();
            if (!inputs.Route.Complete || !inputs.Route.Connected(inputs) || !original.Connected(inputs))
                return T("InputUnavailable");
        }
        if (entry.Level is { } change)
        {
            if (TryLevel(change.Id) is not { } currentLevel) return T("VolumeReadFailed");
            if (VolumeOnly && !VolumeChange.Same(currentLevel, change.After)) return T("VolumeChanged");
        }
        return null;
    }

    internal string? Preview(Preferences prefs, Snapshot current)
    {
        if (last is not { } entry || UnavailableReason(current) != null) return null;
        string Name(string? id) => current.Find(id) is { } device ? prefs.Display(device) : T("None");
        List<string> parts = [];
        if (entry.Before != entry.After)
        {
            parts.Add(T("ProfileSummary", Name(entry.Before.Console), Name(entry.Before.Calls)));
            if (entry.Before.Media != entry.Before.Console) parts.Add(T("Media") + " · " + Name(entry.Before.Media));
        }
        if (entry.BeforeInputs is { } inputs)
        {
            string Mic(string? id) => prefs.InputName(current, id);
            parts.Add(T("InputSummary", Mic(inputs.Console), Mic(inputs.Calls)));
            if (inputs.Media != inputs.Console) parts.Add(T("MediaInput") + " · " + Mic(inputs.Media));
        }
        if (entry.Level is { } change)
        {
            if (TryLevel(change.Id) is not { } level) return null;
            parts.Add(VolumeChange.Same(level, change.After)
                ? T("VolumeUndo", Name(change.Id), VolumeChange.Percent(change.Before.Scalar)) : T("VolumeRetained"));
        }
        return string.Join("\n", parts);
    }

    internal Snapshot Undo(IAudio audio, long? expectedRevision = null)
    {
        KeptManualLevel = false;
        AppliedLevel = null;
        // The tray menu can stay open while Windows changes the defaults.
        Snapshot current;
        try { current = audio.Read(); }
        catch (Exception ex) { throw new InvalidOperationException(T("RefreshError"), ex); }
        if (UnavailableReason(current) is { } reason) throw new InvalidOperationException(reason);
        if (expectedRevision != null && Revision != expectedRevision)
            throw new InvalidOperationException(T("UndoPreviewChanged"));
        try
        {
            var entry = last!.Value;
            Snapshot result;
            if (entry.Level is { } change && VolumeChange.Same(VolumeChange.Read(volume, change.Id), change.After))
            {
                var restored = VolumeChange.Apply(audio, volume!, current, entry.Before, change.Id, change.After,
                    change.Before.Scalar, entry.BeforeInputs);
                result = restored.State;
                if (change.Id == result.Console) AppliedLevel = restored.Change.After;
            }
            else
            {
                if (VolumeOnly) throw new InvalidOperationException(T("VolumeChanged"));
                KeptManualLevel = entry.Level.HasValue;
                result = Switcher.RouteBoth(audio, current, entry.TracksOutputs ? entry.Before : current.Route,
                    entry.BeforeInputs, entry.TracksOutputs);
            }
            Clear("UndoEmpty");
            return result;
        }
        catch
        {
            // The next undo also rechecks the route. A failed read alone is
            // insufficient evidence that another app changed it.
            try { Observe(audio.Read()); } catch { /* wait for a confirmed snapshot */ }
            throw;
        }
    }
}
