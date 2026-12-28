using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Soritgil.Theme;

namespace Soritgil;

internal partial class MainWindow
{
    // Keep pointer capture inside the settings window. A grip drag never clicks
    // the neighboring switch button or sends device information through OLE.
    private sealed class ReorderGrip : Thumb
    {
        public ReorderGrip()
        {
            Template = null;
            Width = 20;
            Focusable = false;
            Cursor = Cursors.SizeNS;
            SetResourceReference(ForegroundProperty, "Sub");
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            for (int i = -1; i <= 1; i++)
            {
                double y = ActualHeight / 2 + i * 5;
                dc.DrawEllipse(Foreground, null, new Point(8, y), 1.2, 1.2);
                dc.DrawEllipse(Foreground, null, new Point(13, y), 1.2, 1.2);
            }
        }
    }

    private static DockPanel? ReorderTarget(StackPanel list, Point position) =>
        list.Children.OfType<DockPanel>().FirstOrDefault(row =>
            row.Tag is int && LayoutInformation.GetLayoutSlot(row).Contains(position));

    private void AddReorderControls(StackPanel list, DockPanel row, int index, int count, string label)
    {
        if (count < 2) return;
        row.Tag = index;
        var grip = new ReorderGrip { ToolTip = T("DragToReorder", label) };
        AutomationProperties.SetName(grip, T("DragToReorder", label));
        row.Children.Add(grip);

        var arrows = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Right(row, arrows);
        void Arrow(string name, string glyph, int delta)
        {
            int target = index + delta;
            var button = Button("", () => MoveRow(list, row, target, name), "Flat");
            button.Content = Theme.Icon(glyph, "Sub", 12);
            button.Width = 24;
            button.MinHeight = 26;
            button.Padding = new Thickness(0);
            button.IsEnabled = target >= 0 && target < count;
            button.ToolTip = T(name, label);
            AutomationProperties.SetName(button, T(name, label));
            AutomationProperties.SetAutomationId(button, name);
            arrows.Children.Add(button);
        }
        Arrow("MoveUp", "\uE70E", -1);
        Arrow("MoveDown", "\uE70D", 1);

        DockPanel? highlight = null;
        Point DragPosition()
        {
            // Thumb keeps capture outside the viewport. Ignore rows scrolled
            // behind the footer, or beyond the visible window.
            if (!list.Children.Contains(row) || InputHitTest(Mouse.GetPosition(this)) is not Visual hit ||
                (hit != list && !list.IsAncestorOf(hit))) return new Point(-1, -1);
            return Mouse.GetPosition(list);
        }
        void CancelDrag(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            grip.CancelDrag();
            e.Handled = true;
        }
        grip.DragStarted += (_, _) => PreviewKeyDown += CancelDrag;
        grip.DragDelta += (_, _) =>
        {
            var next = ReorderTarget(list, DragPosition());
            if (next == highlight) return;
            highlight?.ClearValue(Panel.BackgroundProperty);
            highlight = next;
            if (next != row) next?.SetResourceReference(Panel.BackgroundProperty, "Hover");
        };
        grip.DragCompleted += (_, e) =>
        {
            PreviewKeyDown -= CancelDrag;
            highlight?.ClearValue(Panel.BackgroundProperty);
            highlight = null;
            if (!e.Canceled) DropRow(list, row, DragPosition());
        };
    }

    internal void DropRow(StackPanel list, DockPanel row, Point position)
    {
        if (ReorderTarget(list, position)?.Tag is int target)
            MoveRow(list, row, target, null);
    }

    private void MoveRow(StackPanel list, DockPanel row, int target, string? focus)
    {
        // A device refresh can replace the original row during a drag.
        if (row.Tag is not int index || target == index || !list.Children.Contains(row)) return;
        if (target < 0 || target >= (list == List ? Draft.Slots.Count : Draft.Profiles.Count)) return;
        Draft = list == List
            ? Draft with { Slots = MoveItem(Draft.Slots, index, target) }
            : Draft with { Profiles = MoveItem(Draft.Profiles, index, target) };
        RenderRows();
        Inform(T("OrderChanged"));
        var moved = list.Children.OfType<DockPanel>().Single(r => Equals(r.Tag, target));
        moved.BringIntoView();
        if (focus == null) return;
        var enabled = moved.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<Button>())
            .Where(b => b.IsEnabled);
        (enabled.FirstOrDefault(b => AutomationProperties.GetAutomationId(b) == focus) ?? enabled.First()).Focus();
    }

    private static List<T> MoveItem<T>(List<T> original, int index, int target)
    {
        var ordered = original.ToList();
        ordered.RemoveAt(index);
        ordered.Insert(target, original[index]);
        return ordered;
    }
}
