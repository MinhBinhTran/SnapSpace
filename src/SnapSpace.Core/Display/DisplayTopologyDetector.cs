using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;

namespace SnapSpace.Core.Display;

public static class DisplayTopologyDetector
{
    public static DisplayTopologySnapshot Detect(IReadOnlyList<MonitorInfo> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);

        List<MonitorInfo> active = monitors
            .Where(m => m.MonitorBounds.IsValid && m.WorkArea.IsValid)
            .ToList();

        if (active.Count == 0)
        {
            return new DisplayTopologySnapshot(
                DisplayTopologyKind.Unknown,
                "UNKNOWN:EMPTY",
                "Không có màn hình khả dụng",
                Array.Empty<MonitorInfo>(),
                default,
                null,
                false,
                false);
        }

        int vLeft = active.Min(m => m.MonitorBounds.Left);
        int vTop = active.Min(m => m.MonitorBounds.Top);
        int vRight = active.Max(m => m.MonitorBounds.Right);
        int vBottom = active.Max(m => m.MonitorBounds.Bottom);
        var virtualBounds = new PhysicalRect(vLeft, vTop, vRight, vBottom);

        MonitorInfo primary = active.FirstOrDefault(m => m.IsPrimary) ?? active[0];
        bool hasMixedDpi = active.Select(m => m.Dpi.DpiX).Distinct().Count() > 1;
        bool hasMixedRefresh = active.Select(m => Math.Round(m.RefreshRateHz, 1)).Distinct().Count() > 1;

        DisplayTopologyKind kind;
        if (active.Count == 1)
        {
            MonitorInfo single = active[0];
            if (single.IsDuplicated || (single.DuplicatedTargetStableIds is { Count: >= 2 }))
            {
                kind = DisplayTopologyKind.Duplicated;
            }
            else
            {
                kind = single.ConnectorKind switch
                {
                    DisplayConnectorKind.Internal => DisplayTopologyKind.LaptopOnly,
                    DisplayConnectorKind.External => DisplayTopologyKind.ExternalOnly,
                    _ => DisplayTopologyKind.Unknown
                };
            }
        }
        else if (active.Count == 2)
        {
            kind = DisplayTopologyKind.Extended;
        }
        else
        {
            kind = DisplayTopologyKind.MultiMonitor;
        }

        string signature = BuildCanonicalSignature(kind, active);
        string displayName = kind switch
        {
            DisplayTopologyKind.LaptopOnly => "Chỉ màn hình laptop",
            DisplayTopologyKind.ExternalOnly => "Chỉ màn hình ngoài",
            DisplayTopologyKind.Extended => "Màn hình kép (Mở rộng)",
            DisplayTopologyKind.Duplicated => "Nhân bản màn hình",
            DisplayTopologyKind.MultiMonitor => $"Đa màn hình ({active.Count} màn hình)",
            _ => "Màn hình đơn"
        };

        return new DisplayTopologySnapshot(
            kind,
            signature,
            displayName,
            active,
            virtualBounds,
            primary.EffectiveStableId,
            hasMixedDpi,
            hasMixedRefresh);
    }

    public static string BuildCanonicalSignature(DisplayTopologyKind kind, IReadOnlyList<MonitorInfo> active)
    {
        var tokens = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (MonitorInfo m in active)
        {
            if (kind == DisplayTopologyKind.Duplicated && m.DuplicatedTargetStableIds is { Count: >= 2 })
            {
                foreach (string target in m.DuplicatedTargetStableIds)
                {
                    if (!string.IsNullOrWhiteSpace(target))
                        tokens.Add(target);
                }
            }
            else
            {
                tokens.Add(m.EffectiveStableId);
            }
        }

        return $"{kind}:{string.Join("|", tokens)}";
    }
}
