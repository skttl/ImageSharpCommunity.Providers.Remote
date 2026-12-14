using System.Collections.Concurrent;
using System.Text;
using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SixLabors.ImageSharp.Web.Caching;
using SixLabors.ImageSharp.Web.DependencyInjection;
using SixLabors.ImageSharp.Web.Providers;

namespace ImageSharpCommunity.Providers.Remote;

public static class Helpers
{
    private static ConcurrentDictionary<string, HttpClient> HttpClients { get; } =
        new ConcurrentDictionary<string, HttpClient>();

    /// <summary>
    /// Gets the remote URL for a given path, based on the specified options.
    /// </summary>
    /// <param name="path">The path for which to retrieve the remote URL.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <returns>The remote URL for the given path, or null if no matching remote image provider setting is found.</returns>
    public static HttpClient GetRemoteImageProviderHttpClient(
        this IHttpClientFactory factory,
        RemoteImageProviderSetting setting
    )
    {
        if (
            HttpClients.TryGetValue(setting.ClientDictionaryKey, out HttpClient? HttpClient)
            && HttpClient is not null
        )
        {
            return HttpClient;
        }

        var httpClient = factory.CreateClient(setting.ClientDictionaryKey);

        if (!string.IsNullOrWhiteSpace(setting.UserAgent))
        {
            // set useragent string of client:
            httpClient.DefaultRequestHeaders.Add("User-Agent", setting.UserAgent);
        }
        httpClient.Timeout = TimeSpan.FromMilliseconds(setting.Timeout);
        httpClient.MaxResponseContentBufferSize = setting.MaxBytes;

        HttpClients.AddOrUpdate(setting.ClientDictionaryKey, httpClient, (_, _) => httpClient);

        return httpClient;
    }

    /// <summary>
    /// Checks if a given path is valid for a specific setting, based on the provided options.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <param name="setting">The remote image provider setting to validate against.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <returns>True if the path is valid for the specified setting, false otherwise.</returns>
    public static bool IsValidForSetting(this Uri uri, RemoteImageProviderSetting setting)
    {
        return setting.AllowAllDomains || setting.Rules.AllowsHost(uri.Host);
    }

    /// <summary>
    /// Gets the remote URL for a given path, based on the specified options.
    /// </summary>
    /// <param name="path">The path for which to retrieve the remote URL.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <param name="queryString">Optional raw query string from the incoming request, used to pass through parameters defined in the matching setting.</param>
    /// <returns>The remote URL for the given path, or null if no matching remote image provider setting is found.</returns>
    public static string? GetSourceUrlForRemoteImageProviderUrl(
        this PathString path,
        RemoteImageProviderOptions options,
        QueryString queryString = default
    )
    {
        return path.GetMatchingRemoteImageProviderSetting(options) is { } setting
            ? new RemoteImageRequest(path, queryString, options, setting).SourceUrl
            : null;
    }

    /// <summary>
    /// Gets the remote image provider setting that matches the given path, based on the specified options.
    /// </summary>
    /// <param name="path">The path for which to find a matching remote image provider setting.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <returns>The remote image provider setting that matches the given path, or null if no matching setting is found.</returns>
    public static RemoteImageProviderSetting? GetMatchingRemoteImageProviderSetting(
        this PathString path,
        RemoteImageProviderOptions options
    )
    {
        return options.Settings?.FirstOrDefault(x => path.IsMatchingRemoteImageProviderSetting(x));
    }

    /// <summary>
    /// Checks if the given path matches any of the remote image provider options.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <returns>True if the given path matches any of the remote image provider options, false otherwise.</returns>
    public static bool IsMatchingRemoteImageProviderOptions(
        this PathString path,
        RemoteImageProviderOptions options
    )
    {
        return path.GetMatchingRemoteImageProviderSetting(options) != null;
    }

