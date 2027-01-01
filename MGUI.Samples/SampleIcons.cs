using System.Collections.Generic;
using System.IO;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace MGUI.Samples
{
    /// <summary>
    /// Registers the icons the samples name. They are cells of one sheet drawn from Lucide icons
    /// (<c>Content/Icons/Lucide.txt</c>), shipped with the samples only.
    /// </summary>
    public static class SampleIcons
    {
        /// <summary>The name of the whole sheet in <see cref="MGResources.Textures"/>.</summary>
        public const string SheetName = "SampleIcons";

        /// <summary>The asset of the sheet.</summary>
        public static readonly string SheetAsset = Path.Combine("Icons", "SampleIcons");

        private const int Spacing = 1;

        public static void Register(MGDesktop desktop)
        {
            MGResources resources = desktop.Resources;
            var sheet = resources.AssetProvider.LoadImage(SheetAsset);
            resources.AddTexture(SheetName, new(sheet));

            List<(string Name, int Row, int Column)> icons = new()
            {
                ("ArrowRightGreen", 0, 0),
                ("ArrowDownGreen", 0, 1),
                ("ArrowLeftGreen", 1, 0),
                ("ArrowUpGreen", 1, 1),

                ("GoldBullion", 1, 4),
                ("SilverBullion", 1, 5),
                ("BronzeBullion", 1, 6),

                ("SkullOpen", 1, 7),
                ("SkullClosed", 1, 8),
                ("SkullAndCrossbones", 4, 3),

                ("Wrench", 1, 10),
                ("Backpack", 1, 11),

                ("Diamond", 2, 9),
                ("Ruby", 2, 11),

                ("GoldMedal", 2, 4),

                ("Delete", 5, 3),
                ("CheckMarkGreen", 5, 4),

                ("Computer", 4, 10),
                ("Save", 4, 11),

                ("SteelFloor", 2, 2)
            };
            foreach (var (name, row, column) in icons)
            {
                resources.AddTexture(name, new MGTextureData(sheet, Cell(row, column, size: 16, topMargin: 6)));
            }

            resources.AddTexture("CheckMarkGreen_12x12", new MGTextureData(sheet, Cell(1, 2, size: 12, topMargin: 166)));
        }

        private static Rectangle Cell(int row, int column, int size, int topMargin)
            => new(column * (size + Spacing), topMargin + row * (size + Spacing), size, size);
    }
}
