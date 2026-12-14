using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp.Web.Providers;
using SixLabors.ImageSharp.Web.Resolvers;

namespace ImageSharpCommunity.Providers.Remote;

public class RemoteImageProvider : IImageProvider
{
    private readonly IHttpClientFactory _clientFactory;
    private readonly RemoteImageProviderOptions _options;
    private readonly ILogger<RemoteImageProvider> _logger;
    private readonly ILogger<RemoteImageResolver> _resolverLogger;
    private readonly SourceMetadataCache _metadata;

    public RemoteImageProvider(
        IHttpClientFactory clientFactory,
        IOptions<RemoteImageProviderOptions> options,
        ILogger<RemoteImageProvider> logger,
        ILogger<RemoteImageResolver> resolverLogger,
        IMemoryCache cache
    )
    {
        _clientFactory = clientFactory;
        _options = options.Value;
        _logger = logger;
        _resolverLogger = resolverLogger;
        _metadata = new SourceMetadataCache(cache);
    }

    public ProcessingBehavior ProcessingBehavior => ProcessingBehavior.All;

    private Func<HttpContext, bool>? _match;
    public Func<HttpContext, bool> Match
    {
        get => _match ?? IsMatch;
        set => _match = value;
    }

    public bool IsValidRequest(HttpContext context) => GetSource(context) is not null;

    private (RemoteImageProviderSetting Setting, string Url)? GetSource(HttpContext context)
    {
        var request = RemoteImageRequest.Get(context, _options);
        if (request is null)
        {
            RemoteLog.NoMatch(_logger, context.Request.Path);
            return null;
        }

        if (request.SourceUrl is not string url)
        {
            RemoteLog.NoUrl(_logger, context.Request.Path);
            return null;
        }

        var setting = request.Setting;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            RemoteLog.InvalidUrl(_logger, url, context.Request.Path);
            return null;
        }
        if (!uri.IsValidForSetting(setting))
        {
            RemoteLog.InvalidDomain(_logger, url, context.Request.Path, setting.Prefix);
            return null;
        }

        return (setting, url);
    }

    public async Task<IImageResolver?> GetAsync(HttpContext context)
    {
        if (GetSource(context) is not (var setting, var url))
        {
            return null;
        }

        var resolver = new RemoteImageResolver(_clientFactory, url, setting, _resolverLogger, _options)
        {
            MetadataCache = _metadata,
            RequestAborted = context.RequestAborted
        };
        return await resolver.VerifyAsync() ? resolver : null;
    }

    private bool IsMatch(HttpContext context)
    {
        if (RemoteImageRequest.Get(context, _options) is null)
        {
            RemoteLog.NoMatch(_logger, context.Request.Path);
            return false;
        }
        return true;
    }
}
