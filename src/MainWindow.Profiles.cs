using System.Windows.Automation;
using System.Windows.Controls;
using static Soritgil.Theme;

namespace Soritgil;

internal partial class MainWindow
{
    private void EditProfile(int index, bool capture = false)
    {
        Snapshot current;
        try { current = audio.Read(); }
        catch { Inform(T("RefreshError"), true); return; }
        try
        {
            UpdateState(current);
            var editor = capture ? ProfileDialog.FromCurrent(Draft, current) : new ProfileDialog(Draft, current, index);
            editor.Owner = this;
            if (editor.ShowDialog() != true) return;
            Draft = editor.Result;
            RenderRows();
            Inform(T("ProfileChanged"));
        }
        catch (Exception ex) { Inform(ex.Message, true); }
    }

    private void RemoveProfile(int index)
    {
        var dialog = new RemoveProfileDialog(Draft, index) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        Draft = dialog.Result;
        RenderRows();
        Inform(T("ProfileChanged"));
    }

    private EndpointLevel? profileLevel;
    internal ProfilePreview NextProfile { get; private set; }
    private void UpdateProfileCycle()
    {
        var next = NextProfile = profileCycle.Preview(Draft, state, profileLevel);
        ProfileCycleButton.IsEnabled = next.Target != null;
        ProfileCycleDetail.Text = Draft.Compact && next.Target != null ? next.Target.Name : next.Text;
        ProfileCycleDetail.Visibility = Draft.Profiles.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ProfileCycleButton.ToolTip = next.Text;
        AutomationProperties.SetHelpText(ProfileCycleButton, next.Text);
        AutomationProperties.SetHelpText(ProfileCycleKey, next.Text);
    }
    private void RenderProfiles()
    {
        Save.IsEnabled = SettingsEditor.IsEnabled && Draft.HasSetup;
        profileLevel = history.MatchingLevel(Draft, state);
        UpdateProfileCycle();
        ProfileList.Children.Clear();
        if (Draft.Profiles.Count == 0)
        {
            var hint = Text(T("ProfileEmpty"), "Sub");
            hint.Margin = new Thickness(15, 12, 15, 12);
            ProfileList.Children.Add(hint);
        }
        for (int i = 0; i < Draft.Profiles.Count; i++)
        {
            int index = i;
            var profile = Draft.Profiles[i];
            if (i > 0)
            {
                var line = new Border { Height = 1 };
                line.SetResourceReference(Border.BackgroundProperty, "Line");
                ProfileList.Children.Add(line);
            }
            int gap = Draft.Compact ? 5 : 8;
            var row = new DockPanel { Margin = new Thickness(5, gap, 12, gap) };
            var delete = Button("", () => RemoveProfile(index), "Flat");
            delete.Content = Theme.Icon("\uE74D", "Sub", 14);
            delete.ToolTip = T("Delete");
            AutomationProperties.SetName(delete, $"{T("Delete")} · {profile.Name}");
            Right(row, delete);
            var edit = Button(T("Edit"), () => EditProfile(index), "Link");
            AutomationProperties.SetName(edit, $"{T("EditProfile")} · {profile.Name}");
            Right(row, edit);
            if (profile.Hotkey is { } hotkey)
                Right(row, Text(hotkey.ToString(), "Sub", 12));
            AddReorderControls(ProfileList, row, index, Draft.Profiles.Count, profile.Name);

            var reason = profile.UnavailableReason(state);
            bool available = reason == null;
            bool active = available && profile.Matches(state) && profile.VolumeMatches(profileLevel);
            string summary = Draft.Summary(profile, state);
            var apply = Button("", () => OnProfile?.Invoke(profile, Draft), "Flat");
            apply.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            apply.IsEnabled = available;
            apply.ToolTip = reason ?? summary;
            if (reason != null) AutomationProperties.SetHelpText(apply, reason);
            AutomationProperties.SetName(apply, T("RunProfile", profile.Name) + " · " + summary);
            var content = new DockPanel();
            var icon = Theme.Icon(active ? "\uE73E" : "\uE9D2", active ? "Tone" : "Ink", 17);
            icon.Margin = new Thickness(0, 0, 13, 0);
            content.Children.Add(icon);
            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = Draft.Compact && profile.VolumeLabel is { } volume ? $"{profile.Name} · {volume}" : profile.Name;
            labels.Children.Add(Text(name, active ? "Tone" : "Ink", Draft.Compact ? 13 : 14, active));
            if (!Draft.Compact || !available)
            {
                var detail = Text(reason ?? summary, "Sub", 12);
                detail.TextWrapping = TextWrapping.Wrap;
                labels.Children.Add(detail);
            }
            content.Children.Add(labels);
            apply.Content = content;
            row.Children.Add(apply);
            ProfileList.Children.Add(row);
        }
    }
}
