#nullable enable
using System;

namespace ZeroAlloc.Mediator.Generator
{
    /// <summary>
    /// Which request-settings registries the referenced bridge packages offer, read once per
    /// compilation so an unrelated edit leaves the emitted source cached.
    /// </summary>
    internal readonly struct SettingsRegistries : IEquatable<SettingsRegistries>
    {
        public SettingsRegistries(bool resilience, bool cache)
        {
            Resilience = resilience;
            Cache = cache;
        }

        /// <summary>Whether ZeroAlloc.Mediator.Resilience has <c>ResilienceRequestSettings</c>.</summary>
        public bool Resilience { get; }

        /// <summary>Whether ZeroAlloc.Mediator.Cache has <c>CacheRequestSettings</c>.</summary>
        public bool Cache { get; }

        /// <summary>Whether any registry is there, so the registration is emitted.</summary>
        public bool Any => Resilience || Cache;

        public bool Equals(SettingsRegistries other) => Resilience == other.Resilience && Cache == other.Cache;

        public override bool Equals(object? obj) => obj is SettingsRegistries other && Equals(other);

        public override int GetHashCode() => (Resilience ? 1 : 0) | (Cache ? 2 : 0);
    }
}
