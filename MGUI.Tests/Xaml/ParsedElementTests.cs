using MGUI.Core.UI;
using MGUI.Core.UI.XAML;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using Window = MGUI.Core.UI.XAML.Window;

namespace MGUI.Tests.Xaml;

/// <summary>What a host can read and take from a parsed document before it builds the window (ADR-0067).</summary>
public class ParsedElementTests
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" xmlns:dataBinding="clr-namespace:MGUI.Core.UI.DataBinding;assembly=MGUI.Core"
                Left="0" Top="0" Width="400" Height="300">
            <Window.Styles>
                <Style TargetType="Button">
                    <Setter Property="Padding" Value="9,7" />
                </Style>
            </Window.Styles>
            <StackPanel Name="Outer" Orientation="Vertical">
                <StackPanel Name="Rows" Orientation="Vertical">
                    <TextBlock Name="First" Text="Kept" />
                    <Button Name="Row" IsEnabled="{dataBinding:MGBinding Path=CanRun}"><TextBlock Text="Sample" /></Button>
                </StackPanel>
                <Border Name="Frame"><TextBlock Name="Inside" Text="Content" /></Border>
                <GroupBox Name="Group"><GroupBox.Header><TextBlock Name="Title" Text="Header" /></GroupBox.Header></GroupBox>
            </StackPanel>
        </Window>
        """;

    private static MGDesktop NewDesktop() => new(new GraphTestRuntime(new Rectangle(0, 0, 800, 600)));

    private static Window Parse(MGDesktop desktop)
        => XAMLParser.ParseWindowDefinition(XamlDocumentSource.FromString(Markup), desktop.Resources, XamlLoaderMode.Strict);

    [Fact]
    public void AChildOfAPanel_IsTakenWithItsParent_AndTheWindowIsBuiltWithoutIt()
    {
        var desktop = NewDesktop();
        var window = Parse(desktop);

        Assert.True(window.TryTakeDescendant("Row", out var row, out var parent));
        Assert.IsType<Button>(row);
        Assert.Equal("Row", row.Name);
        Assert.Equal("Rows", parent.Name);

        var built = window.ToElement(desktop);
        Assert.False(built.TryGetElementByName("Row", out MGElement _));
        Assert.True(built.TryGetElementByName("First", out MGElement _));
    }

    [Fact]
    public void TheContentOfAControl_IsTaken()
    {
        var desktop = NewDesktop();
        var window = Parse(desktop);

        Assert.True(window.TryTakeDescendant("Inside", out _, out var parent));
        Assert.Null(Assert.IsType<Border>(parent).Content);

        Assert.True(window.ToElement(desktop).TryGetElementByName("Frame", out MGElement _));
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("Title")]
    public void AnElementThatIsAbsentOrHeldOtherwise_IsNotTaken(string name)
    {
        var desktop = NewDesktop();
        var window = Parse(desktop);
        var before = window.GetDescendants().Count();

        Assert.False(window.TryTakeDescendant(name, out var element, out var parent));

        Assert.Null(element);
        Assert.Null(parent);
        Assert.Equal(before, window.GetDescendants().Count());
    }

    [Fact]
    public void AnElementTaken_KeepsTheStylesOfItsDocument_InEachCopy()
    {
        var desktop = NewDesktop();
        var window = Parse(desktop);
        window.TryTakeDescendant("Row", out var row, out _);
        row.Name = null;
        var built = window.ToElement(desktop);

        var template = new ContentTemplate { Content = row };
        var first = Assert.IsType<MGButton>(template.GetContent(built, null, null));
        var second = Assert.IsType<MGButton>(template.GetContent(built, null, null));

        Assert.NotSame(first, second);
        Assert.Equal(9, first.Padding.Left);
        Assert.Equal(7, second.Padding.Top);
        Assert.Equal("Sample", Assert.IsType<MGTextBlock>(second.Content).Text);
    }

    [Fact]
    public void TheDescendants_AreGiven_ParentsFirst()
    {
        var names = Parse(NewDesktop()).GetDescendants().Select(x => x.Name).Where(x => x != null).ToList();

        Assert.Equal(["Outer", "Rows", "First", "Row", "Frame", "Inside", "Group", "Title"], names);
    }

    [Fact]
    public void AProperty_SetByABinding_IsTold()
    {
        var row = Parse(NewDesktop()).GetDescendants().Single(x => x.Name == "Row");

        Assert.True(row.IsSetByBindingOrResource(nameof(Element.IsEnabled)));
        Assert.False(row.IsSetByBindingOrResource(nameof(Element.Visibility)));
    }
}
