using ZeroAlloc.Resilience;

namespace ZeroAlloc.Mediator.Resilience;

// The policies of one request type, built from the attributes the generated code registered.
internal sealed class RequestPolicies(RetryPolicy? retry, CircuitBreakerPolicy? circuitBreaker, TimeoutPolicy? timeout)
{
    internal RetryPolicy? Retry { get; } = retry;
    internal CircuitBreakerPolicy? CircuitBreaker { get; } = circuitBreaker;
    internal TimeoutPolicy? Timeout { get; } = timeout;
    internal bool IsEmpty => Retry is null && CircuitBreaker is null && Timeout is null;
}
