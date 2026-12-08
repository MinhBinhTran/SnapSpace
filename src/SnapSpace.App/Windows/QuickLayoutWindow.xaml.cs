using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SnapSpace.App.ViewModels;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;

namespace SnapSpace.App.Windows;

public partial class QuickLayoutWindow : Window
{
    private readonly ObservableCollection<ZoneAssignmentItemViewModel> zoneAssignments = new();
    private long previousForegroundHandle;
    private Func<MonitorInfo, LayoutDefinition, IReadOnlyList<ZoneWindowAssignment>, Task>? applyCallback;
    private Func<Task>? undoCallback;
    private bool isInitialized;
    private bool isClosing;

    public QuickLayoutWindow()
    {
        InitializeComponent();
        ZonesItemsControl.ItemsSource = zoneAssignments;
    }

    internal ObservableCollection<WindowOptionItem> WindowOptions { get; } = new();

    internal void OpenForSelection(
        long foregroundHandle,
        IReadOnlyList<MonitorOptionItem> monitors,
        MonitorOptionItem? initialMonitor,
        IReadOnlyList<LayoutPresetItemViewModel> layouts,
        LayoutPresetItemViewModel? currentSelection,
        IReadOnlyList<WindowOptionItem> windowOptions,
        bool foregroundIsEligible,
        Func<MonitorInfo, LayoutDefinition, IReadOnlyList<ZoneWindowAssignment>, Task> onApply,
        Func<Task> onUndo)
    {
        isInitialized = false;
        previousForegroundHandle = foregroundHandle;
        applyCallback = onApply;
        undoCallback = onUndo;

        WindowOptions.Clear();
        foreach (WindowOptionItem opt in windowOptions)
            WindowOptions.Add(opt);

        MonitorComboBox.ItemsSource = monitors;
        MonitorComboBox.SelectedItem = initialMonitor ?? monitors.FirstOrDefault();

        LayoutListBox.ItemsSource = layouts;
        LayoutListBox.SelectedItem = currentSelection ?? layouts.FirstOrDefault();

        zoneAssignments.Clear();
        isInitialized = true;
        RebuildZoneAssignments(foregroundIsEligible ? foregroundHandle : 0);

        if (foregroundHandle != 0 && !foregroundIsEligible)
        {
            HintTextBlock.Text = "Cửa sổ hiện tại không đủ điều kiện sắp xếp; vui lòng chọn cửa sổ cụ thể cho từng vùng bên trên.";
            HintTextBlock.Visibility = Visibility.Visible;
        }
        else
        {
            HintTextBlock.Visibility = Visibility.Collapsed;
        }

        Show();
        Activate();
        LayoutListBox.Focus();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseAndRestoreFocus();
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            _ = ApplySelectedAsync();
            return;
        }

        int numberIndex = e.Key switch
        {
            >= Key.D1 and <= Key.D9 => e.Key - Key.D1,
            >= Key.NumPad1 and <= Key.NumPad9 => e.Key - Key.NumPad1,
            _ => -1
        };

        if (numberIndex >= 0 && numberIndex < LayoutListBox.Items.Count)
        {
            e.Handled = true;
            LayoutListBox.SelectedIndex = numberIndex;
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        CloseSafely();
    }

    private void OnMonitorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isInitialized)
            return;

        UpdateApplyState();
    }

    private void OnLayoutSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isInitialized)
            return;

        RebuildZoneAssignments(0);
    }

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ApplyButton.IsEnabled)
            _ = ApplySelectedAsync();
    }

    private async void OnApplyClicked(object sender, RoutedEventArgs e) => await ApplySelectedAsync();

    private async void OnUndoClicked(object sender, RoutedEventArgs e)
    {
        CloseSafely();
        if (undoCallback is not null)
            await undoCallback();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e) => CloseAndRestoreFocus();

    private void RebuildZoneAssignments(long initialForegroundHandle)
    {
        var previousByZone = zoneAssignments.ToDictionary(z => z.ZoneIndex, z => z.SelectedWindow);
        zoneAssignments.Clear();

        if (LayoutListBox.SelectedItem is not LayoutPresetItemViewModel selected)
        {
            UpdateApplyState();
            return;
        }

        for (int i = 0; i < selected.ZoneCount; i++)
        {
            var item = new ZoneAssignmentItemViewModel(i, OnZoneSelectionChanged);
            WindowOptionItem initial = WindowOptionItem.Empty;
            if (i == 0 && initialForegroundHandle != 0)
            {
                initial = WindowOptions.FirstOrDefault(w => w.Identity?.Handle == initialForegroundHandle)
                    ?? WindowOptionItem.Empty;
            }
            else if (previousByZone.TryGetValue(i, out WindowOptionItem? prev) && prev?.Identity is WindowIdentity prevId)
            {
                initial = WindowOptions.FirstOrDefault(w => w.Identity is WindowIdentity id && id.Matches(prevId))
                    ?? WindowOptionItem.Empty;
            }

            item.SetSelectedWindowSilently(initial);
            zoneAssignments.Add(item);
        }

        UpdateApplyState();
    }

    private void OnZoneSelectionChanged(ZoneAssignmentItemViewModel changedZone, WindowOptionItem? selected)
    {
        if (selected?.Identity is WindowIdentity chosenId)
        {
            foreach (ZoneAssignmentItemViewModel other in zoneAssignments)
            {
                if (!ReferenceEquals(other, changedZone)
                    && other.SelectedWindow?.Identity is WindowIdentity otherId
                    && otherId.Handle == chosenId.Handle)
                {
                    other.SetSelectedWindowSilently(WindowOptionItem.Empty);
                }
            }
        }

        UpdateApplyState();
    }

    private void UpdateApplyState()
    {
        ApplyButton.IsEnabled =
            MonitorComboBox.SelectedItem is MonitorOptionItem
            && LayoutListBox.SelectedItem is LayoutPresetItemViewModel
            && zoneAssignments.Any(z => z.SelectedWindow?.Identity is not null);
    }

    private async Task ApplySelectedAsync()
    {
        if (MonitorComboBox.SelectedItem is not MonitorOptionItem monitorItem
            || LayoutListBox.SelectedItem is not LayoutPresetItemViewModel selected)
        {
            return;
        }

        ZoneWindowAssignment[] assignments = zoneAssignments
            .Where(z => z.SelectedWindow?.Identity is not null)
            .Select(z => new ZoneWindowAssignment(z.ZoneIndex, z.SelectedWindow!.Identity!.Value))
            .ToArray();

        if (assignments.Length == 0)
        {
            HintTextBlock.Text = "Vui lòng chọn ít nhất một cửa sổ trước khi áp dụng.";
            HintTextBlock.Visibility = Visibility.Visible;
            return;
        }

        CloseSafely();
        if (applyCallback is not null)
            await applyCallback(monitorItem.Monitor, selected.Definition, assignments);
    }

    private void CloseAndRestoreFocus()
    {
        CloseSafely();
        if (previousForegroundHandle != 0)
            _ = SetForegroundWindow(new IntPtr(previousForegroundHandle));
    }

    private void CloseSafely()
    {
        if (isClosing)
            return;

        isClosing = true;
        Close();
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
