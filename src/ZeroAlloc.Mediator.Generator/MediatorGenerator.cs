#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ZeroAlloc.Pipeline.Generators;

namespace ZeroAlloc.Mediator.Generator
{
    [Generator]
    public sealed class MediatorGenerator : IIncrementalGenerator
    {
        private static readonly SymbolDisplayFormat FullyQualifiedFormat =
            SymbolDisplayFormat.FullyQualifiedFormat;

        private const string PipelineBehaviorStateActivationMetadataName =
            "ZeroAlloc.Mediator.PipelineBehaviorStateActivation";


        /// <summary>
        /// The type parameters of a behavior's <c>Handle</c> in the Send pipeline:
        /// TRequest, TResponse and the state, which is the request's service provider.
        /// </summary>
        internal const int SendHandleTypeParameterCount = 3;

        /// <summary>The state every Send pipeline threads through <c>next</c>.</summary>
        private const string SendStateTypeName = "global::System.IServiceProvider";

        private const string MediatorTracingAttributeMetadataName =
            "ZeroAlloc.Mediator.MediatorTracingAttribute";

        private const string ResilienceRequestSettingsMetadataName =
            "ZeroAlloc.Mediator.Resilience.ResilienceRequestSettings";
        private const string CacheRequestSettingsMetadataName =
            "ZeroAlloc.Mediator.Cache.CacheRequestSettings";
        private const string MediatorRetryAttributeMetadataName =
            "ZeroAlloc.Mediator.Resilience.MediatorRetryAttribute";
        private const string MediatorCircuitBreakerAttributeMetadataName =
            "ZeroAlloc.Mediator.Resilience.MediatorCircuitBreakerAttribute";
        private const string MediatorTimeoutAttributeMetadataName =
            "ZeroAlloc.Mediator.Resilience.MediatorTimeoutAttribute";
        private const string CacheResponseAttributeMetadataName =
            "ZeroAlloc.Mediator.Cache.CacheResponseAttribute";

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // Each transform returns one model per handler interface the class implements, so a
            // class handling two notifications, or two requests, is dispatched for both; SelectMany
            // flattens them. The handler models carry the location their diagnostics point at. The emitted source
            // is built from the same models with the location stripped, so moving a handler
            // reruns the diagnostics but leaves the emitted source cached.
            var requestHandlerInfos = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => node is ClassDeclarationSyntax cds && cds.BaseList != null,
                transform: static (ctx, ct) => GetRequestHandlerInfos(ctx, ct))
                .SelectMany(static (x, _) => x)
                .WithTrackingName(TrackingNames.RequestHandlers);
            var requestHandlers = requestHandlerInfos
                .Select(static (x, _) => x.WithoutLocation())
                .Collect();

