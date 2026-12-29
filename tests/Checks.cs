using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Runtime.InteropServices;
using Soritgil;

internal class Simulated(Snapshot state) : IAudio
{
    public Snapshot State = state;
    public List<Role> Calls = [];
    public bool Couple, Fail;
    public Action? OnRead;
    public Snapshot Read() { OnRead?.Invoke(); return State; }
    public void Set(Role role, string id)
    {
        Calls.Add(role);
        if (Fail && role == Role.Multimedia) throw new IOException();
        State = role switch
        {
            Role.Console => State with { Console = id, Calls = Couple ? id : State.Calls },
            Role.Multimedia => State with { Media = id },
            _ => State with { Calls = id }
        };
    }
}
internal static partial class Checks
{
    static int total;
    static void Check(bool val, string description)
    {
        if (!val) throw new CheckFailure("FAILED: " + description);
        Console.WriteLine($"  OK {++total} {description}");
    }
    static void Error(Action action, string description)
    {
        try { action(); } catch (Exception) { Check(true, description); return; }
        throw new CheckFailure("Missing error: " + description);
    }
    static readonly Output a = new("a", "Test Speakers"), b = new("b", "Test Headset - Game"), c = new("c", "Test Headset - Chat"), x = new("x", "Calls");
    static readonly Snapshot state = new([a, b, c, x], a.Id, a.Id, x.Id);
    static readonly Preferences p = Preferences.Suggest(state);

    public static void LiveTargets()
    {
        static Output[] Plan(Snapshot initial) => Live.CycleTargets(initial, b.Label, c.Label, a.Label);

        Check(Plan(state).SequenceEqual([b, c, a]), "live cycle ends on the original default");
        Error(() => Live.CycleTargets(state, b.Label, b.Label, a.Label), "reject repeated selection");
        Error(() => Plan(state with { Devices = [a, b, c, x, new("extra", b.Label)] }), "reject ambiguous label");
        Error(() => Plan(state with { Devices = [a, b, c with { Id = b.Id }, x] }), "reject two labels for one output");
        Error(() => Plan(state with { Devices = [a, b, x] }), "reject missing target");
        Error(() => Plan(state with { Console = b.Id, Media = b.Id }), "reject wrong original default");
        Error(() => Plan(state with { Media = c.Id }), "reject split playback defaults");
        Error(() => Plan(state with { Calls = null }), "reject missing communications default");
        Error(() => Plan(state with { Devices = [a, b, c] }), "reject disconnected communications default");
    }

