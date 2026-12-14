using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace ImageSharpCommunity.Providers.Remote.Configuration;

internal sealed class RemoteImageRules
{
    private readonly string[] _domains;
    private readonly string[] _patterns;
    private readonly string[] _parameters;
    private readonly HashSet<string> _hosts;
    private readonly Regex[] _matchers;
    private readonly HashSet<string> _allowedParameters;

    public RemoteImageRules(RemoteImageProviderSetting setting)
    {
        _domains = setting.AllowedDomains.ToArray();
        _patterns = setting.AllowedDomainsRegex.ToArray();
        _parameters = setting.PassThroughParameters.ToArray();
        _hosts = new HashSet<string>(_domains, StringComparer.Ordinal);
        _allowedParameters = new HashSet<string>(_parameters, StringComparer.OrdinalIgnoreCase);
        _matchers = _domains.Where(d => d != "*" && d.Contains('*'))
            .Select(d => "^" + Regex.Escape(d).Replace("\\*", "(.*)") + "$")
            .Concat(_patterns)
            .Select(pattern => new Regex(pattern))
            .ToArray();
    }

    // Public options expose mutable lists, including in-place changes.
    public bool Matches(RemoteImageProviderSetting setting) =>
        CollectionsMarshal.AsSpan(setting.AllowedDomains).SequenceEqual(_domains)
        && CollectionsMarshal.AsSpan(setting.AllowedDomainsRegex).SequenceEqual(_patterns)
        && CollectionsMarshal.AsSpan(setting.PassThroughParameters).SequenceEqual(_parameters);

    public bool AllowsHost(string host)
    {
        if (_hosts.Contains("*") || _hosts.Contains(host))
            return true;

        foreach (var matcher in _matchers)
        {
            if (matcher.IsMatch(host))
                return true;
        }

        return false;
    }

    public bool AllowsParameter(string name) => _allowedParameters.Contains(name);
}
