using System.Windows.Automation;
using System.Windows.Controls;
using static Soritgil.Theme;

namespace Soritgil;

internal sealed class ProfileDialog : Editor
{
    internal readonly TextBox NameInput = new()
    {
        MaxLength = Output.AliasLimit, MinHeight = 34, VerticalContentAlignment = VerticalAlignment.Center
    };
    internal readonly ComboBox PlaybackChoice = OutputPicker(), CallsChoice = OutputPicker();
    private const int InitialPercent = 30;
    internal readonly ComboBox VolumeChoice = new() { MinHeight = 34 };
    internal readonly Slider VolumeSlider = new()
    {
        Minimum = 0, Maximum = 100, SmallChange = 1, LargeChange = 5, TickFrequency = 1,
        IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, MinHeight = 28
    };
    internal readonly CheckBox UseShortcut = new() { Margin = new(0, 14, 0, 6) };
    internal readonly Dictionary<ModifierKeys, CheckBox> Modifiers = [];
    internal readonly ComboBox KeyList = new() { MinWidth = 0, Width = 104, MinHeight = 32 };

    internal static ProfileDialog FromCurrent(Preferences prefs, Snapshot state)
    {
        // A profile can only represent one playback endpoint for both roles.
        if (state.Find(state.Console) == null || state.Find(state.Media) == null || state.Find(state.Calls) == null)
            throw new InvalidOperationException(T("CaptureMissing"));
        if (state.Console != state.Media)
            throw new InvalidOperationException(T("CaptureSplit"));

        var dialog = new ProfileDialog(prefs, state, -1) { Title = T("CaptureProfile") };
        dialog.PlaybackChoice.SelectedValue = state.Console;
        dialog.CallsChoice.SelectedValue = state.Calls;
        return dialog;
    }

