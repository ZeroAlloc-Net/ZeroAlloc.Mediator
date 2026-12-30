---
id: performance
title: Performance
slug: /docs/performance
description: Zero-allocation design decisions and benchmark results against MediatR.
sidebar_position: 8
---

# Performance

ZeroAlloc.Mediator is built for hot paths where mediator overhead would otherwise be measurable. This page explains the four design decisions that eliminate allocation, the benchmark results that validate them, and guidance for when zero-allocation actually matters in practice.

## Why Mediators Usually Allocate

Libraries like MediatR perform several heap operations on every dispatch:

- Maintain a `Dictionary<Type, object>` mapping request types to handler factories
- Build and iterate a `List<IPipelineBehavior<TRequest, TResponse>>` per dispatch
- Box value types when passing through generic interfaces
- Allocate `Task<TResponse>` objects even for synchronous completions
- Use reflection or compiled expressions for handler resolution

Each of these is a heap allocation. Under high throughput (10k+ req/sec), GC pressure builds up. The minor GC pauses that result may be invisible at low load but become measurable — and sometimes dominant — in latency-sensitive or high-throughput workloads.

## How ZeroAlloc.Mediator Eliminates Allocation

Four architectural decisions make zero allocation possible.

### 1. Compile-time dispatch

The Roslyn source generator emits one strongly-typed overload per request type. No dictionary. No casting.

```csharp
// Generated (simplified): called directly, no lookup
public static ValueTask<OrderId> Send(
    PlaceOrderCommand request, CancellationToken ct = default)
    => __InCallerContext((request, ct), static s => __SendCore(s.Item1, s.Item2));

private static ValueTask<OrderId> __SendCore(PlaceOrderCommand request, CancellationToken ct)
{
    if (_activitySource.HasListeners())
        return __SendWithActivity(request, ct);   // async body: opens the span, tags errors
    try
    {
        var handler = _placeOrderHandlerFactory?.Invoke() ?? new PlaceOrderHandler();
        return __Observe(handler.Handle(request, ct)); // the handler's own ValueTask, returned as is
    }
    catch (Exception ex)
    {
        return ValueTask.FromException<OrderId>(ex);
    }
}
```

`Send` is not an `async` method. With nothing listening to the `ZeroAlloc.Mediator` `ActivitySource`, it returns whatever the handler returns, so there is no state machine to box even when the handler suspends. With a listener, the call goes to an `async` twin that keeps the span open for the whole handler lifetime. A handler that throws synchronously still surfaces the exception when the caller awaits, as before.

`__InCallerContext` runs the dispatch the way the runtime starts an `async` method, so an `AsyncLocal` a handler or behavior writes before returning does not reach the caller. It uses a struct and a cached static lambda and allocates nothing. `__Observe` turns an already faulted task that holds an `OperationCanceledException` into a canceled one, as awaiting it did.

Because the overload is resolved at compile time, the call site is a direct method invocation with no runtime type inspection or dictionary lookup.

### 2. Inlined pipeline behaviors

Behaviors become nested static lambda calls, not a list to iterate.

```csharp
// Generated (simplified) with 2 behaviors, same Send as above
private static ValueTask<OrderId> __SendCore(PlaceOrderCommand request, CancellationToken ct)
{
    if (_activitySource.HasListeners())
        return __SendWithActivity(request, ct);
    try
    {
        return __Observe(LoggingBehavior.Handle<PlaceOrderCommand, OrderId, IServiceProvider?>(request, null, ct,
            static (r1, s1, c1) => ValidationBehavior.Handle<PlaceOrderCommand, OrderId, IServiceProvider?>(r1, s1, c1,
                static (r2, s2, c2) =>
                {
                    var handler = _placeOrderHandlerFactory?.Invoke() ?? new PlaceOrderHandler();
                    return handler.Handle(r2, c2);
                })));
    }
    catch (Exception ex)
    {
        return ValueTask.FromException<OrderId>(ex);
    }
}
```

