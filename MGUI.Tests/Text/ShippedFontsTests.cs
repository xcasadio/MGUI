using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace MGUI.Tests.Text;

/// <summary>
/// Every font file shipped by MGUI.Core must be one that may be redistributed: its license text sits next to it and
/// is copied with it, and its <c>name</c> table does not name Microsoft or Monotype as the manufacturer.
/// </summary>
public class ShippedFontsTests
{
    private const int ManufacturerNameId = 8;

    private static readonly string ContentFolder = TestRepository.Combine("MGUI.Core", "Content");

    private static IEnumerable<string> ShippedFontFiles()
        => Directory.EnumerateFiles(Path.Combine(ContentFolder, "Fonts"), "*.*", SearchOption.AllDirectories)
            .Where(x => Path.GetExtension(x).ToLowerInvariant() is ".ttf" or ".otf");

    [Fact]
    public void EveryShippedFontHasItsLicenseTextNextToItAndCopiedWithIt()
    {
        string mgcb = File.ReadAllText(Path.Combine(ContentFolder, "MGUI.Core.Content.mgcb"));
        List<string> failures = new();

        foreach (string font in ShippedFontFiles())
        {
            string folder = Path.GetDirectoryName(font);
            string fontName = Path.GetFileNameWithoutExtension(font);
            string license = Directory.EnumerateFiles(folder, "*.txt")
                .FirstOrDefault(x => fontName.StartsWith(Path.GetFileNameWithoutExtension(x), StringComparison.OrdinalIgnoreCase));

            if (license == null)
            {
                failures.Add($"{font}: no license text next to it");
                continue;
            }

            string relative = Path.GetRelativePath(ContentFolder, license).Replace('\\', '/');
            if (!mgcb.Contains("/copy:" + relative, StringComparison.Ordinal))
                failures.Add($"{font}: its license '{relative}' is not copied by the content project");
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void NoShippedFontComesFromMicrosoftOrMonotype()
    {
        List<string> failures = new();

        foreach (string font in ShippedFontFiles())
        {
            string manufacturer = ReadName(File.ReadAllBytes(font), ManufacturerNameId) ?? string.Empty;
            if (manufacturer.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) || manufacturer.Contains("Monotype", StringComparison.OrdinalIgnoreCase))
                failures.Add($"{font}: manufacturer '{manufacturer}'");
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void EveryConvertedFontIsBuiltFromAFontFileOfTheRepository()
    {
        List<string> failures = new();

        foreach (string description in Directory.EnumerateFiles(Path.Combine(ContentFolder, "Fonts"), "*.spritefont", SearchOption.AllDirectories))
        {
            string fontName = Regex.Match(File.ReadAllText(description), "<FontName>(.*?)</FontName>").Groups[1].Value;
            if (!File.Exists(Path.Combine(Path.GetDirectoryName(description), fontName)))
                failures.Add($"{description}: '{fontName}' is not a file of the repository, so the installed fonts decide the result");
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>Reads an English (United States) Windows entry of the TrueType <c>name</c> table.</summary>
    private static string ReadName(byte[] font, int nameId)
    {
        int ReadUInt16(int offset) => (font[offset] << 8) | font[offset + 1];
        int ReadInt32(int offset) => (ReadUInt16(offset) << 16) | ReadUInt16(offset + 2);

        int tableCount = ReadUInt16(4);
        for (int i = 0; i < tableCount; i++)
        {
            int record = 12 + 16 * i;
            if (Encoding.ASCII.GetString(font, record, 4) != "name")
                continue;

            int table = ReadInt32(record + 8);
            int nameCount = ReadUInt16(table + 2);
            int strings = table + ReadUInt16(table + 4);
            for (int j = 0; j < nameCount; j++)
            {
                int entry = table + 6 + 12 * j;
                if (ReadUInt16(entry) == 3 && ReadUInt16(entry + 4) == 0x409 && ReadUInt16(entry + 6) == nameId)
                    return Encoding.BigEndianUnicode.GetString(font, strings + ReadUInt16(entry + 10), ReadUInt16(entry + 8));
            }
        }

        return null;
    }
}
