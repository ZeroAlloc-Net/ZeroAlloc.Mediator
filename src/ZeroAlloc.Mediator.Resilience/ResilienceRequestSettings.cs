using System.ComponentModel;

namespace ZeroAlloc.Mediator.Resilience;

/// <summary>
/// Takes the resilience attributes of each request type from the code the Mediator source
/// generator emits, so <see cref="ResilienceBehavior"/> reads no attributes at run time.
/// Not intended for direct use.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ResilienceRequestSettings
{
    /// <summary>
    /// Registers the policies of <typeparamref name="TRequest"/>. The generated module initializer
    /// calls it once for every request type the assembly dispatches, with <see langword="null"/>
    /// for an attribute the type does not carry. A later call for the same type is ignored, so a
    /// circuit breaker keeps its state.
    /// </summary>
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <param name="retry">The type's <see cref="MediatorRetryAttribute"/>, or <see langword="null"/>.</param>
    /// <param name="circuitBreaker">The type's <see cref="MediatorCircuitBreakerAttribute"/>, or <see langword="null"/>.</param>
    /// <param name="timeout">The type's <see cref="MediatorTimeoutAttribute"/>, or <see langword="null"/>.</param>
    public static void Register<TRequest>(
        MediatorRetryAttribute? retry,
        MediatorCircuitBreakerAttribute? circuitBreaker,
        MediatorTimeoutAttribute? timeout)
        => ResiliencePolicies<TRequest>.Register(retry, circuitBreaker, timeout);
}