The state (`null` here, the request's service provider for `IMediator.Send`) is threaded through `next`, so every lambda is `static` and created once. The pipeline is a static call chain baked in at code generation time. There is no `List<IPipelineBehavior>` allocated or iterated at runtime.

### 3. Value type requests

`readonly record struct` means the request data lives on the stack for synchronous call chains. No heap allocation for the request itself.

```csharp
public readonly record struct PlaceOrderCommand(CustomerId CustomerId, ProductId ProductId) : IRequest<OrderId>;
```

Passing a struct through the generated overloads keeps it on the stack. Only async continuations that capture the struct cause a heap allocation — and only when the handler actually suspends.

### 4. ValueTask over Task

`ValueTask<TResponse>` completes without allocating a `Task` object when the handler returns synchronously or via `ValueTask.FromResult(...)`.

```csharp
public ValueTask<OrderId> Handle(PlaceOrderCommand request, CancellationToken ct)
    => ValueTask.FromResult(new OrderId(Guid.NewGuid())); // 0 B allocated
```

For I/O-bound handlers that do suspend, `ValueTask` still reduces overhead compared to `Task` on the fast path.

### When handlers suspend

A handler that returns a task that has not completed yet is the common case in real applications, and the 0 B rows below use handlers that complete synchronously. What the generated code adds for a pending handler, with no listener on the `ZeroAlloc.Mediator` `ActivitySource`, is gated by `PendingDispatchAllocationTests` with handlers that return a pending task:

| Call | Pending handler | Before |
|---|---:|---:|
| `Mediator.Send`, with or without a pipeline behavior that forwards `next` | 0 B | 248 B |
| `IMediator.Send`, with or without a pipeline behavior that forwards `next` | 0 B | 144 B |
| Sequential `Mediator.Publish`, one handler, or the last of several pending | 0 B | 240 B |
| `Mediator.Publish`, two handlers, the first pending | 248 B | 240 B |
| `IMediator.Publish`, one handler | 152 B | 152 B |
| `IMediator.Publish`, two handlers, the first pending | 160 B | 160 B |

The handler's own task is returned as is, so the generated code adds nothing. The exceptions:

- A `[ParallelNotification]` publish with a pending handler allocates its tasks, a `Task[]` and `Task.WhenAll`, as described under [Tips for Maximum Performance](#tips-for-maximum-performance).
- A sequential `Publish` must run the second handler after the first one finishes, so when a handler that is not the last is pending, the rest of the publish continues in an `async` method. That method's state machine is the 248 B.
- `IMediator.Publish` is still an `async` method, because its handler loop is followed by an enumeration of `INotificationHandler<T>` from the container. A pending handler boxes its state machine.
- A pipeline behavior that awaits `next` is an `async` method, and boxes its own state machine when `next` is pending. The bridge packages' behaviors apply to every request and are such behaviors, so with them referenced a pending `Send` allocates for each one.
- With a listener on the source, `Send` and `Publish` open an `Activity` and keep their `async` bodies, so they allocate.

## Benchmark Results

Measured 2026-10-17 with BenchmarkDotNet on .NET 10, Release build, on an otherwise idle machine. Full benchmark source in `tests/ZeroAlloc.Mediator.Benchmarks/`.

```
BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.9711)
12th Gen Intel Core i9-12900HK 2.50GHz, 1 CPU, 20 logical and 14 physical cores
.NET SDK 10.0.402
  [Host] : .NET 10.0.13 (10.0.13, 10.0.1326.50504), X64 RyuJIT x86-64-v3
```

> Allocations are exact. Speed is shown as same-run ratios; absolute timings are not published.

Each benchmark ran out of process in three launches, pinned to two performance cores. `MediatR time` is MediatR's mean time divided by ZeroAlloc.Mediator's for the same operation in the same run, with the lowest and highest of the three launches in brackets.

<!-- BENCH:START -->
| Operation | MediatR time | ZA Alloc | MediatR Alloc |
|---|---:|---:|---:|
| Send | **3.89×** (3.54–4.30) | 0 B | 224 B |
| Publish (1 handler) | **16.36×** (15.79–17.43) | 0 B | 792 B |
| Publish (multi handler) | **20.41×** (20.12–20.72) | 0 B | 1,032 B |
| Send + Pipeline | **4.24×** (3.59–4.80) | 0 B | 152 B |
| Send (via IMediator DI, scope per call) | **1.48×** (1.45–1.50) | 176 B | 496 B |
| Send + Pipeline (via IMediator DI, scope per call) | **1.37×** (1.35–1.39) | 176 B | 352 B |
| Publish, 1 handler (via IMediator DI, scope per call) | **2.69×** (2.64–2.78) | 176 B | 992 B |
| Publish, multi handler (via IMediator DI, scope per call) | **3.20×** (3.11–3.34) | 200 B | 1,232 B |
| Stream (5 items) | **2.77×** (2.73–2.83) | 104 B | 528 B |
| Stream (via IMediator DI, scope per call) | **2.25×** (2.21–2.29) | 280 B | 728 B |

The static `Mediator` class is **3.9–20× faster** than MediatR, with zero heap allocations on every non-streaming path. An earlier run reported 160× for `Send`, from a 0.5 ns figure for the static call, too short to measure reliably; the ratio above comes from three pinned launches. `HotPathAllocationTests` and `SpanExceptionDescriptionTests` gate `Send`, `Send` + pipeline, `IMediator.Send` + pipeline and `Publish` at 0 B, and `HotPathAllocationTests` also gates `Send` and `Publish` with no factory registered.

**Handler fallback.** These rows use handlers with a parameterless constructor and no registered factory. The static `Mediator` then reuses one cached instance per handler type, provided the handler is stateless: no instance fields, auto-properties, field-like events or primary-constructor parameters, on the class or on any base class, and no base class from another assembly, whose private fields the generator cannot see. Static fields and constants do not count. The cache is filled on first use and published with `Interlocked.CompareExchange`, so every caller shares one instance; it does not rely on the JIT, so the 0 B holds before tier-up too. Before [#328](https://github.com/ZeroAlloc-Net/ZeroAlloc.Mediator/issues/328) the fallback created the handler on every call, 24 B for an empty class, and these rows read 0 B only because the .NET 10 JIT stack-allocated it.

A handler that holds state is still created on every call, so state never leaks from one call into the next; that is one handler object per call. `Mediator.Configure(c => c.SetFactory(() => handler))` is only needed for such stateful handlers, when you want them shared, or 0 B. A registered factory always takes precedence over the cached instance.

**IMediator allocation sources.** The two DI rows create a scope and resolve `IMediator` from it on every call, the way an ASP.NET Core request does, so they include the scope and the transient `MediatorService`. `IMediator.Send` through pipeline behaviors adds nothing on top of that. Before 7.0 its lambdas read the provider it was resolved from, so the compiler could not cache them and each `Send` allocated one `next` delegate per behavior: 64 B for each behavior that awaits, such as the authorization bridge, plus 72 B for the `AsyncLocal` write behind `PipelineBehaviorServices.Current`. 7.0 passes the provider through `next` as the pipeline state, so every lambda is `static` and the compiler creates each one once. `HotPathAllocationTests` gates `IMediator.Send` through two behaviors that await and are not inlined, with the Cache, Validation and Resilience bridges in the same chain, at 0 B; that case allocated 392 B per call in 6.x. The authorization pipeline, whose `Send` still allocates the transient handler and the 32 B security-context adapter, went from 184 B to 56 B. The benchmark's behavior only forwards to `next`, so the .NET 10 JIT inlined it and kept the delegate on the stack even in 6.x; its row did not change. See [How a bridge reaches your container](dependency-injection.md#how-a-bridge-reaches-your-container).

**Stream allocation source.** The 104 B on the ZA Stream row is the C# compiler's `async IAsyncEnumerable<T>` state-machine allocation for the user's handler method (e.g. `async IAsyncEnumerable<int> Handle(...) { yield return ...; }`). Any mediator dispatching to such handlers pays this cost — MediatR pays it *on top of* its own ~424 B wrapper. ZA.Mediator's own stream-dispatch contribution is 0 B. .NET 10 has no pooled state-machine builder for `async IAsyncEnumerable<T>` (unlike `ValueTask` with `[AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder))]`); the only way to drop below 104 B is to implement `IAsyncEnumerable<T>` by hand without `yield return`.
<!-- BENCH:END -->

## Dispatch Comparison

```mermaid
flowchart LR
    subgraph "ZeroAlloc.Mediator"
        A1["Mediator.Send(PlaceOrderCommand)"]
        B1["_placeOrderHandlerFactory()"]
        C1["PlaceOrderHandler.Handle(request, ct)"]
        A1 --> B1 --> C1
        note1["✓ No dictionary\n✓ No casting\n✓ No allocation"]
    end
    subgraph "MediatR"
        A2["mediator.Send(PlaceOrderCommand)"]
        B2["Dictionary&lt;Type, object&gt; lookup"]
        C2["List&lt;IPipelineBehavior&gt; iteration"]
        D2["PlaceOrderHandler.Handle(request, ct)"]
        A2 --> B2 --> C2 --> D2
        note2["✗ Dictionary lookup\n✗ List allocation\n✗ Boxing on value types"]
    end
```

## Native AOT

ZeroAlloc.Mediator is fully AOT-compatible. There is no reflection at runtime — all dispatch is statically compiled. To publish as Native AOT:

```xml
<PropertyGroup>
    <PublishAot>true</PublishAot>
    <InvariantGlobalization>true</InvariantGlobalization>
</PropertyGroup>
```

```bash
dotnet publish -r linux-x64 -c Release
```

The generated code uses no `Type.GetType()`, no `Activator.CreateInstance()`, no expression trees, and no dynamic methods — all of which break under AOT. Because the source generator runs at compile time and emits plain C# with no runtime type inspection, the published binary contains only direct method calls.

## When Zero Allocation Matters

**It matters for:**

- Background processing loops handling >10k messages/second
- Low-latency APIs where p99 latency is a hard requirement
- .NET Native AOT deployments where JIT warm-up doesn't exist
- Memory-constrained environments (containers with <256 MB, IoT, embedded .NET)
- High-frequency financial or telemetry pipelines

**It probably doesn't matter for:**

- Standard web APIs handling <1k req/sec (the 100 ns MediatR cost is ~0.0001% of a 100 ms response time)
- Batch jobs that run once a day
- CRUD APIs where the database round-trip dominates latency by 5–6 orders of magnitude

If your profiler or allocation tracker does not show the mediator as a hotspot, the performance characteristics between ZeroAlloc.Mediator and MediatR are irrelevant for your use case. Choose based on API ergonomics or AOT requirements instead.

## Tips for Maximum Performance

1. **Use `readonly record struct` for all request and notification types** — the single highest-impact change. Keeping requests on the stack eliminates the per-request heap allocation entirely on sync paths.

2. **Use `ValueTask.FromResult(value)` in sync handlers** — avoids `Task` allocation. Return `ValueTask<TResponse>` directly rather than wrapping in `Task.FromResult`.

3. **Use static `Mediator.Send` on hot paths** — skip the `IMediator` virtual call when throughput matters. The static overloads are direct calls; the interface dispatch adds one indirection.

4. **Keep pipeline behaviors stateless and `static`** — no instance allocation per request. A `static` behavior method captured in a lambda does not close over any heap object.

5. **Use `[ParallelNotification]` for independent notification handlers** — reduces wall-clock time on multi-handler notifications by dispatching handlers concurrently rather than sequentially. A parallel publish whose handlers all complete synchronously allocates nothing; each handler that is still running, or that failed, costs a `Task`, and together they cost one `Task[]` and the `Task.WhenAll` that awaits them.

6. **Implement `ISpanFormattable` on `[CacheResponse]` requests** — the cache key is `"<request type full name>:<request>"`. A cache hit formats it into a stack buffer and looks it up as a span with the default `MemoryCache`, so the key string is built only on a miss. The request's own text is the remaining cost: a record formats itself through `ToString`, which allocates on every hit, while a request that implements `ISpanFormattable` writes into the buffer and makes the hit allocation-free. With another `IMemoryCache` or for a key over 256 characters, a hit builds the key string.