            var notificationHandlerInfos = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => node is ClassDeclarationSyntax cds && cds.BaseList != null,
                transform: static (ctx, ct) => GetNotificationHandlerInfos(ctx, ct))
                .SelectMany(static (x, _) => x)
                .WithTrackingName(TrackingNames.NotificationHandlers);
            var notificationHandlers = notificationHandlerInfos
                .Select(static (x, _) => x.WithoutLocation())
                .Collect();

            var streamHandlerInfos = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => node is ClassDeclarationSyntax cds && cds.BaseList != null,
                transform: static (ctx, ct) => GetStreamHandlerInfos(ctx, ct))
                .SelectMany(static (x, _) => x)
                .WithTrackingName(TrackingNames.StreamHandlers);
            var streamHandlers = streamHandlerInfos
                .Select(static (x, _) => x.WithoutLocation())
                .Collect();

            // Use ForAttributeWithMetadataName so Roslyn can cache at the per-class level and
            // avoid re-running discovery on every compilation change (unlike CompilationProvider).
            // Two registrations are needed: one for direct use of the base attribute and one for
            // the ZeroAlloc.Mediator subclass attribute — ForAttributeWithMetadataName matches
            // exact FQNs only (no subclass walk). Each yields every attributed type, including one
            // without IPipelineBehavior: that one stays out of the pipeline and is reported as ZAM009.
            var sourceBehaviorsBase = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    "ZeroAlloc.Pipeline.PipelineBehaviorAttribute",
                    predicate: static (node, _) => node is ClassDeclarationSyntax,
                    transform: static (ctx, _) => SourceBehaviorInfo.From(ctx))
                .Where(static x => x != null)
                .Select(static (x, _) => x!)
                .WithTrackingName(TrackingNames.SourceBehaviors);

            var sourceBehaviorsMediator = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    "ZeroAlloc.Mediator.PipelineBehaviorAttribute",
                    predicate: static (node, _) => node is ClassDeclarationSyntax,
                    transform: static (ctx, _) => SourceBehaviorInfo.From(ctx))
                .Where(static x => x != null)
                .Select(static (x, _) => x!)
                .WithTrackingName(TrackingNames.SourceBehaviors);

            var pipelineBehaviorsBase = sourceBehaviorsBase
                .Where(static x => x.Info != null)
                .Select(static (x, _) => x.Info!);
            var pipelineBehaviorsMediator = sourceBehaviorsMediator
                .Where(static x => x.Info != null)
                .Select(static (x, _) => x.Info!);

            // Behaviors shipped in referenced assemblies, such as the bridge packages'. The two
            // providers above only see this compilation's syntax trees.
            var referencedBehaviors = context.CompilationProvider
                .Select(static (compilation, ct) => ReferencedBehaviorDiscovery.Discover(compilation, ct));

            // OrderBy is stable, so equal Orders keep source behaviors ahead of referenced ones.
            // ZAM006 still reports the tie.
            var pipelineBehaviors = pipelineBehaviorsBase.Collect()
                .Combine(pipelineBehaviorsMediator.Collect())
                .Combine(referencedBehaviors)
                .Select(static (pair, _) =>
                    pair.Left.Left.AddRange(pair.Left.Right)
                        .AddRange(pair.Right.Items)
                        .OrderBy(static b => b.Order)
                        .ToImmutableArray());

            // Which behaviors have a CheckStream, for the stream dispatch.
            var behaviorServices = sourceBehaviorsBase.Collect()
                .Combine(sourceBehaviorsMediator.Collect())
                .Combine(referencedBehaviors)
                .Select(static (pair, _) => new BehaviorServicesMap(
                    pair.Left.Left.AddRange(pair.Left.Right)
                        .Where(static x => x.Services != null)
                        .Select(static x => x.Services!)
                        .ToImmutableArray()
                        .AddRange(pair.Right.Services)));

            var requestTypes = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => node is TypeDeclarationSyntax tds && tds.BaseList != null,
                transform: static (ctx, ct) => GetRequestTypeInfo(ctx, ct))
                .Where(static x => x != null)
                .WithTrackingName(TrackingNames.RequestTypes)
                .Collect();

            // Notification types are discovered independently of their handlers so Publish can be
            // emitted for a notification whose only handler this compilation cannot see — one
            // emitted by another source generator (generators cannot observe each other's output)
            // or living in a referenced assembly. Without this, ZeroAlloc.Saga's trigger events
            // get no Publish overload at all and the documented usage does not compile
            // (ZeroAlloc.Saga#127).
            var notificationTypes = context.SyntaxProvider.CreateSyntaxProvider(
                predicate: static (node, _) => node is TypeDeclarationSyntax tds && tds.BaseList != null,
                transform: static (ctx, ct) => GetNotificationTypeInfo(ctx, ct))
                .Where(static x => x != null)
                .WithTrackingName(TrackingNames.NotificationTypes)
                .Collect();

            // ZAM010: [CacheResponse] request types whose cache key is their type name. The
            // attribute lives in ZeroAlloc.Mediator.Cache; without that package nothing matches.
            var cachedRequestKeys = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    CachedRequestKeyInfo.AttributeMetadataName,
                    predicate: static (node, _) => node is TypeDeclarationSyntax,
                    transform: static (ctx, ct) => CachedRequestKeyInfo.From(ctx, ct))
                .Where(static x => x != null)
                .Select(static (x, _) => x!)
                .WithTrackingName(TrackingNames.CachedRequestKeys);

            context.RegisterSourceOutput(cachedRequestKeys, static (spc, info) =>
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.CachedRequestWithoutValueKey,
                    LocationInfo.ToLocation(info.Location),
                    info.RequestTypeName)));

            // ZAM011: [CacheResponse] records with a printed member whose text is its type name.
            var cachedRecordMemberKeys = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    CachedRequestKeyInfo.AttributeMetadataName,
                    predicate: static (node, _) => node is RecordDeclarationSyntax,
                    transform: static (ctx, ct) => CachedRecordMemberKeyInfo.From(ctx, ct))
                .Where(static x => x != null)
                .Select(static (x, _) => x!)
                .WithTrackingName(TrackingNames.CachedRecordMemberKeys);

            context.RegisterSourceOutput(cachedRecordMemberKeys, static (spc, info) =>
            {
                foreach (var member in info.Members)
                {
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.CachedRecordMemberWithoutValueText,
                        LocationInfo.ToLocation(member.Location),
                        member.Path,
                        info.RequestTypeName,
                        member.TypeName));
                }
            });

            // Whether the referenced ZeroAlloc.Mediator runtime has PipelineBehaviorStateActivation.
            // The generator ships separately from the runtime, so an older runtime is possible;
            // the activation hook is emitted only when the type is there to call.
            var hasStateActivation = context.CompilationProvider
                .Select(static (compilation, _) =>
                    compilation.GetTypeByMetadataName(PipelineBehaviorStateActivationMetadataName) != null);

            // Whether a failed dispatch span takes the exception message as its status
            // description: off by default, [assembly: MediatorTracing(ExceptionDescription = true)]
            // turns it on.
            // Read once per compilation into a bool, so an unrelated edit leaves the source cached.
            var spanExceptionDescription = context.CompilationProvider
                .Select(static (compilation, _) => ReadSpanExceptionDescription(compilation));

            // Which request-settings registries the referenced packages offer. The behaviors in
            // ZeroAlloc.Mediator.Resilience and ZeroAlloc.Mediator.Cache read each request's
            // attributes from these registries, which the emitted Mediator.RequestSettings fills, so
            // they read no attributes at run time.
            var settingsRegistries = context.CompilationProvider
                .Select(static (compilation, _) => new SettingsRegistries(
                    compilation.GetTypeByMetadataName(ResilienceRequestSettingsMetadataName) != null,
                    compilation.GetTypeByMetadataName(CacheRequestSettingsMetadataName) != null));

            var combined = requestHandlers
                .Combine(notificationHandlers)
                .Combine(streamHandlers)
                .Combine(pipelineBehaviors.Combine(behaviorServices))
                .Combine(notificationTypes)
                .Combine(hasStateActivation.Combine(spanExceptionDescription))
                .Combine(settingsRegistries)
                .WithTrackingName(TrackingNames.EmitInputs);

            // Diagnostics have their own output, fed by the located models, so a moved handler
            // or request reports at its new place without regenerating the source.
            var diagnosticInputs = requestHandlerInfos.Collect()
                .Combine(notificationHandlerInfos.Collect())
                .Combine(streamHandlerInfos.Collect())
                .Combine(pipelineBehaviors)
                .Combine(sourceBehaviorsBase.Collect().Combine(sourceBehaviorsMediator.Collect()))
                .Combine(requestTypes)
                .WithTrackingName(TrackingNames.DiagnosticInputs);

            context.RegisterSourceOutput(diagnosticInputs, static (spc, data) =>
                ReportDiagnostics(
                    spc,
                    requestHandlers: data.Left.Left.Left.Left.Left,
                    notificationHandlers: data.Left.Left.Left.Left.Right,
                    streamHandlers: data.Left.Left.Left.Right,
                    pipelineBehaviors: data.Left.Left.Right,
                    sourceBehaviors: data.Left.Right.Left.AddRange(data.Left.Right.Right),
                    requestTypes: data.Right));

            context.RegisterSourceOutput(combined, static (spc, all) =>
            {
                var data = all.Left;
                var registries = all.Right;
                var requestInfos = data.Left.Left.Left.Left.Left;
                var notificationInfos = data.Left.Left.Left.Left.Right;
                var streamInfos = data.Left.Left.Left.Right;
                var pipelineInfos = data.Left.Left.Right.Left;
                var servicesMap = data.Left.Left.Right.Right;
                var notificationTypeNames = data.Left.Right;
                var activateBehaviorState = data.Right.Left;
                var exceptionDescription = data.Right.Right;

                var source = GenerateMediatorClass(requestInfos, notificationInfos, streamInfos, pipelineInfos, servicesMap, notificationTypeNames, activateBehaviorState, exceptionDescription, registries);
                spc.AddSource("ZeroAlloc.Mediator.g.cs", source);

                var handlerRegistrations = CollectHandlerRegistrations(requestInfos, notificationInfos, streamInfos);
                var diSource = GenerateServiceCollectionExtensions(activateBehaviorState, handlerRegistrations);
                spc.AddSource("ZeroAlloc.Mediator.ServiceCollection.g.cs", diSource);
            });
        }

        // ExceptionDescription from [assembly: MediatorTracing], or false, its default, when the
        // attribute or the property is absent. An older runtime without the attribute type
        // cannot carry it, so it gets the default too. False is the default because a message
        // can carry request or response content that every listener on the source receives.
        private static bool ReadSpanExceptionDescription(Compilation compilation)
        {
            foreach (var attribute in compilation.Assembly.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() != MediatorTracingAttributeMetadataName)
                    continue;

                foreach (var argument in attribute.NamedArguments)
                {
                    if (argument.Key == "ExceptionDescription" && argument.Value.Value is bool value)
                        return value;
                }
            }

            return false;
        }

        private static bool HasAccessibleParameterlessConstructor(INamedTypeSymbol type)
        {
            foreach (var ctor in type.InstanceConstructors)
            {
                if (ctor.Parameters.Length == 0 &&
                    (ctor.DeclaredAccessibility == Accessibility.Public
                     || ctor.DeclaredAccessibility == Accessibility.Internal))
                    return true;
            }
            // If no instance constructors are explicitly declared, C# emits a public parameterless one
            // for non-static classes by default — but Roslyn always reports it in InstanceConstructors,
            // so the loop above already covers that case. The fallback branch handles the (rare)
            // case where a symbol has an empty InstanceConstructors list (synthetic types).
            return type.InstanceConstructors.IsDefaultOrEmpty;
        }

        /// <summary>
        /// Whether <paramref name="type"/> holds no instance state, so the static Mediator can
        /// share one instance of it across calls and threads. Walks the whole base-type chain:
        /// any instance field, including an auto-property or field-like event backing field,
        /// makes it stateful. Static fields and constants do not. A captured primary-constructor
        /// parameter becomes a hidden field, so a type with primary-constructor parameters counts
        /// as stateful. A base type from a referenced assembly does too: Roslyn does not import
        /// its private fields, so its state cannot be ruled out.
        /// </summary>
        private static bool IsStateless(INamedTypeSymbol type)
        {
            for (var current = type; current is not null; current = current.BaseType)
            {
                if (current.SpecialType == SpecialType.System_Object) return true;
                if (!current.Locations.Any(l => l.IsInSource)) return false;

                foreach (var member in current.GetMembers())
                {
                    if (member is IFieldSymbol field && !field.IsStatic && !field.IsConst)
                        return false;
                    if (member is IEventSymbol evt && !evt.IsStatic && !evt.IsAbstract
                        && evt.AddMethod is not null && evt.AddMethod.IsImplicitlyDeclared)
                        return false;
                }

                foreach (var reference in current.DeclaringSyntaxReferences)
                {
                    if (reference.GetSyntax() is TypeDeclarationSyntax declaration
                        && declaration.ParameterList is not null
                        && declaration.ParameterList.Parameters.Count > 0)
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The ServiceLifetime value <paramref name="handler"/> asks for, or null to use the
        /// <c>AddMediator</c> default. <c>[HandlerLifetime]</c> wins, then a ZeroAlloc.Inject
        /// lifetime attribute. Read from the attributes themselves, so registration needs no
        /// reflection.
        /// </summary>
        /// <remarks>
        /// The Inject attributes are matched by name, so Mediator takes no dependency on that
        /// package. Honouring them matters because Inject's generated registration uses TryAdd:
        /// called after <c>AddMediator()</c>, it cannot change the lifetime registered here.
        /// </remarks>
        private static int? GetHandlerLifetime(INamedTypeSymbol handler)
        {
            int? injectLifetime = null;
            foreach (var attribute in handler.GetAttributes())
            {
                switch (attribute.AttributeClass?.ToDisplayString())
                {
                    case "ZeroAlloc.Mediator.HandlerLifetimeAttribute":
                        if (attribute.ConstructorArguments.Length == 1
                            && attribute.ConstructorArguments[0].Value is int lifetime)
                        {
                            return lifetime;
                        }
                        break;
                    // The values of Microsoft.Extensions.DependencyInjection.ServiceLifetime.
                    case "ZeroAlloc.Inject.SingletonAttribute":
                        injectLifetime ??= 0;
                        break;
                    case "ZeroAlloc.Inject.ScopedAttribute":
                        injectLifetime ??= 1;
                        break;
                    case "ZeroAlloc.Inject.TransientAttribute":
                        injectLifetime ??= 2;
                        break;
                }
            }

            return injectLifetime;
        }

        /// <summary>
        /// Whether <paramref name="type"/> has a public instance constructor, which Microsoft DI
        /// needs to build it. The implicit default constructor counts.
        /// </summary>
        private static bool HasPublicConstructor(INamedTypeSymbol type)
        {
            foreach (var ctor in type.InstanceConstructors)
            {
                if (ctor.DeclaredAccessibility == Accessibility.Public) return true;
            }

            return false;
        }

        /// <summary>
        /// Whether <paramref name="symbol"/> or a type it is nested in declares type parameters.
        /// <c>Outer&lt;T&gt;.Handler</c> is not generic itself, but naming it still needs a
        /// <c>T</c> the generated code does not have.
        /// </summary>
        private static bool IsOpenGeneric(INamedTypeSymbol symbol)
        {
            for (var current = symbol; current != null; current = current.ContainingType)
            {
                if (current.TypeParameters.Length > 0) return true;
            }

            return false;
        }

        private static bool IsAccessible(INamedTypeSymbol symbol)
        {
            var current = symbol;
            while (current != null)
            {
                if (current.DeclaredAccessibility == Accessibility.Private
                    || current.DeclaredAccessibility == Accessibility.Protected
                    || current.DeclaredAccessibility == Accessibility.ProtectedAndInternal)
                {
                    return false;
                }
                current = current.ContainingType;
            }
            return true;
        }

        /// <summary>
        /// The class a handler transform describes, or null when it describes nothing: the node is
        /// not a class the generated code can name, or it is a later declaration of a partial class
        /// whose first declaration with a base list already describes it. Without that check, each
        /// such declaration would describe every interface of the class again.
        /// </summary>
        private static INamedTypeSymbol? GetHandlerClass(
            GeneratorSyntaxContext context, System.Threading.CancellationToken ct)
        {
            var classDecl = (ClassDeclarationSyntax)context.Node;
            var symbol = context.SemanticModel.GetDeclaredSymbol(classDecl, ct);
            if (symbol == null) return null;
            if (!IsAccessible(symbol)) return null;
            // Open generic handlers cannot be registered as factory fields because the type
            // parameter is unbound at code-emit time; the runtime scanner filters them out too.
            if (IsOpenGeneric(symbol)) return null;

            foreach (var reference in symbol.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax(ct) is ClassDeclarationSyntax { BaseList: not null } first)
                    return first == classDecl ? symbol : null;
            }

            return null;
        }

        /// <summary>
        /// One model per <c>IRequestHandler&lt;TRequest, TResponse&gt;</c> the class implements,
        /// so a class that handles several requests is dispatched for each. An interface whose
        /// request or response type the generated public Mediator cannot name is skipped.
        /// </summary>
        private static ImmutableArray<RequestHandlerInfo> GetRequestHandlerInfos(
            GeneratorSyntaxContext context, System.Threading.CancellationToken ct)
        {
            var symbol = GetHandlerClass(context, ct);
            if (symbol == null) return ImmutableArray<RequestHandlerInfo>.Empty;

            ImmutableArray<RequestHandlerInfo>.Builder? infos = null;
            foreach (var iface in symbol.AllInterfaces)
            {
                if (iface.OriginalDefinition.ToDisplayString() == "ZeroAlloc.Mediator.IRequestHandler<TRequest, TResponse>"
                    && iface.TypeArguments.Length == 2)
                {
                    // Skip if the request type is less accessible than the generated Mediator class (public).
                    if (iface.TypeArguments[0] is INamedTypeSymbol reqNamed && !IsAccessible(reqNamed)) continue;
                    if (iface.TypeArguments[1] is INamedTypeSymbol respNamed && !IsAccessible(respNamed)) continue;
                    var requestType = iface.TypeArguments[0].ToDisplayString(FullyQualifiedFormat);
                    var responseType = iface.TypeArguments[1].ToDisplayString(FullyQualifiedFormat);
                    var handlerType = symbol.ToDisplayString(FullyQualifiedFormat);
                    var isValueType = iface.TypeArguments[0].IsValueType;
                    var hasParameterlessCtor = HasAccessibleParameterlessConstructor(symbol);
                    var location = LocationInfo.From(((ClassDeclarationSyntax)context.Node).Identifier.GetLocation());
                    (infos ??= ImmutableArray.CreateBuilder<RequestHandlerInfo>()).Add(
                        new RequestHandlerInfo(requestType, responseType, handlerType, isValueType, hasParameterlessCtor, location, GetHandlerLifetime(symbol), symbol.IsAbstract, HasPublicConstructor(symbol), IsStateless(symbol), RenderResilienceSettings(iface.TypeArguments[0]), RenderAttribute(iface.TypeArguments[0], CacheResponseAttributeMetadataName)));
                }
            }

            return infos?.ToImmutable() ?? ImmutableArray<RequestHandlerInfo>.Empty;
        }

        /// <summary>
        /// One model per <c>INotificationHandler&lt;TNotification&gt;</c> the class implements,
        /// so a class that handles several notifications is dispatched for each.
        /// </summary>
        private static ImmutableArray<NotificationHandlerInfo> GetNotificationHandlerInfos(
            GeneratorSyntaxContext context, System.Threading.CancellationToken ct)
        {
            var symbol = GetHandlerClass(context, ct);
            if (symbol == null) return ImmutableArray<NotificationHandlerInfo>.Empty;
            var classDecl = (ClassDeclarationSyntax)context.Node;

            ImmutableArray<NotificationHandlerInfo>.Builder? infos = null;
            foreach (var iface in symbol.AllInterfaces)
            {
                if (iface.OriginalDefinition.ToDisplayString() == "ZeroAlloc.Mediator.INotificationHandler<TNotification>"
                    && iface.TypeArguments.Length == 1)
                {
                    var notificationSymbol = iface.TypeArguments[0];
                    var notificationType = notificationSymbol.ToDisplayString(FullyQualifiedFormat);
                    var handlerType = symbol.ToDisplayString(FullyQualifiedFormat);

                    // Check if notification type has [ParallelNotification]
                    var isParallel = notificationSymbol.GetAttributes().Any(a =>
                        a.AttributeClass?.ToDisplayString() == "ZeroAlloc.Mediator.ParallelNotificationAttribute");

                    // Detect base handler: TNotification is an interface or abstract class
                    var isBaseHandler = notificationSymbol.TypeKind == TypeKind.Interface
                        || notificationSymbol.IsAbstract;

                    // Collect all INotification-derived interfaces the notification type implements
                    var baseTypeNames = new List<string>();
                    if (!isBaseHandler)
                    {
                        foreach (var baseIface in notificationSymbol.AllInterfaces)
                        {
                            if (IsNotificationInterface(baseIface))
                            {
                                baseTypeNames.Add(baseIface.ToDisplayString(FullyQualifiedFormat));
                            }
                        }
                    }

                    var hasParameterlessCtor = HasAccessibleParameterlessConstructor(symbol);
                    var location = LocationInfo.From(classDecl.Identifier.GetLocation());
                    (infos ??= ImmutableArray.CreateBuilder<NotificationHandlerInfo>()).Add(new NotificationHandlerInfo(
                        notificationType,
                        handlerType,
                        isParallel,
                        isBaseHandler,
                        string.Join(";", baseTypeNames),
                        hasParameterlessCtor,
                        location,
                        GetHandlerLifetime(symbol),
                        symbol.IsAbstract,
                        HasPublicConstructor(symbol),
                        IsStateless(symbol)));
                }
            }

            return infos?.ToImmutable() ?? ImmutableArray<NotificationHandlerInfo>.Empty;
        }

        /// <summary>
        /// Describes a concrete notification type declared in this compilation, or null if the
        /// node is not one. Unlike <see cref="GetNotificationHandlerInfos"/> this looks at the
        /// notification itself rather than its handlers, so a notification remains publishable
        /// when every handler for it is invisible to this compilation.
        /// </summary>
        private static NotificationTypeInfo? GetNotificationTypeInfo(
            GeneratorSyntaxContext context, System.Threading.CancellationToken ct)
        {
            var typeDecl = (TypeDeclarationSyntax)context.Node;
            if (context.SemanticModel.GetDeclaredSymbol(typeDecl, ct) is not INamedTypeSymbol symbol)
                return null;

            // Source-declared only, mirroring GetRequestTypeInfo.
            foreach (var location in symbol.Locations)
            {
                if (!location.IsInSource) return null;
            }

            // Interfaces and abstract types reach handlers through base-handler matching rather
            // than a Publish overload of their own; open generics, including types nested in one,
            // cannot be dispatched.
            if (symbol.TypeKind == TypeKind.Interface || symbol.IsAbstract) return null;
            if (IsOpenGeneric(symbol)) return null;
            if (!IsAccessible(symbol)) return null;

            foreach (var iface in symbol.AllInterfaces)
            {
                if (iface.ToDisplayString() == "ZeroAlloc.Mediator.INotification")
                {
                    var isParallel = symbol.GetAttributes().Any(a =>
                        a.AttributeClass?.ToDisplayString() == "ZeroAlloc.Mediator.ParallelNotificationAttribute");
                    return new NotificationTypeInfo(
                        symbol.ToDisplayString(FullyQualifiedFormat),
                        isParallel);
                }
            }

            return null;
        }

        private static bool IsNotificationInterface(INamedTypeSymbol symbol)
        {
            if (symbol.TypeKind != TypeKind.Interface) return false;

            // Check if this interface is or derives from INotification
            if (symbol.ToDisplayString() == "ZeroAlloc.Mediator.INotification") return true;

            foreach (var iface in symbol.AllInterfaces)
            {
                if (iface.ToDisplayString() == "ZeroAlloc.Mediator.INotification") return true;
            }

            return false;
        }

        /// <summary>
        /// One model per <c>IStreamRequestHandler&lt;TRequest, TResponse&gt;</c> the class
        /// implements, so a class that handles several stream requests is dispatched for each.
        /// </summary>
        private static ImmutableArray<StreamHandlerInfo> GetStreamHandlerInfos(
            GeneratorSyntaxContext context, System.Threading.CancellationToken ct)
        {
            var symbol = GetHandlerClass(context, ct);
            if (symbol == null) return ImmutableArray<StreamHandlerInfo>.Empty;
            var classDecl = (ClassDeclarationSyntax)context.Node;

            ImmutableArray<StreamHandlerInfo>.Builder? infos = null;
            foreach (var iface in symbol.AllInterfaces)
            {
                if (iface.OriginalDefinition.ToDisplayString() == "ZeroAlloc.Mediator.IStreamRequestHandler<TRequest, TResponse>"
                    && iface.TypeArguments.Length == 2)
                {
                    var requestType = iface.TypeArguments[0].ToDisplayString(FullyQualifiedFormat);
                    var responseType = iface.TypeArguments[1].ToDisplayString(FullyQualifiedFormat);
                    var handlerType = symbol.ToDisplayString(FullyQualifiedFormat);
                    var hasParameterlessCtor = HasAccessibleParameterlessConstructor(symbol);
                    var location = LocationInfo.From(classDecl.Identifier.GetLocation());
                    (infos ??= ImmutableArray.CreateBuilder<StreamHandlerInfo>()).Add(
                        new StreamHandlerInfo(requestType, responseType, handlerType, hasParameterlessCtor, location, GetHandlerLifetime(symbol), symbol.IsAbstract, HasPublicConstructor(symbol), IsStateless(symbol)));
                }
            }

            return infos?.ToImmutable() ?? ImmutableArray<StreamHandlerInfo>.Empty;
        }

        private static RequestTypeInfo? GetRequestTypeInfo(
            GeneratorSyntaxContext context, System.Threading.CancellationToken ct)
        {
            var typeDecl = (TypeDeclarationSyntax)context.Node;
            var symbol = context.SemanticModel.GetDeclaredSymbol(typeDecl, ct) as INamedTypeSymbol;
            if (symbol == null) return null;

            // Only report for types defined in the current compilation's syntax trees
            foreach (var location in symbol.Locations)
            {
                if (!location.IsInSource) return null;
            }

            foreach (var iface in symbol.AllInterfaces)
            {
                if (iface.OriginalDefinition.ToDisplayString() == "ZeroAlloc.Mediator.IRequest<TResponse>"
                    && iface.TypeArguments.Length == 1)
                {
                    var requestType = symbol.ToDisplayString(FullyQualifiedFormat);
                    var responseType = iface.TypeArguments[0].ToDisplayString(FullyQualifiedFormat);
                    return new RequestTypeInfo(requestType, responseType, LocationInfo.From(typeDecl.Identifier.GetLocation()));
                }
            }

            return null;
        }

        private static void ReportDiagnostics(
            Microsoft.CodeAnalysis.SourceProductionContext spc,
            ImmutableArray<RequestHandlerInfo> requestHandlers,
            ImmutableArray<NotificationHandlerInfo> notificationHandlers,
            ImmutableArray<StreamHandlerInfo> streamHandlers,
            ImmutableArray<PipelineBehaviorInfo> pipelineBehaviors,
            ImmutableArray<SourceBehaviorInfo> sourceBehaviors,
            ImmutableArray<RequestTypeInfo?> requestTypes)
        {
            var validHandlers = requestHandlers.ToList();
            var validNotificationHandlers = notificationHandlers.ToList();
            var validStreamHandlers = streamHandlers.ToList();

            // A partial request type is described once per declaration that has a base list. Its
            // first declaration stands for it, so each rule reports it once.
            var requestTypeByName = new Dictionary<string, RequestTypeInfo>(StringComparer.Ordinal);
            foreach (var requestType in requestTypes)
            {
                if (requestType == null) continue;
                if (!requestTypeByName.TryGetValue(requestType.RequestTypeName, out var known)
                    || LocationInfo.Compare(requestType.Location, known.Location) < 0)
                {
                    requestTypeByName[requestType.RequestTypeName] = requestType;
                }
            }

            // ZAM001: No registered handler for a request type. At the request type.
            var handledRequestTypes = new HashSet<string>(validHandlers.Select(h => h.RequestTypeName));
            foreach (var requestType in requestTypes)
            {
                if (requestType == null || !ReferenceEquals(requestTypeByName[requestType.RequestTypeName], requestType))
                    continue;
                if (!handledRequestTypes.Contains(requestType.RequestTypeName))
                {
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.NoHandler,
                        LocationInfo.ToLocation(requestType.Location),
                        requestType.RequestTypeName));
                }
            }

            // ZAM002: Duplicate handlers for the same request type. At the later handler, with
            // the others as additional locations.
            var grouped = validHandlers.GroupBy(h => h.RequestTypeName).ToList();
            foreach (var group in grouped)
            {
                var handlers = group.OrderBy(h => h.HandlerLocation, LocationInfo.Order).ToList();
                if (handlers.Count > 1)
                {
                    var handlerNames = string.Join(", ", group.Select(h => h.HandlerTypeName));
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.DuplicateHandler,
                        LocationInfo.ToLocation(handlers[handlers.Count - 1].HandlerLocation),
                        ToLocations(handlers.Take(handlers.Count - 1).Select(h => h.HandlerLocation)),
                        group.Key,
                        handlerNames));
                }
            }

            // ZAM003: Request type is a class (not a value type). At the request type when it is
            // declared in this compilation, otherwise at the handler, the code here that uses it.
            var seenRequestTypes = new HashSet<string>();
            foreach (var handler in validHandlers)
            {
                if (!handler.IsRequestValueType && seenRequestTypes.Add(handler.RequestTypeName))
                {
                    var location = requestTypeByName.TryGetValue(handler.RequestTypeName, out var requestType)
                        ? requestType.Location
                        : handler.HandlerLocation;
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.ClassRequest,
                        LocationInfo.ToLocation(location),
                        handler.RequestTypeName));
                }
            }

            // Behaviors declared in this compilation have a place to report at. A referenced one
            // has none here, and only takes part in the order check.
            var sourceBehaviorByName = new Dictionary<string, SourceBehaviorInfo>(StringComparer.Ordinal);
            foreach (var behavior in sourceBehaviors)
            {
                if (!sourceBehaviorByName.ContainsKey(behavior.Candidate.BehaviorTypeName))
                    sourceBehaviorByName.Add(behavior.Candidate.BehaviorTypeName, behavior);
            }

            // ZAM005: Missing behavior Handle method (3 type params expected for Send pipeline:
            // TRequest, TResponse and the state).
            // At the behavior class.
            var validBehaviors = pipelineBehaviors.ToList();
            foreach (var behavior in PipelineDiagnosticRules.FindMissingHandleMethod(validBehaviors, SendHandleTypeParameterCount))
            {
                sourceBehaviorByName.TryGetValue(behavior.BehaviorTypeName, out var declared);
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.MissingBehaviorHandleMethod,
                    LocationInfo.ToLocation(declared?.TypeLocation),
                    behavior.BehaviorTypeName));
            }

            // ZAM006: Duplicate behavior order. At the later attribute that sets the order, with
            // the others declared here as additional locations. A tie between referenced behaviors
            // only is not in this compilation's code, and has no location.
            foreach (var group in PipelineDiagnosticRules.FindDuplicateOrders(validBehaviors))
            {
                var behaviorNames = string.Join(", ", group.Select(b => b.BehaviorTypeName));
                var attributes = group
                    .Select(b => sourceBehaviorByName.TryGetValue(b.BehaviorTypeName, out var declared) ? declared.AttributeLocation : null)
                    .Where(l => l != null)
                    .OrderBy(l => l, LocationInfo.Order)
                    .ToList();
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.DuplicateBehaviorOrder,
                    attributes.Count > 0 ? attributes[attributes.Count - 1]!.ToLocation() : Location.None,
                    ToLocations(attributes.Take(Math.Max(0, attributes.Count - 1))),
                    behaviorNames,
                    group.Key));
            }

            // ZAM009: A type with a behavior attribute that does not implement IPipelineBehavior,
            // so it never joins the pipeline. At the class. A type with both the base and the
            // Mediator attribute comes from both providers; report it once.
            var seenMissingInterface = new HashSet<string>(StringComparer.Ordinal);
            var candidates = sourceBehaviors.Select(b => b.Candidate);
            foreach (var candidate in PipelineDiagnosticRules.FindMissingPipelineBehaviorInterface(candidates))
            {
                if (!seenMissingInterface.Add(candidate.BehaviorTypeName)) continue;

                sourceBehaviorByName.TryGetValue(candidate.BehaviorTypeName, out var declared);
                spc.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticDescriptors.BehaviorMissingPipelineBehaviorInterface,
                    LocationInfo.ToLocation(declared?.TypeLocation),
                    candidate.BehaviorTypeName,
                    candidate.IsStatic
                        ? "a static class cannot implement an interface, so make the class non-static and implement IPipelineBehavior"
                        : "implement IPipelineBehavior"));
            }

            // ZAM008: Handler has no accessible parameterless constructor. At the handler class.
            // A class implementing multiple handler interfaces (e.g. IRequestHandler<X,Y> AND
            // INotificationHandler<Z>) appears in more than one list — deduplicate so the
            // diagnostic fires once per handler type.
            var seenMissingCtor = new HashSet<string>(StringComparer.Ordinal);
            void ReportIfMissingCtor(string handlerTypeName, LocationInfo? location)
            {
                if (seenMissingCtor.Add(handlerTypeName))
                    spc.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.HandlerMissingParameterlessConstructor,
                        LocationInfo.ToLocation(location),
                        handlerTypeName));
            }

            foreach (var h in validHandlers.Where(x => !x.HasParameterlessConstructor))
                ReportIfMissingCtor(h.HandlerTypeName, h.HandlerLocation);
            foreach (var h in validNotificationHandlers.Where(x => !x.HasParameterlessConstructor))
                ReportIfMissingCtor(h.HandlerTypeName, h.HandlerLocation);
            foreach (var h in validStreamHandlers.Where(x => !x.HasParameterlessConstructor))
                ReportIfMissingCtor(h.HandlerTypeName, h.HandlerLocation);
        }

        private static IEnumerable<Location> ToLocations(IEnumerable<LocationInfo?> locations) =>
            locations.Where(l => l != null).Select(l => l!.ToLocation());

        /// <summary>
        /// Every concrete handler type across the three kinds once, in ordinal order, with its
        /// lifetime from <see cref="GetHandlerLifetime"/> or null. Abstract handlers, and handlers without a public
        /// constructor, cannot be built by a container, so they are left out.
        /// </summary>
        private static List<KeyValuePair<string, int?>> CollectHandlerRegistrations(
            ImmutableArray<RequestHandlerInfo> requestHandlers,
            ImmutableArray<NotificationHandlerInfo> notificationHandlers,
            ImmutableArray<StreamHandlerInfo> streamHandlers)
        {
            var byType = new SortedDictionary<string, int?>(StringComparer.Ordinal);
            foreach (var h in requestHandlers)
                if (IsRegistrable(h.IsAbstract, h.HasPublicConstructor) && !byType.ContainsKey(h.HandlerTypeName)) byType[h.HandlerTypeName] = h.Lifetime;
            foreach (var h in notificationHandlers)
                if (IsRegistrable(h.IsAbstract, h.HasPublicConstructor) && !byType.ContainsKey(h.HandlerTypeName)) byType[h.HandlerTypeName] = h.Lifetime;
            foreach (var h in streamHandlers)
                if (IsRegistrable(h.IsAbstract, h.HasPublicConstructor) && !byType.ContainsKey(h.HandlerTypeName)) byType[h.HandlerTypeName] = h.Lifetime;
            return byType.ToList();
        }

        private static bool IsRegistrable(bool isAbstract, bool hasPublicConstructor) =>
            !isAbstract && hasPublicConstructor;

        private static string LifetimeExpression(int? lifetime) => lifetime switch
        {
            0 => "global::Microsoft.Extensions.DependencyInjection.ServiceLifetime.Singleton",
            1 => "global::Microsoft.Extensions.DependencyInjection.ServiceLifetime.Scoped",
            2 => "global::Microsoft.Extensions.DependencyInjection.ServiceLifetime.Transient",
            null => "defaultHandlerLifetime",
            // An out-of-range value stays visible, so the container rejects it at runtime.
            _ => "(global::Microsoft.Extensions.DependencyInjection.ServiceLifetime)" + lifetime.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        private static string GenerateServiceCollectionExtensions(bool activateBehaviorState, List<KeyValuePair<string, int?>> handlers)
        {
            var registrations = new StringBuilder();
            foreach (var handler in handlers)
            {
                registrations
                    .Append("            services.TryAdd(new global::Microsoft.Extensions.DependencyInjection.ServiceDescriptor(typeof(")
                    .Append(handler.Key).Append("), typeof(").Append(handler.Key).Append("), ")
                    .Append(LifetimeExpression(handler.Value)).Append("));\r\n");
            }

            // Pipeline behaviors are static, so bridge packages keep their dependencies in static
            // state. The activation fills that state from this container: registering it here
            // lets the generated MediatorService resolve it without the app doing anything.
            var activationRegistration = activateBehaviorState
                ? "            services.TryAddSingleton<global::ZeroAlloc.Mediator.PipelineBehaviorStateActivation>();\r\n"
                : string.Empty;

            return
                "// <auto-generated />\r\n" +
                "#nullable enable\r\n" +
                // EPC12: the emitted catch sets the activity status from ex.Message and then
                // rethrows, so the exception is preserved. The rule targets handlers that
                // swallow it. Disabled in the emitted file so consumers building with
                // warnings-as-errors do not inherit a false positive.
                "#pragma warning disable EPC12\r\n" +
                "using Microsoft.Extensions.DependencyInjection;\r\n" +
                "using Microsoft.Extensions.DependencyInjection.Extensions;\r\n" +
                "using ZeroAlloc.Mediator;\r\n" +
                "\r\n" +
                "namespace Microsoft.Extensions.DependencyInjection\r\n" +
                "{\r\n" +
                "    // Internal so two assemblies that both run the ZeroAlloc.Mediator source generator\r\n" +
                "    // can both be referenced from a third project without CS0121 ambiguity at the\r\n" +
                "    // services.AddMediator() call site. Each consuming assembly gets its own internal\r\n" +
                "    // copy and resolves to its own MediatorService specialisation.\r\n" +
                "    internal static partial class MediatorServiceCollectionExtensions\r\n" +
                "    {\r\n" +
                "        /// <summary>\r\n" +
                "        /// Registers <see cref=\"global::ZeroAlloc.Mediator.IMediator\"/> and every request, notification\r\n" +
                "        /// and stream handler in this assembly, each as its concrete type with a transient lifetime\r\n" +
                "        /// unless it carries <c>[HandlerLifetime]</c> or a ZeroAlloc.Inject lifetime attribute. Returns an\r\n" +
                "        /// <see cref=\"global::ZeroAlloc.Mediator.IMediatorBuilder\"/> for chaining bridge-package\r\n" +
                "        /// registrations (<c>WithCache()</c>, <c>WithValidation()</c>, <c>WithResilience()</c>, etc.).\r\n" +
                "        /// </summary>\r\n" +
                "        /// <remarks>\r\n" +
                "        /// Registration is generated at compile time, so it is trim- and AOT-safe. Handlers are\r\n" +
                "        /// added with TryAdd, so a handler you registered yourself before this call keeps your\r\n" +
                "        /// registration. A TryAdd after this call is a no-op.\r\n" +
                "        /// The static <c>ZeroAlloc.Mediator.Mediator</c> dispatcher API is unaffected.\r\n" +
                "        /// </remarks>\r\n" +
                "        internal static global::ZeroAlloc.Mediator.IMediatorBuilder AddMediator(\r\n" +
                "            this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services)\r\n" +
                "            => AddMediator(services, global::Microsoft.Extensions.DependencyInjection.ServiceLifetime.Transient);\r\n" +
                "\r\n" +
                "        /// <summary>\r\n" +
                "        /// Same as <c>AddMediator()</c>, with <paramref name=\"defaultHandlerLifetime\"/> for handlers\r\n" +
                "        /// that carry neither <c>[HandlerLifetime]</c> nor a ZeroAlloc.Inject lifetime attribute.\r\n" +
                "        /// </summary>\r\n" +
                "        internal static global::ZeroAlloc.Mediator.IMediatorBuilder AddMediator(\r\n" +
                "            this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services,\r\n" +
                "            global::Microsoft.Extensions.DependencyInjection.ServiceLifetime defaultHandlerLifetime)\r\n" +
                "        {\r\n" +
                "            services.TryAddTransient<global::ZeroAlloc.Mediator.IMediator, global::ZeroAlloc.Mediator.MediatorService>();\r\n" +
                activationRegistration +
                registrations +
                "            return new global::ZeroAlloc.Mediator.MediatorBuilder(services);\r\n" +
                "        }\r\n" +
                "    }\r\n" +
                "}\r\n";
        }

        /// <summary>
        /// The arguments of a request type's <c>ResilienceRequestSettings.Register</c> call, one
        /// per resilience attribute.
        /// </summary>
        private static string RenderResilienceSettings(ITypeSymbol requestType) =>
            RenderAttribute(requestType, MediatorRetryAttributeMetadataName) + ", " +
            RenderAttribute(requestType, MediatorCircuitBreakerAttributeMetadataName) + ", " +
            RenderAttribute(requestType, MediatorTimeoutAttributeMetadataName);

        /// <summary>
        /// An expression that builds the attribute <paramref name="attributeMetadataName"/> as the
        /// request type declares it, constructor arguments and named properties included, or
        /// <c>null</c> when the type does not carry it. The attributes are declared with
        /// <c>Inherited = false</c>, so only the type's own attributes count.
        /// </summary>
        private static string RenderAttribute(ITypeSymbol requestType, string attributeMetadataName)
        {
            foreach (var attribute in requestType.GetAttributes())
            {
                var attributeClass = attribute.AttributeClass;
                if (attributeClass is null || attributeClass.ToDisplayString() != attributeMetadataName)
                    continue;

                var sb = new StringBuilder();
                sb.Append("new ").Append(attributeClass.ToDisplayString(FullyQualifiedFormat)).Append('(');
                for (var i = 0; i < attribute.ConstructorArguments.Length; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(attribute.ConstructorArguments[i].ToCSharpString());
                }
                sb.Append(')');
                if (attribute.NamedArguments.Length > 0)
                {
                    sb.Append(" { ");
                    for (var i = 0; i < attribute.NamedArguments.Length; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        var named = attribute.NamedArguments[i];
                        sb.Append(named.Key).Append(" = ").Append(named.Value.ToCSharpString());
                    }
                    sb.Append(" }");
                }
                return sb.ToString();
            }

            return "null";
        }

        /// <summary>The field every Send that runs a pipeline reads before it, so the registration has run.</summary>
        private const string RequestSettingsGuard = "global::ZeroAlloc.Mediator.Mediator.RequestSettings.Registered";

        /// <summary>
        /// Emits <c>Mediator.RequestSettings</c>, whose static field initializer hands each
        /// dispatched request type's resilience and cache attributes to the registries of the
        /// referenced packages. Every generated Send that runs a pipeline reads
        /// <see cref="RequestSettingsGuard"/> first, and the runtime runs a type's initializer
        /// before the first read of one of its static fields, so the registration has finished
        /// before any behavior runs, however other startup code is ordered. It registers every
        /// request type, attributed or not, so a behavior that finds a type unregistered knows the
        /// dispatch was compiled by a generator older than its package and fails loudly instead of
        /// silently skipping the request's policies.
        /// </summary>
        private static void EmitRequestSettingsRegistration(
            StringBuilder sb, List<RequestHandlerInfo> requests, SettingsRegistries registries)
        {
            if (!registries.Any || requests.Count == 0)
                return;

            sb.AppendLine("        internal static class RequestSettings");
            sb.AppendLine("        {");
            sb.AppendLine("            internal static readonly bool Registered = Register();");
            sb.AppendLine();
            sb.AppendLine("            private static bool Register()");
            sb.AppendLine("            {");
            var registered = new HashSet<string>(StringComparer.Ordinal);
            foreach (var request in requests)
            {
                if (!registered.Add(request.RequestTypeName)) continue;
                if (registries.Resilience)
                    sb.AppendLine(string.Format(
                        "                global::{0}.Register<{1}>({2});",
                        ResilienceRequestSettingsMetadataName, request.RequestTypeName, request.ResilienceSettings));
                if (registries.Cache)
                    sb.AppendLine(string.Format(
                        "                global::{0}.Register<{1}>({2});",
                        CacheRequestSettingsMetadataName, request.RequestTypeName, request.CacheSettings));
            }
            sb.AppendLine("                return true;");
            sb.AppendLine("            }");
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        private static string GenerateMediatorClass(
            ImmutableArray<RequestHandlerInfo> requestHandlers,
            ImmutableArray<NotificationHandlerInfo> notificationHandlers,
            ImmutableArray<StreamHandlerInfo> streamHandlers,
            ImmutableArray<PipelineBehaviorInfo> pipelineBehaviors,
            BehaviorServicesMap behaviorServices,
            ImmutableArray<NotificationTypeInfo?> notificationTypes,
            bool activateBehaviorState,
            bool exceptionDescription,
            SettingsRegistries registries)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("#nullable enable");
            // Same reason as the other emitted header: the catch this file contains rethrows,
            // so EPC12's "only ex.Message is observed" does not apply to it.
            sb.AppendLine("#pragma warning disable EPC12");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Threading;");
            sb.AppendLine("using System.Threading.Tasks;");
            sb.AppendLine();
            sb.AppendLine("namespace ZeroAlloc.Mediator");
            sb.AppendLine("{");
            sb.AppendLine("    internal static partial class Mediator");
            sb.AppendLine("    {");

            var validRequests = requestHandlers.ToList();
            var validNotifications = notificationHandlers.ToList();
            var validStreams = streamHandlers.ToList();
            var validPipelines = pipelineBehaviors.ToList();

            // Every notification this assembly can publish: those with a handler visible here,
            // plus every notification type declared in source. The union is what IMediator and
            // MediatorService expose Publish for — the static Mediator.Publish path below stays
            // handler-driven, because it dispatches through compile-time factories and has no
            // IServiceProvider to enumerate.
            var validNotificationTypes = notificationTypes.Where(x => x != null).Select(x => x!).ToList();
            var publishableNotifications = BuildPublishTargets(validNotifications, validNotificationTypes);

            // Emit ActivitySource field
            sb.AppendLine("        private static readonly global::System.Diagnostics.ActivitySource _activitySource = new(\"ZeroAlloc.Mediator\");");
            sb.AppendLine();

            // Emit factory fields for handlers — deduplicated by handler type name so that a
            // single class implementing multiple handler interfaces produces one field, not many.
            var emittedFactoryFields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var handler in validRequests)
            {
                if (!emittedFactoryFields.Add(handler.HandlerTypeName)) continue;
                var fieldName = GetFactoryFieldName(handler.HandlerTypeName);
                sb.AppendLine(string.Format("        internal static Func<{0}>? {1};", handler.HandlerTypeName, fieldName));
            }
            foreach (var handler in validNotifications)
            {
                if (!emittedFactoryFields.Add(handler.HandlerTypeName)) continue;
                var fieldName = GetFactoryFieldName(handler.HandlerTypeName);
                sb.AppendLine(string.Format("        internal static Func<{0}>? {1};", handler.HandlerTypeName, fieldName));
            }
            foreach (var handler in validStreams)
            {
                if (!emittedFactoryFields.Add(handler.HandlerTypeName)) continue;
                var fieldName = GetFactoryFieldName(handler.HandlerTypeName);
                sb.AppendLine(string.Format("        internal static Func<{0}>? {1};", handler.HandlerTypeName, fieldName));
            }

            sb.AppendLine();

            EmitHandlerInstanceCaches(sb, validRequests
                .Select(h => (h.HandlerTypeName, IsCached(h.HasParameterlessConstructor, h.IsAbstract, h.IsStateless)))
                .Concat(validNotifications.Select(h => (h.HandlerTypeName, IsCached(h.HasParameterlessConstructor, h.IsAbstract, h.IsStateless))))
                .Concat(validStreams.Select(h => (h.HandlerTypeName, IsCached(h.HasParameterlessConstructor, h.IsAbstract, h.IsStateless)))));

            EmitDispatchHelpers(sb);

            // Emit Send methods
            foreach (var handler in validRequests)
            {
                EmitSendMethod(sb, handler, validPipelines, exceptionDescription, registries.Any);
            }

            EmitRequestSettingsRegistration(sb, validRequests, registries);

            // Emit Publish methods
            EmitPublishMethods(sb, validNotifications, exceptionDescription);

            // Emit CreateStream methods
            foreach (var handler in validStreams)
            {
                EmitCreateStreamMethod(sb, handler, GetStreamChecks(validPipelines, behaviorServices, handler.RequestTypeName), exceptionDescription);
            }

            // Emit Configure method
            EmitConfigureMethod(sb);

            sb.AppendLine("    }");

            // Emit MediatorConfig class
            EmitMediatorConfigClass(sb, validRequests, validNotifications, validStreams);

            sb.AppendLine();

            // Emit IMediator interface
            EmitIMediatorInterface(sb, validRequests, publishableNotifications, validStreams);

            sb.AppendLine();

            // Emit MediatorService class
            EmitMediatorService(sb, validRequests, validNotifications, publishableNotifications, validStreams, validPipelines, behaviorServices, activateBehaviorState, exceptionDescription, registries.Any);

            sb.AppendLine("}");

            return sb.ToString();
        }

        // One cache per stateless handler type, deduplicated like the factory fields. The first
        // dispatch builds the handler in a cold helper and publishes it with CompareExchange, so
        // every caller sees the same instance; a race can run the constructor twice but only one
        // instance is ever kept. A constructor that throws propagates as before and caches
        // nothing, so the next dispatch tries again. Sharing the instance is safe because the
        // handler has no instance state to race on.
        private static void EmitHandlerInstanceCaches(StringBuilder sb, IEnumerable<(string HandlerTypeName, bool IsCached)> handlers)
        {
            var emitted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (handlerTypeName, isCached) in handlers)
            {
                if (!isCached || !emitted.Add(handlerTypeName)) continue;
                var fieldName = GetInstanceFieldName(handlerTypeName);
                sb.AppendLine(string.Format("        private static {0}? {1};", handlerTypeName, fieldName));
                sb.AppendLine();
                sb.AppendLine("        [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]");
                sb.AppendLine(string.Format("        private static {0} {1}()", handlerTypeName, GetInstanceCreateMethodName(handlerTypeName)));
                sb.AppendLine("        {");
                sb.AppendLine(string.Format("            var created = new {0}();", handlerTypeName));
                sb.AppendLine(string.Format("            return global::System.Threading.Interlocked.CompareExchange(ref {0}, created, null) ?? created;", fieldName));
                sb.AppendLine("        }");
                sb.AppendLine();
            }
        }

        // The other things the async methods did for their caller, kept by the non-async entry points.
        // __InCallerContext runs a dispatch through AsyncValueTaskMethodBuilder.Start, as an async
        // method does, so what a handler changes in the ExecutionContext, an AsyncLocal included, or
        // in the SynchronizationContext is undone before the caller continues. The state is a tuple
        // and the delegate a cached static lambda, so it allocates nothing. __Observe rethrows an
        // already faulted task inside the entry point's try, so a task faulted with an
        // OperationCanceledException ends Canceled, as awaiting it did.
        private static void EmitCallerContextHelpers(StringBuilder sb)
        {
            sb.AppendLine("        private struct __ContextBoundary<TState, TResult> : global::System.Runtime.CompilerServices.IAsyncStateMachine");
            sb.AppendLine("        {");
            sb.AppendLine("            public TState State;");
            sb.AppendLine("            public global::System.Func<TState, TResult> Dispatch;");
            sb.AppendLine("            public TResult Result;");
            sb.AppendLine("            public void MoveNext() => Result = Dispatch(State);");
            sb.AppendLine("            public void SetStateMachine(global::System.Runtime.CompilerServices.IAsyncStateMachine stateMachine) { }");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        private static TResult __InCallerContext<TState, TResult>(TState state, global::System.Func<TState, TResult> dispatch)");
            sb.AppendLine("        {");
            sb.AppendLine("            var boundary = new __ContextBoundary<TState, TResult> { State = state, Dispatch = dispatch };");
            sb.AppendLine("            default(global::System.Runtime.CompilerServices.AsyncValueTaskMethodBuilder).Start(ref boundary);");
            sb.AppendLine("            return boundary.Result;");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        private static global::System.Threading.Tasks.ValueTask<T> __Observe<T>(global::System.Threading.Tasks.ValueTask<T> task)");
            sb.AppendLine("        {");
            sb.AppendLine("            if (task.IsFaulted) task.GetAwaiter().GetResult();");
            sb.AppendLine("            return task;");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        private static global::System.Threading.Tasks.ValueTask __Observe(global::System.Threading.Tasks.ValueTask task)");
            sb.AppendLine("        {");
            sb.AppendLine("            if (task.IsFaulted) task.GetAwaiter().GetResult();");
            sb.AppendLine("            return task;");
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        // What the async methods did with an OperationCanceledException thrown before a task was
        // returned: the async builder ends such a task Canceled, and awaiting it rethrows the very
        // exception. The non-async entry points hand it to an async helper that rethrows it, so the
        // builder does exactly that again. Failure path only, so it may allocate.
        private static void EmitDispatchHelpers(StringBuilder sb)
        {
            EmitCallerContextHelpers(sb);
            sb.AppendLine("        private static async global::System.Threading.Tasks.ValueTask<T> __CanceledValueTask<T>(global::System.OperationCanceledException exception)");
            sb.AppendLine("        {");
            sb.AppendLine("            await global::System.Threading.Tasks.Task.CompletedTask;");
            sb.AppendLine("            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();");
            sb.AppendLine("            return default!;");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        private static async global::System.Threading.Tasks.ValueTask __CanceledValueTask(global::System.OperationCanceledException exception)");
            sb.AppendLine("        {");
            sb.AppendLine("            await global::System.Threading.Tasks.Task.CompletedTask;");
            sb.AppendLine("            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();");
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        // The start of a non-async Send. A Send that runs a pipeline reads the registration guard
        // once, ahead of the listener check so both paths are covered, and inside the try so a
        // failing registration faults the returned task, as it did from the async method.
        private static void EmitEntryProlog(StringBuilder sb, bool guardRequestSettings)
        {
            if (guardRequestSettings)
            {
                sb.AppendLine("            try");
                sb.AppendLine("            {");
                sb.AppendLine("                _ = " + RequestSettingsGuard + ";");
                sb.AppendLine("                if (_activitySource.HasListeners())");
                sb.AppendLine("                    return __SendWithActivity(request, ct);");
                return;
            }

            sb.AppendLine("            if (_activitySource.HasListeners())");
            sb.AppendLine("                return __SendWithActivity(request, ct);");
            sb.AppendLine("            try");
            sb.AppendLine("            {");
        }

        private static void EmitSendMethod(
            StringBuilder sb,
            RequestHandlerInfo handler,
            List<PipelineBehaviorInfo> pipelines,
            bool exceptionDescription, bool guardRequestSettings)
        {
            var applicablePipelines = pipelines
                .Where(p => (p.AppliesTo == null || p.AppliesTo == handler.RequestTypeName)
                         && p.HasValidHandleMethod(SendHandleTypeParameterCount))
                .ToList();

            var requestSimpleName = GetSimpleTypeName(handler.RequestTypeName);

            // Send is not async. With no listener on the ActivitySource it returns what the handler
            // (or the first behavior of the chain) returns, so a handler that has not completed
            // costs no state machine box. A synchronous throw is turned into a faulted ValueTask, so
            // callers see the failure where they always did: when they await. With a listener the
            // call goes to __SendWithActivity, whose async body keeps the span open for the full
            // handler lifetime and tags the error.
            string? chain = null;
            if (applicablePipelines.Count != 0)
            {
                var handlerTypeName = handler.HandlerTypeName;
                var factoryFieldName = GetFactoryFieldName(handler.HandlerTypeName);
                var fallback = GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless);
                var shape = new PipelineShape
                {
                    TypeArguments = new[] { handler.RequestTypeName, handler.ResponseTypeName },
                    OuterParameterNames = new[] { "request", "ct" },
                    LambdaParameterPrefixes = new[] { "r", "c" },
                    // The static Mediator has no provider, so the state is null. A behavior that
                    // needs services then opens a scope of its own, or has none to use.
                    State = new PipelineState { TypeName = SendStateTypeName + "?", Argument = "null" },
                    InnermostBodyFactory = depth => string.Format(
                        "{{ var handler = {0}?.Invoke() ?? {1}; return handler.Handle(r{2}, c{2}); }}",
                        factoryFieldName,
                        fallback,
                        depth),
                };

                chain = PipelineEmitter.EmitChain(applicablePipelines, shape);
            }

            sb.AppendLine(string.Format(
                "        public static ValueTask<{0}> Send({1} request, CancellationToken ct = default)",
                handler.ResponseTypeName, handler.RequestTypeName));
            sb.AppendLine("            => __InCallerContext((request, ct), static __s => __SendCore(__s.Item1, __s.Item2));");
            sb.AppendLine();
            sb.AppendLine(string.Format(
                "        private static ValueTask<{0}> __SendCore({1} request, CancellationToken ct)",
                handler.ResponseTypeName, handler.RequestTypeName));
            sb.AppendLine("        {");
            EmitEntryProlog(sb, guardRequestSettings && applicablePipelines.Count > 0);
            if (chain is null)
            {
                var fieldName = GetFactoryFieldName(handler.HandlerTypeName);
                var fallback = GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless);
                sb.AppendLine(string.Format("                var handler = {0}?.Invoke() ?? {1};", fieldName, fallback));
                sb.AppendLine("                return __Observe(handler.Handle(request, ct));");
            }
            else
            {
                sb.AppendLine(string.Format("                return __Observe({0});", chain));
            }
            sb.AppendLine("            }");
            sb.AppendLine("            catch (global::System.OperationCanceledException __oce)");
            sb.AppendLine("            {");
            sb.AppendLine(string.Format("                return __CanceledValueTask<{0}>(__oce);", handler.ResponseTypeName));
            sb.AppendLine("            }");
            sb.AppendLine("            catch (global::System.Exception __ex)");
            sb.AppendLine("            {");
            sb.AppendLine(string.Format("                return ValueTask.FromException<{0}>(__ex);", handler.ResponseTypeName));
            sb.AppendLine("            }");
            sb.AppendLine("        }");
            sb.AppendLine();

            sb.AppendLine(string.Format(
                "        private static async ValueTask<{0}> __SendWithActivity({1} request, CancellationToken ct)",
                handler.ResponseTypeName, handler.RequestTypeName));
            sb.AppendLine("        {");
            sb.AppendLine("            using var __activity = _activitySource.StartActivity(\"mediator.send\");");
            sb.AppendLine(string.Format("            __activity?.SetTag(\"request.type\", \"{0}\");", requestSimpleName));
            sb.AppendLine("            try");
            sb.AppendLine("            {");
            if (chain is null)
            {
                var fieldName = GetFactoryFieldName(handler.HandlerTypeName);
                var fallback = GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless);
                sb.AppendLine(string.Format(
                    "                var handler = {0}?.Invoke() ?? {1};",
                    fieldName, fallback));
                sb.AppendLine("                return await handler.Handle(request, ct);");
            }
            else
            {
                sb.AppendLine(string.Format("                return await {0};", chain));
            }

            sb.AppendLine("            }");
            EmitSpanErrorCatch(sb, exceptionDescription);
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        /// <summary>
        /// The argument a Publish passes to <paramref name="handler"/>. A base handler gets the
        /// notification converted to the base type it handles, so the call binds to that
        /// <c>Handle</c> overload: a class that handles both the concrete notification and its base
        /// would otherwise have its concrete overload called twice. The conversion is the one the
        /// call made implicitly before, so it allocates nothing new.
        /// </summary>
        private static string NotificationArgument(NotificationHandlerInfo handler) =>
            handler.IsBaseHandler ? "(" + handler.NotificationTypeName + ")notification" : "notification";

        private static void EmitPublishMethods(
            StringBuilder sb,
            List<NotificationHandlerInfo> handlers,
            bool exceptionDescription)
        {
            // Separate base handlers (for interfaces/abstract) from concrete handlers
            var baseHandlers = handlers.Where(h => h.IsBaseHandler).ToList();
            var concreteHandlers = handlers.Where(h => !h.IsBaseHandler).ToList();

            // Group concrete handlers by notification type
            var grouped = concreteHandlers.GroupBy(h => h.NotificationTypeName).ToList();

            foreach (var group in grouped)
            {
                var notificationType = group.Key;
                var isParallel = group.Any(h => h.IsParallel);
                var handlerList = group.ToList();

                // Find matching base handlers by checking the concrete type's base interfaces
                var baseTypeNames = handlerList[0].BaseNotificationTypeNames;
                var baseTypeSet = string.IsNullOrEmpty(baseTypeNames)
                    ? new HashSet<string>()
                    : new HashSet<string>(baseTypeNames.Split(';'));

                var matchingBaseHandlers = baseHandlers
                    .Where(bh => baseTypeSet.Contains(bh.NotificationTypeName))
                    .ToList();

                // Combine concrete + matching base handlers
                var allHandlers = new List<NotificationHandlerInfo>(handlerList);
                allHandlers.AddRange(matchingBaseHandlers);

                var notificationSimpleName = GetSimpleTypeName(notificationType);

                // Publish is not async, for the reason Send is not: with no listener on the
                // ActivitySource a handler that has not completed costs no state machine box. A
                // synchronous throw becomes a faulted ValueTask, as it was from the async method.
                // With a listener the call goes to __PublishWithActivity, the span-covering body.
                //
                // Sequential: handlers run in order, each only after the previous one completed.
                // While they complete synchronously the loop never leaves this frame. The first
                // one that has not completed hands the rest to __PublishContinue, which awaits it
                // and runs the handlers after it, so ordering and what is thrown are unchanged.
                // Parallel: all handlers start here, as before; only when one is pending does the
                // call wait on Task.WhenAll in __AwaitParallel.
                sb.AppendLine(string.Format(
                    "        public static ValueTask Publish({0} notification, CancellationToken ct = default)",
                    notificationType));
                sb.AppendLine("            => __InCallerContext((notification, ct), static __s => __PublishCore(__s.Item1, __s.Item2));");
                sb.AppendLine();
                sb.AppendLine(string.Format(
                    "        private static ValueTask __PublishCore({0} notification, CancellationToken ct)",
                    notificationType));
                sb.AppendLine("        {");
                sb.AppendLine("            if (_activitySource.HasListeners())");
                sb.AppendLine("                return __PublishWithActivity(notification, ct);");
                sb.AppendLine("            try");
                sb.AppendLine("            {");
                if (isParallel)
                {
                    sb.AppendLine("                global::System.Threading.Tasks.Task[]? __pending = null;");
                    sb.AppendLine("                var __pendingCount = 0;");
                    foreach (var handler in allHandlers)
                    {
                        sb.AppendLine(string.Format(
                            "                __TrackParallelHandler(({0}?.Invoke() ?? {1}).Handle({2}, ct), ref __pending, ref __pendingCount, {3});",
                            GetFactoryFieldName(handler.HandlerTypeName),
                            GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless),
                            NotificationArgument(handler), allHandlers.Count));
                    }

                    sb.AppendLine("                return __pending is null ? default : __AwaitParallel(__pending, __pendingCount);");
                }
                else
                {
                    for (var i = 0; i < allHandlers.Count; i++)
                    {
                        var handler = allHandlers[i];
                        sb.AppendLine(string.Format(
                            "                var __t{0} = ({1}?.Invoke() ?? {2}).Handle({3}, ct);",
                            i,
                            GetFactoryFieldName(handler.HandlerTypeName),
                            GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless),
                            NotificationArgument(handler)));
                        if (i == allHandlers.Count - 1)
                        {
                            // Nothing runs after the last handler, so its task is the publish.
                            sb.AppendLine(string.Format("                return __Observe(__t{0});", i));
                            continue;
                        }

                        sb.AppendLine(string.Format(
                            "                if (!__t{0}.IsCompletedSuccessfully) return __PublishContinue(__t{0}, {1}, notification, ct);",
                            i, i + 1));
                        sb.AppendLine(string.Format("                __t{0}.GetAwaiter().GetResult();", i));
                    }

                }

                sb.AppendLine("            }");
                sb.AppendLine("            catch (global::System.OperationCanceledException __oce)");
                sb.AppendLine("            {");
                sb.AppendLine("                return __CanceledValueTask(__oce);");
                sb.AppendLine("            }");
                sb.AppendLine("            catch (global::System.Exception __ex)");
                sb.AppendLine("            {");
                sb.AppendLine("                return ValueTask.FromException(__ex);");
                sb.AppendLine("            }");
                sb.AppendLine("        }");
                sb.AppendLine();

                if (!isParallel && allHandlers.Count > 0)
                {
                    sb.AppendLine(string.Format(
                        "        private static async ValueTask __PublishContinue(ValueTask pending, int next, {0} notification, CancellationToken ct)",
                        notificationType));
                    sb.AppendLine("        {");
                    sb.AppendLine("            await pending;");
                    if (allHandlers.Count > 1)
                    {
                        sb.AppendLine("            switch (next)");
                        sb.AppendLine("            {");
                        for (var i = 1; i < allHandlers.Count; i++)
                            sb.AppendLine(string.Format("                case {0}: goto __h{0};", i));
                        sb.AppendLine("                default: return;");
                        sb.AppendLine("            }");
                        for (var i = 1; i < allHandlers.Count; i++)
                        {
                            var handler = allHandlers[i];
                            sb.AppendLine(string.Format(
                                "            __h{0}: await ({1}?.Invoke() ?? {2}).Handle({3}, ct);",
                                i,
                                GetFactoryFieldName(handler.HandlerTypeName),
                                GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless),
                                NotificationArgument(handler)));
                        }
                    }

                    sb.AppendLine("        }");
                    sb.AppendLine();
                }

                sb.AppendLine(string.Format(
                    "        private static async ValueTask __PublishWithActivity({0} notification, CancellationToken ct)",
                    notificationType));
                sb.AppendLine("        {");
                sb.AppendLine("            using var __activity = _activitySource.StartActivity(\"mediator.publish\");");
                sb.AppendLine(string.Format("            __activity?.SetTag(\"notification.type\", \"{0}\");", notificationSimpleName));
                sb.AppendLine("            try");
                sb.AppendLine("            {");
                if (isParallel)
                {
                    // Only handlers that did not complete successfully reach Task.WhenAll, so a
                    // publish whose handlers all complete synchronously allocates nothing.
                    sb.AppendLine("                global::System.Threading.Tasks.Task[]? __pending = null;");
                    sb.AppendLine("                var __pendingCount = 0;");
                    foreach (var handler in allHandlers)
                    {
                        sb.AppendLine(string.Format(
                            "                __TrackParallelHandler(({0}?.Invoke() ?? {1}).Handle({2}, ct), ref __pending, ref __pendingCount, {3});",
                            GetFactoryFieldName(handler.HandlerTypeName),
                            GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless),
                            NotificationArgument(handler), allHandlers.Count));
                    }

                    sb.AppendLine("                if (__pending is not null)");
                    sb.AppendLine("                    await Task.WhenAll(__PendingTasks(__pending, __pendingCount));");
                }
                else
                {
                    foreach (var handler in allHandlers)
                    {
                        sb.AppendLine(string.Format(
                            "                await ({0}?.Invoke() ?? {1}).Handle({2}, ct);",
                            GetFactoryFieldName(handler.HandlerTypeName),
                            GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless),
                            NotificationArgument(handler)));
                    }
                }

                sb.AppendLine("            }");
                EmitSpanErrorCatch(sb, exceptionDescription);
                sb.AppendLine("        }");

                sb.AppendLine();
            }

            if (grouped.Any(g => g.Any(h => h.IsParallel)))
                EmitParallelPublishHelpers(sb);
        }

        /// <summary>
        /// Emits the helpers a [ParallelNotification] Publish fans out through. A handler whose
        /// ValueTask already completed successfully adds no exception, no cancellation and no wait
        /// to Task.WhenAll, so it is consumed in place, which also releases a pooled
        /// IValueTaskSource. Only faulted, canceled or pending results become a Task, in handler
        /// order, so what the publish throws and when it completes are unchanged. When every
        /// handler completes synchronously, the publish allocates nothing.
        /// </summary>
        private static void EmitParallelPublishHelpers(StringBuilder sb)
        {
            sb.AppendLine("        private static void __TrackParallelHandler(global::System.Threading.Tasks.ValueTask task, ref global::System.Threading.Tasks.Task[]? pending, ref int count, int capacity)");
            sb.AppendLine("        {");
            sb.AppendLine("            if (task.IsCompletedSuccessfully)");
            sb.AppendLine("            {");
            sb.AppendLine("                task.GetAwaiter().GetResult();");
            sb.AppendLine("                return;");
            sb.AppendLine("            }");
            sb.AppendLine("            if (pending is null) pending = new global::System.Threading.Tasks.Task[capacity];");
            sb.AppendLine("            else if (count == pending.Length) global::System.Array.Resize(ref pending, count * 2);");
            sb.AppendLine("            pending[count++] = task.AsTask();");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        private static async global::System.Threading.Tasks.ValueTask __AwaitParallel(global::System.Threading.Tasks.Task[] pending, int count)");
            sb.AppendLine("            => await global::System.Threading.Tasks.Task.WhenAll(__PendingTasks(pending, count));");
            sb.AppendLine();
            sb.AppendLine("        private static global::System.Threading.Tasks.Task[] __PendingTasks(global::System.Threading.Tasks.Task[] pending, int count)");
            sb.AppendLine("        {");
            sb.AppendLine("            if (count != pending.Length) global::System.Array.Resize(ref pending, count);");
            sb.AppendLine("            return pending;");
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        // The behaviors that check a stream request before its handler runs: those in the
        // pipeline that apply to this request and have a CheckStream method. In pipeline order,
        // so authorization still runs before validation. Empty when none apply, and then the
        // generated CreateStream is exactly what it was before checks existed.
        private static List<string> GetStreamChecks(
            List<PipelineBehaviorInfo> pipelines,
            BehaviorServicesMap behaviorServices,
            string requestTypeName)
        {
            return pipelines
                .Where(p => (p.AppliesTo == null || p.AppliesTo == requestTypeName)
                         && behaviorServices.Get(p.BehaviorTypeName).HasStreamCheck)
                .Select(p => p.BehaviorTypeName)
                .ToList();
        }

        private static void EmitCreateStreamMethod(StringBuilder sb, StreamHandlerInfo handler, List<string> streamChecks, bool exceptionDescription)
        {
            var fieldName = GetFactoryFieldName(handler.HandlerTypeName);
            var requestSimpleName = GetSimpleTypeName(handler.RequestTypeName);
            sb.AppendLine(string.Format(
                "        public static System.Collections.Generic.IAsyncEnumerable<{0}> CreateStream({1} request, CancellationToken ct = default)",
                handler.ResponseTypeName, handler.RequestTypeName));
            sb.AppendLine("        {");
            var fallback = GetFallbackExpression(handler.HandlerTypeName, handler.HasParameterlessConstructor, handler.IsAbstract, handler.IsStateless);
            var handlerExpression = string.Format("{0}?.Invoke() ?? {1}", fieldName, fallback);
            EmitStreamSpanBody(sb, requestSimpleName, handlerExpression, streamChecks, exceptionDescription);
            sb.AppendLine("        }");
            sb.AppendLine();
            EmitCheckedStreamIterator(sb, handler, streamChecks, "null", isStatic: true);
        }

        // The catch that ends every generated dispatch span: Send, Publish and CreateStream, on
        // both the static Mediator and MediatorService, so none of them can drift. It marks the
        // span as an error and tags error.type with the exception's fully-qualified type name,
        // the same value TelemetryBehavior puts on its metrics. That follows the OpenTelemetry
        // convention for recording errors: error.type is present only when the operation fails.
        // The exception message becomes the status description only when the assembly opts in
        // with [assembly: MediatorTracing(ExceptionDescription = true)], because a message can
        // carry request or response content that every listener on the source would receive.
        private static void EmitSpanErrorCatch(StringBuilder sb, bool exceptionDescription)
        {
            sb.AppendLine("            catch (global::System.Exception __ex)");
            sb.AppendLine("            {");
            sb.AppendLine("                if (__activity is not null)");
            sb.AppendLine("                {");
            sb.AppendLine(exceptionDescription
                ? "                    __activity.SetStatus(global::System.Diagnostics.ActivityStatusCode.Error, __ex.Message);"
                : "                    __activity.SetStatus(global::System.Diagnostics.ActivityStatusCode.Error);");
            sb.AppendLine("                    __activity.SetTag(\"error.type\", __ex.GetType().FullName ?? \"_OTHER\");");
            sb.AppendLine("                }");
            sb.AppendLine("                throw;");
            sb.AppendLine("            }");
        }

        // The body of CreateStream on both the static Mediator and MediatorService, so the two
        // paths cannot drift apart again (#238). The span covers only creating the stream —
        // resolving the handler and calling Handle — not enumerating it: "dispatch" semantics.
        // A failure while creating it marks the span as an error, the same as Send and Publish.
        //
        // When a behavior checks stream requests (authorization, validation), creating the
        // stream hands back the checked iterator below instead of the handler's own. The handler
        // is still created here, so a handler that cannot be created fails CreateStream, inside
        // this span, as it always has; but its Handle is not called until the checks have
        // passed. The checks are asynchronous and CreateStream is not, so they run when
        // enumeration starts and a denial surfaces from the first MoveNextAsync, after this
        // span has ended.
        private static void EmitStreamSpanBody(
            StringBuilder sb,
            string requestSimpleName,
            string handlerExpression,
            List<string> streamChecks,
            bool exceptionDescription)
        {
            sb.AppendLine("            using var __activity = _activitySource.StartActivity(\"mediator.stream\");");
            sb.AppendLine(string.Format("            __activity?.SetTag(\"request.type\", \"{0}\");", requestSimpleName));
            sb.AppendLine("            try");
            sb.AppendLine("            {");
            sb.AppendLine(string.Format("                var handler = {0};", handlerExpression));
            sb.AppendLine(streamChecks.Count == 0
                ? "                return handler.Handle(request, ct);"
                : "                return __CheckedStream(handler, request, ct);");
            sb.AppendLine("            }");
            EmitSpanErrorCatch(sb, exceptionDescription);
        }

        // The iterator behind CreateStream for a request some behavior checks. It runs each
        // behavior's CheckStream in pipeline order, awaited, and only then calls the handler's
        // Handle and forwards its items, so a denied or invalid request never reaches Handle and
        // yields nothing. The token is the enumerator's, which [EnumeratorCancellation] merges with
        // the one CreateStream received. The static Mediator passes no provider: a behavior then
        // opens a scope of its own, as for Send.
        // MediatorService passes its provider, which is the request's scope when IMediator was
        // resolved from one. Nothing is emitted, and nothing allocated, for a request no
        // behavior checks.
        private static void EmitCheckedStreamIterator(
            StringBuilder sb,
            StreamHandlerInfo handler,
            List<string> streamChecks,
            string servicesArgument,
            bool isStatic)
        {
            if (streamChecks.Count == 0)
                return;

            sb.AppendLine(string.Format(
                "        private {0}async global::System.Collections.Generic.IAsyncEnumerable<{1}> __CheckedStream({2} handler, {3} request, [global::System.Runtime.CompilerServices.EnumeratorCancellation] global::System.Threading.CancellationToken ct)",
                isStatic ? "static " : string.Empty, handler.ResponseTypeName, handler.HandlerTypeName, handler.RequestTypeName));
            sb.AppendLine("        {");
            foreach (var behavior in streamChecks)
            {
                sb.AppendLine(string.Format(
                    "            await {0}.CheckStream<{1}>(request, {2}, ct).ConfigureAwait(false);",
                    behavior, handler.RequestTypeName, servicesArgument));
            }
            sb.AppendLine("            await foreach (var item in handler.Handle(request, ct).WithCancellation(ct).ConfigureAwait(false))");
            sb.AppendLine("                yield return item;");
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        // Emits Mediator.Configure(Action<MediatorConfig>). The MediatorConfig instance has no
        // state — its sole purpose is to give callers a fluent surface for SetFactory<T>. The
        // actual side effect is in MediatorConfig.SetFactory<T>, which mutates the static
        // Mediator._<x>Factory fields directly. Don't replace the instance with a static class:
        // it would break the existing public API shape (c => c.SetFactory<T>(...)).
        private static void EmitConfigureMethod(StringBuilder sb)
        {
            sb.AppendLine("        public static void Configure(Action<MediatorConfig> configure)");
            sb.AppendLine("        {");
            sb.AppendLine("            var config = new MediatorConfig();");
            sb.AppendLine("            configure(config);");
            sb.AppendLine("        }");
            sb.AppendLine();
        }

        private static void EmitMediatorConfigClass(
            StringBuilder sb,
            List<RequestHandlerInfo> requestHandlers,
            List<NotificationHandlerInfo> notificationHandlers,
            List<StreamHandlerInfo> streamHandlers)
        {
            sb.AppendLine();
            sb.AppendLine("    internal sealed class MediatorConfig");
            sb.AppendLine("    {");
            sb.AppendLine("        public void SetFactory<THandler>(Func<THandler> factory) where THandler : class");
            sb.AppendLine("        {");

            // Deduplicate across all handler lists so a class implementing multiple
            // handler interfaces does not produce duplicate locals in the SetFactory dispatch.
            var allHandlers = new List<KeyValuePair<string, string>>();
            var seenAllHandlers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var h in requestHandlers)
            {
                if (seenAllHandlers.Add(h.HandlerTypeName))
                    allHandlers.Add(new KeyValuePair<string, string>(h.HandlerTypeName, GetFactoryFieldName(h.HandlerTypeName)));
            }
            foreach (var h in notificationHandlers)
            {
                if (seenAllHandlers.Add(h.HandlerTypeName))
                    allHandlers.Add(new KeyValuePair<string, string>(h.HandlerTypeName, GetFactoryFieldName(h.HandlerTypeName)));
            }
            foreach (var h in streamHandlers)
            {
                if (seenAllHandlers.Add(h.HandlerTypeName))
                    allHandlers.Add(new KeyValuePair<string, string>(h.HandlerTypeName, GetFactoryFieldName(h.HandlerTypeName)));
            }

            bool first = true;
            foreach (var pair in allHandlers)
            {
                var keyword = first ? "if" : "else if";
                first = false;
                sb.AppendLine(string.Format(
                    "            {0} (factory is Func<{1}> {2}Factory)",
                    keyword, pair.Key, SanitizeFieldName(pair.Key)));
                sb.AppendLine(string.Format(
                    "                Mediator.{0} = {1}Factory;",
                    pair.Value, SanitizeFieldName(pair.Key)));
            }

            sb.AppendLine("        }");
            sb.AppendLine("    }");
        }

        /// <summary>
        /// One emitted Publish overload: the notification type, whether it dispatches in
        /// parallel, and the handlers for it this compilation can see (possibly none).
        /// </summary>
        private sealed class PublishTarget
        {
            public PublishTarget(string notificationTypeName, bool isParallel, List<NotificationHandlerInfo> handlers)
            {
                NotificationTypeName = notificationTypeName;
                IsParallel = isParallel;
                Handlers = handlers;
            }

            public string NotificationTypeName { get; }
            public bool IsParallel { get; }
            public List<NotificationHandlerInfo> Handlers { get; }
        }

        /// <summary>
        /// Unions handler-derived notification types with source-declared ones, attaching the
        /// compile-time handlers (concrete plus matching base handlers) for each.
        /// </summary>
        private static List<PublishTarget> BuildPublishTargets(
            List<NotificationHandlerInfo> notificationHandlers,
            List<NotificationTypeInfo> notificationTypes)
        {
            var byType = notificationHandlers
                .Where(h => !h.IsBaseHandler)
                .GroupBy(h => h.NotificationTypeName, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

            var parallelByType = notificationTypes
                .GroupBy(t => t.NotificationTypeName, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Any(t => t.IsParallel), StringComparer.Ordinal);

            var allTypeNames = byType.Keys
                .Concat(parallelByType.Keys)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();

            var targets = new List<PublishTarget>(allTypeNames.Count);
            foreach (var typeName in allTypeNames)
            {
                var handlerList = byType.TryGetValue(typeName, out var hs)
                    ? hs
                    : new List<NotificationHandlerInfo>();

                // Base handlers (INotificationHandler<SomeBaseInterface>) matched the same way
                // the static path does in EmitPublishMethods.
                var allHandlers = new List<NotificationHandlerInfo>(handlerList);
                if (handlerList.Count > 0)
                {
                    var baseTypeNames = handlerList[0].BaseNotificationTypeNames;
                    if (!string.IsNullOrEmpty(baseTypeNames))
                    {
                        var baseTypeSet = new HashSet<string>(baseTypeNames.Split(';'), StringComparer.Ordinal);
                        allHandlers.AddRange(notificationHandlers
                            .Where(h => h.IsBaseHandler && baseTypeSet.Contains(h.NotificationTypeName)));
                    }
                }

                // [ParallelNotification] may be known from either discovery path.
                var isParallel = handlerList.Any(h => h.IsParallel)
                    || (parallelByType.TryGetValue(typeName, out var p) && p);

                targets.Add(new PublishTarget(typeName, isParallel, allHandlers));
            }

            return targets;
        }

        /// <summary>
        /// Emits the DI enumeration appended to every generated Publish. Handlers already invoked
        /// through their concrete registration are skipped, so a handler registered under both
        /// contracts runs exactly once. The guard is an inline type test rather than a HashSet —
        /// the concrete handler types are known at compile time, so dedup costs no allocation.
        /// It is conditioned on the concrete resolution having actually produced an instance;
        /// when it did not, the enumerated instance is the only one and must run.
        /// </summary>
        private static void EmitInterfaceEnumeration(
            StringBuilder sb,
            string notificationType,
            List<NotificationHandlerInfo> allHandlers,
            bool parallel,
            bool tracksDispatch)
        {
            sb.AppendLine(string.Format(
                "                foreach (var __ih in global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetServices<global::ZeroAlloc.Mediator.INotificationHandler<{0}>>(_services))",
                notificationType));
            sb.AppendLine("                {");
            for (var i = 0; i < allHandlers.Count; i++)
            {
                sb.AppendLine(string.Format(
                    "                    if (__h{0} is not null && __ih is {1}) continue;",
                    i, allHandlers[i].HandlerTypeName));
            }
            if (tracksDispatch)
            {
                sb.AppendLine("                    __dispatched = true;");
            }
            if (parallel)
            {
                sb.AppendLine(string.Format(
                    "                    __TrackParallelHandler(__ih.Handle(notification, ct), ref __pending, ref __pendingCount, {0});",
                    allHandlers.Count + 4));
            }
            else
            {
                sb.AppendLine("                    await __ih.Handle(notification, ct).ConfigureAwait(false);");
            }
            sb.AppendLine("                }");
        }

        /// <summary>
        /// Preserves the pre-fix diagnostic. Generated Publish used to call GetRequiredService,
        /// which threw when a known handler was not registered; that error is still worth having,
        /// so it is re-thrown when nothing at all handled the notification. Emitted only when this
        /// compilation knows of at least one handler — for a notification whose handlers are all
        /// invisible here, publishing to nobody is legitimate and must stay silent.
        /// </summary>
        private static void EmitNoHandlerGuard(
            StringBuilder sb,
            string notificationType,
            List<NotificationHandlerInfo> allHandlers,
            string condition)
        {
            if (allHandlers.Count == 0) return;

            var handlerNames = string.Join(", ", allHandlers.Select(h => h.HandlerTypeName));
            sb.AppendLine(string.Format("                if ({0})", condition));
            sb.AppendLine(string.Format(
                "                    throw new global::System.InvalidOperationException(\"No handler registered for {0}. Known handlers: {1}. Register them with services.AddMediator(), or register INotificationHandler<{0}> implementations directly.\");",
                EscapeForLiteral(notificationType), EscapeForLiteral(handlerNames)));
        }

        private static string EscapeForLiteral(string value)
            => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static void EmitIMediatorInterface(
            StringBuilder sb,
            List<RequestHandlerInfo> requestHandlers,
            List<PublishTarget> publishableNotifications,
            List<StreamHandlerInfo> streamHandlers)
        {
            // Internal for the same reason as MediatorServiceCollectionExtensions: the members
            // below are derived from the handlers discovered in *this* assembly, so every
            // assembly running the generator gets a differently-shaped IMediator. Emitting it
            // public made those copies visible to each other and any project referencing two
            // such assemblies failed with CS0436 (issue #100).
            //
            // This type cannot live in the runtime package instead — a shared IMediator would
            // have no members at all, since there are no handlers to derive them from.
            sb.AppendLine("    internal partial interface IMediator");
            sb.AppendLine("    {");

            foreach (var handler in requestHandlers)
            {
                sb.AppendLine(string.Format(
                    "        ValueTask<{0}> Send({1} request, CancellationToken ct = default);",
                    handler.ResponseTypeName, handler.RequestTypeName));
            }

            foreach (var target in publishableNotifications)
            {
                sb.AppendLine(string.Format(
                    "        ValueTask Publish({0} notification, CancellationToken ct = default);",
                    target.NotificationTypeName));
            }

            foreach (var handler in streamHandlers)
            {
                sb.AppendLine(string.Format(
                    "        System.Collections.Generic.IAsyncEnumerable<{0}> CreateStream({1} request, CancellationToken ct = default);",
                    handler.ResponseTypeName, handler.RequestTypeName));
            }

            sb.AppendLine("    }");
        }

        private static void EmitMediatorService(
            StringBuilder sb,
            List<RequestHandlerInfo> requestHandlers,
            List<NotificationHandlerInfo> notificationHandlers,
            List<PublishTarget> publishableNotifications,
            List<StreamHandlerInfo> streamHandlers,
            List<PipelineBehaviorInfo> pipelineBehaviors,
            BehaviorServicesMap behaviorServices,
            bool activateBehaviorState,
            bool exceptionDescription, bool guardRequestSettings)
        {
            sb.AppendLine("    internal partial class MediatorService : IMediator");
            sb.AppendLine("    {");
            sb.AppendLine("        private readonly global::System.IServiceProvider _services;");
            sb.AppendLine("        private static readonly global::System.Diagnostics.ActivitySource _activitySource = new(\"ZeroAlloc.Mediator\");");
            if (activateBehaviorState)
            {
                // Resolving the singleton activation runs the bridge packages' initializers once
                // per container, the first time that container hands out an IMediator. After
                // that it is a singleton lookup. GetService, not GetRequiredService, so an
                // IMediator registered without AddMediator() still resolves.
                sb.AppendLine("        public MediatorService(global::System.IServiceProvider services)");
                sb.AppendLine("        {");
                sb.AppendLine("            _services = services;");
                sb.AppendLine("            _ = global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<global::ZeroAlloc.Mediator.PipelineBehaviorStateActivation>(services);");
                sb.AppendLine("        }");
            }
            else
            {
                sb.AppendLine("        public MediatorService(global::System.IServiceProvider services) => _services = services;");
            }
            sb.AppendLine();
            EmitDispatchHelpers(sb);

            // Request handlers — resolve from injected provider, wrap in pipeline behaviors,
            // and instrument with the same activity span as the static path.
            foreach (var handler in requestHandlers)
            {
                var applicablePipelines = pipelineBehaviors
                    .Where(p => (p.AppliesTo == null || p.AppliesTo == handler.RequestTypeName)
                             && p.HasValidHandleMethod(SendHandleTypeParameterCount))
                    .ToList();

                var requestSimpleName = GetSimpleTypeName(handler.RequestTypeName);

                // Not async, like the static Send: with no listener on the ActivitySource it returns
                // what the handler or the first behavior returns, and a synchronous throw becomes
                // a faulted ValueTask. With a listener it calls __SendWithActivity.
                string? chain = null;
                if (applicablePipelines.Count != 0)
                {
                    // Pipeline behaviors are static, so they get the services of the request they
                    // handle as the state: this MediatorService's provider, which is the request's
                    // scope when IMediator came from one. Never a process-wide provider, which
                    // would be the root and would serve every request the scoped services of
                    // whichever request resolved them first. The state is threaded through next,
                    // so every lambda is static and the compiler creates each one once.
                    var handlerTypeName = handler.HandlerTypeName;
                    var shape = new PipelineShape
                    {
                        TypeArguments = new[] { handler.RequestTypeName, handler.ResponseTypeName },
                        OuterParameterNames = new[] { "request", "ct" },
                        LambdaParameterPrefixes = new[] { "r", "c" },
                        State = new PipelineState { TypeName = SendStateTypeName, Argument = "_services" },
                        InnermostBodyFactory = depth => string.Format(
                            "{{ var handler = global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<{0}>(s{1}); return handler.Handle(r{1}, c{1}); }}",
                            handlerTypeName, depth),
                    };
                    chain = PipelineEmitter.EmitChain(applicablePipelines, shape);
                }

                var resolveHandler = string.Format(
                    "var handler = global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<{0}>(_services);",
                    handler.HandlerTypeName);

                sb.AppendLine(string.Format(
                    "        public global::System.Threading.Tasks.ValueTask<{0}> Send({1} request, global::System.Threading.CancellationToken ct)",
                    handler.ResponseTypeName, handler.RequestTypeName));
                sb.AppendLine("            => __InCallerContext((this, request, ct), static __s => __s.Item1.__SendCore(__s.Item2, __s.Item3));");
                sb.AppendLine();
                sb.AppendLine(string.Format(
                    "        private global::System.Threading.Tasks.ValueTask<{0}> __SendCore({1} request, global::System.Threading.CancellationToken ct)",
                    handler.ResponseTypeName, handler.RequestTypeName));
                sb.AppendLine("        {");
                EmitEntryProlog(sb, guardRequestSettings && applicablePipelines.Count > 0);
                if (chain is null)
                {
                    sb.AppendLine("                " + resolveHandler);
                    sb.AppendLine("                return __Observe(handler.Handle(request, ct));");
                }
                else
                {
                    sb.AppendLine(string.Format("                return __Observe({0});", chain));
                }
                sb.AppendLine("            }");
                sb.AppendLine("            catch (global::System.OperationCanceledException __oce)");
                sb.AppendLine("            {");
                sb.AppendLine(string.Format("                return __CanceledValueTask<{0}>(__oce);", handler.ResponseTypeName));
                sb.AppendLine("            }");
                sb.AppendLine("            catch (global::System.Exception __ex)");
                sb.AppendLine("            {");
                sb.AppendLine(string.Format("                return global::System.Threading.Tasks.ValueTask.FromException<{0}>(__ex);", handler.ResponseTypeName));
                sb.AppendLine("            }");
                sb.AppendLine("        }");
                sb.AppendLine();

                sb.AppendLine(string.Format(
                    "        private async global::System.Threading.Tasks.ValueTask<{0}> __SendWithActivity({1} request, global::System.Threading.CancellationToken ct)",
                    handler.ResponseTypeName, handler.RequestTypeName));
                sb.AppendLine("        {");
                sb.AppendLine("            using var __activity = _activitySource.StartActivity(\"mediator.send\");");
                sb.AppendLine(string.Format("            __activity?.SetTag(\"request.type\", \"{0}\");", requestSimpleName));
                sb.AppendLine("            try");
                sb.AppendLine("            {");
                if (chain is null)
                {
                    sb.AppendLine("                " + resolveHandler);
                    sb.AppendLine("                return await handler.Handle(request, ct).ConfigureAwait(false);");
                }
                else
                {
                    sb.AppendLine(string.Format("                return await {0}.ConfigureAwait(false);", chain));
                }

                sb.AppendLine("            }");
                EmitSpanErrorCatch(sb, exceptionDescription);
                sb.AppendLine("        }");
                sb.AppendLine();
            }

            // Publish resolves compile-time handlers leniently (GetService, not
            // GetRequiredService) and then enumerates INotificationHandler<T> from DI. The
            // enumeration is what reaches handlers this compilation cannot see: those emitted by
            // another source generator, and those registered by interface rather than by concrete
            // type — which is how ZeroAlloc.Saga registers (ZeroAlloc.Saga#127).
            //
            // It runs unconditionally rather than only when no compile-time handler exists.
            // Gating it would reopen the silent no-op the issue describes: a host declaring its
            // own handler would close the gate and skip the saga without error. The measured cost
            // of an enumeration that finds nothing is ~30ns and zero allocation — MS DI returns
            // Array.Empty<T>() — so correctness wins. See
            // tests/ZeroAlloc.Mediator.Benchmarks.Dispatch/RESULTS.md.
            foreach (var target in publishableNotifications)
            {
                var notificationType = target.NotificationTypeName;
                var allHandlers = target.Handlers;
                var isParallel = target.IsParallel;
                var notificationSimpleName = GetSimpleTypeName(notificationType);

                sb.AppendLine(string.Format(
                    "        public async global::System.Threading.Tasks.ValueTask Publish({0} notification, global::System.Threading.CancellationToken ct)",
                    notificationType));
                sb.AppendLine("        {");
                sb.AppendLine("            using var __activity = _activitySource.StartActivity(\"mediator.publish\");");
                sb.AppendLine(string.Format("            __activity?.SetTag(\"notification.type\", \"{0}\");", notificationSimpleName));
                sb.AppendLine("            try");
                sb.AppendLine("            {");

                // Resolve each compile-time handler first, so source order is preserved for
                // consumers who registered by concrete type (the pre-fix behaviour).
                for (var i = 0; i < allHandlers.Count; i++)
                {
                    sb.AppendLine(string.Format(
                        "                var __h{0} = global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<{1}>(_services);",
                        i, allHandlers[i].HandlerTypeName));
                }

                // __dispatched only exists to feed the no-handler guard, which is emitted only
                // when this compilation knows of a handler. Declaring it otherwise would leave an
                // unread local in the generated source.
                var tracksDispatch = allHandlers.Count > 0;
                if (tracksDispatch)
                {
                    sb.AppendLine("                var __dispatched = false;");
                }

                if (isParallel)
                {
                    // Only handlers that did not complete successfully reach Task.WhenAll, so a
                    // publish whose handlers all complete synchronously allocates nothing.
                    var capacity = allHandlers.Count + 4;
                    sb.AppendLine("                global::System.Threading.Tasks.Task[]? __pending = null;");
                    sb.AppendLine("                var __pendingCount = 0;");
                    for (var i = 0; i < allHandlers.Count; i++)
                    {
                        sb.AppendLine(string.Format(
                            "                if (__h{0} is not null) {{ __dispatched = true; __TrackParallelHandler(__h{0}.Handle({1}, ct), ref __pending, ref __pendingCount, {2}); }}",
                            i, NotificationArgument(allHandlers[i]), capacity));
                    }
                    EmitInterfaceEnumeration(sb, notificationType, allHandlers, parallel: true, tracksDispatch: tracksDispatch);
                    EmitNoHandlerGuard(sb, notificationType, allHandlers, "!__dispatched");
                    sb.AppendLine("                if (__pending is not null)");
                    sb.AppendLine("                    await global::System.Threading.Tasks.Task.WhenAll(__PendingTasks(__pending, __pendingCount)).ConfigureAwait(false);");
                }
                else
                {
                    for (var i = 0; i < allHandlers.Count; i++)
                    {
                        sb.AppendLine(string.Format(
                            "                if (__h{0} is not null) {{ __dispatched = true; await __h{0}.Handle({1}, ct).ConfigureAwait(false); }}",
                            i, NotificationArgument(allHandlers[i])));
                    }
                    EmitInterfaceEnumeration(sb, notificationType, allHandlers, parallel: false, tracksDispatch: tracksDispatch);
                    EmitNoHandlerGuard(sb, notificationType, allHandlers, "!__dispatched");
                }

                sb.AppendLine("            }");
                EmitSpanErrorCatch(sb, exceptionDescription);
                sb.AppendLine("        }");
                sb.AppendLine();
            }

            if (publishableNotifications.Any(t => t.IsParallel))
                EmitParallelPublishHelpers(sb);

            foreach (var handler in streamHandlers)
            {
                sb.AppendLine(string.Format(
                    "        public global::System.Collections.Generic.IAsyncEnumerable<{0}> CreateStream({1} request, global::System.Threading.CancellationToken ct)",
                    handler.ResponseTypeName, handler.RequestTypeName));
                sb.AppendLine("        {");
                var handlerExpression = string.Format(
                    "global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<{0}>(_services)",
                    handler.HandlerTypeName);
                var streamChecks = GetStreamChecks(pipelineBehaviors, behaviorServices, handler.RequestTypeName);
                EmitStreamSpanBody(sb, GetSimpleTypeName(handler.RequestTypeName), handlerExpression, streamChecks, exceptionDescription);
                sb.AppendLine("        }");
                sb.AppendLine();
                EmitCheckedStreamIterator(sb, handler, streamChecks, "_services", isStatic: false);
            }

            sb.AppendLine("    }");
        }

        // What a static dispatch uses when no factory is registered. A stateless handler is
        // shared through its cached instance, see EmitHandlerInstanceCaches; any other handler with a
        // parameterless constructor is created per call, so its state never leaks between calls.
        private static string GetFallbackExpression(string handlerTypeName, bool hasParameterlessConstructor, bool isAbstract, bool isStateless)
        {
            if (IsCached(hasParameterlessConstructor, isAbstract, isStateless))
                return string.Format("({0} ?? {1}())", GetInstanceFieldName(handlerTypeName), GetInstanceCreateMethodName(handlerTypeName));

            return hasParameterlessConstructor
                ? string.Format("new {0}()", handlerTypeName)
                : string.Format(
                    "throw new global::System.InvalidOperationException(\"No factory registered for {0}. Inject IMediator (services.AddMediator()) or call Mediator.Configure(c => c.SetFactory<{0}>(() => new {0}(...))).\")",
                    handlerTypeName);
        }

        private static string GetSimpleTypeName(string fullyQualifiedName)
        {
            var name = fullyQualifiedName;
            if (name.StartsWith("global::"))
            {
                name = name.Substring("global::".Length);
            }

            var lastDot = name.LastIndexOf('.');
            if (lastDot >= 0)
            {
                name = name.Substring(lastDot + 1);
            }

            return name;
        }

        private static string GetFactoryFieldName(string handlerTypeName)
        {
            // Convert "global::TestApp.PingHandler" to "_pingHandlerFactory"
            var simpleName = GetSimpleTypeName(handlerTypeName);
            return "_" + char.ToLowerInvariant(simpleName[0]) + simpleName.Substring(1) + "Factory";
        }

        // A handler the static Mediator shares instead of creating per call: one it can construct
        // itself and that holds no instance state.
        private static bool IsCached(bool hasParameterlessConstructor, bool isAbstract, bool isStateless)
            => hasParameterlessConstructor && !isAbstract && isStateless;

        private static string GetInstanceFieldName(string handlerTypeName)
        {
            // Convert "global::TestApp.PingHandler" to "_pingHandlerInstance"
            return "_" + SanitizeFieldName(handlerTypeName) + "Instance";
        }

        private static string GetInstanceCreateMethodName(string handlerTypeName)
        {
            // Convert "global::TestApp.PingHandler" to "__CreatePingHandlerInstance"
            return "__Create" + GetSimpleTypeName(handlerTypeName) + "Instance";
        }

        private static string SanitizeFieldName(string handlerTypeName)
        {
            var simpleName = GetSimpleTypeName(handlerTypeName);
            return char.ToLowerInvariant(simpleName[0]) + simpleName.Substring(1);
        }
    }
}
