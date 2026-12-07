using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using SnapSpace.App.Themes;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;

namespace SnapSpace.App.Windows;

public partial class CustomLayoutEditorWindow : Window
{
    private sealed record TemplateOption(CustomPresetTemplateKind Kind, string DisplayName);

    private readonly MonitorInfo monitor;
    private readonly GapSettings gaps;
    private readonly AppThemeMode themeMode;
    private readonly LayoutPresetEditorSession session;
    private readonly bool isInitialized;

    public CustomLayoutEditorWindow(
        MonitorInfo monitor,
        GapSettings gaps,
        AppThemeMode themeMode,
        LayoutDefinition? existing = null)
    {
        this.monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
        this.gaps = gaps;
        this.themeMode = themeMode;
        session = new LayoutPresetEditorSession(existing);

        InitializeComponent();

        TemplateOption[] options =
        [
            new(CustomPresetTemplateKind.FullInset, "Toàn vùng có viền (1 vùng)"),
            new(CustomPresetTemplateKind.Centered, "Căn giữa (1 vùng)"),
            new(CustomPresetTemplateKind.TwoColumns, "Hai cột (2 vùng: 60:40, 75:25...)"),
            new(CustomPresetTemplateKind.TwoRows, "Hai hàng (2 vùng: Trên / Dưới)"),
            new(CustomPresetTemplateKind.ThreeColumns, "Ba cột tùy chỉnh (3 vùng)"),
            new(CustomPresetTemplateKind.MainAndTwoSide, "Một chính + hai phụ (3 vùng)"),
            new(CustomPresetTemplateKind.MainAndThreeSide, "Một chính + ba phụ (4 vùng)"),
            new(CustomPresetTemplateKind.Grid2x2, "Lưới 2×2 (4 vùng)"),
            new(CustomPresetTemplateKind.MainAndFourSide, "Một chính + bốn phụ (5 vùng)"),
            new(CustomPresetTemplateKind.Grid3x2, "Lưới 2×3 (6 vùng)"),
            new(CustomPresetTemplateKind.Grid2x3, "Lưới 3×2 (6 vùng)"),
            new(CustomPresetTemplateKind.MainAndSixSide, "Một chính + sáu phụ (7 vùng)"),
            new(CustomPresetTemplateKind.Grid4x2, "Lưới 2×4 (8 vùng)"),
            new(CustomPresetTemplateKind.Grid2x4, "Lưới 4×2 (8 vùng)")
        ];
        TemplateComboBox.ItemsSource = options;
        TemplateComboBox.DisplayMemberPath = nameof(TemplateOption.DisplayName);

        TemplateOption? initialOption = options.FirstOrDefault(o => o.Kind == session.Template) ?? options[2];
        TemplateComboBox.SelectedItem = initialOption;

        PrimaryRatioSlider.Value = session.PrimaryPercent;
        MiddleRatioSlider.Value = session.MiddlePercent;
        CenteredWidthSlider.Value = session.WidthPercent;
        CenteredHeightSlider.Value = session.HeightPercent;

        if (existing is not null)
        {
            Title = "Chỉnh sửa bố cục tùy chỉnh";
            HeaderText.Text = "Chỉnh sửa bố cục tùy chỉnh";
        }

        NameTextBox.Text = session.Name;

        isInitialized = true;
        UpdateVisibilityForTemplate();
        RecomputePreview();
    }

