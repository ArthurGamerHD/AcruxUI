using System;

namespace Acrux.Core
{
    /// <summary>
    /// A member renamed in C# after release to make room for Avalonia's member of its old name (an event, usually). The
    /// toolkit keeps serving its old ids (its call or accessors and, for a virtual, its hook) under <see cref="Name"/>, so mods built
    /// with an older ClientApi still connect and work; the current ClientApi leaves it out, so mods built against it use
    /// the Avalonia member instead.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
    internal sealed class LegacyBridgeAttribute : Attribute
    {
        public LegacyBridgeAttribute(string name)
        {
            Name = name;
        }

        /// <summary>The member's name when it was released: the name its ids carry.</summary>
        public string Name { get; }
    }
}
