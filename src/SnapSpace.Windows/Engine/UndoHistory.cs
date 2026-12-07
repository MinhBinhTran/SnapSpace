using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Native;

namespace SnapSpace.Windows.Engine;

public sealed record WindowUndoSnapshot(
    WindowIdentity Identity,
    RawWindowPlacement RawPlacement,
    string MonitorId,
    PhysicalRect PreNativeBounds,
    PhysicalRect? PreVisibleBounds,
    WindowVisualState PreVisualState);

public sealed record UndoTransaction(
    Guid OperationId,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<WindowUndoSnapshot> Snapshots);

public sealed class UndoHistory
{
    private readonly int maxCapacity;
    private readonly List<UndoTransaction> stack = new();
    private readonly object syncRoot = new();

    public UndoHistory(int maxCapacity = 10)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCapacity);
        this.maxCapacity = maxCapacity;
    }

    public int Count
    {
        get
        {
            lock (syncRoot)
                return stack.Count;
        }
    }

    public bool CanUndo => Count > 0;

    public void Push(UndoTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (transaction.Snapshots.Count == 0)
            return;

        lock (syncRoot)
        {
            stack.Add(transaction);
            if (stack.Count > maxCapacity)
                stack.RemoveAt(0);
        }
    }

    public bool TryPop(out UndoTransaction? transaction)
    {
        lock (syncRoot)
        {
            if (stack.Count == 0)
            {
                transaction = null;
                return false;
            }

            int lastIndex = stack.Count - 1;
            transaction = stack[lastIndex];
            stack.RemoveAt(lastIndex);
            return true;
        }
    }

    public UndoTransaction? Peek()
    {
        lock (syncRoot)
            return stack.Count == 0 ? null : stack[^1];
    }

    public void Clear()
    {
        lock (syncRoot)
            stack.Clear();
    }
}
