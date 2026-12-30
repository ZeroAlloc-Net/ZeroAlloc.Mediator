using System.Runtime.ExceptionServices;
using ZeroAlloc.Resilience;

namespace ZeroAlloc.Mediator.Resilience;

// The policies of one request type, built from the attributes the generated code registered.
internal sealed class RequestPolicies
{
    internal RequestPolicies(RetryPolicy? retry, CircuitBreakerPolicy? circuitBreaker, TimeoutPolicy? timeout)
    {
        Retry = retry;
        CircuitBreaker = circuitBreaker;
        Timeout = timeout;
        IsEmpty = retry is null && circuitBreaker is null && timeout is null;
    }

    private RequestPolicies(ExceptionDispatchInfo fault) => Fault = fault;

    // Attribute values a policy rejects. Registration runs for every dispatched request type before
    // the first Send, so the error is kept and thrown when this request type is dispatched, as it
    // was when the attributes were read on first use, instead of failing every other request.
    internal static RequestPolicies Faulted(Exception exception) => new(ExceptionDispatchInfo.Capture(exception));

    internal RetryPolicy? Retry { get; }
    internal CircuitBreakerPolicy? CircuitBreaker { get; }
    internal TimeoutPolicy? Timeout { get; }
    internal ExceptionDispatchInfo? Fault { get; }

    // False for a faulted entry, so the fast path does not skip its fault.
    internal bool IsEmpty { get; }
}
