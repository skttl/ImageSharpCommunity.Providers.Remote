using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp.Web;
using SixLabors.ImageSharp.Web.Resolvers;

namespace ImageSharpCommunity.Providers.Remote;

public class RemoteImageResolver : IImageResolver
{
    private readonly IHttpClientFactory _clientFactory;
    private readonly string _url;
    private readonly RemoteImageProviderSetting _setting;
    private readonly ILogger<RemoteImageResolver> _logger;
    private readonly RemoteImageProviderOptions _options;

    public RemoteImageResolver(
        IHttpClientFactory clientFactory,
        string url,
        RemoteImageProviderSetting setting,
        ILogger<RemoteImageResolver> logger,
        RemoteImageProviderOptions options
    )
    {
        _clientFactory = clientFactory;
        _url = url;
        _setting = setting;
        _logger = logger;
        _options = options;
    }

    internal CancellationToken RequestAborted { get; init; }
    internal SourceMetadataCache? MetadataCache { get; init; }
    private HeadResult? _verified;

    internal async Task<bool> VerifyAsync()
    {
        if (!_setting.VerifyUrl)
        {
            return true;
        }

        // Even a non-cacheable HEAD can supply metadata for this request.
        _verified = await GetHeadAsync();
        return _verified.Success;
    }

    public async Task<ImageMetadata> GetMetaDataAsync() =>
        (_verified ?? await GetHeadAsync()).Metadata;

    private Task<HeadResult> GetHeadAsync() =>
        MetadataCache?.GetAsync(_setting, _url, FetchHeadAsync, RequestAborted)
        ?? FetchHeadAsync(RequestAborted);

    internal sealed record HeadResult(bool Success, ImageMetadata Metadata, TimeSpan Lifetime);

    private async Task<HeadResult> FetchHeadAsync(CancellationToken cancellation)
    {
        RemoteLog.Metadata(_logger, _url);

        var client = _clientFactory.GetRemoteImageProviderHttpClient(_setting);

        using var request = new HttpRequestMessage(HttpMethod.Head, _url);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);

        if (!response.Content.Headers.ContentLength.HasValue)
        {
            RemoteLog.MissingLength(_logger, _url);
        }

        if (!response.Content.Headers.LastModified.HasValue)
        {
            RemoteLog.MissingModified(_logger, _url);
        }

        if (response.Headers.CacheControl?.MaxAge is null)
        {
            RemoteLog.Fallback(_logger, _url, _options.FallbackMaxAge);
        }

        var control = response.Headers.CacheControl;
        var maxAge = control?.MaxAge ?? _options.FallbackMaxAge;
        var metadata = new ImageMetadata(
            response.Content.Headers.LastModified.GetValueOrDefault().UtcDateTime,
            maxAge,
            response.Content.Headers.ContentLength.GetValueOrDefault()
        );

        var lifetime = control is { NoStore: true } or { NoCache: true } or { Private: true }
            ? TimeSpan.Zero
            : maxAge;
        return new HeadResult(response.IsSuccessStatusCode, metadata, lifetime);
    }

    public async Task<Stream> OpenReadAsync()
    {
        RemoteLog.Image(_logger, _url);

        var client = _clientFactory.GetRemoteImageProviderHttpClient(_setting);

        // ResponseHeadersRead stops HttpClient's timeout after the headers.
        // Transfer ownership of the deadline and response to the returned stream.
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(RequestAborted);
        deadline.CancelAfter(client.Timeout);
        HttpResponseMessage? response = null;
        try
        {
            response = await client.GetAsync(_url, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (response.Content.Headers.ContentLength > _setting.MaxBytes)
                throw new HttpRequestException("Remote image exceeds MaxBytes.");

            var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            return new RemoteImageStream(response, stream, deadline, _setting.MaxBytes);
        }
        catch
        {
            response?.Dispose();
            deadline.Dispose();
            throw;
        }
    }
}
