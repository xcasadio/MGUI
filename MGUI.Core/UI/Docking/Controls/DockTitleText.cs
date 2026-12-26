namespace MGUI.Core.UI.Docking.Controls;

/// <summary>A <see cref="DockLayout.DockPanelNode.Title"/> is data, often a file or asset name chosen by a user: docking draws it
/// as written, never as markup (ADR-0057).</summary>
internal static class DockTitleText
{
    /// <summary>The label of a panel menu entry, at the font size <see cref="MGContextMenu.AddButton(string, System.Action{MGContextMenuButton})"/> uses.</summary>
    internal static MGTextBlock CreateMenuLabel(MGContextMenu menu, string title)
        => new(menu, title, null, menu.GetTheme().FontSettings.ContextMenuFontSize)
        {
            AllowsInlineFormatting = false
        };
}
