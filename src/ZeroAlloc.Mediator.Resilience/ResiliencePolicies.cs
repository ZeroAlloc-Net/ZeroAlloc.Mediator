using ZeroAlloc.Resilience;

namespace ZeroAlloc.Mediator.Resilience;

// Per-TRequest type: the policies the generated code registered, then a static read per call.
internal static class ResiliencePolicies<TRequest>
{
    private static RequestPolicies? s_current;

    // Null until the generated code registered the type. Every generated Send that runs a
    // pipeline registers its assembly's request types first, so null means the generator that
    // compiled the dispatch is older than this package and did not emit the registration.
    internal static RequestPolicies? Current => Volatile.Read(ref s_current);

    internal static void Register(
        MediatorRetryAttribute? retry,
        MediatorCircuitBreakerAttribute? circuitBreaker,
        MediatorTimeoutAttribute? timeout)
    {
        if (Current is not null)
            return;

        RequestPolicies policies;
        try
        {
            policies = new RequestPolicies(
                retry is null ? null : new RetryPolicy(retry.MaxAttempts, retry.BackoffMs, retry.Jitter, retry.PerAttemptTimeoutMs),
                circuitBreaker is null ? null : new CircuitBreakerPolicy(circuitBreaker.MaxFailures, circuitBreaker.ResetMs, circuitBreaker.HalfOpenProbes),
                timeout is null ? null : new TimeoutPolicy(timeout.Ms));
        }
        catch (ArgumentException ex)
        {
            policies = RequestPolicies.Faulted(ex);
        }

        // First registration wins, so two assemblies that both register the type share one
        // circuit breaker.
        Interlocked.CompareExchange(ref s_current, policies, null);
    }

    internal static InvalidOperationException NotRegistered() => new(
        $"No resilience settings were registered for {typeof(TRequest).FullName}. The Mediator source generator " +
        "registers them for every request it dispatches; reference ZeroAlloc.Mediator.Generator from the same " +
        "release as ZeroAlloc.Mediator.Resilience.");
}
