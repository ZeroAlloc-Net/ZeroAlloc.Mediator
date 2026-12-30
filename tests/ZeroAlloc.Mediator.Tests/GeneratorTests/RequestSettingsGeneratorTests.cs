using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ZeroAlloc.Mediator.Cache;
using ZeroAlloc.Mediator.Resilience;

namespace ZeroAlloc.Mediator.Tests.GeneratorTests;

/// <summary>
/// The generator hands each dispatched request type's resilience and cache attributes to the
/// registries of ZeroAlloc.Mediator.Resilience and ZeroAlloc.Mediator.Cache from a static field
/// initializer that every Send with a pipeline reads first, so their behaviors read no attributes
/// at run time (#491).
/// </summary>
public class RequestSettingsGeneratorTests
{
    private const string Source = """
        using ZeroAlloc.Mediator;
        using ZeroAlloc.Mediator.Cache;
        using ZeroAlloc.Mediator.Resilience;
        using System.Threading;
        using System.Threading.Tasks;
        namespace TestApp;

        [MediatorRetry(MaxAttempts = 4, BackoffMs = 10, Jitter = true)]
        [MediatorCircuitBreaker(MaxFailures = 2)]
        [MediatorTimeout(Ms = 500)]
        [CacheResponse(TtlMs = 1000, Sliding = true)]
        public readonly record struct Attributed(int Id) : IRequest<int>;

        public sealed record Plain(int Id) : IRequest<int>;

        public sealed class AttributedHandler : IRequestHandler<Attributed, int>
        {
            public ValueTask<int> Handle(Attributed request, CancellationToken ct) => ValueTask.FromResult(0);
        }

        public sealed class PlainHandler : IRequestHandler<Plain, int>
        {
            public ValueTask<int> Handle(Plain request, CancellationToken ct) => ValueTask.FromResult(0);
        }
        """;

    private static MetadataReference[] BridgeReferences() =>
    [
        MetadataReference.CreateFromFile(typeof(ResilienceBehavior).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(CacheBehavior).Assembly.Location),
    ];

    [Fact]
    public void AttributedRequest_IsRegisteredWithItsDeclaredValues()
    {
        var (output, _) = GeneratorTestHelper.RunGenerator(Source, BridgeReferences());

        Assert.Contains("internal static readonly bool Registered = Register();", output, StringComparison.Ordinal);
        Assert.Contains(
            "global::ZeroAlloc.Mediator.Resilience.ResilienceRequestSettings.Register<global::TestApp.Attributed>(" +
            "new global::ZeroAlloc.Mediator.Resilience.MediatorRetryAttribute() { MaxAttempts = 4, BackoffMs = 10, Jitter = true }, " +
            "new global::ZeroAlloc.Mediator.Resilience.MediatorCircuitBreakerAttribute() { MaxFailures = 2 }, " +
            "new global::ZeroAlloc.Mediator.Resilience.MediatorTimeoutAttribute() { Ms = 500 });",
            output, StringComparison.Ordinal);
        Assert.Contains(
            "global::ZeroAlloc.Mediator.Cache.CacheRequestSettings.Register<global::TestApp.Attributed>(" +
            "new global::ZeroAlloc.Mediator.Cache.CacheResponseAttribute() { TtlMs = 1000, Sliding = true });",
            output, StringComparison.Ordinal);
    }

    [Fact]
    public void RequestWithoutAttributes_IsRegisteredWithNulls()
    {
        // Registered all the same, so a behavior can tell "no attributes" from "compiled by an
        // older generator that registers nothing".
        var (output, _) = GeneratorTestHelper.RunGenerator(Source, BridgeReferences());

        Assert.Contains(
            "global::ZeroAlloc.Mediator.Resilience.ResilienceRequestSettings.Register<global::TestApp.Plain>(null, null, null);",
            output, StringComparison.Ordinal);
        Assert.Contains(
            "global::ZeroAlloc.Mediator.Cache.CacheRequestSettings.Register<global::TestApp.Plain>(null);",
            output, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutTheBridgePackages_NoRegistrationIsEmitted()
    {
        var (output, _) = GeneratorTestHelper.RunGenerator("""
            using ZeroAlloc.Mediator;
            using System.Threading;
            using System.Threading.Tasks;
            namespace TestApp;
            public sealed record Plain(int Id) : IRequest<int>;
            public sealed class PlainHandler : IRequestHandler<Plain, int>
            {
                public ValueTask<int> Handle(Plain request, CancellationToken ct) => ValueTask.FromResult(0);
            }
            """);

        Assert.DoesNotContain("RequestSettings", output, StringComparison.Ordinal);
    }

    [Fact]
    public void EverySendWithAPipeline_RunsTheRegistrationFirst()
    {
        // A static field read runs the type initializer first, so the registration is done
        // before any behavior runs, whatever other startup code runs before the first Send.
        var (output, _) = GeneratorTestHelper.RunGenerator(Source, BridgeReferences());

        const string guard = "_ = global::ZeroAlloc.Mediator.Mediator.RequestSettings.Registered;";
        var sends = output.Split("Send(").Length - 1;
        var guards = output.Split(guard).Length - 1;
        Assert.True(guards >= 4, $"expected a guard in the static and the IMediator Send of both requests, found {guards}");
        Assert.True(guards <= sends);
    }

    [Fact]
    public void RegistrationGuard_PrecedesTheListenerCheck()
    {
        // Send splits on whether the ActivitySource has listeners; the registration must have run
        // whichever way it goes, so the guard comes first.
        var (output, _) = GeneratorTestHelper.RunGenerator(Source, BridgeReferences());

        const string guard = "_ = global::ZeroAlloc.Mediator.Mediator.RequestSettings.Registered;";
        const string check = "if (_activitySource.HasListeners())";
        var entries = output.Split("return __SendWithActivity(request, ct);");
        Assert.Equal(5, entries.Length);
        foreach (var beforeCall in entries[..^1])
        {
            var checkAt = beforeCall.LastIndexOf(check, StringComparison.Ordinal);
            var guardAt = beforeCall.LastIndexOf(guard, StringComparison.Ordinal);
            var signatureAt = beforeCall.LastIndexOf(" __SendCore(", StringComparison.Ordinal);
            Assert.True(signatureAt < guardAt && guardAt < checkAt, "guard missing before the listener check");
        }
    }

    [Fact]
    public void EmittedRegistration_Compiles()
    {
        var references = GeneratorTestHelper.CompilableReferences();
        references.AddRange(BridgeReferences());
        var compilation = CSharpCompilation.Create(
            "TestAssembly",
            [CSharpSyntaxTree.ParseText(Source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new Generator.MediatorGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);

        Assert.Empty(outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }
}
