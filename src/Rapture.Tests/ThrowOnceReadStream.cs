namespace Rapture.Tests;

internal sealed class ThrowOnceReadStream(byte[] payload, Exception exception) : MemoryStream(payload)
{
    private bool hasThrown;

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (!hasThrown)
        {
            hasThrown = true;
            throw exception;
        }

        return base.Read(buffer, offset, count);
    }
}
