using Rapture.Core;

namespace Rapture.Tests;

internal sealed class QueuedInputConnection(params object?[] reads) : IInputReportConnection
{
    private readonly Queue<object?> pending = new(reads);
    public bool IsDisposed { get; private set; }
    public int ReadCount { get; private set; }

    public int? Read(byte[] report)
    {
        ReadCount++;
        object? next = pending.Count > 0 ? pending.Dequeue() : Array.Empty<byte>();
        if (next is null)
        {
            return null;
        }
        if (next is Exception exception)
        {
            throw exception;
        }

        byte[] bytes = (byte[])next;
        bytes.CopyTo(report, 0);
        return bytes.Length;
    }

    public void Dispose() => IsDisposed = true;
}
