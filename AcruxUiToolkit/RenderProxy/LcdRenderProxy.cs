using Sandbox.ModAPI;

namespace Acrux.Lcd
{
    /// <summary>
    /// The Render Proxy panels: LCD panels that each show part of a host panel's frame, so one app spans
    /// several panels. Settings are kept on the proxy panel and synced in multiplayer.
    /// </summary>
    public static class LcdRenderProxy
    {
        /// <summary>The surface script id of a proxy panel.</summary>
        public static string ScriptId => RenderProxySurfaceScript.ID;

        /// <summary>The largest offset, in screens, a proxy may have in each direction.</summary>
        public static int MaxOffset => RenderProxySettings.MAX_OFFSET;

        /// <summary>
        /// Makes <paramref name="panel"/> a proxy of the panel <paramref name="hostEntityId"/>, placed
        /// <paramref name="offsetX"/> screens to the right of it and <paramref name="offsetY"/> screens below it,
        /// and switches its script to the proxy. With <paramref name="autoAdjust"/> the proxy keeps the host's
        /// rotation and recalculates its offset from where it sits. False when <paramref name="panel"/> is null
        /// or closed.
        /// </summary>
        public static bool Configure(IMyTextPanel panel, long hostEntityId, int offsetX, int offsetY, bool autoAdjust)
        {
            if (panel == null || panel.MarkedForClose)
                return false;
            RenderProxySettingsStore.Set(panel, new RenderProxySettings
            {
                HostId = hostEntityId,
                OffsetX = offsetX,
                OffsetY = offsetY,
                AutoAdjust = autoAdjust
            });
            RenderProxyLayout.SelectProxyScript(panel);
            return true;
        }

        /// <summary>The host <paramref name="panel"/> mirrors, or 0.</summary>
        public static long GetHost(IMyTextPanel panel)
        {
            return panel == null ? 0L : RenderProxySettingsStore.Get(panel).HostId;
        }

        /// <summary>How many screens right of its host <paramref name="panel"/> sits.</summary>
        public static int GetOffsetX(IMyTextPanel panel)
        {
            return panel == null ? 0 : RenderProxySettingsStore.Get(panel).OffsetX;
        }

        /// <summary>How many screens below its host <paramref name="panel"/> sits.</summary>
        public static int GetOffsetY(IMyTextPanel panel)
        {
            return panel == null ? 0 : RenderProxySettingsStore.Get(panel).OffsetY;
        }

        /// <summary>Whether <paramref name="panel"/> follows its host's rotation and recalculates its offset.</summary>
        public static bool GetAutoAdjust(IMyTextPanel panel)
        {
            return panel == null || RenderProxySettingsStore.Get(panel).AutoAdjust;
        }
    }
}