    internal ProfileDialog(Preferences prefs, Snapshot state, int index)
        : base(T(index == -1 ? "AddProfile" : "EditProfile"), prefs)
    {
        Width = 530;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height - 16;
        Accept.IsDefault = true;
        var root = new StackPanel();
        Body.Children.Add(new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        void Field(string label, Control control)
        {
            var caption = Text(label, "Sub", 12);
            caption.Margin = new(0, root.Children.Count == 0 ? 0 : 12, 0, 5);
            AutomationProperties.SetName(control, label);
            root.Children.Add(caption);
            root.Children.Add(control);
        }

        var profile = index == -1 ? null : prefs.Profiles[index];
        NameInput.Text = profile?.Name ?? "";
        Field(T("ProfileName"), NameInput);
        Field(T("ProfilePlayback"), PlaybackChoice);
        Field(T("ProfileCalls"), CallsChoice);

        // Prefer live device names while keeping both saved endpoints editable when unplugged.
        var devices = state.Devices.Concat(new[] { profile?.Playback, profile?.Calls }.OfType<Output>())
            .DistinctBy(d => d.Id).ToArray();
        CallsChoice.Items.Add(new ComboBoxItem { Content = T("KeepCalls") });
        foreach (var device in devices)
        {
            var label = prefs.Aliases.TryGetValue(device.Id, out var alias) ? $"{alias}  ·  {device.Name}" : device.Name;
            if (devices.Count(d => d.Name == device.Name) > 1)
                label = $"{device.Id[^Math.Min(9, device.Id.Length)..].TrimEnd('}')} · {label}";
            if (state.Find(device.Id) == null) label = $"({T("Offline")}) {label}";
            foreach (var picker in new[] { PlaybackChoice, CallsChoice })
                picker.Items.Add(new ComboBoxItem { Content = label, Tag = device.Id, ToolTip = device.Name + "\n" + device.Id });
        }
        PlaybackChoice.SelectedValue = profile?.Playback.Id ?? state.Find(state.Console)?.Id ?? devices.FirstOrDefault()?.Id;
        if (profile?.Calls is { } calls) CallsChoice.SelectedValue = calls.Id;
        else CallsChoice.SelectedIndex = 0;

        Field(T("VolumeModeLabel"), VolumeChoice);
        VolumeChoice.ItemsSource = new[] { T("VolumeKeep"), T("VolumeSet"), T("VolumeLimit") };
        VolumeChoice.SelectedIndex = (int)(profile?.VolumeMode ?? VolumeMode.Keep);
        var volumeDetails = new StackPanel { Margin = new(0, 6, 0, 0) };
        var level = new DockPanel();
        var percent = Text("", "Tone", 14, true);
        percent.TextAlignment = TextAlignment.Right;
        percent.Width = 54;
        Right(level, percent);
        VolumeSlider.Value = profile?.VolumePercent ?? InitialPercent;
        AutomationProperties.SetName(VolumeSlider, T("VolumePercentLabel"));
        AutomationProperties.SetHelpText(VolumeSlider, T("VolumeDeviceHint"));
        level.Children.Add(VolumeSlider);
        volumeDetails.Children.Add(level);
        var hint = Text(T("VolumeDeviceHint"), "Sub", 12);
        hint.TextWrapping = TextWrapping.Wrap;
        hint.Margin = new(0, 3, 0, 0);
        volumeDetails.Children.Add(hint);
        root.Children.Add(volumeDetails);

        UseShortcut.Content = T("ProfileShortcut");
        UseShortcut.IsChecked = profile?.Hotkey != null;
        root.Children.Add(UseShortcut);
        var keys = new WrapPanel();
        var used = prefs.Bindings();
        var shortcut = profile?.Hotkey ?? Shortcut.Keys.Where(k => k >= Key.F1 && k <= Key.F11)
            .Select(k => new Shortcut(prefs.Common, k))
            .FirstOrDefault(k => !used.ContainsKey(k), new Shortcut(prefs.Common, Key.F1));
        foreach (var mod in Shortcut.Modifiers)
        {
            var box = new CheckBox
            {
                MinWidth = 0, Width = 71, Margin = new(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
                Content = Shortcut.ModName(mod), IsChecked = shortcut.Mods.HasFlag(mod)
            };
            Modifiers.Add(mod, box);
            keys.Children.Add(box);
        }
        KeyList.ItemsSource = Shortcut.Keys.Select(Shortcut.KeyName).ToArray();
        KeyList.SelectedIndex = Array.IndexOf(Shortcut.Keys, shortcut.Key);
        AutomationProperties.SetName(KeyList, T("LastKey"));
        keys.Children.Add(KeyList);
        root.Children.Add(keys);

        Output? Selected(ComboBox picker) => devices.FirstOrDefault(d => d.Id == (string?)picker.SelectedValue);
        void Check()
        {
            keys.IsEnabled = UseShortcut.IsChecked == true;
            var mode = (VolumeMode)VolumeChoice.SelectedIndex;
            int? value = mode == VolumeMode.Keep ? null : (int)Math.Round(VolumeSlider.Value);
            volumeDetails.Visibility = value.HasValue ? Visibility.Visible : Visibility.Collapsed;
            percent.Text = value.HasValue ? $"{value}%" : "";
            if (NameInput.Text.Length == 0 && PlaybackChoice.SelectedIndex >= 0)
            {
                Accept.IsEnabled = false;
                Status.Text = T("BadProfileName");
                Status.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
                return;
            }
            var mods = Modifiers.Where(pair => pair.Value.IsChecked == true).Aggregate(ModifierKeys.None, (m, p) => m | p.Key);
            Validate(() =>
            {
                var playback = Selected(PlaybackChoice) ?? throw new InvalidOperationException(T("NoDevice"));
                Shortcut? key = null;
                if (keys.IsEnabled)
                {
                    if (KeyList.SelectedIndex < 0) throw new InvalidOperationException(T("KeyRequired"));
                    key = new Shortcut(mods, Shortcut.Keys[KeyList.SelectedIndex]);
                }
                return prefs.WithProfile(index, new AudioProfile(NameInput.Text, playback, Selected(CallsChoice), key, mode, value));
            }, T(!keys.IsEnabled ? "ProfileHint" : mods.HasFlag(ModifierKeys.Windows) ? "WindowsKey" : "KeyCheck"));
        }
        NameInput.TextChanged += (_, _) => Check();
        PlaybackChoice.SelectionChanged += (_, _) =>
        {
            // Never carry a volume chosen for one output over to another.
            VolumeChoice.SelectedIndex = (int)VolumeMode.Keep;
            VolumeSlider.Value = InitialPercent;
            Check();
        };
        VolumeSlider.ValueChanged += (_, _) => Check();
        foreach (var picker in new[] { VolumeChoice, CallsChoice, KeyList })
            picker.SelectionChanged += (_, _) => Check();
        foreach (var box in Modifiers.Values.Append(UseShortcut))
        {
            box.Checked += (_, _) => Check();
            box.Unchecked += (_, _) => Check();
        }
        Loaded += (_, _) => { NameInput.Focus(); NameInput.SelectAll(); };
        PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (!e.IsRepeat && Keyboard.Modifiers != ModifierKeys.None && Shortcut.Keys.Contains(key))
                e.Handled = Capture(new(Keyboard.Modifiers, key));
        };
        Check();
    }

    internal bool Capture(Shortcut shortcut)
    {
        if (UseShortcut.IsChecked != true || NameInput.IsKeyboardFocusWithin) return false;
        foreach (var (mod, box) in Modifiers) box.IsChecked = shortcut.Mods.HasFlag(mod);
        KeyList.SelectedIndex = Array.IndexOf(Shortcut.Keys, shortcut.Key);
        return true;
    }

    private static ComboBox OutputPicker() => new() { MinHeight = 34, SelectedValuePath = nameof(ComboBoxItem.Tag) };
}

internal sealed class RemoveProfileDialog : Editor
{
    internal RemoveProfileDialog(Preferences prefs, int index) : base(T("Profiles"), prefs.WithoutProfile(index))
    {
        SizeToContent = SizeToContent.Height;
        var prompt = Text(T("DeleteProfile", prefs.Profiles[index].Name), "Ink", 15, true);
        prompt.TextWrapping = TextWrapping.Wrap;
        Body.Children.Add(prompt);
        Accept.Content = T("Delete");
        Status.Text = T("ProfileChanged");
        Status.SetResourceReference(TextBlock.ForegroundProperty, "Sub");
    }
}
