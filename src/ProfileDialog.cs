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
    internal readonly ComboBox MicrophoneChoice = OutputPicker(), CallsMicrophoneChoice = OutputPicker();
    internal readonly CheckBox LinkMicrophone = new() { Content = T("SameAsMic") };
    internal readonly CheckBox? IncludeMicrophones;
    internal readonly Button? UseGameChat;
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

        var dialog = new ProfileDialog(prefs, state, -1, capture: true);
        dialog.PlaybackChoice.SelectedValue = state.Console;
        dialog.CallsChoice.SelectedValue = state.Calls;
        return dialog;
    }

    private static string? CaptureInputReason(Snapshot state)
    {
        if (state.InputReadFailed) return T("CaptureInputReadFailed");
        var route = state.InputRoute;
        if (!route.Complete || !route.Connected(state.ForInput())) return T("CaptureInputMissing");
        return route.Console != route.Media ? T("CaptureInputSplit") : null;
    }

    internal ProfileDialog(Preferences prefs, Snapshot state, int index) : this(prefs, state, index, false) { }

    private ProfileDialog(Preferences prefs, Snapshot state, int index, bool capture)
        : base(T(capture ? "CaptureProfile" : index == -1 ? "AddProfile" : "EditProfile"), prefs)
    {
        Width = 530;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height - 16;
        Accept.IsDefault = true;
        var root = new StackPanel();
        Body.Children.Add(new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        void Field(string label, Control control, CheckBox? link = null)
        {
            var caption = Text(label, "Sub", 12);
            var heading = new DockPanel { Margin = new(0, root.Children.Count == 0 ? 0 : 12, 0, 5) };
            if (link != null)
            {
                Right(heading, link);
                AutomationProperties.SetName(link, $"{label} · {link.Content}");
            }
            heading.Children.Add(caption);
            AutomationProperties.SetName(control, label);
            root.Children.Add(heading);
            root.Children.Add(control);
        }

        var profile = index == -1 ? null : prefs.Profiles[index];
        NameInput.Text = profile?.Name ?? "";
        Field(T("ProfileName"), NameInput);
        Field(T("ProfilePlayback"), PlaybackChoice);
        Field(T("ProfileCalls"), CallsChoice);

        var initialOutput = profile == null && prefs.Slots.Count > 0
            ? state.Find(state.Console) ?? state.Devices.FirstOrDefault() : profile?.Playback;
        var outputs = Populate(prefs, state, initialOutput, profile?.Calls, PlaybackChoice, CallsChoice);
        if (profile?.LinkPlayback == true) CallsChoice.SelectedIndex = 1;

        var suggestion = GameChatSuggestion.Find(state.Devices);
        if (suggestion != null)
        {
            var title = T("EditorGameChat", suggestion.Group);
            UseGameChat = Button(title, () =>
            {
                PlaybackChoice.SelectedValue = suggestion.Game.Id;
                CallsChoice.SelectedValue = suggestion.Chat.Id;
                CallsChoice.Focus();
            }, "Link");
            UseGameChat.Content = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap };
            UseGameChat.ToolTip = $"{suggestion.Game.Name}\n{suggestion.Chat.Name}";
            UseGameChat.HorizontalContentAlignment = HorizontalAlignment.Left;
            AutomationProperties.SetName(UseGameChat, title);
            root.Children.Add(UseGameChat);
        }

        string? inputWarning = state.InputReadFailed ? T("InputReadFailed") : null;
        if (capture)
        {
            inputWarning = CaptureInputReason(state);
            IncludeMicrophones = new CheckBox { Content = T("CaptureInputs"), IsEnabled = inputWarning == null };
            if (inputWarning != null) AutomationProperties.SetHelpText(IncludeMicrophones, inputWarning);
        }
        Field(T("Microphone"), MicrophoneChoice, IncludeMicrophones);
        Field(T("CallsMicrophone"), CallsMicrophoneChoice, LinkMicrophone);
        var inputs = Populate(prefs, state, profile?.Microphone, profile?.CallsMicrophone,
            MicrophoneChoice, CallsMicrophoneChoice, input: true);
        LinkMicrophone.IsChecked = profile?.LinkMicrophone == true;
        if (inputWarning != null)
        {
            var warning = Text(inputWarning, "Sub", 12);
            warning.TextWrapping = TextWrapping.Wrap;
            warning.Focusable = true;
            AutomationProperties.SetName(warning, inputWarning);
            warning.Margin = new(0, 4, 0, 0);
            root.Children.Add(warning);
        }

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
        // On first run the first microphone profile can be the only saved action.
        var used = prefs.Bindings(allowEmpty: true);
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

        static Output? Selected(ComboBox picker, Output[] devices) =>
            picker.SelectedValue is string id ? devices.FirstOrDefault(d => d.Id == id) : null;
        void Check()
        {
            keys.IsEnabled = UseShortcut.IsChecked == true;
            var playback = Selected(PlaybackChoice, outputs);
            var calls = Selected(CallsChoice, outputs);
            if (UseGameChat != null && suggestion != null)
                UseGameChat.Visibility = playback == suggestion.Game && calls == suggestion.Chat
                    ? Visibility.Collapsed : Visibility.Visible;
            var linkMic = LinkMicrophone.IsChecked == true;
            CallsMicrophoneChoice.Visibility = linkMic ? Visibility.Collapsed : Visibility.Visible;
            VolumeChoice.IsEnabled = playback != null;
            var mode = playback == null ? VolumeMode.Keep : (VolumeMode)VolumeChoice.SelectedIndex;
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
                Shortcut? key = null;
                if (keys.IsEnabled)
                {
                    if (KeyList.SelectedIndex < 0) throw new InvalidOperationException(T("KeyRequired"));
                    key = new Shortcut(mods, Shortcut.Keys[KeyList.SelectedIndex]);
                }
                return prefs.WithProfile(index, new AudioProfile(NameInput.Text, playback, calls, key, mode, value,
                    Selected(MicrophoneChoice, inputs), linkMic ? null : Selected(CallsMicrophoneChoice, inputs),
                    LinkMicrophone: linkMic, LinkPlayback: CallsChoice.SelectedIndex == 1));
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
        // Offer the common two-role microphone setup until the user makes a separate choice.
        bool suggestLink = profile?.Microphone == null && profile?.CallsMicrophone == null && profile?.LinkMicrophone != true;
        bool suggesting = false;
        MicrophoneChoice.SelectionChanged += (_, _) =>
        {
            if (suggestLink)
            {
                suggesting = true;
                LinkMicrophone.IsChecked = MicrophoneChoice.SelectedValue is string;
                suggesting = false;
            }
            Check();
        };
        void LinkChanged(object sender, RoutedEventArgs e)
        {
            if (!suggesting) suggestLink = false;
            Check();
        }
        CallsMicrophoneChoice.SelectionChanged += LinkChanged;
        LinkMicrophone.Checked += LinkChanged;
        LinkMicrophone.Unchecked += LinkChanged;
        if (IncludeMicrophones is { IsEnabled: true } include)
        {
            bool applying = false;
            var previous = (Main: 0, Calls: 0, Link: false, Suggest: true);
            void ToggleInputs(object sender, RoutedEventArgs e)
            {
                if (applying) return;
                applying = true;
                if (include.IsChecked == true)
                {
                    // Capture both IDs explicitly even if they happen to be the same.
                    previous = (MicrophoneChoice.SelectedIndex, CallsMicrophoneChoice.SelectedIndex,
                        LinkMicrophone.IsChecked == true, suggestLink);
                    suggestLink = false;
                    LinkMicrophone.IsChecked = false;
                    MicrophoneChoice.SelectedValue = state.InputRoute.Console;
                    CallsMicrophoneChoice.SelectedValue = state.InputRoute.Calls;
                }
                else
                {
                    MicrophoneChoice.SelectedIndex = previous.Main;
                    CallsMicrophoneChoice.SelectedIndex = previous.Calls;
                    LinkMicrophone.IsChecked = previous.Link;
                    suggestLink = previous.Suggest;
                }
                applying = false;
            }
            void Edited(object sender, RoutedEventArgs e)
            {
                if (applying || include.IsChecked != true) return;
                // A manual edit takes precedence over restoring the previous selections.
                applying = true;
                include.IsChecked = false;
                applying = false;
            }
            include.Checked += ToggleInputs;
            include.Unchecked += ToggleInputs;
            MicrophoneChoice.SelectionChanged += Edited;
            CallsMicrophoneChoice.SelectionChanged += Edited;
            LinkMicrophone.Checked += Edited;
            LinkMicrophone.Unchecked += Edited;
        }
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

    // Only offer endpoints of the correct direction. Keep disconnected choices editable by ID.
    private static Output[] Populate(Preferences prefs, Snapshot state, Output? primary, Output? calls,
        ComboBox mainPicker, ComboBox callsPicker, bool input = false)
    {
        var live = input ? state.Inputs : state.Devices;
        var devices = live.Concat(new[] { primary, calls }.OfType<Output>()).DistinctBy(d => d.Id).ToArray();
        var pickers = new[] { mainPicker, callsPicker };
        foreach (var picker in pickers)
            picker.Items.Add(new ComboBoxItem { Content = T("EditorKeep") });
        if (!input) callsPicker.Items.Add(new ComboBoxItem { Content = T("SameAsPlayback") });
        foreach (var device in devices)
        {
            var label = input ? prefs.InputName(state, device.Id, device) : prefs.Aliases.GetValueOrDefault(device.Id) ?? device.Name;
            if (prefs.Aliases.ContainsKey(device.Id)) label += $"  ·  {device.Name}";
            if (!input && devices.Count(d => d.Name == device.Name) > 1)
                label = $"{device.Id[^Math.Min(9, device.Id.Length)..].TrimEnd('}')} · {label}";
            if (!(input && state.InputReadFailed) && !live.Any(d => d.Id == device.Id)) label = $"({T("Offline")}) {label}";
            foreach (var picker in pickers)
                picker.Items.Add(new ComboBoxItem { Content = label, Tag = device.Id, ToolTip = device.Name + "\n" + device.Id });
        }
        foreach (var picker in pickers) picker.SelectedIndex = 0;
        if (primary != null) mainPicker.SelectedValue = primary.Id;
        if (calls != null) callsPicker.SelectedValue = calls.Id;
        return devices;
    }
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
