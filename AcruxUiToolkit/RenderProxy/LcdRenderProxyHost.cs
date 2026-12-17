using System;
using Adk.Utils;
using System.Collections.Generic;
using LcdEyeTrackingApi;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI;
using VRage.Utils;
using VRageMath;
using IMyTextSurface = Sandbox.ModAPI.Ingame.IMyTextSurface;

namespace Acrux.Lcd
{
    /// <summary>
    /// Lets Render Proxy panels show parts of a surface's frame, so one app spans several LCD panels. The client
    /// that draws the surface creates one host per surface script, lays its UI out over
    /// <see cref="ExpandViewBox"/> (the surface plus every proxy around it) and hands each whole, unclipped
    /// frame to <see cref="Publish"/>. Proxies forward the pointer to the surface through the shared tracker, at
    /// the surface coordinates of the proxied area.
    /// </summary>
    public sealed class LcdRenderProxyHost : IDisposable
    {
        readonly RenderProxyHostCore _core;

        /// <summary>Starts hosting proxies for <paramref name="surface"/> of <paramref name="block"/>.</summary>
        public LcdRenderProxyHost(IMyCubeBlock block, IMyTextSurface surface)
        {
            if (block == null)
                throw new ArgumentNullException("block");
            if (surface == null)
                throw new ArgumentNullException("surface");
            _core = new RenderProxyHostCore(block, surface);
        }

        /// <summary>Whether any proxy shows part of this surface.</summary>
        public bool HasProxies => _core.HasProxies;

        /// <summary>Changes whenever a proxy joins, leaves or moves, so <see cref="ExpandViewBox"/> may differ.</summary>
        public int Version => _core.Version;

        /// <summary>
        /// Called on the game thread after <see cref="Version"/> changed: lay the UI out again over
        /// <see cref="ExpandViewBox"/> and render.
        /// </summary>
        public Action Changed
        {
            get { return _core.Changed; }
            set { _core.Changed = value; }
        }

        /// <summary>
        /// <paramref name="viewBox"/> (the surface's own area, in texture pixels) grown over every proxy. Lay the
        /// UI out over it; the parts outside the texture show on the proxies.
        /// </summary>
        public RectangleF ExpandViewBox(RectangleF viewBox)
        {
            return _core.ExpandViewBox(viewBox);
        }

        /// <summary>
        /// Hands the surface's frame (whole, before clipping it to the texture) to its proxies. Returns whether it
        /// differs from the last one; an unchanged frame is not sent again.
        /// </summary>
        public bool Publish(List<MySprite> frame)
        {
            return _core.Publish(frame);
        }

        /// <summary>Stops hosting; the proxies show that they are not linked.</summary>
        public void Dispose()
        {
            _core.Dispose();
        }
    }

    internal sealed class RenderProxyHostCore
    {
        readonly List<MySprite> _frame = new List<MySprite>();
        readonly List<RenderProxySurfaceScript> _proxies = new List<RenderProxySurfaceScript>();
        readonly List<RenderProxySurfaceScript> _notify = new List<RenderProxySurfaceScript>();
        bool _hasFrame;
        int _surfaceIndex = -1;
        int _version;

        public RenderProxyHostCore(IMyCubeBlock block, IMyTextSurface surface)
        {
            Block = block;
            Surface = surface;
            Rekey();
        }

        public IMyCubeBlock Block { get; }

        public IMyTextSurface Surface { get; }

        public int SurfaceIndex => _surfaceIndex;

        public bool IsDisposed { get; private set; }

        public int Version => _version;

        public Action Changed { get; set; }

        public bool HasProxies
        {
            get
            {
                lock (_proxies)
                    return _proxies.Count > 0;
            }
        }

        public RectangleF ExpandViewBox(RectangleF viewBox)
        {
            float minX = 0f;
            float minY = 0f;
            float maxX = 0f;
            float maxY = 0f;
            lock (_proxies)
            {
                for (int i = 0; i < _proxies.Count; i++)
                {
                    Vector2 offset = _proxies[i].HostOffset;
                    minX = Math.Min(minX, offset.X);
                    minY = Math.Min(minY, offset.Y);
                    maxX = Math.Max(maxX, offset.X);
                    maxY = Math.Max(maxY, offset.Y);
                }
            }
            return new RectangleF(viewBox.X + minX, viewBox.Y + minY, viewBox.Width + (maxX - minX),
                viewBox.Height + (maxY - minY));
        }

        public bool Publish(List<MySprite> frame)
        {
            if (IsDisposed || frame == null)
                return false;
            Rekey();
            lock (_proxies)
            {
                if (_proxies.Count == 0)
                {
                    _hasFrame = false;
                    return false;
                }
                if (_hasFrame && SameFrame(frame, _frame))
                    return false;
                _frame.Clear();
                _frame.AddRange(frame);
                _hasFrame = true;
                _notify.Clear();
                _notify.AddRange(_proxies);
            }
            for (int i = 0; i < _notify.Count; i++)
                _notify[i].ShowHostFrame(_frame);
            _notify.Clear();
            return true;
        }

