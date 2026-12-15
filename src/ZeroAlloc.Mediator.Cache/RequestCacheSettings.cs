namespace ZeroAlloc.Mediator.Cache;

// Whether one request type is cached, and how, as the generated code registered it.
internal sealed class RequestCacheSettings(CacheResponseAttribute? attribute)
{
    internal static readonly RequestCacheSettings NotCached = new(null);

    // Null for a request type without [CacheResponse].
    internal CacheResponseAttribute? Attribute { get; } = attribute;
}
