using System;
using System.Collections.Generic;
using LcdEyeTrackingApi;
using Sandbox.Game.Components;
using Sandbox.Game.GameSystems.TextSurfaceScripts;
using Sandbox.ModAPI;
using VRage.Game.GUI.TextPanel;
using VRage.ModAPI;
using VRageMath;
using IMyCubeBlock = VRage.Game.ModAPI.Ingame.IMyCubeBlock;
using IMyTextSurface = Sandbox.ModAPI.Ingame.IMyTextSurface;

namespace Acrux.Lcd
{
    /// <summary>
    /// The Render Proxy surface script: shows the part of a host panel's frame that lies at this panel's offset and
    /// forwards the pointer there. Any surface script that publishes through <see cref="LcdRenderProxyHost"/> can host.
    /// </summary>
    [MyTextSurfaceScript(ID, TITLE)]
    internal sealed class RenderProxySurfaceScript : MyTextSurfaceScriptBase
    {
        public const string ID = "Acrux_RenderProxy";
        const string TITLE = "Render Proxy";

        enum Status
        {
            None,
            Linked,
            NotTextPanel,
            NotLinked,
            Resolution,
            UnsupportedHost
        }

        readonly List<MySprite> _sprites = new List<MySprite>();
        LcdSurfaceLayers _statusBackground;
        RenderProxyHostCore _host;
        Vector2 _hostOffset;
        Status _status;
        Status _shownStatus;
        long _trackerHandle;
        long _forwardHandle;
        int _initialAutoAdjustAttempts;
        bool _disposed;

        const int INITIAL_AUTO_ADJUST_ATTEMPTS = 10;

        public RenderProxySurfaceScript(IMyTextSurface surface, IMyCubeBlock block, Vector2 size)
            : base(surface, block, size)
        {
            RenderProxySession.RunOnGameThread(ScheduleInitialAutoAdjust);
        }

        public override ScriptUpdate NeedsUpdate => ScriptUpdate.Update10;

        IMyTextPanel Panel => m_block as IMyTextPanel;

        /// <summary>Where this panel's area starts in the host's texture coordinates, relative to the host's own area.</summary>
        internal Vector2 HostOffset => _hostOffset;

        public override void Run()
        {
            if (_disposed)
                return;
            Resolve();
            if (_status != Status.Linked && _status != _shownStatus)
                DrawStatus();
            _shownStatus = _status;
        }

        public override void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Detach();
            UnregisterPointer();
            base.Dispose();
        }

        void Resolve()
        {
            IMyTextPanel panel = Panel;
            if (panel == null)
            {
                Unlink(Status.NotTextPanel);
                return;
            }

            RenderProxySettings settings = RenderProxySettingsStore.Get(panel);
            IMyTextPanel hostPanel = RenderProxyLayout.GetHostPanel(panel, settings.HostId);
            if (hostPanel == null)
            {
                Unlink(Status.NotLinked);
                return;
            }
            if (!RenderProxyLayout.SameResolution(hostPanel.TextureSize, m_surface.TextureSize))
            {
                Unlink(Status.Resolution);
                return;
            }

            int hostRotation = RenderProxyLayout.GetRotationIndex(hostPanel);
            // Each rotation of a panel has its own script; the proxy follows the host's so both draw the same way up.
            if (settings.AutoAdjust && RenderProxyLayout.GetRotationIndex(panel) != hostRotation)
            {
                Unlink(Status.NotLinked);
                RenderProxyLayout.SetRotationIndex(panel, hostRotation);
                return;
            }

            RenderProxyHostCore host = RenderProxyRegistry.Find(hostPanel.EntityId, hostRotation);
            if (host == null)
            {
                Unlink(Status.UnsupportedHost);
                return;
            }

            Vector2 offset = RenderProxyLayout.GetPixelOffset(m_surface, settings.OffsetX, settings.OffsetY);
            if (!ReferenceEquals(host, _host))
            {
                Detach();
                _hostOffset = offset;
                _host = host;
                host.Attach(this);
            }
            else if (offset != _hostOffset)
            {
                _hostOffset = offset;
                host.ProxyMoved();
            }
            _status = Status.Linked;
            UpdatePointer(hostPanel.EntityId, hostRotation);
        }

        void Unlink(Status status)
        {
            Detach();
            UnregisterPointer();
            _status = status;
        }

        void Detach()
        {
            RenderProxyHostCore host = _host;
            _host = null;
            if (host != null)
                host.Detach(this);
        }

        internal void HostLost(RenderProxyHostCore host)
        {
            if (!ReferenceEquals(host, _host))
                return;
            _host = null;
            _status = Status.UnsupportedHost;
            _shownStatus = Status.None;
        }

