using System.Collections.ObjectModel;
using System.Reflection;
using MGUI.Core.UI;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Input;

/// <summary>A context menu listens to exactly the items it holds, and shows them in the order of <see cref="MGContextMenu.Items"/>,
/// whether they are added, removed, replaced or moved.</summary>
public class ContextMenuItemLinkTests
{
    private static MGContextMenu NewMenu()
    {
        GraphTestRuntime runtime = new(new Rectangle(0, 0, 1280, 720));
        MGDesktop desktop = new(runtime);
        MGWindow window = new(desktop, 20, 30, 400, 300);
        desktop.Windows.Add(window);
        return new MGContextMenu(window);
    }

    private static int Links(MGContextMenu menu, MGContextMenuItem item)
    {
        string eventName = item is MGContextMenuButton ? "OnSelected" : "OnToggled";
        var field = item.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (field.GetValue(item) as Delegate)?.GetInvocationList().Count(x => ReferenceEquals(x.Target, menu)) ?? 0;
    }

    private static void AssertShown(MGContextMenu menu)
        => Assert.Equal(menu.Items.Cast<MGElement>(), menu.ItemsPanel.Children);

    [Fact]
    public void AddingAndRemovingItems_LinksAndUnlinksEachOne()
    {
        var menu = NewMenu();
        MGContextMenuItem[] items = { menu.AddButton("button", _ => { }), menu.AddCheckBox("toggle", false), menu.AddRadioButton("radio", "group") };

        Assert.All(items, item => Assert.Equal(1, Links(menu, item)));
        AssertShown(menu);

        foreach (var item in items)
        {
            Assert.True(menu.Items.Remove(item));
            Assert.Equal(0, Links(menu, item));
            AssertShown(menu);
        }
    }

    [Fact]
    public void ReplacingAnItem_UnlinksTheOldOneAndLinksTheNewOne()
    {
        var menu = NewMenu();
        menu.AddButton("first", _ => { });
        var removed = menu.AddCheckBox("removed", false);
        menu.AddButton("last", _ => { });
        var added = menu.AddRadioButton("added", "group");
        menu.Items.Remove(added);

        menu.Items[1] = added;

        Assert.Equal(0, Links(menu, removed));
        Assert.Equal(1, Links(menu, added));
        AssertShown(menu);
    }

    [Fact]
    public void MovingAnItem_KeepsOneLinkAndTheNewOrder()
    {
        var menu = NewMenu();
        var moved = menu.AddButton("moved", _ => { });
        menu.AddCheckBox("middle", false);
        menu.AddButton("last", _ => { });

        ((ObservableCollection<MGContextMenuItem>)menu.Items).Move(0, 2);

        Assert.Same(moved, menu.Items[2]);
        Assert.Equal(1, Links(menu, moved));
        AssertShown(menu);
    }
}
