using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using static Soritgil.Theme;

namespace Soritgil;

internal abstract class Editor : Window
{
    protected readonly DockPanel Body = new() { Margin = new Thickness(20) };
    internal Preferences Result { get; private set; }
    protected readonly TextBlock Status = Text("", "Danger", 12);
    internal readonly Button Accept;
    protected Editor(string title, Preferences prefs)
    {
        Result = prefs; Title = title; Setup(this); ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = 500; ResizeMode = ResizeMode.NoResize;
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 12, 0, 0) };
        Accept = Button(T("Apply"), () => DialogResult = true, "Primary"); Accept.MinWidth = 85;
        var cancel = Button(T("Cancel"), () => DialogResult = false);
        cancel.IsCancel = true; cancel.MinWidth = 75; cancel.Margin = new(0, 0, 8, 0);
        footer.Children.Add(cancel); footer.Children.Add(Accept);
        DockPanel.SetDock(footer, Dock.Bottom); Body.Children.Add(footer);
        Status.TextWrapping = TextWrapping.Wrap; Status.Margin = new(0, 8, 0, 0);
        DockPanel.SetDock(Status, Dock.Bottom); Body.Children.Add(Status);
        Content = Body;
    }
    protected void Validate(Func<Preferences> create, string info, bool allowEmpty = false)
    {
        try
        {
            var next = create(); next.Bindings(allowEmpty); Result = next;
            Accept.IsEnabled = true; Status.Text = info; Status.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
        }
        catch (Exception ex) { Accept.IsEnabled = false; Status.Text = ex.Message; Status.SetResourceReference(TextBlock.ForegroundProperty, "Danger"); }
    }
}

