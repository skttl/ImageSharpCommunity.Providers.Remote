using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SixLabors.ImageSharp.Web.Resolvers;
using Xunit;

namespace ImageSharpCommunity.Providers.Remote.Tests;

public class RemoteImageStreamTests : IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly Body _body = new();
    private readonly RemoteImageProviderSetting _setting = new("/remote")
    {
        AllowAllDomains = true,
        VerifyUrl = false,
        UserAgent = Guid.NewGuid().ToString(),
        MaxBytes = 3
    };

    private async Task<IImageResolver> ResolveAsync(CancellationToken aborted = default, long? length = null)
    {
        var factory = new Mock<IHttpClientFactory>();
        var handler = new Origin(_body, length);
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler));
        var provider = new RemoteImageProvider(factory.Object,
            Options.Create(new RemoteImageProviderOptions { Settings = { _setting } }),
            NullLogger<RemoteImageProvider>.Instance, NullLogger<RemoteImageResolver>.Instance, _cache);
        var context = new DefaultHttpContext { RequestAborted = aborted };
        context.Request.Path = "/remote/https://example.org/photo.png";
        return (await provider.GetAsync(context))!;
    }

    [Fact]
    public async Task OpeningDoesNotReadBodyAndDisposingReleasesIt()
    {
        var resolver = await ResolveAsync();
        using (var stream = await resolver.OpenReadAsync())
        {
            Assert.Equal(0, _body.Position);
            Assert.Equal(1, stream.ReadByte());
            Assert.Equal(2, await stream.ReadAsync(new byte[8]));
            Assert.Equal(0, await stream.ReadAsync(new byte[8]));
        }
        Assert.False(_body.CanRead);
    }

    [Fact]
    public async Task OversizedContentLengthRejectedBeforeReading()
    {
        var resolver = await ResolveAsync(length: 4);
        await Assert.ThrowsAsync<HttpRequestException>(() => resolver.OpenReadAsync());
        Assert.False(_body.CanRead);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnknownLengthEnforcesTotalAcrossReads(bool sync)
    {
        _setting.MaxBytes = 2;
        var resolver = await ResolveAsync();
        using var stream = await resolver.OpenReadAsync();
        Assert.Equal(1, stream.ReadByte());
        if (sync)
            Assert.Throws<HttpRequestException>(() => stream.Read(new byte[8], 0, 8));
        else
            await Assert.ThrowsAsync<HttpRequestException>(() => stream.ReadAsync(new byte[8]).AsTask());
        Assert.False(_body.CanRead);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeadlineAndRequestAbortInterruptPendingBodyRead(bool abortRequest)
    {
        using var abort = new CancellationTokenSource();
        _body.Block = true;
        if (!abortRequest)
            _setting.Timeout = 300;
        var resolver = await ResolveAsync(abort.Token);
        using var stream = await resolver.OpenReadAsync();
        var read = stream.ReadAsync(new byte[1]).AsTask();
        if (abortRequest)
            abort.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    public void Dispose()
    {
        _cache.Dispose();
        _body.Dispose();
    }

    private sealed class Origin(Stream body, long? length) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            var response = new HttpResponseMessage { Content = new StreamContent(body) };
            response.Content.Headers.ContentLength = length;
            return Task.FromResult(response);
        }
    }

    private sealed class Body() : MemoryStream(new byte[] { 1, 2, 3 })
    {
        public override bool CanSeek => false;
        public bool Block { get; set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            if (Block)
                await Task.Delay(Timeout.Infinite, token);
            return await base.ReadAsync(buffer, token);
        }
    }
}
