using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Soritgil;

internal sealed class Hotkeys : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    private readonly HwndSource source;
    private readonly Dictionary<Shortcut, int> ids = [];
    private Dictionary<Shortcut, HotkeyTarget> actions = [];
    private readonly Dictionary<Shortcut, int> unavailable = [];
    internal IReadOnlyDictionary<Shortcut, int> Unavailable => unavailable;
    public event Action<HotkeyTarget>? Triggered;
    public Func<Shortcut, bool>? Intercept { get; set; }
    internal IntPtr Handle => source.Handle;
    private int counter = 500;

    public Hotkeys()
    {
        source = new HwndSource(new HwndSourceParameters("Soritgil.Hotkeys") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
        source.AddHook(Hook);
    }
    private IntPtr Hook(IntPtr hwnd, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message == 0x312)
        {
            handled = true;
            var match = ids.FirstOrDefault(k => k.Value == w.ToInt32());
            if (match.Value != 0 && actions.TryGetValue(match.Key, out var command) && Intercept?.Invoke(match.Key) != true)
                Triggered?.Invoke(command);
        }
        return IntPtr.Zero;
    }
    private int? Acquire(Shortcut key)
    {
        if (ids.ContainsKey(key)) return null;
        do { if (++counter > 0xbfff) counter = 500; } while (ids.ContainsValue(counter));
        if (!RegisterHotKey(source.Handle, counter, (uint)key.Mods | 0x4000, (uint)KeyInterop.VirtualKeyFromKey(key.Key)))
            return Marshal.GetLastWin32Error();
        ids.Add(key, counter);
        return null;
    }

    // Starting and retrying use the saved configuration. A busy key must not
    // prevent the other actions from working or require a settings write.
    internal void RegisterAvailable(Preferences saved)
    {
        var desired = saved.Bindings();
        unavailable.Clear();
        foreach (var (key, target) in desired)
        {
            if (Acquire(key) is { } error) unavailable[key] = error;
            else actions[key] = target;
        }
    }

    public void Install(Preferences prefs, Action? persist = null)
    {
        var desired = prefs.Bindings();
        var acquired = new List<Shortcut>();
        try
        {
            foreach (var key in desired.Keys)
            {
                if (ids.ContainsKey(key)) continue;
                if (Acquire(key) is { } error)
                    throw new InvalidOperationException(T("RegisterError", key, error));
                acquired.Add(key);
            }
            persist?.Invoke();
        }
        catch
        {
            foreach (var key in acquired) Remove(key);
            throw;
        }
        foreach (var key in ids.Keys.Except(desired.Keys).ToArray()) Remove(key);
        actions = desired;
        unavailable.Clear();
    }
    private void Remove(Shortcut key) { UnregisterHotKey(source.Handle, ids[key]); ids.Remove(key); }
    public void Dispose()
    {
        foreach (var k in ids.Keys.ToArray()) Remove(k);
        source.RemoveHook(Hook); source.Dispose();
    }
}
