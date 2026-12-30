using Microsoft.Extensions.DependencyInjection;
using ZeroAlloc.Mediator;
using ZeroAlloc.Mediator.Resilience;
using ZeroAlloc.Resilience;

namespace ZeroAlloc.Mediator.Resilience.Tests;

// ── Request fixtures ──────────────────────────────────────────────────────────

public readonly record struct PlainRequest(int Value) : IRequest<int>;

[MediatorRetry(MaxAttempts = 3, BackoffMs = 1)]
public readonly record struct RetryRequest(int Value) : IRequest<int>;

[MediatorRetry(MaxAttempts = 2, BackoffMs = 1)]
[MediatorTimeout(Ms = 5_000)]
public readonly record struct RetryWithTimeoutRequest(int Value) : IRequest<int>;

[MediatorRetry(MaxAttempts = 2, BackoffMs = 1, PerAttemptTimeoutMs = 2_000)]
public readonly record struct PerAttemptTimeoutRequest(int Value) : IRequest<int>;

[MediatorCircuitBreaker(MaxFailures = 2, ResetMs = 60_000, HalfOpenProbes = 1)]
public readonly record struct CbRequest(int Value) : IRequest<int>;

// Dedicated type for the circuit-open trip test — isolates its circuit state from CbRequest.
[MediatorCircuitBreaker(MaxFailures = 2, ResetMs = 60_000)]
public readonly record struct CbTripRequest(int Value) : IRequest<int>;

[MediatorTimeout(Ms = 5_000)]
public readonly record struct TimeoutRequest(int Value) : IRequest<int>;

[MediatorTimeout(Ms = 50)]
public readonly record struct ShortTimeoutRequest(int Value) : IRequest<int>;

// No handler on purpose: the generator registers only the request types this assembly
// dispatches, so this one stands for a dispatch compiled by an older generator.
#pragma warning disable ZAM001
public readonly record struct UnregisteredRequest(int Value) : IRequest<int>;
#pragma warning restore ZAM001

// MaxAttempts = 0 is rejected by RetryPolicy. Registering it must not fail the other request
// types; the error is thrown when this one is dispatched.
[MediatorRetry(MaxAttempts = 0)]
public readonly record struct InvalidRetryRequest(int Value) : IRequest<int>;

