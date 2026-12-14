using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.Extensions.Caching.Memory;
using static ImageSharpCommunity.Providers.Remote.RemoteImageResolver;

namespace ImageSharpCommunity.Providers.Remote;

internal sealed class SourceMetadataCache
{
    private readonly IMemoryCache _cache;
    private readonly Dictionary<Key, PendingHead> _pending = new();

    // The source URL includes forwarded parameters but excludes local image commands.
    private readonly record struct Key(RemoteImageProviderSetting Setting, string Url);

    private sealed class PendingHead
    {
        public readonly CancellationTokenSource Cancellation = new();
        public readonly Lazy<Task<HeadResult>> Result;
        public int Waiters;

        public PendingHead(Func<CancellationToken, Task<HeadResult>> fetch)
        {
            Result = new Lazy<Task<HeadResult>>(() => fetch(Cancellation.Token));
        }
    }

    public SourceMetadataCache(IMemoryCache cache) => _cache = cache;

    public async Task<HeadResult> GetAsync(RemoteImageProviderSetting setting, string url,
        Func<CancellationToken, Task<HeadResult>> fetch, CancellationToken aborted)
    {
        aborted.ThrowIfCancellationRequested();
        var key = new Key(setting, url);
        if (_cache.TryGetValue(key, out HeadResult? cached) && cached is not null)
            return cached;

        PendingHead pending;
        lock (_pending)
        {
            if (!_pending.TryGetValue(key, out pending!))
            {
                pending = new PendingHead(ct => FetchAsync(key, fetch, ct));
                _pending.Add(key, pending);
            }
            pending.Waiters++;
        }

        try
        {
            return await pending.Result.Value.WaitAsync(aborted);
        }
        finally
        {
            // Only the last waiter may cancel the shared HTTP request.
            bool last;
            lock (_pending)
            {
                last = --pending.Waiters == 0;
                if (last)
                    _pending.Remove(key);
            }
            if (last)
            {
                if (!pending.Result.Value.IsCompleted)
                    pending.Cancellation.Cancel();
                pending.Cancellation.Dispose();
            }
        }
    }

    private async Task<HeadResult> FetchAsync(Key key,
        Func<CancellationToken, Task<HeadResult>> fetch, CancellationToken cancellation)
    {
        if (_cache.TryGetValue(key, out HeadResult? cached) && cached is not null)
            return cached;

        var result = await fetch(cancellation);
        if (result.Success && result.Lifetime > TimeSpan.Zero && !cancellation.IsCancellationRequested)
            _cache.Set(key, result, result.Lifetime);

        return result;
    }
}
