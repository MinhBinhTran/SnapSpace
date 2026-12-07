using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SnapSpace.App.ViewModels;
using SnapSpace.Core.Layouts;

namespace SnapSpace.App.Windows;

public partial class QuickLayoutWindow : Window
{
    private long previousForegroundHandle;
    private Func<LayoutDefinition, long, Task>? applyCallback;
    private Func<Task>? undoCallback;

    public QuickLayoutWindow()
    {
        InitializeComponent();
    }

    internal void OpenForForeground(
        long foregroundHandle,
        IReadOnlyList<LayoutPresetItemViewModel> layouts,
        LayoutPresetItemViewModel? currentSelection,
        Func<LayoutDefinition, long, Task> onApply,
        Func<Task> onUndo)
    {
        previousForegroundHandle = foregroundHandle;
        applyCallback = onApply;
        undoCallback = onUndo;

        LayoutListBox.ItemsSource = layouts;
        LayoutListBox.SelectedItem = currentSelection ?? layouts.FirstOrDefault();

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
            _ = ApplySelectedAsync();
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (IsVisible)
            Hide();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
    }

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        _ = ApplySelectedAsync();
    }

    private async void OnApplyClicked(object sender, RoutedEventArgs e) => await ApplySelectedAsync();

    private async void OnUndoClicked(object sender, RoutedEventArgs e)
    {
        Hide();
        if (undoCallback is not null)
            await undoCallback();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e) => CloseAndRestoreFocus();

    private async Task ApplySelectedAsync()
    {
        if (LayoutListBox.SelectedItem is not LayoutPresetItemViewModel selected)
            return;

        long targetHandle = previousForegroundHandle;
        Hide();

        if (applyCallback is not null)
            await applyCallback(selected.Definition, targetHandle);
    }

    private void CloseAndRestoreFocus()
    {
        Hide();
        if (previousForegroundHandle != 0)
            _ = SetForegroundWindow(new IntPtr(previousForegroundHandle));
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
