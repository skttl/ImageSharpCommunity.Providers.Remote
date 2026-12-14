# Umbraco.Community.ImageSharpRemoteImages

[![Downloads](https://img.shields.io/nuget/dt/Umbraco.Community.ImageSharpRemoteImages?color=cc9900)](https://www.nuget.org/packages/Umbraco.Community.ImageSharpRemoteImages/)
[![NuGet](https://img.shields.io/nuget/vpre/Umbraco.Community.ImageSharpRemoteImages?color=0273B3)](https://www.nuget.org/packages/Umbraco.Community.ImageSharpRemoteImages)
[![GitHub license](https://img.shields.io/github/license/skttl/ImageSharp.Community.Providers.Remote?color=8AB803)](https://github.com/skttl/ImageSharp.Community.Providers.Remote/blob/main/LICENSE)

Umbraco.Community.ImageSharpRemoteImages is a package wrapping [ImageSharpCommunity.Providers.Remote](https://github.com/skttl/ImageSharpCommunity.Providers.Remote/blob/main/README.md), which is a library that provides remote image loading functionality for the ImageSharp.Web library. It allows you to load images from remote URLs and integrate them seamlessly into your ImageSharp-based applications.

## Installation

Version 17.5.0 targets Umbraco 17 and .NET 10. It uses ImageSharpCommunity.Providers.Remote 1.4.0 for streamed downloads, cancellation and shared source metadata. Existing installations can keep their provider settings.

You can install the library via NuGet.

```bash
dotnet add package Umbraco.Community.ImageSharpRemoteImages --version 17.5.0
```

## Documentation

- [Setup](https://github.com/skttl/ImageSharpCommunity.Providers.Remote/blob/main/docs/setup-umbraco.md)
- [Configuration](https://github.com/skttl/ImageSharpCommunity.Providers.Remote/blob/main/docs/configuration.md)
- [Usage](https://github.com/skttl/ImageSharpCommunity.Providers.Remote/blob/main/docs/usage.md)

## Contributing

Contributions to the `Umbraco.Community.ImageSharpRemoteImages` and `ImageSharpCommunity.Providers.Remote` library are welcome! If you encounter any issues or have suggestions for improvements, please feel free to create a new issue or submit a pull request.

## License

The `Umbraco.Community.ImageSharpRemoteImages` and `ImageSharpCommunity.Providers.Remote` library is licensed under the [MIT License](https://opensource.org/licenses/MIT). Please see the [LICENSE](https://github.com/skttl/ImageSharpCommunity.Providers.Remote/blob/main/LICENSE) file for more details.