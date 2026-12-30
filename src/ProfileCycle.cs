namespace Soritgil;

// Display names can collide and linked roles follow the defaults at execution time.
// Compare the IDs of the roles we would change, ignoring unrelated device changes.
internal readonly record struct ProfilePreview(AudioProfile? Target, string Detail,
    OutputRoute OutputChanges = default, OutputRoute InputChanges = default)
{
    internal string Text => Target == null ? Detail : Target.Name + " · " + Detail.Replace("\n", "  /  ");
}

internal sealed class ProfileCycle
{
    private AudioProfile? last;

    internal static bool NeedsLevel(Preferences prefs, Snapshot state) =>
        prefs.Profiles.Any(p => p.VolumeMode != VolumeMode.Keep && p.Matches(state));

    internal AudioProfile? Next(Preferences prefs, Snapshot state, EndpointLevel? level) =>
        Preview(prefs, state, level).Target;

    private AudioProfile? Choose(List<AudioProfile> available, Snapshot state, EndpointLevel? level)
    {
        // Several profiles can match the same route. Only advance the cursor after a successful apply.
        bool Active(AudioProfile profile) => profile.Matches(state) && profile.VolumeMatches(level);
        int current = last == null ? -1 : available.IndexOf(last);
        if (current < 0 || !Active(available[current])) current = available.FindIndex(Active);
        if (current < 0) return available[0];
        return available.Count == 1 ? null : available[(current + 1) % available.Count];
    }

    // Preview and execution use the same cursor. Only a successful switch moves it.
    internal ProfilePreview Preview(Preferences prefs, Snapshot state, EndpointLevel? level)
    {
        if (ReferenceEquals(state, Snapshot.Empty)) return new(null, T("RefreshError"));
        // Unknown volume cannot safely distinguish two profiles on the same route.
        if (level == null && NeedsLevel(prefs, state)) return new(null, T("VolumeReadFailed"));
        var available = prefs.Profiles.Where(profile => profile.Available(state)).ToList();
        if (available.Count == 0) return new(null, T("NoProfilesOnline"));
        var profile = Choose(available, state, level);
        if (profile == null) return new(null, T("AlreadyActive"));

        List<string> changes = [];
        OutputRoute Compare(OutputRoute prior, OutputRoute target, bool input)
        {
            string Name(string? id) => input ? prefs.InputName(state, id) :
                state.Find(id) is { } device ? prefs.Display(device) : T("None");
            bool primary = prior.Console != target.Console || prior.Media != target.Media;
            bool calls = prior.Calls != target.Calls;
            if (primary && calls && target.Console == target.Calls)
                changes.Add(T(input ? "BothMics" : "BothOutputs") + " · " + Name(target.Console));
            else
            {
                if (primary) changes.Add(T(input ? "MicShort" : "ProfilePlayback") + " · " + Name(target.Console));
                if (calls) changes.Add(T(input ? "CallsMicShort" : "Calls") + " · " + Name(target.Calls));
            }
            return new(prior.Console != target.Console ? target.Console : null,
                prior.Media != target.Media ? target.Media : null, calls ? target.Calls : null);
        }
        var outputs = profile.UsesOutputs ? Compare(state.Route, profile.OutputTarget(state), false) : default;
        var inputs = profile.UsesInputs ? Compare(state.InputRoute, profile.InputTarget(state), true) : default;
        if (profile.VolumeLabel is { } volume) changes.Add(volume);
        return new(profile, changes.Count == 0 ? T("SameRoute") : string.Join("\n", changes), outputs, inputs);
    }

    internal void Applied(AudioProfile profile) => last = profile;
    internal void Reset() => last = null;
}