public sealed class InvalidRetryRequestHandler : IRequestHandler<InvalidRetryRequest, int>
{
    public ValueTask<int> Handle(InvalidRetryRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

// Stub handlers — exist only to satisfy the source generator's ZAM001 diagnostic
// (every IRequest<T> needs a registered handler). The actual resilience tests bypass
// the dispatcher by calling ResilienceBehavior.Handle directly with a local lambda,
// so these are never invoked.
public sealed class PlainRequestHandler : IRequestHandler<PlainRequest, int>
{
    public ValueTask<int> Handle(PlainRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class RetryRequestHandler : IRequestHandler<RetryRequest, int>
{
    public ValueTask<int> Handle(RetryRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class RetryWithTimeoutRequestHandler : IRequestHandler<RetryWithTimeoutRequest, int>
{
    public ValueTask<int> Handle(RetryWithTimeoutRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class PerAttemptTimeoutRequestHandler : IRequestHandler<PerAttemptTimeoutRequest, int>
{
    public ValueTask<int> Handle(PerAttemptTimeoutRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class CbRequestHandler : IRequestHandler<CbRequest, int>
{
    public ValueTask<int> Handle(CbRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class CbTripRequestHandler : IRequestHandler<CbTripRequest, int>
{
    public ValueTask<int> Handle(CbTripRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class TimeoutRequestHandler : IRequestHandler<TimeoutRequest, int>
{
    public ValueTask<int> Handle(TimeoutRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

public sealed class ShortTimeoutRequestHandler : IRequestHandler<ShortTimeoutRequest, int>
{
    public ValueTask<int> Handle(ShortTimeoutRequest request, CancellationToken ct) => ValueTask.FromResult(0);
}

// ── Tests ─────────────────────────────────────────────────────────────────────

public sealed class ResilienceBehaviorTests
{
    public ResilienceBehaviorTests()
    {
        // These tests call the behavior directly, not through a generated Send, so they run the
        // generated registration themselves.
        _ = ZeroAlloc.Mediator.Mediator.RequestSettings.Registered;
    }

    // ── Passthrough ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_PlainRequest_PassesThroughWithNoOverhead()
    {
        var callCount = 0;
        ValueTask<int> Next(PlainRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(r.Value * 2);
        }

        var result = await ResilienceBehavior.Handle(new PlainRequest(5), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(10, result);
        Assert.Equal(1, callCount);
    }

    // ── Retry ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_RetryRequest_ReturnsOnFirstSuccess()
    {
        var callCount = 0;
        ValueTask<int> Next(RetryRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(r.Value);
        }

        var result = await ResilienceBehavior.Handle(new RetryRequest(42), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(42, result);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task Handle_RetryRequest_RetriesOnFailureAndSucceeds()
    {
        var callCount = 0;
        ValueTask<int> Next(RetryRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            if (callCount < 3)
                throw new InvalidOperationException("transient");
            return ValueTask.FromResult(99);
        }

        var result = await ResilienceBehavior.Handle(new RetryRequest(0), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(99, result);
        Assert.Equal(3, callCount);
    }

    [Fact]
    public async Task Handle_RetryRequest_ThrowsAfterAllAttemptsExhausted()
    {
        var callCount = 0;
        ValueTask<int> Next(RetryRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            throw new InvalidOperationException("always fails");
        }

        var ex = await Assert.ThrowsAsync<ResilienceException>(
            () => ResilienceBehavior.Handle(new RetryRequest(0), (IServiceProvider?)null, CancellationToken.None, Next).AsTask());

        Assert.Equal(ResiliencePolicy.Retry, ex.Policy);
        Assert.Equal(3, callCount); // MaxAttempts = 3
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    // ── Timeout ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_TimeoutRequest_SucceedsWhenWithinTimeout()
    {
        var callCount = 0;
        ValueTask<int> Next(TimeoutRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(r.Value);
        }

        var result = await ResilienceBehavior.Handle(new TimeoutRequest(7), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(7, result);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task Handle_TimeoutRequest_CancelsWhenTimeoutElapses()
    {
        // ShortTimeoutRequest carries [MediatorTimeout(Ms = 50)].
        // The next delegate awaits forever, so the behavior's totalCts.CancelAfter(50) fires first.
        static async ValueTask<int> Next(ShortTimeoutRequest r, IServiceProvider? _, CancellationToken ct)
        {
            await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
            return 0;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ResilienceBehavior.Handle(new ShortTimeoutRequest(0), (IServiceProvider?)null, CancellationToken.None, Next).AsTask());
    }

    // ── Circuit Breaker ───────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_CbRequest_SucceedsWhenCircuitClosed()
    {
        var callCount = 0;
        ValueTask<int> Next(CbRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(r.Value);
        }

        var result = await ResilienceBehavior.Handle(new CbRequest(3), (IServiceProvider?)null, CancellationToken.None, Next);

        Assert.Equal(3, result);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task Handle_CbRequest_ThrowsWhenCircuitOpen()
    {
        // Trip the circuit by injecting failures directly into the cached policy.
        // Uses CbTripRequest (dedicated type) so its circuit state is fully isolated.
        var cb = ResiliencePolicies<CbTripRequest>.Current!.CircuitBreaker!;

        // Record enough failures to trip the circuit (MaxFailures = 2).
        cb.OnFailure(new InvalidOperationException("f1"));
        cb.OnFailure(new InvalidOperationException("f2"));

        var callCount = 0;
        ValueTask<int> Next(CbTripRequest r, IServiceProvider? _, CancellationToken c)
        {
            callCount++;
            return ValueTask.FromResult(0);
        }

        // Circuit should now be open — behavior throws immediately.
        var ex = await Assert.ThrowsAsync<ResilienceException>(
            () => ResilienceBehavior.Handle(new CbTripRequest(0), (IServiceProvider?)null, CancellationToken.None, Next).AsTask());

        Assert.Equal(ResiliencePolicy.CircuitBreaker, ex.Policy);
        Assert.Equal(0, callCount); // next was never called
    }

    // ── DI extension ─────────────────────────────────────────────────────────

    [Fact]
    public void WithResilience_RegistersMarker()
    {
        var services = new ServiceCollection();
        services.AddMediator().WithResilience();
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<MediatorResilienceMarker>());
    }

    [Fact]
    public void WithResilience_IsIdempotent()
    {
        var services = new ServiceCollection();
        var builder = services.AddMediator();
        builder.WithResilience();
        builder.WithResilience(); // second call must not throw or double-register

        var registrations = services.Count(d => d.ServiceType == typeof(MediatorResilienceMarker));
        Assert.Equal(1, registrations);
    }

    // ── Registered policies ───────────────────────────────────────────────────

    [Fact]
    public void ResiliencePolicies_PlainRequest_HasNoPolicies()
    {
        Assert.Null(ResiliencePolicies<PlainRequest>.Current!.Retry);
        Assert.Null(ResiliencePolicies<PlainRequest>.Current!.CircuitBreaker);
        Assert.Null(ResiliencePolicies<PlainRequest>.Current!.Timeout);
    }

    [Fact]
    public void ResiliencePolicies_RetryRequest_HasRetryPolicy()
    {
        var retry = ResiliencePolicies<RetryRequest>.Current!.Retry;
        Assert.NotNull(retry);
        Assert.Equal(3, retry!.MaxAttempts);
        Assert.Equal(1, retry.BackoffMs);
    }

    [Fact]
    public void ResiliencePolicies_CbRequest_HasCircuitBreakerPolicy()
    {
        var cb = ResiliencePolicies<CbRequest>.Current!.CircuitBreaker;
        Assert.NotNull(cb);
        Assert.Equal(CircuitBreakerState.Closed, cb!.State);
    }

    [Fact]
    public void ResiliencePolicies_TimeoutRequest_HasTimeoutPolicy()
    {
        var timeout = ResiliencePolicies<TimeoutRequest>.Current!.Timeout;
        Assert.NotNull(timeout);
        Assert.Equal(5_000, timeout!.TotalMs);
    }

    [Fact]
    public async Task Handle_UnregisteredRequest_ThrowsNamingTheGenerator()
    {
        static ValueTask<int> Next(UnregisteredRequest r, IServiceProvider? _, CancellationToken c) => ValueTask.FromResult(0);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ResilienceBehavior.Handle(new UnregisteredRequest(1), (IServiceProvider?)null, CancellationToken.None, Next).AsTask());

        Assert.Contains("ZeroAlloc.Mediator.Generator", ex.Message, StringComparison.Ordinal);
        Assert.Contains(typeof(UnregisteredRequest).FullName!, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Register_SecondCallForTheSameType_KeepsTheFirstPolicies()
    {
        var first = ResiliencePolicies<CbRequest>.Current;

        ResilienceRequestSettings.Register<CbRequest>(new MediatorRetryAttribute(), null, null);

        Assert.Same(first, ResiliencePolicies<CbRequest>.Current);
        Assert.Null(ResiliencePolicies<CbRequest>.Current!.Retry);
    }

    [Fact]
    public async Task Handle_RequestWithRejectedPolicyValue_ThrowsOnDispatchOfThatRequestOnly()
    {
        static ValueTask<int> Next(InvalidRetryRequest r, IServiceProvider? _, CancellationToken c) => ValueTask.FromResult(0);

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => ResilienceBehavior.Handle(new InvalidRetryRequest(1), (IServiceProvider?)null, CancellationToken.None, Next).AsTask());
        Assert.NotNull(ResiliencePolicies<RetryRequest>.Current!.Retry);
    }
}
