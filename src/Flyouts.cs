using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;

using static Soritgil.Theme;
using Forms = System.Windows.Forms;
using Point = System.Drawing.Point;


namespace Soritgil;

internal sealed class Flyout : Window
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetStyle(IntPtr h, int idx);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetStyle(IntPtr h, int idx, IntPtr v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RectI rect);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    internal readonly StackPanel Body = new();
    private readonly bool passive;
    private readonly DispatcherTimer timer = new();
    internal Flyout(double width, bool passive = true)
    {
        this.passive = passive;
        Setup(this); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -20000; Top = -20000; ShowInTaskbar = false; Topmost = true;
        AllowsTransparency = true; Background = Brushes.Transparent; ShowActivated = false; Focusable = !passive;
        SizeToContent = SizeToContent.Height; Width = width;
        var card = new Border { CornerRadius = new(12), BorderThickness = new(1), Padding = new Thickness(passive ? 16 : 6, passive ? 13 : 6, passive ? 16 : 6, passive ? 13 : 6) };
        card.SetResourceReference(Border.BackgroundProperty, "Tile");
        card.SetResourceReference(Border.BorderBrushProperty, "Rim");
        card.Child = passive ? Body : new ScrollViewer { Content = Body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        Content = card;
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            var style = GetStyle(h, -20).ToInt64() | 0x80L;
            if (passive) style |= 0x08000020L;
            SetStyle(h, -20, (IntPtr)style);
        };
        timer.Tick += (_, _) => Close(); Closed += (_, _) => timer.Stop();
        if (!passive)
        {
            // Focus can change inside Show or SetForegroundWindow. Let WPF
            // finish processing activation before destroying the menu HWND.
            Deactivated += (_, _) => Dispatcher.BeginInvoke(() =>
            {
                if (IsVisible && !IsActive) Close();
            });
            PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        }
    }
    internal void Place(Point point, Notice? notice = null, int duration = 0)
    {
        var work = Forms.Screen.FromPoint(point).WorkingArea;
        Opacity = 0; Show();
        if (!IsVisible || PresentationSource.FromVisual(this) is not HwndSource { IsDisposed: false } source) return;
        UpdateLayout();
        var h = source.Handle;
        // Move to the destination monitor first so per-monitor DPI is reflected in the final dimensions.
        SetWindowPos(h, new IntPtr(-1), work.Left + work.Width / 2, work.Top + work.Height / 2, 0, 0, 0x11);
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        MaxHeight = Math.Max(100, (work.Height - 24) / dpi); UpdateLayout();
        void Position()
        {
            if (source.IsDisposed || !GetWindowRect(h, out var size)) return;
            var gap = (int)(14 * dpi);
            int width = size.Right - size.Left, height = size.Bottom - size.Top;
            int x = notice switch { Notice.BottomCenter => work.Left + (work.Width - width) / 2, Notice.BottomRight => work.Right - width - gap, _ => point.X - width / 2 };
            int y = notice != null ? work.Bottom - height - gap : point.Y - height - gap;
            if (notice == null && y < work.Top) y = point.Y + gap;
            x = Math.Clamp(x, work.Left + 4, Math.Max(work.Left + 4, work.Right - width - 4));
            y = Math.Clamp(y, work.Top + 4, Math.Max(work.Top + 4, work.Bottom - height - 4));
            SetWindowPos(h, new IntPtr(-1), x, y, 0, 0, 0x11);
        }
        Position();
        // Refreshing a hover card may wrap a longer alias onto a second line.
        if (passive && notice == null)
            SizeChanged += (_, _) => Dispatcher.InvokeAsync(() =>
            {
                if (IsVisible) Position();
            }, DispatcherPriority.Loaded);
        Opacity = 1;
        if (!passive)
        {
            SetForegroundWindow(h);
            if (IsVisible && Activate()) MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
        if (duration > 0) { timer.Interval = TimeSpan.FromMilliseconds(duration); timer.Start(); }
    }
    private void Divide()
    {
        var b = new Border { Height = 1, Margin = new Thickness(0, passive ? 10 : 4, 0, passive ? 10 : 4) };
        b.SetResourceReference(Border.BackgroundProperty, "Rim"); Body.Children.Add(b);
    }
    private void Detail(string label, string value, bool highlight = false)
    {
        var line = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        var title = Text(label, "Sub", 13); title.Width = 106;
        var content = Text(value, highlight ? "Tone" : "Ink", 13, true);
        content.TextWrapping = TextWrapping.Wrap;
        line.Children.Add(title); line.Children.Add(content);
        Body.Children.Add(line);
    }
    internal static Flyout Hover(Preferences p, Snapshot state, string? lastError = null,
        IReadOnlyDictionary<Shortcut, int>? unavailable = null, ProfilePreview? nextProfile = null)
    {
        var w = new Flyout(365);
        w.SetHover(p, state, lastError, unavailable, nextProfile); return w;
    }
    internal void SetHover(Preferences p, Snapshot state, string? lastError = null,
        IReadOnlyDictionary<Shortcut, int>? unavailable = null, ProfilePreview? nextProfile = null)
    {
        Body.Children.Clear();
        var active = state.Find(state.Console);
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
        var glyph = new Image { Width = 23, Height = 23, Source = Theme.Mark };
        glyph.Margin = new(0, 0, 11, 0); top.Children.Add(glyph);
        top.Children.Add(Text(T("App"), "Ink", 15, true));
        Body.Children.Add(top);
        if (ReferenceEquals(state, Snapshot.Empty)) Detail(T("Current"), T("RefreshError"));
        else
        {
            if (state.Devices.Length > 0 || p.Slots.Count > 0)
            {
                Detail(T("Current"), active == null ? T("NoDevice") : p.Display(active));
                Detail(T("Calls"), state.Find(state.Calls) is { } call ? p.Display(call) : T("None"));
            }
            foreach (var (label, value) in p.InputDetails(state)) Detail(label, value);
            if (p.Slots.Count > 0 || p.Profiles.Count > 0) Divide();
            if (p.Slots.Count > 0)
            {
                var next = state.Find(p.Next(state));
                Detail(T("Next"), next == null ? T("None") : p.Display(next));
            }
            if (p.Profiles.Count > 0)
            {
                var choice = nextProfile ?? new ProfileCycle().Preview(p, state, null);
                Detail(T("NextProfile"), choice.Target?.Name ?? choice.Detail, choice.Target != null);
                if (choice.Target != null)
                {
                    var changes = Text(choice.Detail, "Sub", 12);
                    changes.TextWrapping = TextWrapping.Wrap;
                    changes.Margin = new Thickness(106, 0, 0, 2);
                    Body.Children.Add(changes);
                }
            }
        }
        if (lastError != null)
        {
            Divide();
            var error = Text(T("LastFailure", lastError), "Danger", 12);
            error.TextWrapping = TextWrapping.Wrap;
            Body.Children.Add(error);
        }
        Divide();
        var tail = new DockPanel();
        if ((p.Slots.Count > 0 ? p.Cycle : p.ProfileCycleShortcut) is { } shortcut)
        {
            bool activeKey = unavailable?.ContainsKey(shortcut) != true;
            Right(tail, Text(T(p.Slots.Count > 0 ? "Cycle" : "NextProfile") + "  " +
                (activeKey ? shortcut.ToString() : T("KeyInactive")), activeKey ? "Tone" : "Danger", 12, true));
        }
        tail.Children.Add(Text(T("TrayClick"), "Sub", 12));
        Body.Children.Add(tail);
    }
    internal static Flyout Alert(string name, string icon, bool error = false)
    {
        var w = new Flyout(312);
        var row = new DockPanel();
        var glyph = Theme.Icon(icon, error ? "Danger" : "Tone", 23); glyph.Margin = new(0, 0, 14, 0); row.Children.Add(glyph);
        var title = Text(name, "Ink", 14, true); title.TextWrapping = TextWrapping.Wrap;
        row.Children.Add(title); w.Body.Children.Add(row); return w;
    }
    internal static Flyout RouteAlert(Preferences p, Snapshot state, string? title = null, bool inputs = false)
    {
        var current = state.Find(state.Console);
        string Name(string? id) => state.Find(id) is { } item ? p.Display(item) : T("None");
        string glyph = current == null ? "\uE767" : Glyph(current);
        if (!inputs && state.Console == state.Media && state.Media == state.Calls)
        {
            var label = current == null ? T("NoDevice") : Name(state.Console);
            return Alert(title == null ? label : $"{title} · {label}", glyph);
        }
        var popup = Alert(title ?? T("Routed"), glyph);
        popup.Divide();
        if (state.Devices.Length != 0 || !inputs)
        {
            popup.Detail(T("ProfilePlayback"), Name(state.Console));
            if (state.Media != state.Console) popup.Detail(T("Media"), Name(state.Media));
            popup.Detail(T("Calls"), Name(state.Calls));
        }
        if (inputs)
            foreach (var (label, value) in p.InputDetails(state)) popup.Detail(label, value);
        return popup;
    }
    internal static Flyout Menu(Preferences p, Snapshot state, Action<string?> change, Action settings, Action exit,
        Action<AudioProfile> applyProfile, Action? undo = null, string? undoReason = null,
        string? preview = null, bool volumeOnly = false, EndpointLevel? profileLevel = null,
        bool draft = false, IReadOnlyDictionary<Shortcut, int>? unavailable = null,
        Action? cycleProfile = null, string? undoLabel = null, ProfilePreview? nextProfile = null)
    {
        var w = new Flyout(378, false);
        void NoticeLine(string text, string id)
        {
            var info = Text(text, id == "DraftMenu" ? "Tone" : "Sub", 12);
            info.Margin = new Thickness(10, 3, 10, 6);
            info.TextWrapping = TextWrapping.Wrap;
            info.Focusable = true;
            AutomationProperties.SetAutomationId(info, id);
            AutomationProperties.SetName(info, text);
            w.Body.Children.Add(info);
        }
        if (draft) { NoticeLine(T("DraftMenu"), "DraftMenu"); w.Divide(); }
        void Add(string label, string glyph, Shortcut? key, Action clicked, bool current = false, bool enabled = true, string? tooltip = null,
            string? detail = null)
        {
            var button = Button("", () => { w.Close(); clicked(); }, "Flat");
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch; button.ToolTip = tooltip;
            ToolTipService.SetShowOnDisabled(button, true);
            AutomationProperties.SetName(button, label);
            button.IsEnabled = enabled; button.Padding = new Thickness(10, p.Compact ? 5 : 10, 10, p.Compact ? 5 : 10);
            var panel = new DockPanel();
            string? keyError = null;
            if (key is { } shortcut)
            {
                if (unavailable != null && unavailable.TryGetValue(shortcut, out int error))
                    keyError = T("RegisterError", shortcut, error);
                var t = Text(keyError == null ? shortcut.ToString() : T("KeyInactive"), keyError == null ? "Sub" : "Danger", 12);
                t.Margin = new(8, 0, 0, 0);
                Right(panel, t);
            }
            var symbol = Theme.Icon(current ? "\uE73E" : glyph, current ? "Tone" : "Sub", 16); symbol.Margin = new(0, 0, 12, 0); panel.Children.Add(symbol);
            var heading = Text(label, current ? "Tone" : "Ink", p.Compact ? 13 : 14, current);
            panel.Children.Add(heading);
            if (detail == null) button.Content = panel;
            else
            {
                var lines = new StackPanel();
                lines.Children.Add(panel);
                var description = Text(detail, "Sub", 12);
                description.Margin = new Thickness(28, 2, 0, 0);
                description.TextWrapping = TextWrapping.Wrap;
                lines.Children.Add(description);
                button.Content = lines;
            }
            if (keyError != null) button.ToolTip = string.Join("\n", new[] { tooltip, keyError }.OfType<string>());
            if (detail != null || keyError != null)
                AutomationProperties.SetHelpText(button, string.Join("\n", new[] { detail, keyError }.OfType<string>()));
            w.Body.Children.Add(button);
        }
        foreach (var s in p.Slots)
        {
            var d = state.Find(s.Device.Id);
            Add(p.Display(d ?? s.Device) + (d == null ? $" ({T("Offline")})" : ""), Glyph(s.Device), s.Hotkey, () => change(s.Device.Id), state.Console == s.Device.Id, d != null, d?.Name ?? s.Device.Name);
        }
        if (p.Slots.Count > 0)
            Add(T("NextAction"), "\uE8EE", p.Cycle, () => change(null), false, p.Next(state) != null);
        var reason = undo == null ? T("UndoEmpty") : undoReason;
        Add(undoLabel ?? T(volumeOnly ? "UndoVolume" : "Undo"), "\uE7A7", p.UndoShortcut, () => undo?.Invoke(),
            enabled: reason == null, tooltip: reason ?? preview, detail: reason == null ? preview : null);
        if (reason != null) NoticeLine(reason, "UndoReason");
        if (p.Profiles.Count > 0)
        {
            w.Divide();
            var title = Text(T("Profiles"), "Sub", 12, true);
            title.Margin = new Thickness(10, 5, 0, 3);
            w.Body.Children.Add(title);
            foreach (var profile in p.Profiles)
            {
                string? problem = profile.UnavailableReason(state);
                bool available = problem == null;
                string label = available ? profile.Name : $"{profile.Name} ({T("Offline")})";
                Add(label, "\uE9D2", profile.Hotkey, () => applyProfile(profile),
                    available && profile.Matches(state) && profile.VolumeMatches(profileLevel), available,
                    p.Summary(profile, state), problem ?? (profile.UsesInputs ? p.Summary(profile, state) : profile.VolumeLabel));
            }
            if (cycleProfile != null)
            {
                var choice = nextProfile ?? new ProfileCycle().Preview(p, state, profileLevel);
                Add(T("ProfileCycle"), "\uE8EE", p.ProfileCycleShortcut, cycleProfile,
                    enabled: choice.Target != null, tooltip: choice.Text, detail: choice.Text);
            }
        }
        w.Divide(); Add(T("Settings"), "\uE713", null, settings); Add(T("Exit"), "\uE7E8", null, exit);
        return w;
    }
}
[StructLayout(LayoutKind.Sequential)]
internal struct RectI { public int Left, Top, Right, Bottom; }
