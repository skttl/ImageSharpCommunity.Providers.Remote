using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ImageSharpCommunity.Providers.Remote;

internal static partial class RemoteLog
{
    [LoggerMessage(1, LogLevel.Debug, "No matching remote image provider setting found for path: {Path}")]
    public static partial void NoMatch(ILogger logger, PathString path);

    [LoggerMessage(2, LogLevel.Debug, "Source url for path {Path} returned null")]
    public static partial void NoUrl(ILogger logger, PathString path);

    [LoggerMessage(3, LogLevel.Debug, "Source url ({Url}) for path {Path} could not be parsed")]
    public static partial void InvalidUrl(ILogger logger, string url, PathString path);

    [LoggerMessage(4, LogLevel.Debug, "Source url ({Url}) for path {Path} is not valid for setting with prefix {Setting}")]
    public static partial void InvalidDomain(ILogger logger, string url, PathString path, string setting);

    [LoggerMessage(5, LogLevel.Debug, "Requesting metadata from {Url}")]
    public static partial void Metadata(ILogger logger, string url);

    [LoggerMessage(6, LogLevel.Debug, "ContentLength header missing from {Url}")]
    public static partial void MissingLength(ILogger logger, string url);

    [LoggerMessage(7, LogLevel.Debug, "LastModified header missing from {Url}")]
    public static partial void MissingModified(ILogger logger, string url);

    [LoggerMessage(8, LogLevel.Debug, "MaxAge header is null from {Url}, falling back to configured FallbackMaxAge {FallbackMaxAge}")]
    public static partial void Fallback(ILogger logger, string url, TimeSpan fallbackMaxAge);

    [LoggerMessage(9, LogLevel.Debug, "Requesting image from {Url}")]
    public static partial void Image(ILogger logger, string url);
}
