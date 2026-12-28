using System.Text.Json.Serialization;

namespace Soritgil;

public sealed record Output(string Id, string Name)
{
    [JsonIgnore]
    public string Label
    {
        get
        {
            int n = Name.IndexOf('(');
            if (n <= 0 || !Name.EndsWith(')')) return Name;
            string first = Name[..n].Trim();
            return first is "헤드폰" or "스피커" or "헤드셋 이어폰" or "Speakers" or "Headphones" or "Headset Earphone"
                ? Name[(n + 1)..^1] : first;
        }
    }
    [JsonIgnore] public bool IsHeadset => Name.Contains("헤드") || Name.Contains("Head", StringComparison.OrdinalIgnoreCase) || Name.Contains("이어폰");

    public const int AliasLimit = 32;
    public string Display(IReadOnlyDictionary<string, string> aliases) => aliases.GetValueOrDefault(Id) ?? Label;

    public static bool ValidAlias(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= AliasLimit &&
        !value.Any(ch => char.IsControl(ch) || ch is '\u2028' or '\u2029');
}

public static class OutputOrder
{
    public static IReadOnlyList<Output> Suggest(IReadOnlyList<Output> devices, string? currentId)
    {
        var list = new List<Output>();
        if (devices.FirstOrDefault(d => d.Id == currentId) is { } current) list.Add(current);
        var pair = devices.Where(d => d.Label.EndsWith(" - Game", StringComparison.OrdinalIgnoreCase))
            .Select(d => (Game: d, Chat: devices.FirstOrDefault(c => c.Label.Equals(d.Label[..^4] + "Chat", StringComparison.OrdinalIgnoreCase))))
            .FirstOrDefault(pair => pair.Chat != null);
        if (pair.Chat != null)
        {
            if (!list.Contains(pair.Game)) list.Add(pair.Game);
            if (!list.Contains(pair.Chat)) list.Add(pair.Chat);
        }
        else if (devices.OrderByDescending(d => d.Name.StartsWith("헤드폰") || d.Name.StartsWith("Headphones")).FirstOrDefault(d => d.IsHeadset && !list.Contains(d)) is { } headphones) list.Add(headphones);
        if (list.Count == 0 && devices.Count > 0) list.Add(devices[0]);
        return list;
    }

    // The current output can be outside the favorites or offline.
    public static string? Next(IEnumerable<string> favorites, string? currentId, IReadOnlyList<Output> connected)
    {
        var order = favorites.ToArray();
        int start = Array.IndexOf(order, currentId);
        for (int i = 1; i <= order.Length; i++)
        {
            var id = order[(start + i) % order.Length];
            if (id != currentId && connected.Any(d => d.Id == id)) return id;
        }
        return null;
    }
}
