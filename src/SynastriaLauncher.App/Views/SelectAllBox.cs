using Avalonia.Controls;

namespace SynastriaLauncher.App.Views;

// A Select All checkbox over other checkboxes. Hidden ones are left alone and don't count.
public sealed class SelectAllBox
{
    private readonly IReadOnlyList<CheckBox> _boxes;
    private bool _syncing;

    public SelectAllBox(IReadOnlyList<CheckBox> boxes)
    {
        _boxes = boxes;
        Box.IsCheckedChanged += (_, _) => Sync(() =>
        {
            var check = Box.IsChecked == true;
            foreach (var box in _boxes.Where(b => b.IsVisible))
            {
                box.IsChecked = check;
            }
        });
        foreach (var box in _boxes)
        {
            box.IsCheckedChanged += (_, _) => Refresh();
        }
        Refresh();
    }

    public CheckBox Box { get; } = new() { Content = "Select All" };

    public void Refresh() => Sync(() => Box.IsChecked = _boxes.Where(b => b.IsVisible).All(b => b.IsChecked == true));

    private void Sync(Action change)
    {
        if (!_syncing)
        {
            _syncing = true;
            change();
            _syncing = false;
        }
    }
}
