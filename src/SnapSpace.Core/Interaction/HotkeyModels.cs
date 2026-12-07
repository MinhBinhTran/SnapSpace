using System.Text;

namespace SnapSpace.Core.Interaction;

public enum HotkeyAction
{
    QuickLayout,
    Undo,
    SnapForegroundLeft,
    SnapForegroundRight
}

[Flags]
public enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008,
    NoRepeat = 0x4000
}

public readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, uint VirtualKey)
{
    public HotkeyModifiers BaseModifiers => Modifiers & ~HotkeyModifiers.NoRepeat;

    public (bool IsValid, string? ErrorMessage) Validate()
    {
        if (BaseModifiers == HotkeyModifiers.None)
            return (false, "Phím tắt phải có ít nhất một phím bổ trợ (Ctrl, Alt, Shift hoặc Win).");

        if (VirtualKey == 0)
            return (false, "Phím chính của phím tắt không hợp lệ.");

        // Never override reserved Windows Snap or close shortcuts.
        if (BaseModifiers == HotkeyModifiers.Win && VirtualKey is >= 0x25 and <= 0x28)
            return (false, "Không được ghi đè phím tắt Windows Snap (Win + Mũi tên).");

        if (BaseModifiers == HotkeyModifiers.Win && VirtualKey == 0x5A)
            return (false, "Không được ghi đè phím tắt Windows Snap Layouts (Win + Z).");

        if (BaseModifiers == HotkeyModifiers.Alt && VirtualKey == 0x73)
            return (false, "Không được ghi đè phím tắt hệ thống Alt + F4.");

        return (true, null);
    }

    public string FormatDisplay()
    {
        var sb = new StringBuilder();
        HotkeyModifiers mods = BaseModifiers;

        if (mods.HasFlag(HotkeyModifiers.Control))
            sb.Append("Ctrl+");
        if (mods.HasFlag(HotkeyModifiers.Alt))
            sb.Append("Alt+");
        if (mods.HasFlag(HotkeyModifiers.Shift))
            sb.Append("Shift+");
        if (mods.HasFlag(HotkeyModifiers.Win))
            sb.Append("Win+");

        sb.Append(FormatVirtualKey(VirtualKey));
        return sb.ToString();
    }

    private static string FormatVirtualKey(uint vk) =>
        vk switch
        {
            0x20 => "Space",
            0x25 => "Left",
            0x26 => "Up",
            0x27 => "Right",
            0x28 => "Down",
            >= 0x30 and <= 0x39 => ((char)vk).ToString(),
            >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            >= 0x70 and <= 0x7B => $"F{vk - 0x6F}",
            _ => $"0x{vk:X2}"
        };
}

public static class HotkeyDefaults
{
    public static HotkeyGesture QuickLayout { get; } = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x20);
    public static HotkeyGesture Undo { get; } = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x5A);
    public static HotkeyGesture SnapForegroundLeft { get; } = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x25);
    public static HotkeyGesture SnapForegroundRight { get; } = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x27);

    public static IReadOnlyDictionary<HotkeyAction, HotkeyGesture> All { get; } =
        new Dictionary<HotkeyAction, HotkeyGesture>
        {
            [HotkeyAction.QuickLayout] = QuickLayout,
            [HotkeyAction.Undo] = Undo,
            [HotkeyAction.SnapForegroundLeft] = SnapForegroundLeft,
            [HotkeyAction.SnapForegroundRight] = SnapForegroundRight
        };
}

public sealed record HotkeyRegistrationResult(
    HotkeyAction Action,
    HotkeyGesture Gesture,
    bool Succeeded,
    bool ConflictDetected,
    string Message,
    int? NativeErrorCode = null);
