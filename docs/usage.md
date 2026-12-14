# Usage

Given the [example config](setup.md) ([for Umbraco here](setup-umbraco.md)), you can now request remote images using the path `/remote/https://test.com/path/to/img.jpg`.

If using the RemoteUrlPrefix option, you can omit everything stated in the config. Eg. having set RemoteUrlPrefix to `https://test.com/`, you can request images at `/remote/path/to/img.jpg`, which would then resolve to `https://test.com/path/to/img.jpg`.

## IIS / IIS Express note

Simple absolute remote URLs in the path, such as `/remote/https://test.com/path/to/img.jpg`, will often work fine on IIS and IIS Express.

Problems typically appear when the embedded remote URL contains special characters or escaped sequences. In those cases IIS/IIS Express may reject the request before it reaches ASP.NET Core with `HTTP 404.11 - Not Found` from `RequestFilteringModule`.

If the same URL works when running on Kestrel but fails on IIS/IIS Express only for those kinds of URLs, you may need to allow double escaping for that site/application:

```xml
<system.webServer>
  <security>
    <requestFiltering allowDoubleEscaping="true" />
  </security>
</system.webServer>
```

Use this with care, especially in production, since it is a server-level request filtering setting rather than a package setting.

## Passing query string parameters to the remote URL

By default, no query string parameters from the incoming request are forwarded to the remote server. Control this per-setting using `PassThroughAllParameters` and `PassThroughParameters`:

- **`PassThroughAllParameters: true`** — forward all eligible parameters to the remote URL
- **`PassThroughParameters: ["id", "format"]`** — forward only the named parameters (ignored when `PassThroughAllParameters` is true)
- Neither set (default) — forward no parameters

```json
{
  "RemoteImageProvider": {
    "Settings": [
      {
        "Prefix": "/remote",
        "RemoteUrlPrefix": "https://yourserver.com/",
        "AllowedDomains": ["yourserver.com"],
        "PassThroughParameters": ["id", "format"]
      }
    ]
  }
}
```

A request to `/remote/image.png?id=123&format=webp&width=400` will fetch `https://yourserver.com/image.png?id=123&format=webp` from the remote — only the listed parameters are forwarded. `width` is ignored by the remote fetch (but remains in the query string for ImageSharp to process locally).

## Separating remote parameters from ImageSharp processing parameters

You can use a marker parameter to clearly split "what goes to the remote server" from "what ImageSharp processes locally". Configure `QueryParameterMarker` on `RemoteImageProviderOptions` (default: `_iscpr`):

```
/remote/image.png?id=123&format=webp&_iscpr&width=400&format=jpg
```

- Parameters **before** `_iscpr` — eligible for pass-through to the remote (subject to `PassThroughParameters`)
- Parameters **after** `_iscpr` — kept for ImageSharp processing only, never forwarded

In the example above (with `PassThroughParameters: ["id", "format"]`):
- Remote fetch: `image.png?id=123&format=webp`
- ImageSharp processes: `width=400&format=jpg` → returns a resized JPG

You can disable the marker entirely by setting `QueryParameterMarker` to `null` or empty string in your options.

## Generating a local URL

Use `GetRemoteImageProviderUrl` with an allowed source. With the configuration above, this example returns `/remote/image.png?id=123`. The helper removes the configured remote prefix and includes only the allowed query parameters, once each in their original order. Without a remote prefix, the local path includes the full scheme and host.

```cshtml
@using ImageSharpCommunity.Providers.Remote
@using ImageSharpCommunity.Providers.Remote.Configuration
@using Microsoft.Extensions.Options
@inject IOptions<RemoteImageProviderOptions> RemoteOptions
@{
    var uri = new Uri("https://yourserver.com/image.png?id=123&skip=1");
    var localUrl = uri.GetRemoteImageProviderUrl(RemoteOptions.Value);
}
```

The helper returns `null` if no setting allows the source. It does not append the marker automatically. To keep resizing local, append `&_iscpr&width=400` to the example URL. Use `?_iscpr&width=400` if the generated URL has no query string.

## Upgrading to 1.4.0 or 4.1.0

Applications using the standard middleware need no new settings. If you call the provider directly, `IsValidRequest` checks the path, URL and domain locally. Await `GetAsync` and handle a null resolver before reading the image.

`OpenReadAsync` now returns a forward-only stream. Dispose it after use and avoid relying on `Length`, `Position` or `Seek`. An interrupted HTTP request cancels the download. See [configuration](configuration.md) for timeouts, size limits and metadata caching.

- [Setup](setup.md) ([Umbraco](setup-umbraco.md))
- [Configuration](configuration.md)
