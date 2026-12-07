using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SnapSpace.Core.Layouts;

namespace SnapSpace.App.Controls;

public sealed class LayoutPreviewControl : FrameworkElement
{
    private static readonly Typeface CachedTypeface = new(
        new FontFamily("Segoe UI"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout),
        typeof(ComputedLayout),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnLayoutChanged));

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
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender, OnBorderBrushChanged));

    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush),
        typeof(Brush),
        typeof(LayoutPreviewControl),
        new FrameworkPropertyMetadata(Brushes.CornflowerBlue, FrameworkPropertyMetadataOptions.AffectsRender, OnAccentBrushChanged));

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

    private Pen? cachedBorderPen;
    private Brush? cachedBorderPenBrush;
    private Pen? cachedAccentPen;
    private Brush? cachedAccentPenBrush;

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

    private static void OnLayoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not LayoutPreviewControl ctrl)
            return;

        double oldAspect = GetAspect(e.OldValue as ComputedLayout);
        double newAspect = GetAspect(e.NewValue as ComputedLayout);
        if (Math.Abs(oldAspect - newAspect) > 0.001)
            ctrl.InvalidateMeasure();
    }

    private static double GetAspect(ComputedLayout? layout) =>
        layout is not null && layout.WorkArea.IsValid
            ? (double)layout.WorkArea.Width / layout.WorkArea.Height
            : 16.0 / 9.0;

    private static void OnBorderBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LayoutPreviewControl ctrl)
        {
            ctrl.cachedBorderPen = null;
            ctrl.cachedBorderPenBrush = null;
        }
    }

    private static void OnAccentBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LayoutPreviewControl ctrl)
        {
            ctrl.cachedAccentPen = null;
            ctrl.cachedAccentPenBrush = null;
        }
    }

    private Pen GetBorderPen()
    {
        Brush brush = ZoneBorderBrush;
        if (cachedBorderPen is null || !ReferenceEquals(cachedBorderPenBrush, brush))
        {
            var pen = new Pen(brush, 1);
            if (brush.IsFrozen)
                pen.Freeze();
            cachedBorderPen = pen;
            cachedBorderPenBrush = brush;
        }

        return cachedBorderPen;
    }

    private Pen GetAccentPen()
    {
        Brush brush = AccentBrush;
        if (cachedAccentPen is null || !ReferenceEquals(cachedAccentPenBrush, brush))
        {
            var pen = new Pen(brush, 1.5);
            if (brush.IsFrozen)
                pen.Freeze();
            cachedAccentPen = pen;
            cachedAccentPenBrush = brush;
        }

        return cachedAccentPen;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double aspect = GetAspect(Layout);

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
        Pen normalPen = GetBorderPen();
        drawingContext.DrawRoundedRectangle(SurfaceBrush, normalPen, containerRect, corner, corner);

        ComputedLayout? layout = Layout;
        if (layout is null)
            return;

        Pen activePen = GetAccentPen();
        double dpiScale = ShowLabels ? VisualTreeHelper.GetDpi(this).PixelsPerDip : 1.0;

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
                CachedTypeface,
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
