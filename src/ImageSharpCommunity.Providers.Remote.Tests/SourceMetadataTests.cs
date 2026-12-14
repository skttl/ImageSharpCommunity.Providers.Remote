using System.Net;
using ImageSharpCommunity.Providers.Remote.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace ImageSharpCommunity.Providers.Remote.Tests;

public class SourceMetadataTests : IDisposable
{
    private readonly Clock _clock = new();
    private readonly MemoryCache _cache;
    private readonly Origin _origin = new();
    private readonly RemoteImageProviderSetting _setting = new("/remote")
    {
        AllowedDomains = { "example.org" },
        UserAgent = Guid.NewGuid().ToString(),
        PassThroughParameters = { "id" }
    };
    private readonly RemoteImageProviderOptions _options = new();
    private readonly RemoteImageProvider _provider;

    public SourceMetadataTests()
    {
        _cache = new MemoryCache(new MemoryCacheOptions { Clock = _clock });
        _options.Settings.Add(_setting);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(_origin));
        _provider = new RemoteImageProvider(factory.Object, Options.Create(_options),
            NullLogger<RemoteImageProvider>.Instance, NullLogger<RemoteImageResolver>.Instance, _cache);
    }

    private static DefaultHttpContext Request(string query = "?width=200")
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/remote/https://example.org/photo.png";
        context.Request.QueryString = new QueryString(query);
        return context;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VariantsShareMetadataEvenWithoutCacheControl(bool verify)
    {
        _setting.VerifyUrl = verify;
        _options.FallbackMaxAge = TimeSpan.FromMinutes(7);
        var first = await _provider.GetAsync(Request());
        Assert.Equal(verify ? 1 : 0, _origin.Heads);
        var metadata = await first!.GetMetaDataAsync();
        Assert.Equal(1, _origin.Heads);
        Assert.Equal(_options.FallbackMaxAge, metadata.CacheControlMaxAge);
        Assert.Equal(123, metadata.ContentLength);

        var second = await _provider.GetAsync(Request("?width=400"));
        Assert.Equal(123, (await second!.GetMetaDataAsync()).ContentLength);
        Assert.Equal(1, _origin.Heads);
    }

    [Theory]
    [InlineData(null, 60)]
    [InlineData("max-age=120", 120)]
    public async Task MetadataExpiresAtConfiguredLifetime(string? directive, int seconds)
    {
        _origin.CacheControl = directive;
        _options.FallbackMaxAge = TimeSpan.FromMinutes(1);
        await _provider.GetAsync(Request());
        _clock.UtcNow += TimeSpan.FromSeconds(seconds - 1);
        await _provider.GetAsync(Request());
        Assert.Equal(1, _origin.Heads);

        _clock.UtcNow += TimeSpan.FromSeconds(1);
        await _provider.GetAsync(Request());
        Assert.Equal(2, _origin.Heads);
    }

    [Fact]
    public async Task DifferentSettingsDoNotShareVerification()
    {
        _options.Settings.Add(new RemoteImageProviderSetting("/second")
        {
            AllowedDomains = { "example.org" },
            UserAgent = _setting.UserAgent
        });
        var second = Request();
        second.Request.Path = "/second/https://example.org/photo.png";
        Assert.NotNull(await _provider.GetAsync(Request()));
        _origin.Status = HttpStatusCode.NotFound;
        Assert.Null(await _provider.GetAsync(second));
        Assert.Equal(2, _origin.Heads);
    }

    [Fact]
    public async Task PassThroughValuesSeparateSources()
    {
        await _provider.GetAsync(Request("?id=A"));
        await _provider.GetAsync(Request("?id=a"));
        Assert.Equal(2, _origin.Heads);
    }

    [Fact]
    public async Task ExplicitMaxAgeOverridesDisabledFallback()
    {
        _origin.CacheControl = "max-age=120";
        _options.FallbackMaxAge = TimeSpan.Zero;
        var resolver = await _provider.GetAsync(Request());
        Assert.Equal(TimeSpan.FromSeconds(120), (await resolver!.GetMetaDataAsync()).CacheControlMaxAge);
        await _provider.GetAsync(Request());
        Assert.Equal(1, _origin.Heads);
    }

    [Theory]
    [InlineData("no-store, max-age=60")]
    [InlineData("no-cache")]
    [InlineData("private")]
    [InlineData("max-age=0")]
    [InlineData(null)]
    public async Task UncacheableResponsesReuseHeadOnlyWithinRequest(string? directive)
    {
        _origin.CacheControl = directive;
        if (directive == null)
            _options.FallbackMaxAge = TimeSpan.Zero;

        for (int i = 1; i <= 2; i++)
        {
            var resolver = await _provider.GetAsync(Request());
            await resolver!.GetMetaDataAsync();
            Assert.Equal(i, _origin.Heads);
        }
    }

    [Fact]
    public async Task ConcurrentVerificationsAwaitOneHead()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _origin.WaitFor = gate.Task;
        var requests = Enumerable.Range(1, 50)
            .Select(i => _provider.GetAsync(Request($"?width={i}"))).ToArray();
        try
        {
            Assert.All(requests, task => Assert.False(task.IsCompleted));
            Assert.Equal(1, _origin.Heads);
        }
        finally
        {
            gate.SetResult(true);
        }

        foreach (var resolver in await Task.WhenAll(requests))
            Assert.Equal(123, (await resolver!.GetMetaDataAsync()).ContentLength);
        Assert.Equal(1, _origin.Heads);
    }

    [Fact]
    public async Task FailedVerificationDoesNotCacheTransientFailure()
    {
        _origin.Status = HttpStatusCode.NotFound;
        Assert.Null(await _provider.GetAsync(Request()));
        _origin.Status = HttpStatusCode.OK;
        Assert.NotNull(await _provider.GetAsync(Request()));
        Assert.Equal(2, _origin.Heads);
    }

    [Fact]
    public async Task FaultedHeadCanBeRetried()
    {
        _origin.WaitFor = Task.FromException(new HttpRequestException());
        await Assert.ThrowsAsync<HttpRequestException>(() => _provider.GetAsync(Request()));
        _origin.WaitFor = Task.CompletedTask;
        Assert.NotNull(await _provider.GetAsync(Request()));
        Assert.Equal(2, _origin.Heads);
    }

    [Fact]
    public async Task DirectGetRejectsDisallowedHostBeforeSendingHead()
    {
        var context = Request();
        context.Request.Path = "/remote/https://other.example/photo.png";
        Assert.Null(await _provider.GetAsync(context));
        Assert.Equal(0, _origin.Heads);
    }

    [Fact]
    public async Task CancellingOneWaiterLeavesSharedHeadRunning()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _origin.WaitFor = gate.Task;
        using var abort = new CancellationTokenSource();
        var context = Request();
        context.RequestAborted = abort.Token;
        var first = _provider.GetAsync(context);
        var second = _provider.GetAsync(Request("?width=400"));
        abort.Cancel();
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.False(_origin.LastCancellation.IsCancellationRequested);
        }
        finally
        {
            gate.SetResult(true);
        }
        Assert.NotNull(await second);
        Assert.Equal(1, _origin.Heads);
    }

    [Fact]
    public async Task CancellingLastWaiterAbortsHeadAndAllowsRetry()
    {
        using var abort = new CancellationTokenSource();
        var context = Request();
        context.RequestAborted = abort.Token;
        _origin.WaitFor = new TaskCompletionSource<bool>().Task;
        var first = _provider.GetAsync(context);
        abort.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(_origin.LastCancellation.IsCancellationRequested);
        _origin.WaitFor = Task.CompletedTask;
        Assert.NotNull(await _provider.GetAsync(Request()));
        Assert.Equal(2, _origin.Heads);
    }

    [Fact]
    public async Task CacheKeyAndSourceFollowTheSameQueryEvenAfterRewrite()
    {
        var keys = new RemoteImageProviderCacheKey(Options.Create(_options));
        var commands = new SixLabors.ImageSharp.Web.Commands.CommandCollection();
        var context = Request("?ID=Ab%26C&skip=1&id=2&_ISCPR&id=3");
        Assert.True(_provider.Match(context));
        Assert.True(_provider.IsValidRequest(context));
        Assert.NotNull(await _provider.GetAsync(context));
        Assert.Equal("?ID=Ab%26C&id=2", _origin.LastUri!.Query);
        Assert.EndsWith("|id=ab&c&id=2", keys.Create(context, commands));

        context.Request.QueryString = new QueryString("?id=4");
        Assert.EndsWith("|id=4", keys.Create(context, commands));
        Assert.NotNull(await _provider.GetAsync(context));
        Assert.Equal("?id=4", _origin.LastUri!.Query);

        context.Request.Path = "/other/image.png";
        Assert.False(_provider.Match(context));
        Assert.Null(await _provider.GetAsync(context));
        Assert.DoesNotContain("|", keys.Create(context, commands));
    }

    [Fact]
    public void ChangingDomainAndParameterListsRefreshesRules()
    {
        var uri = new Uri("https://example.org/photo.png?id=123&name=abc");
        Assert.EndsWith("?id=123", uri.GetRemoteImageProviderUrl(_options));
        _setting.PassThroughParameters[0] = "name";
        Assert.EndsWith("?name=abc", uri.GetRemoteImageProviderUrl(_options));
        _setting.AllowedDomains[0] = "*.example.org";
        Assert.False(uri.IsValidForSetting(_setting));
        Assert.True(new Uri("https://cdn.example.org/").IsValidForSetting(_setting));
        _setting.AllowedDomainsRegex.Add(@"^example\.org$");
        Assert.True(uri.IsValidForSetting(_setting));
        _setting.AllowedDomainsRegex.Clear();
        Assert.False(uri.IsValidForSetting(_setting));
    }

    public void Dispose()
    {
        _cache.Dispose();
        _origin.Dispose();
    }

    private sealed class Clock : Microsoft.Extensions.Internal.ISystemClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class Origin : HttpMessageHandler
    {
        public int Heads;
        public Uri? LastUri { get; private set; }
        public CancellationToken LastCancellation { get; private set; }
        public string? CacheControl { get; set; }
        public Task WaitFor { get; set; } = Task.CompletedTask;
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Head, request.Method);
            LastUri = request.RequestUri;
            LastCancellation = cancellationToken;
            Interlocked.Increment(ref Heads);
            await WaitFor.WaitAsync(cancellationToken);
            var response = new HttpResponseMessage(Status);
            response.Content.Headers.ContentLength = 123;
            if (CacheControl != null)
                response.Headers.Add("Cache-Control", CacheControl);
            return response;
        }
    }
}
