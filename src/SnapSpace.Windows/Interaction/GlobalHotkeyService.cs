using System.Runtime.InteropServices;
using SnapSpace.Core.Interaction;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Interaction;

public interface IHotkeyPlatform
{
    bool RegisterHotKey(long windowHandle, int id, uint modifiers, uint virtualKey, out int nativeError);
    bool UnregisterHotKey(long windowHandle, int id);
}

public sealed class Win32HotkeyPlatform : IHotkeyPlatform
{
    public bool RegisterHotKey(long windowHandle, int id, uint modifiers, uint virtualKey, out int nativeError)
    {
        if (windowHandle == 0)
        {
            nativeError = 0;
            return false;
        }

        bool ok = NativeMethods.RegisterHotKey(new IntPtr(windowHandle), id, modifiers, virtualKey);
        nativeError = ok ? 0 : Marshal.GetLastWin32Error();
        return ok;
    }

    public bool UnregisterHotKey(long windowHandle, int id) =>
        windowHandle != 0 && NativeMethods.UnregisterHotKey(new IntPtr(windowHandle), id);
}

public sealed class GlobalHotkeyService : IDisposable
{
    private const int BaseHotkeyId = 1001;

    private readonly IHotkeyPlatform platform;
    private readonly Dictionary<HotkeyAction, HotkeyGesture> registeredGestures = new();
    private readonly Dictionary<int, HotkeyAction> idToAction = new();
    private long windowHandle;
    private bool disposed;

    public GlobalHotkeyService(IHotkeyPlatform? platform = null)
    {
        this.platform = platform ?? new Win32HotkeyPlatform();
    }

    public event EventHandler<HotkeyAction>? HotkeyPressed;

    public IReadOnlyDictionary<HotkeyAction, HotkeyGesture> RegisteredGestures => registeredGestures;

    public IReadOnlyList<HotkeyRegistrationResult> RegisterAll(
        long targetWindowHandle,
        IReadOnlyDictionary<HotkeyAction, HotkeyGesture> gestures)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(gestures);

        UnregisterAll();
        windowHandle = targetWindowHandle;

        var results = new List<HotkeyRegistrationResult>(gestures.Count);
        foreach ((HotkeyAction action, HotkeyGesture gesture) in gestures)
            results.Add(RegisterSingleInternal(action, gesture, restorePreviousOnFailure: false));

        return results;
    }

    public HotkeyRegistrationResult UpdateHotkey(HotkeyAction action, HotkeyGesture newGesture)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (windowHandle == 0)
            return new HotkeyRegistrationResult(action, newGesture, false, false, "Cửa sổ nhận phím tắt chưa sẵn sàng.");

        return RegisterSingleInternal(action, newGesture, restorePreviousOnFailure: true);
    }

    public bool HandleHotkeyMessage(int hotkeyId)
    {
        if (disposed || !idToAction.TryGetValue(hotkeyId, out HotkeyAction action))
            return false;

        HotkeyPressed?.Invoke(this, action);
        return true;
    }

    public void UnregisterAll()
    {
        if (windowHandle != 0)
        {
            foreach (int id in idToAction.Keys.ToArray())
                platform.UnregisterHotKey(windowHandle, id);
        }

        idToAction.Clear();
        registeredGestures.Clear();
    }

    public void Dispose()
    {
        if (disposed)
            return;

        UnregisterAll();
        windowHandle = 0;
        disposed = true;
    }

    private HotkeyRegistrationResult RegisterSingleInternal(
        HotkeyAction action,
        HotkeyGesture gesture,
        bool restorePreviousOnFailure)
    {
        (bool isValid, string? error) = gesture.Validate();
        if (!isValid)
            return new HotkeyRegistrationResult(action, gesture, false, false, error ?? "Phím tắt không hợp lệ.");

        foreach ((HotkeyAction existingAction, HotkeyGesture existingGesture) in registeredGestures)
        {
            if (existingAction != action
                && existingGesture.BaseModifiers == gesture.BaseModifiers
                && existingGesture.VirtualKey == gesture.VirtualKey)
            {
                return new HotkeyRegistrationResult(
                    action,
                    gesture,
                    false,
                    true,
                    $"Phím tắt {gesture.FormatDisplay()} bị trùng với thao tác {existingAction}.");
            }
        }

        int id = GetHotkeyId(action);
        bool hadPrevious = registeredGestures.TryGetValue(action, out HotkeyGesture previousGesture);
        if (hadPrevious)
        {
            platform.UnregisterHotKey(windowHandle, id);
            idToAction.Remove(id);
            registeredGestures.Remove(action);
        }

        uint nativeMods = (uint)(gesture.BaseModifiers | HotkeyModifiers.NoRepeat);
        if (platform.RegisterHotKey(windowHandle, id, nativeMods, gesture.VirtualKey, out int nativeError))
        {
            idToAction[id] = action;
            registeredGestures[action] = gesture;
            return new HotkeyRegistrationResult(
                action,
                gesture,
                true,
                false,
                $"Đã đăng ký phím tắt {gesture.FormatDisplay()}.");
        }

        bool conflict = nativeError == NativeConstants.ErrorHotkeyAlreadyRegistered;
        if (restorePreviousOnFailure && hadPrevious)
        {
            uint prevMods = (uint)(previousGesture.BaseModifiers | HotkeyModifiers.NoRepeat);
            if (platform.RegisterHotKey(windowHandle, id, prevMods, previousGesture.VirtualKey, out _))
            {
                idToAction[id] = action;
                registeredGestures[action] = previousGesture;
            }
        }

        string msg = conflict
            ? $"Phím tắt {gesture.FormatDisplay()} đang được ứng dụng khác sử dụng."
            : $"Không thể đăng ký phím tắt {gesture.FormatDisplay()} (lỗi {nativeError}).";

        return new HotkeyRegistrationResult(action, gesture, false, conflict, msg, nativeError);
    }

    private static int GetHotkeyId(HotkeyAction action) => BaseHotkeyId + (int)action;
}
