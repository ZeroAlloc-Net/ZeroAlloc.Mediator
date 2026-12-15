using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using ZeroAlloc.Mediator;
using ZeroAlloc.Mediator.Cache;

namespace ZeroAlloc.Mediator.Cache.Tests;

// Disable parallelism for this collection — tests mutate the shared static CacheBehaviorState.Cache.
[CollectionDefinition("non-parallel", DisableParallelization = true)]
public sealed class NonParallelCollection { }

// Request type without [CacheResponse] — passthrough expected.
public readonly record struct UncachedRequest(int Value) : IRequest<int>;

// Request type with [CacheResponse] — caching expected.
[CacheResponse(TtlMs = 5000)]
public readonly record struct CachedRequest(int Value) : IRequest<int>;

// Request type with sliding [CacheResponse].
[CacheResponse(TtlMs = 1000, Sliding = true)]
public readonly record struct SlidingCachedRequest(int Value) : IRequest<string>;

// Stub handlers — exist only to satisfy the source generator's ZAM001 diagnostic
// (every IRequest<T> needs a registered handler). The actual cache tests bypass
// the dispatcher by calling CacheBehavior.Handle directly with a local lambda,
// so these are never invoked.
public sealed class UncachedRequestHandler : IRequestHandler<UncachedRequest, int>
{
    public ValueTask<int> Handle(UncachedRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class CachedRequestHandler : IRequestHandler<CachedRequest, int>
{
    public ValueTask<int> Handle(CachedRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class SlidingCachedRequestHandler : IRequestHandler<SlidingCachedRequest, string>
{
    public ValueTask<string> Handle(SlidingCachedRequest request, CancellationToken ct) => ValueTask.FromResult(string.Empty);
}

// No handler on purpose: the generator registers only the request types this assembly
// dispatches, so this one stands for a dispatch compiled by an older generator.
#pragma warning disable ZAM001
public readonly record struct UnregisteredCacheRequest(int Value) : IRequest<int>;
#pragma warning restore ZAM001

[Collection("non-parallel")]
public class CacheBehaviorTests : IDisposable
{
    private readonly IMemoryCache _cache;

    public CacheBehaviorTests()
    {
        // These tests call the behavior directly, not through a generated Send, so they run the
        // generated registration themselves.
        _ = ZeroAlloc.Mediator.Mediator.RequestSettings.Registered;
        _cache = new MemoryCache(new MemoryCacheOptions());
        CacheBehaviorState.SetCache(_cache);
    }

    public void Dispose() => _cache.Dispose();

    [Fact]
    public async Task Handle_UnregisteredRequest_ThrowsNamingTheGenerator()
    {
        static ValueTask<int> Next(UnregisteredCacheRequest r, IServiceProvider? _, CancellationToken c) => ValueTask.FromResult(0);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CacheBehavior.Handle(new UnregisteredCacheRequest(1), (IServiceProvider?)null, CancellationToken.None, Next).AsTask());

        Assert.Contains("ZeroAlloc.Mediator.Generator", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Register_SecondCallForTheSameType_KeepsTheFirstSettings()
    {
        var first = CacheSettings<UncachedRequest>.Current;

        CacheRequestSettings.Register<UncachedRequest>(new CacheResponseAttribute { TtlMs = 10 });

        Assert.Same(first, CacheSettings<UncachedRequest>.Current);
        Assert.Null(CacheSettings<UncachedRequest>.Current!.Attribute);
    }

    [Fact]
    public async Task Handle_RequestWithoutAttribute_PassesThrough()
    {
        var callCount = 0;
        ValueTask<int> Next(UncachedRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(r.Value * 2);
        }

        var result1 = await CacheBehavior.Handle(new UncachedRequest(3), (IServiceProvider?)null, CancellationToken.None, Next);
        var result2 = await CacheBehavior.Handle(new UncachedRequest(3), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(6, result1);
        Assert.Equal(6, result2);
        Assert.Equal(2, callCount); // not cached — next called twice
    }

    [Fact]
    public async Task Handle_RequestWithAttribute_ReturnsCachedValueOnSecondCall()
    {
        var callCount = 0;
        ValueTask<int> Next(CachedRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(r.Value * 10);
        }

        var result1 = await CacheBehavior.Handle(new CachedRequest(7), (IServiceProvider?)null, CancellationToken.None, Next);
        var result2 = await CacheBehavior.Handle(new CachedRequest(7), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(70, result1);
        Assert.Equal(70, result2);
        Assert.Equal(1, callCount); // next called only once; second call hits cache
    }

    [Fact]
    public async Task Handle_DifferentRequestValues_CachedSeparately()
    {
        var callCount = 0;
        ValueTask<int> Next(CachedRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(r.Value);
        }

        var result1 = await CacheBehavior.Handle(new CachedRequest(1), (IServiceProvider?)null, CancellationToken.None, Next);
        var result2 = await CacheBehavior.Handle(new CachedRequest(2), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(1, result1);
        Assert.Equal(2, result2);
        Assert.Equal(2, callCount); // distinct keys — both invocations hit next
    }

    [Fact]
    public async Task Handle_SlidingCachedRequest_EntriesHitCache()
    {
        var callCount = 0;
        ValueTask<string> Next(SlidingCachedRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult($"v{r.Value}");
        }

        var result1 = await CacheBehavior.Handle(new SlidingCachedRequest(5), (IServiceProvider?)null, CancellationToken.None, Next);
        var result2 = await CacheBehavior.Handle(new SlidingCachedRequest(5), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal("v5", result1);
        Assert.Equal("v5", result2);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task Handle_CacheNotConfigured_ThrowsInvalidOperationException()
    {
        CacheBehaviorState.SetCache(null!);
        try
        {
            ValueTask<int> Next(CachedRequest r, IServiceProvider? _, CancellationToken c) => ValueTask.FromResult(0);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => CacheBehavior.Handle(new CachedRequest(1), (IServiceProvider?)null, CancellationToken.None, Next).AsTask());
        }
        finally
        {
            CacheBehaviorState.SetCache(_cache);
        }
    }

    [Fact]
    public void WithCache_RegistersMemoryCache()
    {
        var services = new ServiceCollection();
        services.AddMediator().WithCache();
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<IMemoryCache>());
    }

    [Fact]
    public void WithCache_ResolvingActivationWiresTheContainersCache()
    {
        // The route for an app that dispatches only through the static Mediator class and so
        // never resolves IMediator.
        var services = new ServiceCollection();
        services.AddMediator().WithCache();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<PipelineBehaviorStateActivation>();

        Assert.Same(provider.GetRequiredService<IMemoryCache>(), CacheBehaviorState.Cache);

        // Restore for other tests in the same run.
        CacheBehaviorState.SetCache(_cache);
    }
}
