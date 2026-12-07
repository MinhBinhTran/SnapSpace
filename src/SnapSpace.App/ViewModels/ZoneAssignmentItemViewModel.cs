using SnapSpace.Core.Windows;

namespace SnapSpace.App.ViewModels;

internal sealed record WindowOptionItem(WindowIdentity? Identity, string DisplayName)
{
    public static WindowOptionItem Empty { get; } = new(null, "(Để trống)");
}

internal sealed class ZoneAssignmentItemViewModel : ObservableObject
{
    private readonly Action<ZoneAssignmentItemViewModel, WindowOptionItem?> onSelectionChanged;
    private WindowOptionItem? selectedWindow;
    private bool suppressCallback;

    public ZoneAssignmentItemViewModel(
        int zoneIndex,
        Action<ZoneAssignmentItemViewModel, WindowOptionItem?> onSelectionChanged)
    {
        ZoneIndex = zoneIndex;
        this.onSelectionChanged = onSelectionChanged ?? throw new ArgumentNullException(nameof(onSelectionChanged));
    }

    public int ZoneIndex { get; }

    public string ZoneTitle => $"Vùng {ZoneIndex + 1}";

    public WindowOptionItem? SelectedWindow
    {
        get => selectedWindow;
        set
        {
            if (!SetProperty(ref selectedWindow, value))
                return;

            if (!suppressCallback)
                onSelectionChanged(this, value);
        }
    }

    public void SetSelectedWindowSilently(WindowOptionItem? option)
    {
        suppressCallback = true;
        try
        {
            selectedWindow = option;
            OnPropertyChanged(nameof(SelectedWindow));
        }
        finally
        {
            suppressCallback = false;
        }
    }
}
