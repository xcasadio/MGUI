using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace MGUI.Tests.Icons;

/// <summary>
/// The docking icons and the sample sheet come from Lucide and carry its license text with them (ADR-0066): a content project that
/// builds them copies <c>Lucide.txt</c> into the same folder. The sheet of unknown origin is gone.
/// </summary>
public class ShippedIconsTests
{
    private static readonly string CoreContent = TestRepository.Combine("MGUI.Core", "Content", "MGUI.Core.Content.mgcb");
    private static readonly string SamplesContent = TestRepository.Combine("MGUI.Samples", "Content", "Content.mgcb");

    private static List<string> Entries(string mgcb, string directive)
        => File.ReadLines(mgcb)
            .Where(x => x.StartsWith(directive))
            .Select(x => x.Substring(directive.Length).Trim())
            .ToList();

    private static void AssertLicenseCopied(string mgcb, string folder)
    {
        string license = folder + "/Lucide.txt";
        Assert.Contains(license, Entries(mgcb, "/copy:"));

        string source = Path.Combine(Path.GetDirectoryName(mgcb)!, license);
        Assert.Contains("ISC License", File.ReadAllText(source));
    }

    [Fact]
    public void TheDockingIconsOfMguiCore_AreShippedWithTheLucideLicense()
    {
        Assert.Contains(Entries(CoreContent, "/build:"), x => x.StartsWith("Icons/docking/"));
        AssertLicenseCopied(CoreContent, "Icons/docking");
    }

    [Fact]
    public void TheSampleIcons_AreBuiltByTheSamplesOnly_WithTheLucideLicense()
    {
        Assert.Contains("Icons/SampleIcons.png", Entries(SamplesContent, "/build:"));
        Assert.DoesNotContain(Entries(CoreContent, "/build:"), x => x.Contains("SampleIcons"));
        AssertLicenseCopied(SamplesContent, "Icons");
    }

    [Fact]
    public void NoContentProjectBuildsTheSheetOfUnknownOrigin()
    {
        foreach (string mgcb in new[] { CoreContent, SamplesContent })
        {
            Assert.DoesNotContain("AngryMeteor", File.ReadAllText(mgcb));
        }
    }
}
