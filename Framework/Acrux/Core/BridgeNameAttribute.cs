using System;

namespace Acrux.Core
{
    /// <summary>
    /// The name a mirrored type has on the bridge (its members' delegate-table keys, the wrapper factory key and the
    /// name the toolkit reports for its objects) when that differs from its C# name. Lets a type be renamed in C#
    /// without changing the keys released clients call. Read by the mirror generator by name.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Struct)]
    internal sealed class BridgeNameAttribute : Attribute
    {
        public BridgeNameAttribute(string fullName)
        {
            FullName = fullName;
        }

        public string FullName { get; }
    }
}
