using SnapSpace.Core.Layouts;

namespace SnapSpace.App.ViewModels;

internal sealed class LayoutPresetItemViewModel : ObservableObject
{
    private ComputedLayout? previewLayout;

    public LayoutPresetItemViewModel(LayoutDefinition definition)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        ZoneCount = LayoutEngine.CountZones(definition.Root);
    }

    public LayoutDefinition Definition { get; }

    public string Id => Definition.Id;

    public string Name => Definition.Name;

    public string Description => Definition.Description;

    public int ZoneCount { get; }

    public string ZoneCountLabel => $"{ZoneCount} vùng";

    public ComputedLayout? PreviewLayout
    {
        get => previewLayout;
        set => SetProperty(ref previewLayout, value);
    }
}
