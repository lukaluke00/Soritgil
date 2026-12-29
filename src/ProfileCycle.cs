namespace Soritgil;

internal readonly record struct ProfilePreview(AudioProfile? Target, string Detail)
{
    internal string Text => Target == null ? Detail : Target.Name + " · " + Detail.Replace("\n", "  /  ");
}

internal sealed class ProfileCycle
{
    private AudioProfile? last;

    internal AudioProfile? Next(Preferences prefs, Snapshot state, EndpointLevel? level)
    {
        var available = prefs.Profiles.Where(profile => profile.Available(state)).ToList();
        if (available.Count == 0) return null;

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
        var profile = Next(prefs, state, level);
        if (profile == null)
            return new(null, T(prefs.Profiles.Any(p => p.Available(state)) ? "AlreadyActive" : "NoProfilesOnline"));

        List<string> changes = [];
        void Compare(OutputRoute prior, OutputRoute target, bool input)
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
        }
        if (profile.UsesOutputs) Compare(state.Route, profile.OutputTarget(state), false);
        if (profile.UsesInputs) Compare(state.InputRoute, profile.InputTarget(state), true);
        if (profile.VolumeLabel is { } volume) changes.Add(volume);
        return new(profile, changes.Count == 0 ? T("SameRoute") : string.Join("\n", changes));
    }

    internal void Applied(AudioProfile profile) => last = profile;
    internal void Reset() => last = null;
}
