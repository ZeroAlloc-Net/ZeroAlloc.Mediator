using System.ComponentModel;

namespace ZeroAlloc.Mediator.Cache;

/// <summary>
/// Takes the <see cref="CacheResponseAttribute"/> of each request type from the code the Mediator
/// source generator emits, so <see cref="CacheBehavior"/> reads no attributes at run time.
/// Not intended for direct use.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class CacheRequestSettings
{
    /// <summary>
    /// Registers the cache settings of <typeparamref name="TRequest"/>. The generated module
    /// initializer calls it once for every request type the assembly dispatches, with
    /// <see langword="null"/> for a type without the attribute. A later call for the same type is
    /// ignored.
    /// </summary>
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <param name="cacheResponse">The type's <see cref="CacheResponseAttribute"/>, or <see langword="null"/>.</param>
    public static void Register<TRequest>(CacheResponseAttribute? cacheResponse)
        => CacheSettings<TRequest>.Register(cacheResponse);
}