    /// <summary>
    /// Checks if the given path matches the specified remote image provider setting.
    /// </summary>
    /// <param name="path">The path to check.</param>
    /// <param name="setting">The remote image provider setting to compare against.</param>
    /// <returns>True if the given path matches the specified remote image provider setting, false otherwise.</returns>
    public static bool IsMatchingRemoteImageProviderSetting(
        this PathString path,
        RemoteImageProviderSetting setting
    )
    {
        return path.StartsWithSegments(setting.Prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets the remote image provider setting that matches the given URI, based on the specified options.
    /// </summary>
    /// <param name="uri">The URI for which to find a matching remote image provider setting.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <returns>The remote image provider setting that matches the given URI, or null if no matching setting is found.</returns>
    public static RemoteImageProviderSetting? GetMatchingRemoteImageProviderSetting(
        this Uri uri,
        RemoteImageProviderOptions options
    )
    {
        return options.Settings?.FirstOrDefault(x => uri.IsValidForSetting(x));
    }

    /// <summary>
    /// Checks if the given URI matches any of the remote image provider options.
    /// </summary>
    /// <param name="uri">The URI to check.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <returns>True if the given URI matches any of the remote image provider options, false otherwise.</returns>
    public static bool IsMatchingRemoteImageProviderOptions(
        this Uri uri,
        RemoteImageProviderOptions options
    )
    {
        return uri.GetMatchingRemoteImageProviderSetting(options) != null;
    }

    /// <summary>
    /// Gets the remote URL for the given URI, based on the specified options.
    /// </summary>
    /// <param name="uri">The URI for which to retrieve the remote URL.</param>
    /// <param name="options">The options containing the remote image provider settings.</param>
    /// <returns>The remote URL for the given URI, or null if no matching remote image provider setting is found.</returns>
    public static string? GetRemoteImageProviderUrl(
        this Uri uri,
        RemoteImageProviderOptions options
    )
    {
        if (
            uri.GetMatchingRemoteImageProviderSetting(options)
            is not RemoteImageProviderSetting setting
        )
        {
            return null;
        }

        var sb = new StringBuilder();
        sb.Append(setting.Prefix);

        var path = uri.GetLeftPart(UriPartial.Path);

        if (
            string.IsNullOrWhiteSpace(setting.RemoteUrlPrefix) == false
            && Uri.TryCreate(setting.RemoteUrlPrefix, UriKind.Absolute, out Uri? remoteUri)
        )
        {
            var remoteUrl = remoteUri.GetLeftPart(UriPartial.Path);
            if (path.StartsWith(remoteUrl, StringComparison.OrdinalIgnoreCase))
            {
                path = path[remoteUrl.TrimEnd('/').Length..];
            }
        }

        if (setting.Prefix.EndsWith("/") == false && path.StartsWith("/") == false)
        {
            sb.Append("/");
        }

        sb.Append(path);

        var query = RemoteImageRequest.FilterQuery(uri.Query, setting, marker: null, includeKey: false);
        if (query.Encoded.Length > 0)
        {
            sb.Append('?').Append(query.Encoded);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Registers <see cref="RemoteImageProviderCacheKey"/> as the <see cref="ICacheKey"/> implementation.
    /// This ensures requests with different pass-through query parameters produce distinct cache entries.
    /// Call this when using <see cref="RemoteImageProviderSetting.PassThroughParameters"/> or
    /// <see cref="RemoteImageProviderSetting.PassThroughAllParameters"/>.
    /// </summary>
    /// <param name="builder">The ImageSharp builder.</param>
    /// <returns>The <see cref="IImageSharpBuilder"/> to allow chaining.</returns>
    public static IImageSharpBuilder SetRemoteImageProviderCacheKey(this IImageSharpBuilder builder)
    {
        builder.Services.SetRemoteImageProviderCacheKey();
        return builder;
    }

    public static IServiceCollection SetRemoteImageProviderCacheKey(
        this IServiceCollection services
    )
    {
        services.AddSingleton<ICacheKey, RemoteImageProviderCacheKey>();
        return services;
    }

    /// <summary>
    /// Inserts the given <see cref="IImageProvider"/> at the give index into to the provider collection within the service collection.
    /// </summary>
    /// <typeparam name="TProvider">The type of class implementing <see cref="IImageProvider"/> to add.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="index">The zero-based index at which the provider should be inserted.</param>
    /// <returns>The <see cref="IServiceCollection"/>.</returns>
    public static IServiceCollection InsertImageProvider<TProvider>(
        this IServiceCollection services,
        int index
    )
        where TProvider : class, IImageProvider
    {
        var descriptors = services.Where(x => x.ServiceType == typeof(IImageProvider)).ToList();
        descriptors.RemoveAll(x => x.GetImplementationType() == typeof(TProvider));
        descriptors.Insert(index, ServiceDescriptor.Singleton<IImageProvider, TProvider>());

        services.RemoveAll<IImageProvider>();
        services.TryAddEnumerable(descriptors);

        if (typeof(TProvider) == typeof(RemoteImageProvider))
        {
            services.SetRemoteImageProviderCacheKey();
        }

        return services;
    }

    private static Type? GetImplementationType(this ServiceDescriptor descriptor) =>
        descriptor.ImplementationType
        ?? descriptor.ImplementationInstance?.GetType()
        ?? descriptor.ImplementationFactory?.GetType().GenericTypeArguments[1];
}
