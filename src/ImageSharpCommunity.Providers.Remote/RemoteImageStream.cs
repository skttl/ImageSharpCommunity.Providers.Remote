namespace ImageSharpCommunity.Providers.Remote;

/// <summary>Owns the HTTP response and enforces the download budget even without Content-Length.</summary>
internal sealed class RemoteImageStream : Stream
{
    private readonly HttpResponseMessage _response;
    private readonly Stream _inner;
    private readonly CancellationTokenSource _deadline;
    private readonly CancellationTokenRegistration _registration;
    private int _remaining;
    private bool _disposed;

    public RemoteImageStream(HttpResponseMessage response, Stream inner,
        CancellationTokenSource deadline, int maxBytes)
    {
        _response = response;
        _inner = inner;
        _deadline = deadline;
        _remaining = maxBytes;
        // Closing the response also interrupts synchronous network reads.
        _registration = deadline.Token.Register(static state => ((HttpResponseMessage)state!).Dispose(), response);
    }

    public override bool CanRead => !_disposed;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        _deadline.Token.ThrowIfCancellationRequested();
        return Account(_inner.Read(buffer[..Limit(buffer.Length)]));
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        var deadline = _deadline.Token;
        deadline.ThrowIfCancellationRequested();
        using var linked = cancellationToken.CanBeCanceled && cancellationToken != deadline
            ? CancellationTokenSource.CreateLinkedTokenSource(deadline, cancellationToken)
            : null;
        try
        {
            return Account(await _inner.ReadAsync(buffer[..Limit(buffer.Length)], linked?.Token ?? deadline));
        }
        catch (Exception) when (deadline.IsCancellationRequested)
        {
            throw new OperationCanceledException(deadline);
        }
    }

    // Probe one byte at the boundary to distinguish an exact fit from overflow.
    private int Limit(int count) => count > _remaining ? _remaining + 1 : count;

    private int Account(int count)
    {
        _deadline.Token.ThrowIfCancellationRequested();
        if (count > _remaining)
        {
            Dispose();
            throw new HttpRequestException("Remote image exceeds MaxBytes.");
        }
        _remaining -= count;
        return count;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _registration.Dispose();
            _response.Dispose();
            _deadline.Dispose();
        }
        base.Dispose(disposing);
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
