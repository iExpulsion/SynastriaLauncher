// Covers the Select All checkbox in the Copy Character Settings and Shared Chat Windows dialogs: selecting and
// clearing every box in one press, following the boxes, and skipping hidden ones.

using Avalonia.Controls;
using SynastriaLauncher.App.Views;

namespace SynastriaLauncher.Tests;

public sealed class SelectAllBoxTests
{
    private static List<CheckBox> Boxes(params bool[] ticked) => ticked.Select(t => new CheckBox { IsChecked = t }).ToList();

    // One press ticks every box, whichever were ticked before, and the next press clears them all.
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    public void OnePressSetsEveryBox(params bool[] ticked)
    {
        var boxes = Boxes(ticked);
        var all = new SelectAllBox(boxes).Box;
        all.IsChecked = true;
        Assert.All(boxes, b => Assert.True(b.IsChecked));
        Assert.True(all.IsChecked);
        all.IsChecked = false;
        Assert.All(boxes, b => Assert.False(b.IsChecked));
        Assert.False(all.IsChecked);
    }

    // Select All ticks itself when the last box is ticked by hand, and clearing one box leaves the others ticked.
    [Fact]
    public void FollowsTheBoxes()
    {
        var boxes = Boxes(true, false);
        var all = new SelectAllBox(boxes).Box;
        Assert.False(all.IsChecked);
        boxes[1].IsChecked = true;
        Assert.True(all.IsChecked);
        boxes[0].IsChecked = false;
        Assert.False(all.IsChecked);
        Assert.True(boxes[1].IsChecked);
    }

    // The hidden box (the character being copied from) isn't ticked and doesn't keep Select All from being ticked.
    [Fact]
    public void SkipsHiddenBoxes()
    {
        var boxes = Boxes(false, false, false);
        boxes[0].IsVisible = false;
        var all = new SelectAllBox(boxes);
        all.Box.IsChecked = true;
        Assert.Equal([false, true, true], boxes.Select(b => b.IsChecked));
        Assert.True(all.Box.IsChecked);
        boxes[0].IsVisible = true;
        all.Refresh();
        Assert.False(all.Box.IsChecked);
    }
}
