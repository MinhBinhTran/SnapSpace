using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SnapSpace.Core.Layouts;

namespace SnapSpace.App.Controls;

public sealed class LayoutPreviewControl : FrameworkElement
{
    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout),
        typeof(ComputedLayout),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ZoneLabelsProperty = DependencyProperty.Register(
        nameof(ZoneLabels),
        typeof(IReadOnlyDictionary<int, string>),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowLabelsProperty = DependencyProperty.Register(
        nameof(ShowLabels),
        typeof(bool),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HighlightedZoneIndexProperty = DependencyProperty.Register(
        nameof(HighlightedZoneIndex),
        typeof(int?),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ZoneFillBrushProperty = DependencyProperty.Register(
        nameof(ZoneFillBrush),
        typeof(Brush),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(Brushes.SlateGray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ZoneActiveFillBrushProperty = DependencyProperty.Register(
        nameof(ZoneActiveFillBrush),
        typeof(Brush),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(Brushes.CornflowerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ZoneBorderBrushProperty = DependencyProperty.Register(
        nameof(ZoneBorderBrush),
        typeof(Brush),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush),
        typeof(Brush),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(Brushes.CornflowerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(
        nameof(TextBrush),
        typeof(Brush),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SurfaceBrushProperty = DependencyProperty.Register(
        nameof(SurfaceBrush),
        typeof(Brush),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public ComputedLayout? Layout
    {
        get => (ComputedLayout?)GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    public IReadOnlyDictionary<int, string>? ZoneLabels
    {
        get => (IReadOnlyDictionary<int, string>?)GetValue(ZoneLabelsProperty);
        set => SetValue(ZoneLabelsProperty, value);
    }

    public bool ShowLabels
    {
        get => (bool)GetValue(ShowLabelsProperty);
        set => SetValue(ShowLabelsProperty, value);
    }

    public int? HighlightedZoneIndex
    {
        get => (int?)GetValue(HighlightedZoneIndexProperty);
        set => SetValue(HighlightedZoneIndexProperty, value);
    }

    public Brush ZoneFillBrush
    {
        get => (Brush)GetValue(ZoneFillBrushProperty);
        set => SetValue(ZoneFillBrushProperty, value);
    }

    public Brush ZoneActiveFillBrush
    {
        get => (Brush)GetValue(ZoneActiveFillBrushProperty);
        set => SetValue(ZoneActiveFillBrushProperty, value);
    }

    public Brush ZoneBorderBrush
    {
        get => (Brush)GetValue(ZoneBorderBrushProperty);
        set => SetValue(ZoneBorderBrushProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public Brush SurfaceBrush
    {
        get => (Brush)GetValue(SurfaceBrushProperty);
        set => SetValue(SurfaceBrushProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double aspect = 16.0 / 9.0;
        if (Layout is ComputedLayout layout && layout.WorkArea.IsValid)
            aspect = (double)layout.WorkArea.Width / layout.WorkArea.Height;

        double maxW = double.IsInfinity(availableSize.Width) ? 420 : Math.Max(60, availableSize.Width);
        double maxH = double.IsInfinity(availableSize.Height) ? maxW / aspect : Math.Max(40, availableSize.Height);

        double width = maxW;
        double height = width / aspect;
        if (height > maxH)
        {
            height = maxH;
            width = height * aspect;
        }

        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 2 || h <= 2)
            return;

        double corner = ShowLabels ? 10 : 5;
        var containerRect = new Rect(0.5, 0.5, Math.Max(1, w - 1), Math.Max(1, h - 1));
        var containerPen = new Pen(ZoneBorderBrush, 1);
        drawingContext.DrawRoundedRectangle(SurfaceBrush, containerPen, containerRect, corner, corner);

        ComputedLayout? layout = Layout;
        if (layout is null)
            return;

        double dpiScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var normalPen = new Pen(ZoneBorderBrush, 1);
        var activePen = new Pen(AccentBrush, 1.5);

        foreach (LayoutZone zone in layout.Zones)
        {
            double x = zone.NormalizedBounds.X * w;
            double y = zone.NormalizedBounds.Y * h;
            double zw = Math.Max(2, zone.NormalizedBounds.Width * w);
            double zh = Math.Max(2, zone.NormalizedBounds.Height * h);
            var rect = new Rect(x, y, zw, zh);

            bool hasAssignedLabel = ZoneLabels is not null
                && ZoneLabels.TryGetValue(zone.Index, out string? assignedLabel)
                && !string.IsNullOrWhiteSpace(assignedLabel);

            bool isHighlighted = HighlightedZoneIndex == zone.Index || hasAssignedLabel;
            Brush fill = isHighlighted ? ZoneActiveFillBrush : ZoneFillBrush;
            Pen pen = isHighlighted ? activePen : normalPen;
            double zoneRadius = ShowLabels ? 6 : 3;

            drawingContext.DrawRoundedRectangle(fill, pen, rect, zoneRadius, zoneRadius);

            if (!ShowLabels || zw < 28 || zh < 22)
                continue;

            string text = hasAssignedLabel
                ? $"{zone.Index + 1} · {ZoneLabels![zone.Index]}"
                : $"{zone.Index + 1}";

            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                12,
                TextBrush,
                dpiScale)
            {
                MaxTextWidth = Math.Max(10, zw - 12),
                MaxTextHeight = Math.Max(14, zh - 8),
                Trimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center
            };

            double tx = rect.Left + (zw - formatted.Width) / 2.0;
            double ty = rect.Top + (zh - formatted.Height) / 2.0;
            drawingContext.DrawText(formatted, new Point(tx, ty));
        }
    }
}
