using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

namespace ZeroAlloc.Mediator.Tests.GeneratorTests;

// #292: [assembly: MediatorTracing(ExceptionDescription = false)] keeps the exception message out
// of every generated dispatch span. Since #319 that is the default: without the attribute, or with
// it but without the property, the message stays out. Only ExceptionDescription = true keeps it.
public class SpanExceptionDescriptionGeneratorTests
{
    // One of each dispatch kind, on both the static Mediator and MediatorService, so every
    // emitted span catch is in the output: Send, sequential Publish, parallel Publish and
    // CreateStream.
    private const string Handlers = """
        using ZeroAlloc.Mediator;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;

        // ATTRIBUTE

        namespace TestApp;

        public readonly record struct Ping(int Value) : IRequest<int>;

        public class PingHandler : IRequestHandler<Ping, int>
        {
            public ValueTask<int> Handle(Ping request, CancellationToken ct) => ValueTask.FromResult(request.Value);
        }

        public readonly record struct Pinged(int Value) : INotification;

        public class PingedHandler : INotificationHandler<Pinged>
        {
            public ValueTask Handle(Pinged notification, CancellationToken ct) => ValueTask.CompletedTask;
        }

        [ParallelNotification]
        public readonly record struct Fanned(int Value) : INotification;

        public class FannedHandler : INotificationHandler<Fanned>
        {
            public ValueTask Handle(Fanned notification, CancellationToken ct) => ValueTask.CompletedTask;
        }

        public readonly record struct Count(int Max) : IStreamRequest<int>;

        public class CountHandler : IStreamRequestHandler<Count, int>
        {
            public async IAsyncEnumerable<int> Handle(Count request, [EnumeratorCancellation] CancellationToken ct)
            {
                await Task.Yield();
                yield return request.Max;
            }
        }
        """;

    private const string CatchClause = "catch (global::System.Exception __ex)";
    private const string StatusWithMessage =
        "__activity.SetStatus(global::System.Diagnostics.ActivityStatusCode.Error, __ex.Message);";
    private const string StatusWithoutMessage =
        "__activity.SetStatus(global::System.Diagnostics.ActivityStatusCode.Error);";
    private const string ErrorTypeTag =
        "__activity.SetTag(\"error.type\", __ex.GetType().FullName ?? \"_OTHER\");";

    // Send, Publish, parallel Publish and CreateStream, once on Mediator and once on MediatorService.
    private const int ExpectedSpanCatches = 8;

    // The same catches plus the ones in the non-async Send and Publish entry points, which turn a
    // synchronous throw into a faulted ValueTask and have no span to mark: static Send, Publish and
    // parallel Publish, and MediatorService.Send.
    private const int ExpectedCatchClauses = ExpectedSpanCatches + 4;

    public static TheoryData<string> MessageFreeAttributes => new()
    {
        "",
        "[assembly: ZeroAlloc.Mediator.MediatorTracing]",
        "[assembly: ZeroAlloc.Mediator.MediatorTracing(ExceptionDescription = false)]",
    };

    [Fact]
    public void ExceptionDescriptionTrue_EverySpanCatch_SetsTheExceptionMessageAsStatusDescription()
    {
        var output = Generate("[assembly: ZeroAlloc.Mediator.MediatorTracing(ExceptionDescription = true)]");

        Assert.Equal(ExpectedCatchClauses, Occurrences(output, CatchClause));
        Assert.Equal(ExpectedSpanCatches, Occurrences(output, StatusWithMessage));
        Assert.Equal(ExpectedSpanCatches, Occurrences(output, ErrorTypeTag));
        Assert.Equal(0, Occurrences(output, StatusWithoutMessage));
    }

    [Theory]
    [MemberData(nameof(MessageFreeAttributes))]
    public void ByDefault_NoSpanCatch_ReadsTheExceptionMessage(string attribute)
    {
        var output = Generate(attribute);

        Assert.Equal(ExpectedCatchClauses, Occurrences(output, CatchClause));
        Assert.Equal(ExpectedSpanCatches, Occurrences(output, StatusWithoutMessage));
        Assert.Equal(ExpectedSpanCatches, Occurrences(output, ErrorTypeTag));
        Assert.DoesNotContain("__ex.Message", output, StringComparison.Ordinal);
    }

    private static string Generate(string attribute)
    {
        var (output, generatorDiagnostics, compilationDiagnostics) =
            GeneratorTestHelper.RunGeneratorAndCompile(Handlers.Replace("// ATTRIBUTE", attribute, StringComparison.Ordinal));

        Assert.Empty(generatorDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(compilationDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        return output;
    }

    private static int Occurrences(string text, string value)
        => Regex.Matches(text, Regex.Escape(value), RegexOptions.None, TimeSpan.FromSeconds(5)).Count;
}
