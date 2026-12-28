namespace Soritgil;

// One verified switch per running instance. Only the role IDs are needed for undo.
internal sealed class RouteHistory
{
    private (OutputRoute Before, OutputRoute After)? last;
    private string emptyReason = "UndoEmpty";

    private void Clear(string reason)
    {
        last = null;
        emptyReason = reason;
    }

    internal void Record(Snapshot before, Snapshot after)
    {
        if (before.Route == after.Route)
        {
            Observe(after);
            return;
        }
        // Windows cannot restore an unassigned role by calling SetDefaultEndpoint.
        if (!before.Route.Complete || !after.Route.Complete) Clear("UndoUnavailable");
        else last = (before.Route, after.Route);
    }

    internal void Observe(Snapshot current)
    {
        if (last is { } entry && entry.After != current.Route) Clear("UndoChanged");
    }

    internal string? UnavailableReason(Snapshot current)
    {
        Observe(current);
        if (last is not { } entry) return T(emptyReason);
        return entry.Before.Connected(current) && entry.After.Connected(current) ? null : T("UndoUnavailable");
    }

    internal Snapshot Undo(IAudio audio)
    {
        // The tray menu can stay open while Windows changes the defaults.
        Snapshot current;
        try { current = audio.Read(); }
        catch (Exception ex) { throw new InvalidOperationException(T("RefreshError"), ex); }
        if (UnavailableReason(current) is { } reason) throw new InvalidOperationException(reason);
        try
        {
            var result = Switcher.Route(audio, current, last!.Value.Before);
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
