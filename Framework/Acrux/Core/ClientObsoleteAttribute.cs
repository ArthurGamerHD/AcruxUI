using System;

namespace Acrux.Core
{
    /// <summary>
    /// A member kept for clients built against it, which a newer name (usually Avalonia's) replaces. The mirror
    /// generator marks the client's wrapper [Obsolete] and logs the first call a client makes. The toolkit's own source
    /// stays free of [Obsolete]: the game compiles it and would not honour a warning suppression.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Method | AttributeTargets.Field |
                    AttributeTargets.Event)]
    internal sealed class ClientObsoleteAttribute : Attribute
    {
        public ClientObsoleteAttribute(string message)
        {
            Message = message;
        }

        public string Message { get; }
    }
}