    public LayoutDefinition? ResultDefinition { get; private set; }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr handle = new WindowInteropHelper(this).Handle;
        NativeWindowAppearance.Apply(handle, ThemeManager.ResolveIsDark(themeMode), useRoundedCorners: true);
    }

    private void OnTemplateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!isInitialized)
            return;

        UpdateSessionGeometry();
        UpdateVisibilityForTemplate();
        RecomputePreview();
    }

    private void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        if (!isInitialized)
            return;

        session.Name = NameTextBox.Text;
        RecomputePreview();
    }

    private void OnInputChanged(object sender, RoutedEventArgs e)
    {
        if (!isInitialized)
            return;

        UpdateSessionGeometry();
        RecomputePreview();
    }

    private void OnPreset6040(object sender, RoutedEventArgs e) => PrimaryRatioSlider.Value = 60;
    private void OnPreset7525(object sender, RoutedEventArgs e) => PrimaryRatioSlider.Value = 75;
    private void OnPreset7030(object sender, RoutedEventArgs e) => PrimaryRatioSlider.Value = 70;

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        session.Name = NameTextBox.Text;
        (bool ok, LayoutDefinition? def, string? err) = session.BuildResult();
        if (!ok || def is null)
        {
            ShowError(err ?? "Bố cục không hợp lệ.");
            return;
        }

        ResultDefinition = def;
        DialogResult = true;
        Close();
    }

    private void UpdateSessionGeometry()
    {
        if (TemplateComboBox.SelectedItem is not TemplateOption option)
            return;

        session.UpdateGeometry(
            option.Kind,
            (int)Math.Round(PrimaryRatioSlider.Value),
            (int)Math.Round(MiddleRatioSlider.Value),
            (int)Math.Round(CenteredWidthSlider.Value),
            (int)Math.Round(CenteredHeightSlider.Value));
    }

    private void UpdateVisibilityForTemplate()
    {
        if (TemplateComboBox.SelectedItem is not TemplateOption option)
            return;

        bool usesPrimaryRatio = option.Kind is CustomPresetTemplateKind.TwoColumns
            or CustomPresetTemplateKind.TwoRows
            or CustomPresetTemplateKind.ThreeColumns
            or CustomPresetTemplateKind.MainAndTwoSide
            or CustomPresetTemplateKind.MainAndThreeSide
            or CustomPresetTemplateKind.MainAndFourSide
            or CustomPresetTemplateKind.MainAndSixSide;

        RatioPanel.Visibility = usesPrimaryRatio ? Visibility.Visible : Visibility.Collapsed;
        MiddlePanel.Visibility = option.Kind == CustomPresetTemplateKind.ThreeColumns
            ? Visibility.Visible
            : Visibility.Collapsed;
        CenteredPanel.Visibility = option.Kind == CustomPresetTemplateKind.Centered
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void RecomputePreview()
    {
        int primary = (int)Math.Round(PrimaryRatioSlider.Value);
        int middle = (int)Math.Round(MiddleRatioSlider.Value);
        int cw = (int)Math.Round(CenteredWidthSlider.Value);
        int ch = (int)Math.Round(CenteredHeightSlider.Value);

        PrimaryRatioText.Text = $"{primary}% : {100 - primary}%";
        MiddleRatioText.Text = $"{middle}%";
        CenteredWidthText.Text = $"{cw}%";
        CenteredHeightText.Text = $"{ch}%";

        (bool ok, LayoutDefinition? def, string? err) = session.BuildResult();
        if (!ok || def is null)
        {
            PreviewControl.Layout = null;
            ShowError(err ?? "Cấu hình bố cục không hợp lệ.");
            SaveButton.IsEnabled = false;
            return;
        }

        LayoutComputationResult computed = LayoutEngine.Compute(def, gaps, monitor.WorkArea, monitor.Dpi);
        if (!computed.IsSuccess || computed.Layout is null)
        {
            PreviewControl.Layout = null;
            ShowError(computed.ErrorMessage ?? "Khoảng cách hiện tại không đủ cho các vùng của bố cục này.");
            SaveButton.IsEnabled = false;
            return;
        }

        PreviewControl.Layout = computed.Layout;
        ValidationErrorText.Visibility = Visibility.Collapsed;
        SaveButton.IsEnabled = true;
    }

    private void ShowError(string message)
    {
        ValidationErrorText.Text = message;
        ValidationErrorText.Visibility = Visibility.Visible;
    }
}
