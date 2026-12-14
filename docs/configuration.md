# Configuration Options

The `RemoteImageProviderOptions` class provides the following configuration options:

- `Settings`: A list of the different allowed sources for images. 

- `FallbackMaxAge` defaults to one hour (`01:00:00`). When a successful `HEAD` response has no `Cache-Control: max-age`, the provider uses this value for the source metadata cache. Set it to zero to skip fallback caching. An explicit `max-age` takes precedence.

- `QueryParameterMarker`: A query string parameter name used as a divider in the incoming request URL. Parameters appearing **before** this marker are eligible to be forwarded to the remote URL (subject to `PassThroughParameters`). Parameters appearing **after** this marker are ignored for remote forwarding and remain available for ImageSharp processing. Set to `null` or empty to disable. Default is `"_iscpr"`.

Each setting (`RemoteImageProviderSetting`) provides the following configuration options:

- `Prefix`: Specified in the constructor, and defines the local path to prefix all remote image requests with. For example, setting this to `/remote` allows requests like `/remote/https://test.com/test.png` to pass through this provider.
  On IIS/IIS Express, simple URLs like this often work as-is. If the embedded remote URL contains special characters or escaped sequences, you may also need `system.webServer/security/requestFiltering@allowDoubleEscaping="true"` on the host, otherwise IIS can reject the request with `404.11` before it reaches the package.

- `RemoteUrlPrefix` (optional): Prefixes the URL on the server. For example, setting this to `https://test.com/` allows requests like `/remote/test.png` to download `https://test.com/test.png`. Note: You still need to allow the specific domain in the `AllowedDomains` setting.

- `MaxBytes` limits the download to `10485760` bytes (10 MiB) by default. The provider checks `Content-Length` before reading and enforces the limit while streaming, including when the server omits the header. Exceeding it throws `HttpRequestException`.

- `Timeout` defaults to `180000` milliseconds (3 minutes) per HTTP request. The deadline for a `GET` includes reading the response body.

- `UserAgent`: Sets a user agent value for the request. This can be useful for interacting with social networks. By default, it is set to `"ImageSharpRemoteProvider/[current version]"`.

- `HttpClientName`: Sets the name of the HttpClient to use when downloading images. By default, it is set to `"ImageSharpRemoteProvider/HttpClient"`.

- `AllowedDomains`: Specifies a list of allowable domains to process images from. Images from domains not listed here will be blocked. This is an empty list by default. You can add `*` to allow all domains. This can be used instead of, or in combination with `AllowedDomainsRegex`.

- `AllowedDomainsRegex`: Specifies a list of regex patterns, matching allowable domains to process images from. Images from domains not matching any of the regexes will be blocked. This is an empty list by default. This can be used instead of, or in combination with `AllowedDomains`.

- `AllowAllDomains`: Boolean value. If set to true, all domains is allowed to process.

- `AdditionalOptions`: Allows specifying additional `RemoteImageProviderOptions` instances. This can be useful when you have multiple configurations with different prefixes or other settings.

- `VerifyUrl` defaults to `true`. `GetAsync` checks the HTTP status using a `HEAD` request or cached metadata and returns `null` for an unsuccessful status. Disabling verification defers the metadata request until ImageSharp needs it. ImageSharp may still issue `HEAD` requests.

- `PassThroughAllParameters`: Boolean value. If set to true, all eligible query string parameters from the incoming request are forwarded to the remote URL. When true, `PassThroughParameters` is ignored. Default is false.

- `PassThroughParameters`: A list of query string parameter names from the incoming request that should be forwarded to the remote URL. Ignored when `PassThroughAllParameters` is true. Empty by default (forward none).

## Source metadata cache

The provider shares successful `HEAD` results in memory across image variants with the same provider setting and remote URL, including forwarded query parameters. For example, changing a local width can reuse metadata. Changing a forwarded image ID selects a different source.

The provider skips storage for `no-store`, `no-cache`, `private` and non-positive lifetimes. Verification can still supply metadata within the same request. The processed image cache is managed separately by ImageSharp.Web.

Concurrent requests for the same source share a pending `HEAD`. Disconnecting one client cancels its wait. When the last client disconnects, the provider cancels the shared request.

- [Setup](setup.md) ([Umbraco](setup-umbraco.md))
- [Usage](usage.md)
