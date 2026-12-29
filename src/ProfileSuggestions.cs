namespace Soritgil;

internal sealed record GameChatSuggestion(Output Game, Output Chat, string Group)
{
    // Compare the device labels reported by Windows, never the user's display aliases.
    internal static GameChatSuggestion? Find(Output[] devices)
    {
        // Output.Label may also shorten custom names by dropping a parenthesized suffix.
        // Only unwrap known endpoint prefixes here, never discard a device qualifier.
        static string Label(Output device)
        {
            var name = device.Name.Trim();
            var label = device.Label;
            return name.EndsWith($"({label})", StringComparison.Ordinal) ? label.Trim() : name;
        }

        const string suffix = " - Game";
        GameChatSuggestion? found = null;
        foreach (var game in devices)
        {
            var label = Label(game);
            if (!label.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
            var group = label[..^suffix.Length].Trim();
            if (group.Length == 0) continue;
            foreach (var chat in devices)
            {
                if (!Label(chat).Equals(group + " - Chat", StringComparison.OrdinalIgnoreCase)) continue;
                // Two candidates, even with identical names, are ambiguous. Let the user choose.
                if (found != null || game.Id == chat.Id || string.IsNullOrWhiteSpace(game.Id) || string.IsNullOrWhiteSpace(chat.Id)
                    || devices.Count(d => d.Id == game.Id || d.Id == chat.Id) != 2) return null;
                found = new(game, chat, group);
            }
        }
        return found;
    }
}
