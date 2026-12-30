using System.Windows.Automation;
using System.Windows.Controls;
using static Soritgil.Theme;

namespace Soritgil;

internal sealed class DeviceManagerDialog : Editor
{
    private readonly Preferences initial;
    private readonly Snapshot opened;
    private readonly DeviceReplacement[] missing;
    private readonly StackPanel destination = new();
    internal readonly ComboBox SavedDevice = Picker("ManagerSource"), NewDevice = Picker("ManagerTarget");
    internal readonly Dictionary<string, TextBox> AliasBoxes = [];
    internal readonly TextBlock Impact = Line("", "Sub");
    internal bool Replacing => SavedDevice.SelectedIndex > 0;

    internal DeviceManagerDialog(Preferences prefs, Snapshot state) : base(T("DeviceManager"), prefs)
    {
        initial = prefs;
        opened = state;
        missing = DeviceReplacement.Missing(prefs, state).ToArray();
        Width = 550;
        MaxHeight = SystemParameters.WorkArea.Height - 16;
        SizeToContent = SizeToContent.Height;
        var root = new StackPanel();
        Body.Children.Add(new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        if (missing.Length > 0)
        {
            root.Children.Add(Line(T("ManagerMissing"), "Ink", 16, true));
            root.Children.Add(Line(T("ManagerSource"), "Sub"));
            SavedDevice.Items.Add(new ComboBoxItem { Content = T("EditorKeep") });
            foreach (var entry in missing)
            {
                var type = T(entry.Input ? "ManagerInput" : "ManagerOutput");
                var label = entry.Input ? initial.InputChoice(opened, entry.Source) :
                    NamedOutput(entry.Source, missing.Where(d => !d.Input).Select(d => d.Source));
                SavedDevice.Items.Add(Item(entry.Source, $"{type} · {label}"));
            }
            SavedDevice.SelectedIndex = 0;
            SavedDevice.SelectionChanged += (_, _) => SelectSource();
            root.Children.Add(SavedDevice);
            destination.Children.Add(Line(T("ManagerTarget"), "Sub"));
            NewDevice.SelectionChanged += (_, _) => Check();
            destination.Children.Add(NewDevice);
            AutomationProperties.SetLiveSetting(Impact, AutomationLiveSetting.Polite);
            Impact.Focusable = true;
            destination.Children.Add(Impact);
            root.Children.Add(destination);
        }

        root.Children.Add(Line(T("ManagerAliases"), "Ink", 16, true));
        var offline = DeviceReplacement.SavedInputs(prefs).Where(d => state.FindInput(d.Id) == null)
            .DistinctBy(d => d.Id).ToArray();
        var inputs = state.Inputs.DistinctBy(d => d.Id).Concat(offline).ToArray();
        if (state.InputReadFailed) root.Children.Add(Line(T("InputReadFailed"), "Danger"));
        else if (inputs.Length == 0) root.Children.Add(Line(T("ManagerNoInputs"), "Sub"));
        if (inputs.Length != 0) root.Children.Add(Line(T("AliasInfo"), "Sub"));
        foreach (var mic in inputs)
        {
            bool connected = state.FindInput(mic.Id) != null;
            // The adjacent field already shows the alias. Include it in the
            // label only when needed to distinguish duplicate devices or aliases.
            bool unique = !inputs.Any(d => d.Id != mic.Id && d.Name.Equals(mic.Name, StringComparison.OrdinalIgnoreCase));
            var label = unique && initial.InputName(opened, mic.Id, mic) == initial.Aliases.GetValueOrDefault(mic.Id)
                ? mic.Name : initial.InputChoice(opened, mic);
            if (!state.InputReadFailed && !connected) label = $"({T("Offline")}) {label}";
            var row = new DockPanel { Margin = new(0, 7, 0, 0) };
            var box = new TextBox
            {
                Width = 200, MinHeight = 34, VerticalContentAlignment = VerticalAlignment.Center,
                Text = initial.Aliases.GetValueOrDefault(mic.Id) ?? "", Margin = new(12, 0, 0, 0)
            };
            AutomationProperties.SetName(box, T("AliasFor", label));
            AutomationProperties.SetHelpText(box, T("AliasInfo"));
            box.TextChanged += (_, _) => Check();
            AliasBoxes.Add(mic.Id, box);
            Right(row, box);
            row.Children.Add(Line(label, "Ink", 13));
            root.Children.Add(row);
        }
        if (missing.Length == 0 && !state.InputReadFailed) root.Children.Add(Line(T("ManagerNoMissing"), "Sub"));
        SelectSource();
    }

    private static TextBlock Line(string value, string color, int size = 12, bool bold = false)
    {
        var label = Text(value, color, size, bold);
        label.TextWrapping = TextWrapping.Wrap;
        label.Margin = new(0, 7, 0, 4);
        return label;
    }

    private static ComboBox Picker(string label)
    {
        var box = new ComboBox { MinHeight = 34, SelectedValuePath = nameof(ComboBoxItem.Tag) };
        AutomationProperties.SetName(box, T(label));
        return box;
    }

    private static ComboBoxItem Item(Output device, string name) =>
        new() { Content = name, Tag = device.Id, ToolTip = name };

    private string NamedOutput(Output device, IEnumerable<Output> devices)
    {
        var same = devices.Where(d => d.Name.Equals(device.Name, StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
        int index = Array.FindIndex(same, d => d.Id == device.Id);
        var label = same.Length < 2 ? device.Name : $"{device.Name} ({index + 1})";
        return initial.Aliases.TryGetValue(device.Id, out var name) ? $"{name} · {label}" : label;
    }

    private void SelectSource()
    {
        destination.Visibility = Replacing ? Visibility.Visible : Visibility.Collapsed;
        NewDevice.Items.Clear();
        if (Replacing)
        {
            var source = missing[SavedDevice.SelectedIndex - 1];
            var devices = source.Input ? opened.Inputs : opened.Devices;
            NewDevice.Items.Add(new ComboBoxItem { Content = T("ManagerChoose") });
            foreach (var device in devices)
                NewDevice.Items.Add(Item(device, source.Input ? initial.InputChoice(opened, device) : NamedOutput(device, devices)));
            NewDevice.SelectedIndex = 0;
            NewDevice.IsEnabled = devices.Length > 0;
        }
        Check();
    }

    // Recheck both IDs against the latest snapshot after the user confirms.
    internal Preferences Confirm(Snapshot state)
    {
        var prefs = initial;
        foreach (var (id, box) in AliasBoxes)
            if ((initial.Aliases.GetValueOrDefault(id) ?? "") != box.Text.Trim())
                prefs = prefs.WithAlias(id, box.Text);
        if (!Replacing) return prefs;
        if (NewDevice.SelectedValue is not string idToUse)
            throw new InvalidDataException(T(NewDevice.Items.Count <= 1 ? "ManagerNoTarget" : "ManagerChoose"));
        var (result, preview) = missing[SavedDevice.SelectedIndex - 1].Apply(prefs, state, idToUse);
        Impact.Text = T("ManagerPreview") + "\n" + preview;
        return result;
    }

    private void Check()
    {
        Impact.Text = "";
        Validate(() => Confirm(opened), T("ManagerHint"), allowEmpty: true);
        Impact.Visibility = Impact.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (ReferenceEquals(Result, initial)) Accept.IsEnabled = false;
    }
}
