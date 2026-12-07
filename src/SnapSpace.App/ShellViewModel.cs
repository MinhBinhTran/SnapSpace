using System.Windows;
using SnapSpace.Core;

namespace SnapSpace.App;

internal sealed class ShellViewModel
{
    public string PreviewTitle => $"Bố cục mặc định {LayoutDefaults.PrimaryPanePercent}:{LayoutDefaults.SecondaryPanePercent}";
    public GridLength PrimaryWidth => new(LayoutDefaults.PrimaryPanePercent, GridUnitType.Star);
    public GridLength SecondaryWidth => new(LayoutDefaults.SecondaryPanePercent, GridUnitType.Star);
}