        internal void ShowHostFrame(List<MySprite> frame)
        {
            if (_disposed || m_surface == null)
                return;
            Vector2 texture = m_surface.TextureSize;
            Vector2 offset = _hostOffset;
            _sprites.Clear();
            for (int i = 0; i < frame.Count; i++)
            {
                MySprite sprite = frame[i];
                if (sprite.Position.HasValue)
                    sprite.Position = sprite.Position.Value - offset;
                if (sprite.Type == SpriteType.TEXTURE && OutsideTexture(sprite, texture))
                    continue;
                _sprites.Add(sprite);
            }
            Upload(_sprites);
            _sprites.Clear();
            _shownStatus = Status.Linked;
        }

        // A text panel uploads DrawFrame's sprites only every 10th frame; the host publishes as often as it renders
        // (60 fps while the pointer moves), so the frame goes to the panel's texture right away. DrawFrame still gets
        // it, so the game redraws it when the panel comes back into range.
        void Upload(List<MySprite> sprites)
        {
            using (MySpriteDrawFrame drawFrame = m_surface.DrawFrame())
                drawFrame.AddRange(sprites);
            var block = m_block as VRage.Game.ModAPI.IMyCubeBlock;
            var render = block == null ? null : block.Render as MyRenderComponentScreenAreas;
            // A world saved with this script selects it while the block initializes, before it is in the scene and
            // its screen areas exist: DrawFrame has the sprites, and the game draws them once the panel is up.
            if (render == null || !block.InScene)
                return;
            Vector2 surface = m_surface.SurfaceSize;
            Vector2 aspect = surface.X > surface.Y
                ? new Vector2(1f, surface.Y / surface.X)
                : new Vector2(surface.X / surface.Y, 1f);
            render.RenderSpritesToTexture(RenderProxyLayout.GetRotationIndex(block), sprites,
                (Vector2I)m_surface.TextureSize, aspect, m_surface.ScriptBackgroundColor, m_surface.BackgroundAlpha);
        }

        // A host frame covers every proxy; textures wholly on other panels are dropped. Text cannot be measured here and
        // is kept, the game clips it.
        static bool OutsideTexture(MySprite sprite, Vector2 texture)
        {
            if (!sprite.Position.HasValue || !sprite.Size.HasValue)
                return false;
            Vector2 size = sprite.Size.Value;
            Vector2 center = sprite.Position.Value;
            if (sprite.Alignment == TextAlignment.LEFT)
                center.X += size.X * 0.5f;
            else if (sprite.Alignment == TextAlignment.RIGHT)
                center.X -= size.X * 0.5f;
            float radius = size.Length() * 0.5f;
            return center.X + radius < 0f || center.Y + radius < 0f ||
                   center.X - radius > texture.X || center.Y - radius > texture.Y;
        }

        static readonly Color ErrorColor = new Color(96, 32, 32);
        static readonly Color WarningColor = new Color(224, 160, 16);
        const float TITLE_BAR_HEIGHT = 40f;

        // The LCD mod's message screen: its tiled background, the panel's name as the title, and an icon over the
        // message, both with a shadow.
        void DrawStatus()
        {
            if (m_surface == null)
                return;
            string message;
            string icon;
            Color color;
            switch (_status)
            {
                case Status.NotTextPanel:
                    message = "Unsupported Screen";
                    icon = "Cross";
                    color = ErrorColor;
                    break;
                case Status.Resolution:
                    message = "Unsupported resolution";
                    icon = "Acrux_Resolution";
                    color = WarningColor;
                    break;
                case Status.UnsupportedHost:
                    message = "Unsupported script";
                    icon = "Cross";
                    color = ErrorColor;
                    break;
                default:
                    message = "Screen Not Linked";
                    icon = "Acrux_Warning";
                    color = WarningColor;
                    break;
            }

            Vector2 texture = m_surface.TextureSize;
            Vector2 visible = m_surface.SurfaceSize;
            var viewBox = new RectangleF((texture - visible) * 0.5f, visible);
            float scale = Math.Max(0.25f, Math.Min(visible.X, visible.Y) / 512f);

            _sprites.Clear();
            if (_statusBackground == null)
                _statusBackground = new LcdSurfaceLayers(m_surface);
            _statusBackground.PrepareBackground(new Color(m_surface.ScriptBackgroundColor, 0.66f), viewBox);
            _statusBackground.DrawBackground(_sprites);

            var terminal = m_block as IMyTerminalBlock;
            if (terminal != null && !string.IsNullOrEmpty(terminal.CustomName))
            {
                AddShadowed(new MySprite(SpriteType.TEXT, terminal.CustomName,
                    viewBox.Position + new Vector2(12f, 4f) * scale, null, m_surface.ScriptForegroundColor, "White",
                    TextAlignment.LEFT, 1.1f * scale), 2f * scale);
            }

            float top = viewBox.Y + TITLE_BAR_HEIGHT * scale;
            float height = Math.Max(0f, viewBox.Bottom - top);
            var center = new Vector2(viewBox.Center.X, top + height * 0.45f);
            float iconSize = Math.Min(viewBox.Width, height) * 0.4f * 0.9f;
            AddShadowed(new MySprite(SpriteType.TEXTURE, icon, center, new Vector2(iconSize), color, null,
                TextAlignment.CENTER), 2f * scale);
            AddShadowed(new MySprite(SpriteType.TEXT, message, new Vector2(center.X, center.Y + iconSize * 0.5f), null,
                color, "White", TextAlignment.CENTER, scale), 2f * scale);

            Upload(_sprites);
            _sprites.Clear();
        }

