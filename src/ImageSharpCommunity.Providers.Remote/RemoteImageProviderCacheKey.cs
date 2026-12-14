using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp.Web;
using SixLabors.ImageSharp.Web.Caching;
using SixLabors.ImageSharp.Web.Commands;

namespace ImageSharpCommunity.Providers.Remote;

/// <summary>
/// Cache key implementation that extends the default ImageSharp.Web cache key with any
/// pass-through query parameters from the incoming request. This ensures that requests
/// with different remote-bound parameters (e.g. ?id=1 vs ?id=2) produce distinct cache entries.
/// </summary>
public class RemoteImageProviderCacheKey : ICacheKey
{
    private readonly RemoteImageProviderOptions _options;

    public RemoteImageProviderCacheKey(IOptions<RemoteImageProviderOptions> options)
    {
        _options = options.Value;
    }

    /// <inheritdoc/>
    public string Create(HttpContext context, CommandCollection commands)
    {
        var baseKey = CaseHandlingUriBuilder.BuildRelative(
            CaseHandlingUriBuilder.CaseHandling.LowerInvariant,
            context.Request.PathBase,
            context.Request.Path,
            QueryString.Create(commands));

        var suffix = RemoteImageRequest.Get(context, _options)?.CacheSuffix;
        return string.IsNullOrEmpty(suffix) ? baseKey : baseKey + "|" + suffix;
    }
}
