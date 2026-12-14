using System.Text;
using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.AspNetCore.Http;

namespace ImageSharpCommunity.Providers.Remote;

internal sealed class RemoteImageRequest
{
    private readonly RemoteImageProviderOptions _options;
    private readonly PathString _path;
    private readonly QueryString _query;
    private (string Encoded, string Key)? _filtered;
    private string? _sourceUrl;

    internal RemoteImageRequest(PathString path, QueryString query,
        RemoteImageProviderOptions options, RemoteImageProviderSetting setting)
    {
        _options = options;
        _path = path;
        _query = query;
        Setting = setting;
    }

    public RemoteImageProviderSetting Setting { get; }
    public string CacheSuffix => Filtered.Key;
    public string? SourceUrl => _sourceUrl ??= BuildSourceUrl();

    private (string Encoded, string Key) Filtered =>
        _filtered ??= FilterQuery(_query.Value, Setting, _options.QueryParameterMarker);

    public static RemoteImageRequest? Get(HttpContext context, RemoteImageProviderOptions options)
    {
        var path = context.Request.Path;
        var query = context.Request.QueryString;
        var current = context.Features.Get<RemoteImageRequest>();
        if (current != null && current._options == options
            && current._path.Value == path.Value && current._query == query)
        {
            return current;
        }

        var setting = path.GetMatchingRemoteImageProviderSetting(options);
        if (setting is null)
            return null;

        var request = new RemoteImageRequest(path, query, options, setting);
        context.Features.Set(request);
        return request;
    }

    private string? BuildSourceUrl()
    {
        if (!_path.HasValue || _path.Value.Length <= Setting.Prefix.Length)
            return null;

        var url = (Setting.RemoteUrlPrefix + _path.Value[(Setting.Prefix.Length + 1)..])
            .Replace(" ", "%20");
        var query = Filtered.Encoded;
        return query.Length == 0 ? url : url + (url.Contains('?') ? "&" : "?") + query;
    }

    internal static (string Encoded, string Key) FilterQuery(
        string? query, RemoteImageProviderSetting setting, string? marker, bool includeKey = true)
    {
        if (string.IsNullOrEmpty(query)
            || (!setting.PassThroughAllParameters && setting.PassThroughParameters.Count == 0))
            return (string.Empty, string.Empty);

        var rules = setting.PassThroughAllParameters ? null : setting.Rules;
        var encoded = new StringBuilder();
        var key = includeKey ? new StringBuilder() : null;
        var remaining = query.AsSpan().TrimStart('?');
        while (!remaining.IsEmpty)
        {
            int end = remaining.IndexOf('&');
            var part = end < 0 ? remaining : remaining[..end];
            remaining = end < 0 ? default : remaining[(end + 1)..];
            if (part.IsEmpty)
                continue;

            int eq = part.IndexOf('=');
            var name = Uri.UnescapeDataString((eq < 0 ? part : part[..eq]).ToString());
            if (!string.IsNullOrEmpty(marker) && name.Equals(marker, StringComparison.OrdinalIgnoreCase))
                break;
            if (rules != null && !rules.AllowsParameter(name))
                continue;

            if (encoded.Length > 0)
            {
                encoded.Append('&');
                key?.Append('&');
            }

            encoded.Append(Uri.EscapeDataString(name));
            key?.Append(name.ToLowerInvariant());
            if (eq >= 0)
            {
                var value = Uri.UnescapeDataString(part[(eq + 1)..].ToString());
                encoded.Append('=').Append(Uri.EscapeDataString(value));
                key?.Append('=').Append(value.ToLowerInvariant());
            }
        }

        return (encoded.ToString(), key?.ToString() ?? string.Empty);
    }
}
