using System.Windows.Automation;
using System.Windows.Controls;

namespace Soritgil;

internal partial class MainWindow
{
    private void StartupNotice(string key)
    {
        var message = Theme.Text("", "Ink", 13);
        message.TextWrapping = TextWrapping.Wrap;
        message.Margin = new Thickness(0, 0, 0, 8);
        message.SetResourceReference(TextBlock.TextProperty, "Lang." + key);
        AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);
        StartupMessages.Children.Add(message);
    }

    private static Button StartupAction(string key, Action action)
    {
        var button = Theme.Button("", action);
        button.SetResourceReference(ContentControl.ContentProperty, "Lang." + key);
        button.Margin = new Thickness(0, 0, 8, 12);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        AutomationProperties.SetAutomationId(button, key);
        return button;
    }

    internal void OfferRecovery(SettingsInspection inspection, Action selected, Action retry)
    {
        SetEditingEnabled(false);
        if (inspection.Status == SettingsStatus.Unavailable)
        {
            StartupNotice("LoadFailed");
            StartupMessages.Children.Add(StartupAction("RetryRead", retry));
            return;
        }

        void Choose(Preferences? backup)
        {
            selected();
            StartupMessages.Children.Clear();
            if (backup != null)
            {
                Draft = backup;
                Link.IsChecked = backup.LinkCalls;
                Translate(backup.Language);
                SetLabels();
            }
            SetEditingEnabled(true);
            UpdateStyle();
            StartupNotice(backup != null ? "BackupLoaded" : "FreshDraft");
            LoginJump.Focus();
        }

        StartupNotice(inspection.Backup == null ? "BackupMissing" : "BackupAvailable");
        var choices = new WrapPanel();
        if (inspection.Backup is { } backup)
            choices.Children.Add(StartupAction("RestoreBackup", () => Choose(backup)));
        choices.Children.Add(StartupAction("StartFresh", () => Choose(null)));
        StartupMessages.Children.Add(choices);
    }

    internal void ShowUnavailable(IReadOnlyDictionary<Shortcut, int> unavailable, Action retry)
    {
        StartupMessages.Children.Clear();
        if (unavailable.Count == 0)
        {
            Inform(T("KeysRestored"));
            LoginJump.Focus();
            return;
        }
        StartupNotice("KeyFailures");
        StartupNotice(unavailable.Values.All(code => code == 1409) ? "RetryHint" : "KeyHelp");
        var list = Theme.Text(string.Join("   ·   ", unavailable.Select(pair => $"{pair.Key} (Windows {pair.Value})")), "Danger", 12);
        list.TextWrapping = TextWrapping.Wrap;
        list.Margin = new Thickness(0, 0, 0, 8);
        StartupMessages.Children.Add(list);
        StartupMessages.Children.Add(StartupAction("RetryHotkeys", () =>
        {
            retry();
            ShowUnavailable(unavailable, retry);
            if (unavailable.Count != 0)
            {
                var first = unavailable.First();
                Inform(T("RegisterError", first.Key, first.Value), true);
            }
        }));
    }
}
