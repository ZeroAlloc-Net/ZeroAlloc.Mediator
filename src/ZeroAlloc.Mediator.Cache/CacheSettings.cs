namespace ZeroAlloc.Mediator.Cache;

// Per-TRequest type: the settings the generated code registered, then a static read per call.
internal static class CacheSettings<TRequest>
{
    private static RequestCacheSettings? s_current;

    // Null until the generated code registered the type. Every generated Send that runs a
    // pipeline registers its assembly's request types first, so null means the generator that
    // compiled the dispatch is older than this package and did not emit the registration.
    internal static RequestCacheSettings? Current => Volatile.Read(ref s_current);

    internal static void Register(CacheResponseAttribute? attribute)
        => Interlocked.CompareExchange(
            ref s_current,
            attribute is null ? RequestCacheSettings.NotCached : new RequestCacheSettings(attribute),
            null);

    internal static InvalidOperationException NotRegistered() => new(
        $"No cache settings were registered for {typeof(TRequest).FullName}. The Mediator source generator " +
        "registers them for every request it dispatches; reference ZeroAlloc.Mediator.Generator from the same " +
        "release as ZeroAlloc.Mediator.Cache.");
}
