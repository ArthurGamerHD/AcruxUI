using System;
using System.Collections.Generic;
using Acrux.Styling;

namespace Acrux.Toolkit.Server
{
    /// <summary>
    /// Hooks the Acrux UI Toolkit bridge installs so Acrux can use objects from other mods (data contexts that
    /// provide resources) and report problems without throwing.
    /// </summary>
    internal static class ExternalInterop
    {
        internal static Func<object, IResourceProvider> ResourceProviderAdapter;
        internal static Action<string> Warning;
        // Writes one line to the game log: (severity, message), the severity a MyLogSeverity name (Info, Warning, Error).
        internal static Action<string, string> Log;
        // Finds a texture key's file on the render thread and returns the work that reads its pixels (premultiplied RGBA,
        // at most the given side, from the largest mip that fits), which runs on a background thread; null when the key
        // is unknown. Lets a GradientBrush be re-encoded into an OpacityMask texture.
        internal static Func<string, int, Func<Acrux.Rendering.TexturePixels>> LoadTexturePixels;
        // Runs work on a background thread; null runs it inline.
        internal static Action<Action> RunInBackground;

        /// <summary>"Client &lt;client&gt;: &lt;message&gt;" at the given severity, for a problem Acrux found in one client's content.</summary>
        internal static void LogClient(string client, string severity, string message)
        {
            var log = Log;
            if (log != null)
                log(severity, "Client " + (string.IsNullOrEmpty(client) ? "unknown" : client) + ": " + message);
        }

        static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);

        internal static IResourceProvider AsResourceProvider(object value)
        {
            if (value == null)
                return null;
            var provider = value as IResourceProvider;
            if (provider != null)
                return provider;
            var adapter = ResourceProviderAdapter;
            return adapter == null ? null : adapter(value);
        }

        internal static void WarnOnce(string message)
        {
            lock (Warned)
                if (!Warned.Add(message))
                    return;
            var warning = Warning;
            if (warning != null)
                warning(message);
        }
    }
}
