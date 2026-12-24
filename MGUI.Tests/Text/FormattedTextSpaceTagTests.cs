using MGUI.Core.UI;
using MGUI.Core.UI.Text;
using MGUI.Shared.Rendering;
using MGUI.Tests.Graph;
using Microsoft.Xna.Framework;

namespace MGUI.Tests.Text;

/// <summary>The <c>[space=n]</c> tag (MGUI ADR-0052): an image run with no texture and no height, read alike by the scanner and the legacy pipeline.</summary>
public class FormattedTextSpaceTagTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASpace_IsAnImageRunWithNoTexture(bool legacy)
    {
        FormattedTextHarness harness = new(300, legacy);

        harness.TextBlock.Text = "a[space=12]b";

        var runs = harness.TextBlock.Runs.ToList();
        Assert.Equal(3, runs.Count);
        var space = Assert.IsType<MGTextRunImage>(runs[1]);
        Assert.Null(space.SourceName);
        Assert.Equal(12, space.TargetWidth);
        Assert.Equal(0, space.TargetHeight);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASpace_WidensTheLineByItsWidth(bool legacy)
    {
        FormattedTextHarness without = new(600, legacy, wrap: false);
        FormattedTextHarness with = new(600, legacy, wrap: false);

        without.TextBlock.Text = "ab";
        with.TextBlock.Text = "a[space=40]b";
        without.Frame();
        with.Frame();

        Assert.Equal(without.TextBlock.Lines[0].LineWidth + 40, with.TextBlock.Lines[0].LineWidth, 3);
    }

    [Theory]
    [InlineData("[space=0]x")]
    [InlineData("[space=05]x")]
    [InlineData("[space=12345]x")]
    [InlineData("[space=-3]x")]
    [InlineData("[space=1.5]x")]
    [InlineData("[/space]x")]
    public void AnInvalidSpace_IsReadAsText(string text)
    {
        foreach (bool legacy in new[] { false, true })
        {
            FormattedTextHarness harness = new(300, legacy);

            harness.TextBlock.Text = text;

            var run = Assert.IsType<MGTextRunText>(Assert.Single(harness.TextBlock.Runs));
            Assert.Equal(text, run.Text);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASpace_CountsNoCharacter_AndMovesTheTextAfterIt(bool legacy)
    {
        var plain = TextBlockMaxVisibleCharactersTests.NewFixture("ab[space=1]cd", legacy, 400, false);
        var spaced = TextBlockMaxVisibleCharactersTests.NewFixture("ab[space=40]cd", legacy, 400, false);
        var near = TextBlockMaxVisibleCharactersTests.Draw(plain);
        var whole = TextBlockMaxVisibleCharactersTests.Draw(spaced);

        spaced.TextBlock.MaxVisibleCharacters = 3;
        var limited = TextBlockMaxVisibleCharactersTests.Draw(spaced);

        Assert.Equal(4, whole.Sum(x => x.Text.Length));
        Assert.Equal(new[] { "ab", "c" }, limited.Select(x => x.Text));
        Assert.Equal(near[1].Position.X + 39f, whole[1].Position.X, 3);
    }
}