        public void Dispose()
        {
            if (IsDisposed)
                return;
            IsDisposed = true;
            RenderProxyRegistry.Unregister(this);
            lock (_proxies)
            {
                _notify.Clear();
                _notify.AddRange(_proxies);
                _proxies.Clear();
                _frame.Clear();
                _hasFrame = false;
            }
            for (int i = 0; i < _notify.Count; i++)
                _notify[i].HostLost(this);
            _notify.Clear();
            Changed = null;
        }

        // A text panel's surface index is its selected rotation, which belongs to the script instance; it is read
        // again because the host may be created before the panel reports the rotation it was made for.
        void Rekey()
        {
            int index = ScreenTracker.ResolveSurfaceIndex(Block, Surface);
            if (index == _surfaceIndex || index < 0)
                return;
            _surfaceIndex = index;
            RenderProxyRegistry.Register(this);
        }

        public void Attach(RenderProxySurfaceScript proxy)
        {
            if (IsDisposed)
                return;
            bool hadFrame;
            lock (_proxies)
            {
                if (!_proxies.Contains(proxy))
                    _proxies.Add(proxy);
                hadFrame = _hasFrame;
            }
            // Until the host lays out again for the new proxy, the proxy shows what the host drew last.
            if (hadFrame)
                proxy.ShowHostFrame(_frame);
            RaiseChanged();
        }

        public void Detach(RenderProxySurfaceScript proxy)
        {
            bool removed;
            lock (_proxies)
            {
                removed = _proxies.Remove(proxy);
                if (_proxies.Count == 0)
                    _hasFrame = false;
            }
            if (removed && !IsDisposed)
                RaiseChanged();
        }

        public void ProxyMoved()
        {
            if (!IsDisposed)
                RaiseChanged();
        }

        void RaiseChanged()
        {
            _version++;
            // A frame published under the old layout would be skipped as unchanged after the new layout draws it.
            lock (_proxies)
                _hasFrame = false;
            RenderProxySession.RunOnGameThread(InvokeChanged);
        }

        void InvokeChanged()
        {
            var changed = Changed;
            if (changed == null || IsDisposed)
                return;
            try
            {
                changed();
            }
            catch (Exception error)
            {
                LogHelper.Log(MyLogSeverity.Error, "A render proxy host failed to relayout: " + error);
            }
        }

        static bool SameFrame(List<MySprite> left, List<MySprite> right)
        {
            if (left.Count != right.Count)
                return false;
            for (int i = 0; i < left.Count; i++)
            {
                MySprite a = left[i];
                MySprite b = right[i];
                if (a.Type != b.Type || a.Alignment != b.Alignment || a.RotationOrScale != b.RotationOrScale ||
                    a.Position != b.Position || a.Size != b.Size || a.Color != b.Color ||
                    !string.Equals(a.Data, b.Data, StringComparison.Ordinal) ||
                    !string.Equals(a.FontId, b.FontId, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }
    }

    /// <summary>Hosts by block and surface index (a text panel's rotation).</summary>
    internal static class RenderProxyRegistry
    {
        struct Key : IEquatable<Key>
        {
            public long Block;
            public int Surface;

            public bool Equals(Key other)
            {
                return Block == other.Block && Surface == other.Surface;
            }

            public override bool Equals(object obj)
            {
                return obj is Key && Equals((Key)obj);
            }

            public override int GetHashCode()
            {
                return Block.GetHashCode() * 397 ^ Surface;
            }
        }

        static readonly Dictionary<Key, RenderProxyHostCore> Hosts = new Dictionary<Key, RenderProxyHostCore>();
        static readonly Dictionary<RenderProxyHostCore, Key> Keys = new Dictionary<RenderProxyHostCore, Key>();
        static readonly object Lock = new object();

        public static void Register(RenderProxyHostCore host)
        {
            lock (Lock)
            {
                Key old;
                if (Keys.TryGetValue(host, out old))
                {
                    RenderProxyHostCore current;
                    if (Hosts.TryGetValue(old, out current) && ReferenceEquals(current, host))
                        Hosts.Remove(old);
                }
                var key = new Key { Block = host.Block.EntityId, Surface = host.SurfaceIndex };
                Keys[host] = key;
                Hosts[key] = host;
            }
        }

        public static void Unregister(RenderProxyHostCore host)
        {
            lock (Lock)
            {
                Key key;
                if (!Keys.TryGetValue(host, out key))
                    return;
                Keys.Remove(host);
                RenderProxyHostCore current;
                if (Hosts.TryGetValue(key, out current) && ReferenceEquals(current, host))
                    Hosts.Remove(key);
            }
        }

        public static RenderProxyHostCore Find(long blockId, int surfaceIndex)
        {
            lock (Lock)
            {
                RenderProxyHostCore host;
                if (!Hosts.TryGetValue(new Key { Block = blockId, Surface = surfaceIndex }, out host))
                    return null;
                if (host.IsDisposed || host.Block.MarkedForClose || host.Block.Closed)
                    return null;
                return host;
            }
        }

        public static void Clear()
        {
            lock (Lock)
            {
                Hosts.Clear();
                Keys.Clear();
            }
        }
    }
}
