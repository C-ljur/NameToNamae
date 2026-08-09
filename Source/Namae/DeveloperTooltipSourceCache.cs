using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Namae
{
    internal sealed class DeveloperTooltipSourceCache
    {
        internal readonly struct Resolution
        {
            internal readonly MethodInfo SourceMethod;
            internal readonly string TranslationKey;

            internal Resolution(MethodInfo sourceMethod, string translationKey)
            {
                SourceMethod = sourceMethod;
                TranslationKey = translationKey;
            }
        }

        private readonly Dictionary<Identity, Resolution> sources =
            new Dictionary<Identity, Resolution>();

        internal Resolution Resolve(int slot, string tooltip, object icon,
            MethodInfo knownSourceMethod, string knownTranslationKey,
            Func<MethodInfo> sourceResolver,
            Func<string, MethodInfo, string> keyResolver,
            out bool added)
        {
            var identity = new Identity(slot, tooltip, icon);
            if (sources.TryGetValue(identity, out Resolution resolution))
            {
                added = false;
                return resolution;
            }

            MethodInfo source = knownTranslationKey == null
                ? sourceResolver()
                : knownSourceMethod;
            string key = knownTranslationKey ?? keyResolver(tooltip, source);
            resolution = new Resolution(source, key);
            sources.Add(identity, resolution);
            added = true;
            return resolution;
        }

        private readonly struct Identity : IEquatable<Identity>
        {
            private readonly int slot;
            private readonly string tooltip;
            private readonly object icon;

            internal Identity(int slot, string tooltip, object icon)
            {
                this.slot = slot;
                this.tooltip = tooltip;
                this.icon = icon;
            }

            public bool Equals(Identity other)
            {
                return slot == other.slot
                    && string.Equals(tooltip, other.tooltip, StringComparison.Ordinal)
                    && ReferenceEquals(icon, other.icon);
            }

            public override bool Equals(object obj)
            {
                return obj is Identity other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = slot;
                    hash = (hash * 397) ^ (tooltip == null
                        ? 0
                        : StringComparer.Ordinal.GetHashCode(tooltip));
                    hash = (hash * 397) ^ (icon == null
                        ? 0
                        : RuntimeHelpers.GetHashCode(icon));
                    return hash;
                }
            }
        }
    }
}