        void AddShadowed(MySprite sprite, float offset)
        {
            Color color = sprite.Color ?? Color.White;
            MySprite shadow = sprite;
            shadow.Position = sprite.Position + new Vector2(offset);
            shadow.Color = new Color((byte)(color.R / 5), (byte)(color.G / 5), (byte)(color.B / 5), color.A);
            _sprites.Add(shadow);
            _sprites.Add(sprite);
        }

        // ---- Pointer: the proxy is tracked like any surface and hands what it gets to the host's registration ----

        void UpdatePointer(long hostBlockId, int hostRotation)
        {
            ScreenTracker tracker = EyeTrackingSession.Tracker;
            if (tracker == null || MyAPIGateway.Utilities == null || MyAPIGateway.Utilities.IsDedicated)
                return;
            _forwardHandle = tracker.FindHandle(hostBlockId, hostRotation);
            if (_forwardHandle == 0L)
            {
                UnregisterPointer();
                return;
            }
            if (_trackerHandle == 0L)
            {
                var block = m_block as VRage.Game.ModAPI.IMyCubeBlock;
                var surface = m_surface as Sandbox.ModAPI.IMyTextSurface;
                if (block == null || surface == null)
                    return;
                _trackerHandle = tracker.Register(block, surface, OnPointerMoved, OnPointerLeft, OnPointerButton,
                    OnPointerScrolled, OnPointerCaptureLost, 0L);
            }
            // Sharing the host's capture group keeps a held button with the host while the pointer crosses panels.
            tracker.SetCaptureGroup(_trackerHandle, tracker.GetCaptureGroup(_forwardHandle));
            // And the proxy takes input exactly when the host does (hold Alt when seated, the host's heartbeat).
            tracker.SetGate(_trackerHandle, _forwardHandle);
        }

        void UnregisterPointer()
        {
            ScreenTracker tracker = EyeTrackingSession.Tracker;
            if (_trackerHandle != 0L && tracker != null)
                tracker.Unregister(_trackerHandle);
            _trackerHandle = 0L;
            _forwardHandle = 0L;
        }

        void OnPointerMoved(Vector2 point)
        {
            ScreenTracker tracker = EyeTrackingSession.Tracker;
            if (tracker != null && _forwardHandle != 0L)
                tracker.ForwardMoved(_forwardHandle, point + _hostOffset);
        }

        void OnPointerLeft()
        {
            ScreenTracker tracker = EyeTrackingSession.Tracker;
            if (tracker != null && _forwardHandle != 0L)
                tracker.ForwardLeft(_forwardHandle);
        }

        void OnPointerButton(int button, bool pressed)
        {
            ScreenTracker tracker = EyeTrackingSession.Tracker;
            if (tracker != null && _forwardHandle != 0L)
                tracker.ForwardButton(_forwardHandle, button, pressed);
        }

        void OnPointerScrolled(int delta)
        {
            ScreenTracker tracker = EyeTrackingSession.Tracker;
            if (tracker != null && _forwardHandle != 0L)
                tracker.ForwardScrolled(_forwardHandle, delta);
        }

        void OnPointerCaptureLost()
        {
            ScreenTracker tracker = EyeTrackingSession.Tracker;
            if (tracker != null && _forwardHandle != 0L)
                tracker.ForwardCaptureLost(_forwardHandle);
        }

        // ---- Auto adjust: a new proxy places itself from where it sits next to its host ----

        void ScheduleInitialAutoAdjust()
        {
            IMyTextPanel panel = Panel;
            if (_disposed || panel == null || panel.MarkedForClose)
                return;
            RenderProxySettings settings = RenderProxySettingsStore.Get(panel);
            if (!settings.AutoAdjust || settings.HostId == 0L)
                return;
            if (RenderProxyLayout.TryApplyAutoOffset(panel, false))
                return;
            // The host or the grid may still be loading.
            if (++_initialAutoAdjustAttempts < INITIAL_AUTO_ADJUST_ATTEMPTS)
                RenderProxySession.RunNextFrame(ScheduleInitialAutoAdjust);
        }
    }
}
