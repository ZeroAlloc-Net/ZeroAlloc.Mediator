using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using ZeroAlloc.TestHelpers;

namespace ZeroAlloc.Mediator.PendingDispatch.Tests;

// Every handler below returns a task that is still pending when the call returns, so the dispatch
// cannot finish synchronously. A dispatch method that is async has to box its state machine for
// that; the gates pin that the generated entry point is not, while nobody listens to the
// "ZeroAlloc.Mediator" ActivitySource. The handlers share one static source each and own no instance
// state, so the static Mediator caches them and the DI container registers them as singletons.

public readonly record struct PlainRequest(int Value) : IRequest<int>;

public readonly record struct PipedRequest(int Value) : IRequest<int>;

public readonly record struct OneHandlerEvent(int Id) : INotification;

public readonly record struct TwoHandlerEvent(int Id) : INotification;

public readonly record struct LastPendingEvent(int Id) : INotification;

public readonly record struct ThrowingRequest(int Id) : IRequest<int>;

public readonly record struct ThrowingEvent(int Id) : INotification;

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class ThrowingHandler : IRequestHandler<ThrowingRequest, int>
{
    public ValueTask<int> Handle(ThrowingRequest request, CancellationToken ct) => throw new InvalidOperationException("sync throw");
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class ThrowingEventHandler : INotificationHandler<ThrowingEvent>
{
    public ValueTask Handle(ThrowingEvent notification, CancellationToken ct) => throw new InvalidOperationException("sync throw");
}

public readonly record struct CancelingRequest(int Id) : IRequest<int>;

public readonly record struct CancelingEvent(int Id) : INotification;

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class CancelingHandler : IRequestHandler<CancelingRequest, int>
{
    public ValueTask<int> Handle(CancelingRequest request, CancellationToken ct) => throw Thrown;

    public static readonly OperationCanceledException Thrown = new("sync cancel");
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class CancelingEventHandler : INotificationHandler<CancelingEvent>
{
    public ValueTask Handle(CancelingEvent notification, CancellationToken ct) => throw Thrown;

    public static readonly OperationCanceledException Thrown = new("sync cancel");
}

// Handlers that are not async, write an AsyncLocal and return a task that is still pending.
public static class Ambient
{
    public static readonly AsyncLocal<string?> Value = new();
}

public readonly record struct AmbientRequest(int Id) : IRequest<int>;

public readonly record struct AmbientEvent(int Id) : INotification;

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class AmbientHandler : IRequestHandler<AmbientRequest, int>
{
    public ValueTask<int> Handle(AmbientRequest request, CancellationToken ct)
    {
        Ambient.Value.Value = "handler";
        return new(Pending.Result.Task);
    }
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class AmbientEventHandler : INotificationHandler<AmbientEvent>
{
    public ValueTask Handle(AmbientEvent notification, CancellationToken ct)
    {
        Ambient.Value.Value = "handler";
        return new(Pending.Done.Task);
    }
}

// Handlers that return an already faulted task holding an OperationCanceledException.
public readonly record struct FaultedCancelRequest(int Id) : IRequest<int>;

public readonly record struct FaultedCancelEvent(int Id) : INotification;

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class FaultedCancelHandler : IRequestHandler<FaultedCancelRequest, int>
{
    public static readonly OperationCanceledException Thrown = new("faulted cancel");

    public ValueTask<int> Handle(FaultedCancelRequest request, CancellationToken ct) => ValueTask.FromException<int>(Thrown);
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class FaultedCancelEventHandler : INotificationHandler<FaultedCancelEvent>
{
    public static readonly OperationCanceledException Thrown = new("faulted cancel");

    public ValueTask Handle(FaultedCancelEvent notification, CancellationToken ct) => ValueTask.FromException(Thrown);
}

public static class Pending
{
    // Replaced at the start of every test, so each one begins with tasks that are still pending.
    public static TaskCompletionSource<int> Result { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static TaskCompletionSource Done { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static int Ran { get; private set; }

    public static void Hit() => Ran++;

    public static void Reset()
    {
        Ran = 0;
        Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class PlainHandler : IRequestHandler<PlainRequest, int>
{
    public ValueTask<int> Handle(PlainRequest request, CancellationToken ct) => new(Pending.Result.Task);
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class PipedHandler : IRequestHandler<PipedRequest, int>
{
    public ValueTask<int> Handle(PipedRequest request, CancellationToken ct) => new(Pending.Result.Task);
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class OneHandlerEventHandler : INotificationHandler<OneHandlerEvent>
{
    public ValueTask Handle(OneHandlerEvent notification, CancellationToken ct) => new(Pending.Done.Task);
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class TwoHandlerEventHandlerA : INotificationHandler<TwoHandlerEvent>
{
    public ValueTask Handle(TwoHandlerEvent notification, CancellationToken ct)
    {
        Pending.Hit();
        return new(Pending.Done.Task);
    }
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class TwoHandlerEventHandlerB : INotificationHandler<TwoHandlerEvent>
{
    public ValueTask Handle(TwoHandlerEvent notification, CancellationToken ct)
    {
        Pending.Hit();
        return new(Pending.Done.Task);
    }
}

// The first handler completes synchronously and the second, the last, is pending.
[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class LastPendingEventHandlerA : INotificationHandler<LastPendingEvent>
{
    public ValueTask Handle(LastPendingEvent notification, CancellationToken ct) => ValueTask.CompletedTask;
}

[HandlerLifetime(ServiceLifetime.Singleton)]
public sealed class LastPendingEventHandlerB : INotificationHandler<LastPendingEvent>
{
    public ValueTask Handle(LastPendingEvent notification, CancellationToken ct) => new(Pending.Done.Task);
}

// Forwards to next without awaiting: a behavior that awaits boxes its own state machine when next
// is pending, which is the behavior's cost and not the generated entry point's.
[PipelineBehavior(Order = 1, AppliesTo = typeof(PipedRequest))]
public sealed class ForwardingBehavior : IPipelineBehavior
{
    public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
        TRequest request, TState state, CancellationToken ct,
        Func<TRequest, TState, CancellationToken, ValueTask<TResponse>> next)
        where TRequest : IRequest<TResponse>
        => next(request, state, ct);
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PendingDispatchCollection
{
    public const string Name = "pending-dispatch";
}

[Collection(PendingDispatchCollection.Name)]
public sealed class PendingDispatchAllocationTests : IDisposable
{
    private const int Iterations = 1000;

    // Slots for the calls one gate makes: its warmup, its measured windows and any retry. The gate
    // decides how many; a run that exceeded this fails with an index error rather than reallocating.
    private const int MaxCalls = 200_000;

    private readonly ServiceProvider _provider;
    private readonly IMediator _mediator;

    public PendingDispatchAllocationTests()
    {
        var services = new ServiceCollection();
        services.AddMediator();
        _provider = services.BuildServiceProvider();
        _mediator = _provider.GetRequiredService<IMediator>();
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public Task StaticSend_PendingHandler_AllocatesNothing()
        => AssertPendingAsync(0, "Mediator.Send, pending handler", () => Mediator.Send(new PlainRequest(1)));

    [Fact]
    public Task DiSend_PendingHandler_AllocatesNothing()
        => AssertPendingAsync(0, "IMediator.Send, pending handler", () => _mediator.Send(new PlainRequest(1), CancellationToken.None));

    [Fact]
    public Task StaticSend_PendingHandler_ThroughBehavior_AllocatesNothing()
        => AssertPendingAsync(0, "Mediator.Send + behavior, pending handler", () => Mediator.Send(new PipedRequest(1)));

    [Fact]
    public Task DiSend_PendingHandler_ThroughBehavior_AllocatesNothing()
        => AssertPendingAsync(0, "IMediator.Send + behavior, pending handler", () => _mediator.Send(new PipedRequest(1), CancellationToken.None));

    [Fact]
    public Task StaticPublish_OnePendingHandler_AllocatesNothing()
        => AssertPendingAsync(0, "Mediator.Publish, one pending handler", () => Mediator.Publish(new OneHandlerEvent(1)));

    // Budgets that are not 0 are the async continuation a publish needs once a handler that is not
    // the last one is pending: the second handler must wait for it. 248 B is the box of
    // __PublishContinue: its state machine, the pending ValueTask, the notification and the token.
    [Fact]
    public Task StaticPublish_TwoHandlers_FirstPending_PinsTheContinuationBox()
        => AssertPendingAsync(248, "Mediator.Publish, two handlers, first pending", () => Mediator.Publish(new TwoHandlerEvent(1)));

    [Fact]
    public Task StaticPublish_TwoHandlers_LastPending_AllocatesNothing()
        => AssertPendingAsync(0, "Mediator.Publish, two handlers, last pending", () => Mediator.Publish(new LastPendingEvent(1)));

    // IMediator.Publish stays an async method: its handler loop is followed by an enumeration of
    // INotificationHandler<T> from the container, and that position cannot cross a non-async
    // frame. A pending handler therefore boxes the state machine: 152 B with one handler, 160 B with
    // two. Pinned as they were before the static Send and Publish became non-async, not a goal.
    [Fact]
    public Task DiPublish_OnePendingHandler_PinsTheStateMachineBox()
        => AssertPendingAsync(152, "IMediator.Publish, one pending handler", () => _mediator.Publish(new OneHandlerEvent(1), CancellationToken.None));

    [Fact]
    public Task DiPublish_TwoHandlers_FirstPending_PinsTheStateMachineBox()
        => AssertPendingAsync(160, "IMediator.Publish, two handlers, first pending", () => _mediator.Publish(new TwoHandlerEvent(1), CancellationToken.None));

    // The generated methods used to be async, so a handler that throws before returning a task
    // failed the returned ValueTask rather than the call. They still do, with and without a listener.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SynchronousThrow_FailsTheReturnedTask_NotTheCall(bool withListener)
    {
        using var listener = withListener ? Listen() : null;

        var send = Mediator.Send(new ThrowingRequest(1));
        var diSend = _mediator.Send(new ThrowingRequest(1), CancellationToken.None);
        var publish = Mediator.Publish(new ThrowingEvent(1));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await send.ConfigureAwait(true));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await diSend.ConfigureAwait(true));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await publish.ConfigureAwait(true));
    }

    // The async builder ended a task Canceled, not Faulted, when an OperationCanceledException was
    // thrown before any task was returned. The non-async entry points keep that.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SynchronousCancellation_CancelsTheReturnedTask(bool withListener)
    {
        using var listener = withListener ? Listen() : null;

        var send = Mediator.Send(new CancelingRequest(1));
        var diSend = _mediator.Send(new CancelingRequest(1), CancellationToken.None);
        var publish = Mediator.Publish(new CancelingEvent(1));
        var diPublish = _mediator.Publish(new CancelingEvent(1), CancellationToken.None);

        Assert.True(send.IsCanceled);
        Assert.True(diSend.IsCanceled);
        Assert.True(publish.IsCanceled);
        Assert.True(diPublish.IsCanceled);
        Assert.Same(CancelingHandler.Thrown, await Caught(send));
        Assert.Same(CancelingHandler.Thrown, await Caught(diSend));
        Assert.Same(CancelingEventHandler.Thrown, await Caught(publish));
        Assert.Same(CancelingEventHandler.Thrown, await Caught(diPublish));
    }

    // The async methods ran on their own copy of the execution context, so what a handler wrote to
    // an AsyncLocal before returning never reached the caller, pending or not.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AsyncLocalWrittenByAHandler_DoesNotReachTheCaller(bool withListener)
    {
        using var listener = withListener ? Listen() : null;
        Pending.Reset();
        Ambient.Value.Value = "caller";

        var send = Mediator.Send(new AmbientRequest(1));
        Assert.Equal("caller", Ambient.Value.Value);
        var diSend = _mediator.Send(new AmbientRequest(1), CancellationToken.None);
        Assert.Equal("caller", Ambient.Value.Value);
        var publish = Mediator.Publish(new AmbientEvent(1));
        Assert.Equal("caller", Ambient.Value.Value);

        Pending.Result.TrySetResult(1);
        Pending.Done.TrySetResult();
        await send.ConfigureAwait(true);
        await diSend.ConfigureAwait(true);
        await publish.ConfigureAwait(true);
    }

    // Awaiting a faulted task that holds an OperationCanceledException ended the async method
    // Canceled. A handler that returns one already completed keeps that.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompletedTaskFaultedWithCancellation_CancelsTheReturnedTask(bool withListener)
    {
        using var listener = withListener ? Listen() : null;

        var send = Mediator.Send(new FaultedCancelRequest(1));
        var diSend = _mediator.Send(new FaultedCancelRequest(1), CancellationToken.None);
        var publish = Mediator.Publish(new FaultedCancelEvent(1));

        Assert.True(send.IsCanceled);
        Assert.True(diSend.IsCanceled);
        Assert.True(publish.IsCanceled);
        Assert.Same(FaultedCancelHandler.Thrown, await Caught(send));
        Assert.Same(FaultedCancelHandler.Thrown, await Caught(diSend));
        Assert.Same(FaultedCancelEventHandler.Thrown, await Caught(publish));
    }

    private static async Task<Exception> Caught(ValueTask<int> task)
    {
        try { await task.ConfigureAwait(true); }
        catch (OperationCanceledException e) { return e; }
        throw new InvalidOperationException("The task did not throw.");
    }

    private static async Task<Exception> Caught(ValueTask task)
    {
        try { await task.ConfigureAwait(true); }
        catch (OperationCanceledException e) { return e; }
        throw new InvalidOperationException("The task did not throw.");
    }

    // Handlers run in order, each after the previous one finished, also once the first is pending.
    [Fact]
    public async Task StaticPublish_FirstHandlerPending_SecondRunsAfterItCompletes()
    {
        Pending.Reset();
        var publish = Mediator.Publish(new TwoHandlerEvent(1));

        Assert.False(publish.IsCompleted);
        Assert.Equal(1, Pending.Ran);
        Pending.Done.TrySetResult();
        await publish.ConfigureAwait(true);
        Assert.Equal(2, Pending.Ran);
    }

    private static ActivityListener Listen()
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = static s => string.Equals(s.Name, "ZeroAlloc.Mediator", StringComparison.Ordinal),
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    // The control: with a listener on the source every dispatch opens a span and keeps its async
    // body, which boxes its state machine and allocates the Activity. Without this gate the tests
    // above would pass for a Send that never instrumented anything. A figure, not a goal.
    [Fact]
    public async Task StaticSend_WithAListener_KeepsTheSpanAndItsAsyncBody()
    {
        Pending.Reset();
        var stopped = new List<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = static s => string.Equals(s.Name, "ZeroAlloc.Mediator", StringComparison.Ordinal),
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a => { lock (stopped) stopped.Add(a.OperationName); },
        };
        ActivitySource.AddActivityListener(listener);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var pending = Mediator.Send(new PlainRequest(1));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated > 0);
        Assert.False(pending.IsCompleted);
        Pending.Result.TrySetResult(7);
        Assert.Equal(7, await pending.ConfigureAwait(true));
        lock (stopped) Assert.Equal("mediator.send", Assert.Single(stopped));
    }

    // One call per slot of a pre-sized array, completed after measuring: the awaited result of a
    // pending call cannot be part of a gate, and the handlers' shared source completes every slot
    // at once.
    private static async Task AssertPendingAsync(int budget, string label, Func<ValueTask<int>> call)
    {
        Pending.Reset();
        var sink = new ValueTask<int>[MaxCalls];
        var next = 0;

        AllocationGate.AssertBudget(budget, Iterations, () => sink[next++] = call(), label);

        Assert.All(sink.AsSpan(0, next).ToArray(), static t => Assert.False(t.IsCompleted));
        Pending.Result.TrySetResult(1);
        foreach (var task in sink.AsSpan(0, next).ToArray())
            Assert.Equal(1, await task.ConfigureAwait(false));
    }

    private static async Task AssertPendingAsync(int budget, string label, Func<ValueTask> call)
    {
        Pending.Reset();
        var sink = new ValueTask[MaxCalls];
        var next = 0;

        AllocationGate.AssertBudget(budget, Iterations, () => sink[next++] = call(), label);

        Assert.All(sink.AsSpan(0, next).ToArray(), static t => Assert.False(t.IsCompleted));
        Pending.Done.TrySetResult();
        foreach (var task in sink.AsSpan(0, next).ToArray())
            await task.ConfigureAwait(true);
    }
}
