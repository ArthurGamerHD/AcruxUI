using System;
using System.Collections.Generic;

namespace Acrux.Core.PropertySystem
{
    /// <summary>
    /// Runtime catalog populated directly by StyledProperty.Register. Style-owning
    /// controls use explicit static constructors so the CLR initializes their property
    /// fields before the first instance is created.
    /// </summary>
    public static class StyledPropertyCatalog
    {
        static readonly List<IStyledProperty> Properties = new List<IStyledProperty>();
        static readonly List<KeyValuePair<string, IStyledProperty>> Aliases =
            new List<KeyValuePair<string, IStyledProperty>>();

        internal static event Action<IStyledProperty> Registered;

        internal static event Action<IStyledProperty, string> AliasRegistered;

        internal static IList<KeyValuePair<string, IStyledProperty>> AliasSnapshot()
        {
            lock (Properties)
                return new List<KeyValuePair<string, IStyledProperty>>(Aliases);
        }

        // A second name for a property already registered, as Avalonia's names beside Acrux's own: style setters
        // may use either.
        internal static void RegisterAlias(IStyledProperty property, string alias)
        {
            if (property == null || string.IsNullOrWhiteSpace(alias))
                return;
            lock (Properties)
                Aliases.Add(new KeyValuePair<string, IStyledProperty>(alias, property));
            Action<IStyledProperty, string> registered = AliasRegistered;
            if (registered != null)
                registered(property, alias);
        }

        internal static IList<IStyledProperty> Snapshot()
        {
            lock (Properties)
                return new List<IStyledProperty>(Properties);
        }

        internal static void Register(IStyledProperty property)
        {
            if (property == null)
                return;
            lock (Properties)
            {
                if (Properties.Contains(property))
                    return;
                Properties.Add(property);
            }
            Action<IStyledProperty> registered = Registered;
            if (registered != null)
                registered(property);
        }
    }
}