    public static void Logic(string temp)
    {
        Check(p.Slots.Count == 3 && p.Slots[0].Device == a && p.Slots[1].Device == b && p.Slots[2].Device == c, "start list");
        Check(p.Notification == Notice.BottomCenter && !p.LinkCalls && !p.Compact && p.Mode == UiMode.System, "defaults");
        Check(p.Next(state) == b.Id && p.Next(state with { Console = b.Id }) == c.Id, "next");
        Check(p.Next(state with { Console = c.Id }) == a.Id, "cycle wrap");
        Check(p.Next(state with { Devices = [a, c] }) == c.Id, "skip offline");
        Check(p.Next(state with { Devices = [a] }) == null, "one active");
        Check(p.Next(state with { Console = x.Id }) == a.Id, "not in list");
        Check(p.Next(Snapshot.Empty) == null, "all offline");
        var updated = p.WithDevices([c, a, x]);
        Check(updated.Slots[0].Hotkey == p.Slots[2].Hotkey && updated.Slots[2].Hotkey.Key == Key.D2, "keep assigned keys");
        var conflict = p.ChangeShortcut(1, p.Cycle);
        Error(() => conflict.Bindings(), "duplicate hotkeys rejected");
        Error(() => p.ChangeShortcut(2, new(ModifierKeys.Control, Key.F12)).Bindings(), "reserved F12");
        Error(() => p.ChangeShortcut(-2, new(ModifierKeys.None, Key.D0)).Bindings(), "empty modifiers");
        var newSet = p.ChangeShortcut(-2, new(ModifierKeys.Control | ModifierKeys.Shift, Key.D0));
        Check(newSet.Bindings().Keys.All(k => k.Mods == newSet.Common), "common modifiers");
        Check(p.ChangeShortcut(1, new(ModifierKeys.Alt, Key.NumPad4)).Slots[0] == p.Slots[0], "individual override");
        var sim = new Simulated(state);
        var after = Switcher.Change(sim, state, "b", false);
        Check(after.Calls == "x" && after.Console == "b" && after.Media == "b" && !sim.Calls.Contains(Role.Communications), "preserve communications");
        Switcher.Change(sim, after, "b", true);
        Check(sim.State.Calls == "b", "include communications");
        Switcher.Change(sim, sim.State, "a", false);
        Check(sim.State.Calls == "b", "unlink holds last selection");
        sim = new(state) { Couple = true };
        Check(Switcher.Change(sim, state, "b", false).Calls == state.Calls, "Windows coupled communications restored");
        sim = new(state) { Fail = true };
        Error(() => Switcher.Change(sim, state, "b", false), "partial failure");
        Check(sim.State.Same(state), "restore on failure");
        Error(() => Switcher.Change(sim, state, "unknown", false), "invalid render device");
        var store = new SettingsStore(temp);
        Check(store.Load() == null, "clean first run");
        store.Save(p);
        var changed = newSet with { Mode = UiMode.Light, Accent = Tint.Mint, Notification = Notice.BottomRight, Compact = true, LinkCalls = true };
        store.Save(changed);
        var loaded = store.Load()!;
        Check(loaded.Slots.SequenceEqual(changed.Slots) && loaded.LinkCalls && loaded.Notification == Notice.BottomRight && loaded.Accent == Tint.Mint && loaded.Compact, "settings round trip");
        Check(new SettingsStore(temp + ".bak").Load()!.Slots.SequenceEqual(p.Slots), "previous file backed up");
        Error(() => store.Save(conflict), "invalid settings not saved");
        Check(store.Load()!.Slots.SequenceEqual(changed.Slots), "previous settings preserved");
        File.WriteAllText(temp, "{}"); Error(() => store.Load(), "invalid document");
        store.Save(p);
    }
    public static void Registration()
    {
        using var one = new Hotkeys(); using var two = new Hotkeys();
        var second = p.ChangeShortcut(-2, new(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.D0));
        one.Install(p);
        Check(true, "register default Ctrl + Alt + 0/1/2/3");
        List<string?> commands = [];
        one.Triggered += target => commands.Add(target.DeviceId);
        foreach (int n in Enumerable.Range(501, 4)) SendMessage(one.Handle, 0x312, (IntPtr)n, IntPtr.Zero);
        Check(commands.SequenceEqual(new string?[] { null, "a", "b", "c" }), "WM_HOTKEY routes cycle and direct commands");
        Error(() => two.Install(p), "collision");
        Error(() => one.Install(second, () => throw new IOException("save failed")), "simulated write failure");
        Error(() => two.Install(p), "original keys remain");
        two.Install(second);
        Check(true, "newly registered keys rolled back");
    }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RectI r);
    static string[] ToastLabels(Flyout toast) => toast.Body.Children.OfType<DockPanel>()
        .SelectMany(row => row.Children.OfType<TextBlock>()).Select(t => t.Text).ToArray();
    static void Click(Button b)
    {
        var peer = new ButtonAutomationPeer(b);
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)!).Invoke();
        Visual.Pump();
    }
    // Drive the editor in ShowDialog's nested dispatcher loop, then propagate failures.
    static void WithEditor<T>(MainWindow main, Button trigger, Action<T> action) where T : Editor
    {
        var edit = main.Dispatcher.InvokeAsync(() =>
        {
            var dialog = main.OwnedWindows.OfType<T>().Single();
            try { action(dialog); }
            finally { if (dialog.IsVisible) dialog.Close(); }
        }, DispatcherPriority.Background);
        Click(trigger);
        edit.Wait();
    }
    public static void ControllerTest(string temp)
    {
        var sim = new Simulated(state);
        var store = new SettingsStore(temp);
        Theme.Apply(p);
        using var c1 = new Controller(sim, store, new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N")));
        c1.Start(); Visual.Pump();
        Check(c1.Main == null, "saved session starts in tray");
        Check(c1.Tray.Handle != IntPtr.Zero, "tray icon");
        var mouse = new System.Drawing.Point(320, 360);
        c1.Tray.Pointer = () => mouse;
        c1.Tray.MouseDown = () => false;
        void TrayMessage(int message) => SendMessage(c1.Tray.Handle, 0x8001, IntPtr.Zero, (IntPtr)(0x10000 | message));
        TrayMessage(0x200); Visual.Pump(550);
        Check(c1.Hover?.IsVisible == true, "hover card through tray callback");
        var now = GetForegroundWindow();
        var fly = new WindowInteropHelper(c1.Hover!).Handle;
        Check(now != fly && now != c1.Tray.Handle, "hover does not steal focus");
        mouse.Offset(100, -100);
        Visual.Pump(200);
        Check(c1.Hover == null, "card closes after moving mouse away");
        // A Core Audio call can pump a shell notification before the card is ready.
        sim.OnRead = () =>
        {
            sim.OnRead = null;
            TrayMessage(0x407);
            Visual.Pump(15); // Process the queued Leave before the audio read returns.
        };
        TrayMessage(0x406);
        Visual.Pump(450);
        Check(sim.OnRead == null && c1.Hover == null, "leave during the initial audio read cancels the hover card");
        TrayMessage(0x406);
        Visual.Pump(450);
        Check(c1.Hover?.IsVisible == true, "popup shown through NIN_POPUPOPEN");
        TrayMessage(0x201); // WM_LBUTTONDOWN starts a drag to pin the icon.
        Visual.Pump();
        Check(c1.Hover == null && c1.Menu == null, "dragging the tray icon dismisses the card without opening a menu");
        TrayMessage(0x406);
        Visual.Pump(450);
        Check(c1.Hover?.IsVisible == true, "card reopens after moving the tray icon");
        TrayMessage(0x407);
        TrayMessage(0x400);
        Check(c1.Hover?.IsVisible == true && c1.Menu == null, "shell callbacks do not tear down a window inline");
        Visual.Pump(120);
        Check(c1.Hover == null && c1.Menu?.IsVisible == true, "tray click replaces the hover card with the menu");
        Click((Button)c1.Menu!.Body.Children[1]);
        Check(c1.Menu == null && sim.State.Console == "b", "select from tray with fake audio");
        Visual.Pump();
        Check(c1.Toast?.IsVisible == true, "OSD displayed");
        var monitor = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        GetWindowRect(new WindowInteropHelper(c1.Toast!).Handle, out var middle);
        Check(Math.Abs((middle.Left + middle.Right) - (monitor.Left + monitor.Right)) < 8 && middle.Bottom <= monitor.Bottom, "bottom center position");
        c1.Switch("a", p with { Notification = Notice.BottomRight, Duration = NoticeLength.Short }); Visual.Pump();
        GetWindowRect(new WindowInteropHelper(c1.Toast!).Handle, out var right);
        Check(right.Right <= monitor.Right && monitor.Right - right.Right < 70 && right.Bottom <= monitor.Bottom, "bottom right position");
        Visual.Pump(1250);
        Check(c1.Toast == null, "OSD auto close");
        c1.Switch("c", p with { Notification = Notice.Off }); Visual.Pump();
        Check(c1.Toast == null && sim.State.Console == "c", "silent mode");
        TrayMessage(0x7b); Visual.Pump(120);
        Click(c1.Menu!.Body.Children.OfType<Button>().Single(button => AutomationProperties.GetName(button) == Lang.T("Settings")));
        Check(c1.Menu == null && c1.Main?.IsVisible == true, "open settings through the tray context menu");
        var window = c1.Main!;
        window.Left = -8000; window.Top = -8000;
        window.LayoutChoice.SelectedIndex = 1; window.ColorChoice.SelectedIndex = 2; window.Alerts.SelectedIndex = 2;
        Click(window.Save);
        Check(c1.Main == null && store.Load()!.Compact && store.Load()!.Accent == Tint.Mint, "save from UI and return to tray");
        c1.Settings();
        window = c1.Main!;
        window.Left = -8000; window.Top = -8000;
        Check(window.LayoutChoice.SelectedIndex == 1 && window.Alerts.SelectedIndex == 2, "restore UI on reopen");
        window.Alerts.SelectedIndex = 1; Click(window.Cancel);
        Check(store.Load()!.Notification == Notice.Off, "cancel retains saved values");
        var edit = new ShortcutDialog(p, 0);
        edit.Capture(p.Slots[1].Hotkey);
        Check(!edit.Accept.IsEnabled, "key editor duplicate");
        edit.Capture(new Shortcut(ModifierKeys.Control | ModifierKeys.Shift, Key.NumPad3));
        Check(edit.Accept.IsEnabled && edit.Result.Slots[0].Hotkey.Key == Key.NumPad3, "key editor keypad");
        edit.Close();
        TrayLifecycle();
    }

    private static void TrayLifecycle()
    {
        bool opened = false;
        using (var tray = new TrayIcon { Pointer = () => new System.Drawing.Point(320, 360), MouseDown = () => false })
        {
            void Notify(int message) => SendMessage(tray.Handle, 0x8001, IntPtr.Zero, (IntPtr)(0x10000 | message));
            Flyout? card = null;
            bool sourceAlive = false;
            tray.Hover += point =>
            {
                card = Flyout.Hover(p, state);
                card.SourceInitialized += (_, _) =>
                {
                    var source = PresentationSource.FromVisual(card);
                    Notify(0x407); // Explorer dismisses the card inside Window.Show().
                    sourceAlive = source is HwndSource { IsDisposed: false };
                };
                card.Place(point);
            };
            tray.Leave += () => card?.Close();
            Notify(0x406);
            Visual.Pump(450);
            Check(sourceAlive && card?.IsVisible == false, "the hover HWND survives initialization and closes after Show returns");
            tray.Open += _ => opened = true;
            Notify(0x401);
        }
        Visual.Pump();
        Check(!opened, "a queued keyboard selection cannot reopen a menu after disposal");
    }
}
