using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void ReorderTests()
    {
        var original = p.WithProfile(-1, new("Gaming", b, c, new(ModifierKeys.Alt, Key.F1)))
            .WithProfile(-1, new("Desk", a, null, new(ModifierKeys.Alt, Key.F2)));
        var sim = new Simulated(state with { Devices = [a, b, x] });
        var main = new MainWindow(sim, original, sim.State)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false, ShowInTaskbar = false, Left = -9000, Top = -9000
        };
        Preferences? saved = null;
        int switches = 0;
        main.OnSave = value => saved = value;
        main.OnSwitch = (_, _) => switches++;
        main.OnProfile = (_, _) => switches++;
        main.Show();
        Visual.Pump();
        static DockPanel Row(StackPanel list, int index) => list.Children.OfType<DockPanel>().ElementAt(index);
        static Point Center(DockPanel row)
        {
            var box = LayoutInformation.GetLayoutSlot(row);
            return new Point(box.Left + box.Width / 2, box.Top + box.Height / 2);
        }
        static Button Arrow(DockPanel row, string id) => row.Children.OfType<StackPanel>()
            .SelectMany(panel => panel.Children.OfType<Button>()).Single(b => AutomationProperties.GetAutomationId(b) == id);
        var slots = main.List;
        var profiles = main.ProfileList;
        var first = Row(slots, 0);
        Check(!Arrow(first, "MoveUp").IsEnabled && !Arrow(Row(slots, 2), "MoveDown").IsEnabled,
            "output arrow controls stop at the first and last favorite");
        Check(first.Children.OfType<Thumb>().Single().ActualHeight > 0 &&
            !Row(slots, 3).Children.OfType<Thumb>().Any(), "only favorite rows have drag handles");
        main.DropRow(slots, first, Center(Row(slots, 3)));
        main.DropRow(profiles, first, Center(Row(profiles, 1)));
        main.DropRow(slots, first, new Point(-10, 10));
        Check(main.Draft.Slots.SequenceEqual(original.Slots) && main.Draft.Profiles.SequenceEqual(original.Profiles),
            "cycle, cross-list and outside drops are ignored");
        main.DropRow(slots, first, Center(Row(slots, 2)));
        Visual.Pump();
        Check(main.Draft.Slots.SequenceEqual([p.Slots[1], p.Slots[2], p.Slots[0]]) &&
            main.Draft.Next(state with { Console = b.Id }) == c.Id, "dragging a favorite moves its shortcut and cycle position");
        main.DropRow(slots, first, Center(Row(slots, 1)));
        Check(main.Draft.Slots[0] == p.Slots[1], "stale drag handles cannot reorder new rows");
        Click(Arrow(Row(slots, 1), "MoveUp"));
        Check(main.Draft.Slots[0] == p.Slots[2] && main.Draft.Next(sim.State) == b.Id && main.Draft.Next(state) == c.Id,
            "the new cycle order skips offline devices and takes effect on reconnection");
        main.LayoutChoice.SelectedIndex = 1;
        Visual.Pump();
        main.DropRow(profiles, Row(profiles, 1), Center(Row(profiles, 0)));
        Visual.Pump();
        Check(main.Draft.Profiles.SequenceEqual(original.Profiles.AsEnumerable().Reverse()),
            "compact profile drag keeps the assigned shortcuts and offline endpoints");
        Click(Arrow(Row(profiles, 0), "MoveDown"));
        Check(main.Draft.Profiles.SequenceEqual(original.Profiles), "profile arrows move the complete profile");
        Check(saved == null && original.Slots[0].Device == a && original.Profiles[0].Name == "Gaming" &&
            switches == 0 && sim.Calls.Count == 0, "reordering edits only the draft and never triggers playback");
        Click(main.Save);
        Check(saved is { } result && result.Slots[0].Device == c && result.Cycle == original.Cycle &&
            original.Bindings().All(item => result.Bindings()[item.Key] == item.Value),
            "saving the new order keeps every shortcut mapped to the same command");
        main.Close();
    }
}
