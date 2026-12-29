using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using static Soritgil.Theme;

namespace Soritgil;

internal partial class MainWindow : Window
{
    private readonly IAudio audio;
    private Snapshot state = Snapshot.Empty;
    private readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromSeconds(2) };
    internal Preferences Draft { get; private set; }
    internal Action<Preferences>? OnSave;
    internal Func<LoginState>? OnDisableLoginOnly;
    internal Action<Preferences, Snapshot>? OnPreview;
    internal Action<Preferences, Snapshot>? OnTray;
    internal Action<string?, Preferences>? OnSwitch;
    internal Action<AudioProfile, Preferences>? OnProfile;
    internal Action<Preferences>? OnCycleProfile;
    internal Action<Preferences>? OnUndo;
    private readonly RouteHistory history;
    private readonly ProfileCycle profileCycle;
    internal ShortcutDialog? Editing;
    private bool translating;
    private readonly bool firstRun;
    private LoginState loginState;
    internal bool InDialog => OwnedWindows.Count > 0;

    internal MainWindow(IAudio audio, Preferences initial, Snapshot initialState, bool first = false, LoginState loginState = default,
        RouteHistory? history = null, ProfileCycle? profileCycle = null)
    {
        this.history = history ?? new RouteHistory();
        this.profileCycle = profileCycle ?? new ProfileCycle();
        this.audio = audio; state = initialState; Draft = initial;
        this.loginState = loginState;
        firstRun = first;
        Translate(initial.Language);
        InitializeComponent(); Setup(this);
        MaxHeight = Math.Max(MinHeight, SystemParameters.WorkArea.Height - 16);
        if (initial.Profiles.Count == 0) Height -= 76;
        if (initial.Compact) Height -= 114;
        Login.IsEnabled = loginState.Editable;
        Login.IsChecked = loginState.Enabled;
        Login.Checked += (_, _) => UpdateLogin();
        Login.Unchecked += (_, _) => UpdateLogin();
        LoginJump.Click += (_, _) =>
        {
            UIElement target = Login.IsEnabled ? Login : LoginHint;
            target.Focus();
            LoginRow.BringIntoView();
        };
        DisableLoginOnly.Click += (_, _) => DisableStartup();
        Link.IsChecked = initial.LinkCalls;
        SetLabels();
        LanguageChoice.SelectionChanged += (_, _) =>
        {
            if (translating || LanguageChoice.SelectedIndex < 0) return;
            Draft = Draft with { Language = (UiLanguage)LanguageChoice.SelectedIndex };
            Translate(Draft.Language);
            SetLabels();
            UpdateStyle();
        };
        foreach (var combo in new[] { ModeChoice, LayoutChoice, ColorChoice, Alerts, Duration })
            combo.SelectionChanged += (_, _) => UpdateStyle();
        Link.Click += (_, _) => UpdateStyle();
        Save.Click += (_, _) =>
        {
            try { Draft.Bindings(); OnSave?.Invoke(Draft); }
            catch (Exception ex) { Inform(ex.Message, true); }
        };
        Cancel.Click += (_, _) => Close();
        Preview.Click += (_, _) => OnPreview?.Invoke(Draft, state);
        Tray.Click += (_, _) => OnTray?.Invoke(Draft, state);
        Pick.Click += (_, _) => PickDevices();
        ManageDevices.Click += (_, _) => OpenDeviceManager();
        AddProfile.Click += (_, _) => EditProfile(-1);
        CaptureProfile.Click += (_, _) => EditProfile(-1, true);
        ProfileCycleKey.Click += (_, _) => Edit(ShortcutDialog.ProfileCycleTarget);
        ProfileCycleButton.Click += (_, _) => OnCycleProfile?.Invoke(Draft);
        UndoKey.Click += (_, _) => Edit(ShortcutDialog.UndoTarget);
        Restore.Click += (_, _) => OnUndo?.Invoke(Draft);
        Common.Click += (_, _) => Edit(-2);
        refresh.Tick += (_, _) =>
        {
            if (!IsVisible || InDialog || WindowState == WindowState.Minimized) return;
            try { UpdateState(audio.Read()); }
            catch { UpdateState(Snapshot.Empty); Inform(T("RefreshError"), true); }
        };
        Loaded += (_, _) => refresh.Start();
        Closed += (_, _) => refresh.Stop();
        UpdateStyle();
    }
    private void SetLabels()
    {
        translating = true;
        try
        {
            LanguageChoice.ItemsSource = new[] { T("System"), "한국어", "English" };
            LanguageChoice.SelectedIndex = (int)Draft.Language;
            LayoutChoice.ItemsSource = new[] { T("Standard"), T("Compact") };
            LayoutChoice.SelectedIndex = Draft.Compact ? 1 : 0;
            ModeChoice.ItemsSource = new[] { T("System"), T("Light"), T("Dark") };
            ModeChoice.SelectedIndex = (int)Draft.Mode;
            ColorChoice.ItemsSource = new[] { T("System"), T("Blue"), T("Mint"), T("Violet") };
            ColorChoice.SelectedIndex = (int)Draft.Accent;
            Alerts.ItemsSource = new[] { T("Center"), T("Right"), T("Silent") };
            Alerts.SelectedIndex = (int)Draft.Notification;
            Duration.ItemsSource = new[] { T("Short"), T("Normal"), T("Long") };
            Duration.SelectedIndex = (int)Draft.Duration;
            Inform(T(firstRun ? Draft.Slots.Count == 0 && state.Inputs.Length > 0 ? "InputFirst" : "First" : "Ready"));
        }
        finally { translating = false; }
    }
    internal void Inform(string message, bool error = false)
    {
        Message.Text = message; Message.SetResourceReference(TextBlock.ForegroundProperty, error ? "Danger" : "Sub");
    }
    internal void SetEditingEnabled(bool enabled)
    {
        SettingsEditor.IsEnabled = LoginJump.IsEnabled = Tray.IsEnabled = ManageDevices.IsEnabled = enabled;
        Save.IsEnabled = enabled && Draft.HasSetup;
    }
    private void UpdateLogin()
    {
        var status = T(loginState.Status switch
        {
            LoginStatus.Moved => "LoginPrevious",
            LoginStatus.Conflict => "LoginConflict",
            LoginStatus.Unavailable => "LoginUnknown",
            _ => loginState.Enabled ? "On" : "Off"
        });
        var requested = Login.IsChecked == true;
        bool pending = loginState.Editable && requested != loginState.Enabled;
        if (pending)
            status = T("LoginPending", status, T(requested ? "On" : "Off"));
        LoginSummary.Text = T("LoginStatus", status);
        AutomationProperties.SetName(LoginJump, LoginSummary.Text);
        AutomationProperties.SetHelpText(Login, LoginSummary.Text);
        LoginHint.Text = pending ? status : T(loginState.HintKey);
        LoginHint.Visibility = Draft.Compact && !pending && loginState.Status is LoginStatus.Off or LoginStatus.On
            ? Visibility.Collapsed : Visibility.Visible;
        LoginHint.Focusable = !loginState.Editable;
        DisableLoginOnly.Visibility = loginState.Status == LoginStatus.On ? Visibility.Visible : Visibility.Collapsed;
    }
    private void DisableStartup()
    {
        if (loginState.Status != LoginStatus.On || OnDisableLoginOnly == null) return;
        try
        {
            var updated = OnDisableLoginOnly();
            if (updated.Status != LoginStatus.Off) throw new InvalidOperationException(T("LoginChanged"));
            loginState = updated;
            Login.IsChecked = false;
            UpdateLogin();
            Login.Focus();
            Inform(T("LoginDisabled"));
        }
        catch (Exception ex)
        {
            Inform(ex is InvalidOperationException && ex.Message == T("LoginChanged") ? T("LoginChanged") : T("LoginWrite"), true);
        }
    }
    internal void UpdateState(Snapshot next)
    {
        if (state.Same(next) && ReferenceEquals(state, Snapshot.Empty) == ReferenceEquals(next, Snapshot.Empty))
        {
            UpdateUndo(next);
            if (profileLevel != history.MatchingLevel(Draft, next)) RenderProfiles();
            else UpdateProfileCycle();
            return;
        }
        state = next; RenderRows();
    }
    private void UpdateUndo(Snapshot current)
    {
        string? reason = ReferenceEquals(current, Snapshot.Empty) ? T("RefreshError") : history.UnavailableReason(current);
        string? preview = reason == null ? history.Preview(Draft, current) : null;
        UndoLabel.Text = history.UndoLabel;
        AutomationProperties.SetName(UndoKey, T("KeyFor", UndoLabel.Text, UndoKey.Content));
        UndoPreview.Text = preview ?? "";
        UndoPreview.Visibility = preview == null ? Visibility.Collapsed : Visibility.Visible;
        UndoReason.Text = reason ?? "";
        UndoReason.Visibility = reason == null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(UndoReason, reason == null ? "" : UndoLabel.Text + " · " + reason);
        AutomationProperties.SetHelpText(UndoKey, reason ?? "");
        Restore.IsEnabled = reason == null;
        Restore.ToolTip = reason ?? preview ?? UndoLabel.Text;
        AutomationProperties.SetName(Restore, UndoLabel.Text);
        AutomationProperties.SetHelpText(Restore, (string)Restore.ToolTip);
    }
    private void UpdateStyle()
    {
        if (translating) return;
        Draft = Draft with
        {
            Mode = (UiMode)ModeChoice.SelectedIndex,
            Accent = (Tint)ColorChoice.SelectedIndex,
            Compact = LayoutChoice.SelectedIndex == 1,
            LinkCalls = Link.IsChecked == true,
            Notification = (Notice)Alerts.SelectedIndex,
            Duration = (NoticeLength)Duration.SelectedIndex
        };
        Preview.IsEnabled = Duration.IsEnabled = Draft.Notification != Notice.Off;
        Hint.Text = Draft.LinkCalls ? T("LinkedHint") : T("UnlinkedHint");
        Theme.Apply(Draft);
        RenderRows();
    }
    private void PickDevices()
    {
        try
        {
            UpdateState(audio.Read());
            var dlg = new DeviceDialog(Draft, state) { Owner = this };
            if (dlg.ShowDialog() == true) { Draft = dlg.Result; RenderRows(); Inform(T("ListSaved")); }
        }
        catch (Exception ex) { Inform(ex.Message, true); }
    }
    private void OpenDeviceManager()
    {
        try
        {
            UpdateState(audio.Read());
            var dialog = new DeviceManagerDialog(Draft, state) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            if (dialog.Replacing)
            {
                var current = audio.Read();
                UpdateState(current);
                Draft = dialog.Confirm(current);
            }
            else Draft = dialog.Result;
            RenderRows();
            Inform(T("ProfileChanged"));
        }
        catch (InvalidDataException ex) { Inform(ex.Message, true); }
        catch { Inform(T("RefreshError"), true); }
    }
    private void EditAlias(Output device)
    {
        var dialog = new AliasDialog(Draft, device) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        Draft = dialog.Result;
        RenderRows();
        Inform(T("AliasSaved"));
    }
    private void Edit(int index)
    {
        try
        {
            Editing = new ShortcutDialog(Draft, index) { Owner = this };
            if (Editing.ShowDialog() == true) { Draft = Editing.Result; RenderRows(); Inform(T("KeySaved")); }
        }
        finally { Editing = null; }
    }
    private void RenderRows()
    {
        bool compact = Draft.Compact;
        var display = compact ? Visibility.Collapsed : Visibility.Visible;
        Wave.Visibility = Phone.Visibility = Bell.Visibility = Power.Visibility = Hint.Visibility = UndoIcon.Visibility = display;
        UndoLabel.FontSize = compact ? 13 : 14;
        UndoReason.Margin = new Thickness(compact ? 9 : 42, 0, 9, 4);
        UndoRow.Margin = new Thickness(5, compact ? 5 : 8, 12, compact ? 5 : 8);
        UndoKey.MinHeight = compact ? 28 : 32;
        UndoKey.Content = Draft.UndoShortcut?.ToString() ?? T("NoShortcut");
        ProfileCycleIcon.Visibility = display;
        ProfileCycleLabel.FontSize = compact ? 13 : 14;
        ProfileCycleRow.Margin = UndoRow.Margin;
        ProfileCycleKey.MinHeight = UndoKey.MinHeight;
        ProfileCycleKey.Content = Draft.ProfileCycleShortcut?.ToString() ?? T("NoShortcut");
        AutomationProperties.SetName(ProfileCycleKey, T("KeyFor", T("ProfileCycle"), ProfileCycleKey.Content));
        UpdateUndo(state);
        UpdateLogin();
        CallsRow.Margin = AlertsRow.Margin = LoginRow.Margin = new Thickness(15, compact ? 6 : 10, 15, compact ? 6 : 10);
        List.Children.Clear();
        int i = 0;
        foreach (var slot in Draft.Slots)
        {
            var d = state.Find(slot.Device.Id) ?? slot.Device;
            bool offline = state.Find(d.Id) == null;
            string sub = offline ? T("Offline") : d.IsHeadset ? T("Headset") : d.Name.Contains("Voicemeeter") ? T("Virtual") :
                d.Name.Contains("스피커") || d.Name.Contains("Speaker", StringComparison.OrdinalIgnoreCase) ? T("Speakers") : d.Name.Contains("NVIDIA") ? T("Monitor") : T("Playback");
            if (d.Id == state.Console) sub += " · " + T("InUse");
            AddRow(i++, d, sub, slot.Hotkey, offline);
        }
        if (i == 0)
            List.Children.Add(new TextBlock { Text = T(Draft.HasSetup ? "InputSetup" : state.Inputs.Length > 0 ? "InputFirst" : "Empty"),
                Margin = new(15), TextWrapping = TextWrapping.Wrap });
        else AddRow(-1, null, T("Order"), Draft.Cycle, false);
        RenderProfiles();
        string NameFor(string? id) => state.Find(id) is { } item ? Draft.Display(item) : T("None");
        Current.Text = NameFor(state.Console) + "      ·      " + T("Calls") + "   " + NameFor(state.Calls);
        Current.ToolTip = Current.Text;
        OutputStatus.Visibility = state.Devices.Length == 0 && i == 0 ? Visibility.Collapsed : Visibility.Visible;
        var inputs = Draft.InputDetails(state).ToArray();
        InputCaption.Text = inputs[0].Label;
        CurrentInputs.Text = string.Join("      ·      ", inputs.Select((entry, index) =>
            index == 0 ? entry.Value : entry.Label + "   " + entry.Value));
        CurrentInputs.ToolTip = string.Join("\n", inputs.Select(entry => entry.Label + " · " + entry.Value));
        AutomationProperties.SetName(CurrentInputs, (string)CurrentInputs.ToolTip);
        Common.IsEnabled = Draft.Slots.Count != 0;
        Link.IsEnabled = Draft.Slots.Count != 0;
        CaptureProfile.IsEnabled = state.Devices.Length != 0 && Draft.HasSetup;
        AddProfile.IsEnabled = state.Devices.Length != 0 || state.Inputs.Length != 0;
    }
    private void AddRow(int index, Output? d, string detail, Shortcut key, bool offline)
    {
        if (List.Children.Count > 0) { var line = new Border { Height = 1 }; line.SetResourceReference(Border.BackgroundProperty, "Line"); List.Children.Add(line); }
        bool compact = Draft.Compact, current = d != null && d.Id == state.Console;
        var row = new DockPanel { Margin = new Thickness(0, compact ? 5 : 8, 12, compact ? 5 : 8) };
        var bar = new Border { Width = 3, Margin = new(0, 6, 2, 6), CornerRadius = new(2) };
        if (current) bar.SetResourceReference(Border.BackgroundProperty, "Tone");
        row.Children.Add(bar);
        var change = Button(key.ToString(), () => Edit(index));
        change.VerticalAlignment = VerticalAlignment.Center;
        change.ToolTip = T("EditKey");
        var label = d == null ? T("NextAction") : Draft.Display(d);
        AutomationProperties.SetName(change, T("KeyFor", label, key));
        var keyRow = new StackPanel { Orientation = Orientation.Horizontal };
        keyRow.Children.Add(Text(key.ToString(), "Ink", compact ? 12 : 13));
        if (!compact) { var edit = Theme.Icon("\uE70F", "Sub", 12); edit.Margin = new(10, 0, 0, 0); keyRow.Children.Add(edit); }
        change.Content = keyRow; change.Padding = new Thickness(11, 4, 11, 4);
        change.MinHeight = compact ? 28 : 32; Right(row, change);
        if (d != null)
        {
            var alias = Button(T("Alias"), () => EditAlias(d), "Link");
            alias.Margin = new Thickness(0, 0, 6, 0);
            alias.VerticalAlignment = VerticalAlignment.Center;
            alias.ToolTip = T("AliasFor", d.Name);
            AutomationProperties.SetName(alias, T("AliasFor", label));
            Right(row, alias);
            AddReorderControls(List, row, index, Draft.Slots.Count, label);
        }
        var action = Button("", () => OnSwitch?.Invoke(d?.Id, Draft), "Flat");
        action.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        action.IsEnabled = !offline;
        action.ToolTip = (d?.Name ?? T("ConnectedNext")) + " · " + T(offline ? "Offline" : "SwitchNow");
        action.Padding = new(10, 2, 8, 2);
        AutomationProperties.SetName(action, d == null ? label : T("SwitchTo", label));
        var left = new DockPanel();
        if (!compact)
        {
            var icon = Theme.Icon(d == null ? "\uE8EE" : Glyph(d), current ? "Tone" : "Ink");
            icon.Margin = new(0, 0, 13, 0); left.Children.Add(icon);
        }
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(Text((compact && current ? "✓  " : "") + label + (compact && offline ? $" ({T("Offline")})" : ""), current && compact ? "Tone" : "Ink", compact ? 13 : 14, current));
        if (!compact) names.Children.Add(Text(detail, current ? "Tone" : "Sub", 12));
        left.Children.Add(names); action.Content = left;
        row.Children.Add(action); List.Children.Add(row);
    }
}