internal sealed class DeviceDialog : Editor
{
    private readonly List<Output> selected;
    internal readonly StackPanel Choices = new();
    private readonly Preferences initial;
    internal DeviceDialog(Preferences prefs, Snapshot snapshot) : base(T("Pick"), prefs)
    {
        initial = prefs;
        Height = Math.Min(SystemParameters.WorkArea.Height - 20, 614);
        Width = 540; ResizeMode = ResizeMode.CanResize; MinHeight = 350; MinWidth = 430;
        selected = prefs.Slots.Select(s => snapshot.Find(s.Device.Id) ?? s.Device).ToList();
        var heading = Text(T("DeviceHeading"), "Ink", 17, true);
        heading.Margin = new(0, 0, 0, 14); DockPanel.SetDock(heading, Dock.Top); Body.Children.Add(heading);
        Body.Children.Add(new ScrollViewer { Content = Choices, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var all = selected.Concat(snapshot.Devices).DistinctBy(d => d.Id).ToArray();
        foreach (var item in all)
        {
            bool offline = snapshot.Find(item.Id) == null;
            var c = new CheckBox
            {
                IsChecked = selected.Contains(item),
                Tag = item,
                Margin = new(1, 4, 5, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = item.Name + "\n" + item.Id,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            var label = prefs.Aliases.TryGetValue(item.Id, out var alias) ? $"{alias}  ·  {item.Name}" : item.Name;
            if (all.Count(d => d.Name == item.Name) > 1) label += $" · {item.Id[^Math.Min(9, item.Id.Length)..].TrimEnd('}')}";
            c.Content = new TextBlock { Text = label + (offline ? $" ({T("Offline")})" : ""), TextWrapping = TextWrapping.Wrap };
            c.Click += (_, _) =>
            {
                if (c.IsChecked == true) selected.Add(item); else selected.Remove(item);
                Check();
            };
            Choices.Children.Add(c);
        }
        Check();
    }
    private void Check()
    {
        foreach (CheckBox box in Choices.Children) box.IsEnabled = selected.Count < 9 || box.IsChecked == true;
        Validate(() => initial.WithDevices(selected), selected.Count == 0 ? T("InputSetup") : T("Count", selected.Count));
    }
}

internal sealed class ShortcutDialog : Editor
{
    internal const int UndoTarget = -3;
    internal const int ProfileCycleTarget = -4;
    internal readonly CheckBox Assign = new() { Content = T("ProfileShortcut"), Margin = new(0, 0, 0, 10) };
    private readonly StackPanel controls = new() { Orientation = Orientation.Horizontal };
    private readonly Dictionary<ModifierKeys, CheckBox> boxes = [];
    internal readonly ComboBox KeyList = new() { MinWidth = 0, Width = 104, MinHeight = 32 };
    private readonly int index;
    private bool Optional => index is UndoTarget or ProfileCycleTarget;
    private readonly Preferences initial;
    private readonly TextBlock sample = Text("", "Tone", 18, true);
    internal ShortcutDialog(Preferences prefs, int target) : base(target == -2 ? T("Common") : T("EditKey"), prefs)
    {
        initial = prefs; index = target; SizeToContent = SizeToContent.Height;
        var root = new StackPanel();
        Body.Children.Add(root);
        string name = target switch
        {
            ProfileCycleTarget => T("ProfileCycleKey"),
            UndoTarget => T("Undo"),
            -2 => T("AllShortcuts"),
            -1 => T("NextAction"),
            _ => prefs.Display(prefs.Slots[target].Device)
        };
        root.Children.Add(Text(name, "Ink", 16, true));
        var instruction = Text(target == -2 ? T("ChangeMods") : T("KeysHint"), "Sub");
        instruction.Margin = new(0, 5, 0, 12); root.Children.Add(instruction);
        var assigned = target == ProfileCycleTarget ? prefs.ProfileCycleShortcut : prefs.UndoShortcut;
        if (Optional)
        {
            Assign.IsChecked = assigned.HasValue;
            Assign.Click += (_, _) => Check();
            root.Children.Add(Assign);
        }
        var current = Optional ? assigned ?? new Shortcut(prefs.Common, target == ProfileCycleTarget ? Key.P : Key.Z)
            : target < 0 ? prefs.Cycle : prefs.Slots[target].Hotkey;
        foreach (var mod in Shortcut.Modifiers)
        {
            var box = new CheckBox
            {
                MinWidth = 0,
                Width = 71,
                Content = Shortcut.ModName(mod),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new(0, 0, 12, 0),
                IsChecked = (target == -2 ? prefs.Common : current.Mods).HasFlag(mod)
            };
            box.Click += (_, _) => Check();
            controls.Children.Add(box); boxes.Add(mod, box);
        }
        KeyList.ItemsSource = Shortcut.Keys.Select(Shortcut.KeyName).ToArray();
        KeyList.SelectedIndex = Array.IndexOf(Shortcut.Keys, current.Key);
        AutomationProperties.SetName(KeyList, T("LastKey"));
        KeyList.SelectionChanged += (_, _) => Check();
        if (index != -2) controls.Children.Add(KeyList);
        root.Children.Add(controls);
        sample.Margin = new(0, 15, 0, 2);
        root.Children.Add(sample);
        PreviewKeyDown += (_, e) =>
        {
            if (e.IsRepeat) return;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (Keyboard.Modifiers != ModifierKeys.None && Shortcut.Keys.Contains(key))
            {
                Capture(new(Keyboard.Modifiers, key)); e.Handled = true;
            }
        };
        Check();
    }
    public void Capture(Shortcut key)
    {
        if (Optional) Assign.IsChecked = true;
        foreach (var (m, b) in boxes) b.IsChecked = key.Mods.HasFlag(m);
        if (index != -2) KeyList.SelectedIndex = Array.IndexOf(Shortcut.Keys, key.Key);
        Check();
    }
    private void Check()
    {
        if (Optional && Assign.IsChecked != true)
        {
            controls.IsEnabled = false;
            sample.Text = T("NoShortcut");
            Validate(() => SetOptional(null), T(index == ProfileCycleTarget ? "ProfileCycleHint" : "UndoTrayHint"));
            return;
        }
        controls.IsEnabled = true;
        var mods = boxes.Where(pair => pair.Value.IsChecked == true).Aggregate(ModifierKeys.None, (m, p) => m | p.Key);
        var value = new Shortcut(mods, Shortcut.Keys[Math.Max(0, KeyList.SelectedIndex)]);
        sample.Text = index == -2 ? string.Join(" + ", Shortcut.Modifiers.Where(m => mods.HasFlag(m)).Select(Shortcut.ModName).Append(T("ExistingKeys"))) : value.ToString();
        Validate(() => Optional ? SetOptional(value) : initial.ChangeShortcut(index, value),
            mods.HasFlag(ModifierKeys.Windows) ? T("WindowsKey") :
            index == -2 ? T("ChangedCount", initial.Slots.Count + 1) : T("KeyCheck"));
    }
    private Preferences SetOptional(Shortcut? value) => index == ProfileCycleTarget
        ? initial with { ProfileCycleShortcut = value }
        : initial with { UndoShortcut = value };
}

internal sealed class AliasDialog : Editor
{
    internal readonly TextBox Input = new()
    {
        MaxLength = Output.AliasLimit,
        MinHeight = 34,
        VerticalContentAlignment = VerticalAlignment.Center,
        Margin = new(0, 10, 0, 0)
    };
    internal readonly Button Reset;
    internal AliasDialog(Preferences prefs, Output device) : base(T("AliasTitle"), prefs)
    {
        SizeToContent = SizeToContent.Height;
        Accept.IsDefault = true;
        var root = new StackPanel();
        Body.Children.Add(root);
        var name = Text(device.Name, "Ink", 15, true);
        name.TextWrapping = TextWrapping.Wrap;
        root.Children.Add(name);
        AutomationProperties.SetName(Input, T("Alias"));
        Input.Text = prefs.Aliases.GetValueOrDefault(device.Id) ?? "";
        root.Children.Add(Input);
        var bar = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        Reset = Button(T("AliasReset"), () => { Input.Clear(); Input.Focus(); }, "Link");
        var count = Text("", "Sub", 12);
        Right(bar, Reset);
        bar.Children.Add(count);
        root.Children.Add(bar);
        void CheckName()
        {
            count.Text = $"{Input.Text.Length} / {Output.AliasLimit}";
            Reset.IsEnabled = Input.Text.Length != 0;
            Validate(() => prefs.WithAlias(device.Id, Input.Text), T("AliasInfo"));
        }
        Input.TextChanged += (_, _) => CheckName();
        Loaded += (_, _) => { Input.Focus(); Input.SelectAll(); };
        CheckName();
    }
}
