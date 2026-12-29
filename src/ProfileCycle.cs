namespace Soritgil;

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

    internal void Applied(AudioProfile profile) => last = profile;
    internal void Reset() => last = null;
}
