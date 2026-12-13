using System;
using System.Collections.Generic;
using LcdEyeTrackingApi.Geometry;
using Sandbox.Game.Components;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Interfaces;
using VRage;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRageMath;

namespace Acrux.Lcd
{
    /// <summary>Where proxy panels sit relative to their host, and setting them up from the grid.</summary>
    internal static class RenderProxyLayout
    {
        static readonly List<IMySlimBlock> Blocks = new List<IMySlimBlock>();

        public static bool IsProxyPanel(IMyTextPanel panel)
        {
            return panel != null && panel.ContentType == ContentType.SCRIPT &&
                   string.Equals(panel.Script, RenderProxySurfaceScript.ID, StringComparison.Ordinal);
        }

        /// <summary>The panel <paramref name="proxy"/> can mirror under <paramref name="hostId"/>, or null.</summary>
        public static IMyTextPanel GetHostPanel(IMyTextPanel proxy, long hostId)
        {
            if (proxy == null || hostId == 0L)
                return null;
            IMyEntity entity;
            if (!MyAPIGateway.Entities.TryGetEntityById(hostId, out entity))
                return null;
            var host = entity as IMyTextPanel;
            return IsHostCandidate(proxy, host) ? host : null;
        }

        public static bool IsHostCandidate(IMyTextPanel proxy, IMyTextPanel host)
        {
            return host != null && proxy != null && !host.MarkedForClose && !host.Closed &&
                   host.EntityId != proxy.EntityId && !IsProxyPanel(host);
        }

        public static bool SameResolution(Vector2 a, Vector2 b)
        {
            return Math.Abs(a.X - b.X) < 0.5f && Math.Abs(a.Y - b.Y) < 0.5f;
        }

        // Offsets count visible screen pages, not texture pages: a cropped panel (Sci-Fi LCD Panel 5x3: 512x512
        // texture, 512x310 shown) centres its visible area in the texture, so one step is one visible area.
        public static Vector2 GetPixelOffset(Sandbox.ModAPI.Ingame.IMyTextSurface surface, int x, int y)
        {
            Vector2 texture = surface.TextureSize;
            Vector2 visible = surface.SurfaceSize;
            if (visible.X <= 0f || visible.Y <= 0f)
                visible = texture;
            visible = Vector2.Min(visible, texture);
            return new Vector2(visible.X * x, visible.Y * y);
        }

        public static int GetRotationIndex(IMyCubeBlock block)
        {
            var panel = block as IMyTextPanel;
            if (panel == null)
                return 0;
            foreach (var component in panel.Components)
            {
                var lcd = component as IMyLcdSurfaceComponent;
                if (lcd != null)
                    return lcd.SelectedRotationIndex;
            }
            return 0;
        }

        public static bool SetRotationIndex(IMyTextPanel panel, int rotationIndex)
        {
            var property = panel == null ? null : panel.GetProperty("Rotate") as ITerminalProperty<float>;
            if (property == null)
                return false;
            rotationIndex = ((rotationIndex % 4) + 4) % 4;
            if (NormalizeRotationIndex(property.GetValue(panel)) == rotationIndex)
                return false;
            property.SetValue(panel, rotationIndex * 90f);
            return true;
        }

        static int NormalizeRotationIndex(float degrees)
        {
            int index = (int)Math.Round(degrees / 90f) % 4;
            return index < 0 ? index + 4 : index;
        }

        // ---- Auto offset ----

        sealed class HostFrame
        {
            public long HostId;
            public int HostRotation;
            public IMyCubeGrid Grid;
            public string Subtype;
            public Vector2 TextureSize;
            public Vector3I Right;
            public Vector3I Up;
            public Vector3I Forward;
            public Vector3D Center;
            public double StepX;
            public double StepY;
        }

        public static bool CanApplyAutoOffset(IMyTextPanel panel)
        {
            int x;
            int y;
            HostFrame frame;
            return TryCalculate(panel, out x, out y, out frame);
        }

        /// <summary>
        /// Sets the proxy's offset from where it sits beside its host. With <paramref name="cascade"/>, also makes
        /// every blank panel between the host and this one a proxy of the same host.
        /// </summary>
        public static bool TryApplyAutoOffset(IMyTextPanel panel, bool cascade)
        {
            int x;
            int y;
            HostFrame frame;
            if (!TryCalculate(panel, out x, out y, out frame))
                return false;
            RenderProxySettings settings = RenderProxySettingsStore.Get(panel);
            settings.OffsetX = x;
            settings.OffsetY = y;
            RenderProxySettingsStore.Set(panel, settings);
            if (cascade)
                Cascade(panel, frame, x, y);
            return true;
        }

        static bool TryCalculate(IMyTextPanel panel, out int x, out int y, out HostFrame frame)
        {
            x = 0;
            y = 0;
            frame = null;
            if (panel == null)
                return false;
            IMyTextPanel host = GetHostPanel(panel, RenderProxySettingsStore.Get(panel).HostId);
            if (host == null || host.CubeGrid == null || host.CubeGrid != panel.CubeGrid ||
                host.BlockDefinition.SubtypeName != panel.BlockDefinition.SubtypeName)
                return false;
            if (!TryCreateHostFrame(host, out frame))
                return false;
            return TryCalculateFor(panel, frame, out x, out y);
        }

        static bool TryCreateHostFrame(IMyTextPanel host, out HostFrame frame)
        {
            frame = null;
            int rotation = GetRotationIndex(host);
            Vector3I right;
            Vector3I up;
            Vector3I forward;
            Vector3D center;
            double stepX;
            double stepY;
            if (!TryGetScreenGridFrame(host, rotation, out right, out up, out forward, out center, out stepX,
                    out stepY))
                return false;
            frame = new HostFrame
            {
                HostId = host.EntityId,
                HostRotation = rotation,
                Grid = host.CubeGrid,
                Subtype = host.BlockDefinition.SubtypeName,
                TextureSize = host.TextureSize,
                Right = right,
                Up = up,
                Forward = forward,
                Center = center,
                StepX = stepX,
                StepY = stepY
            };
            return true;
        }

        static bool TryCalculateFor(IMyTextPanel panel, HostFrame frame, out int x, out int y)
        {
            x = 0;
            y = 0;
            if (panel == null || frame == null || panel.MarkedForClose || panel.CubeGrid != frame.Grid ||
                panel.BlockDefinition.SubtypeName != frame.Subtype || !SameResolution(panel.TextureSize, frame.TextureSize))
                return false;

            Vector3I right;
            Vector3I up;
            Vector3I forward;
            Vector3D center;
            double stepX;
            double stepY;
            // The proxy is measured as if it were turned like the host, which is how it will be turned.
            if (!TryGetScreenGridFrame(panel, frame.HostRotation, out right, out up, out forward, out center,
                    out stepX, out stepY))
                return false;
            if (right != frame.Right || up != frame.Up || forward != frame.Forward)
                return false;
            if (frame.StepX <= 0.05d || frame.StepY <= 0.05d || Math.Abs(stepX - frame.StepX) > 0.05d ||
                Math.Abs(stepY - frame.StepY) > 0.05d)
                return false;

            Vector3D delta = center - frame.Center;
            if (Math.Abs(Dot(delta, frame.Forward)) > 0.05d)
                return false;
            int xCells;
            int yCells;
            if (!TryRoundCells(Dot(delta, frame.Right) / frame.StepX, out xCells) ||
                !TryRoundCells(Dot(delta, -frame.Up) / frame.StepY, out yCells))
                return false;
            if (Math.Abs(xCells) > RenderProxySettings.MAX_OFFSET || Math.Abs(yCells) > RenderProxySettings.MAX_OFFSET)
                return false;
            x = xCells;
            y = yCells;
            return true;
        }

        static void Cascade(IMyTextPanel origin, HostFrame frame, int startX, int startY)
        {
            var targets = new List<MyTuple<IMyTextPanel, int, int, int>>();
            Blocks.Clear();
            frame.Grid.GetBlocks(Blocks);
            int minX = Math.Min(0, startX);
            int maxX = Math.Max(0, startX);
            int minY = Math.Min(0, startY);
            int maxY = Math.Max(0, startY);
            for (int i = 0; i < Blocks.Count; i++)
            {
                var panel = Blocks[i].FatBlock as IMyTextPanel;
                if (panel == null || panel.EntityId == origin.EntityId || panel.EntityId == frame.HostId ||
                    !IsBlankOrProxy(panel))
                    continue;
                int x;
                int y;
                if (!TryCalculateFor(panel, frame, out x, out y) || (x == 0 && y == 0) ||
                    x < minX || x > maxX || y < minY || y > maxY)
                    continue;
                targets.Add(new MyTuple<IMyTextPanel, int, int, int>(panel, x, y,
                    Math.Abs(x - startX) + Math.Abs(y - startY)));
            }
            Blocks.Clear();
            targets.Sort((a, b) =>
            {
                int distance = a.Item4.CompareTo(b.Item4);
                return distance != 0 ? distance : a.Item1.EntityId.CompareTo(b.Item1.EntityId);
            });
            // One panel per frame: each one switches script and rotation, which the game applies over a few updates.
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                int delay = i;
                RenderProxySession.RunAfterFrames(delay + 1,
                    () => ConfigureProxy(target.Item1, frame.HostId, target.Item2, target.Item3, frame.HostRotation));
            }
        }

        static bool IsBlankOrProxy(IMyTextPanel panel)
        {
            if (panel == null || panel.MarkedForClose)
                return false;
            if (panel.ContentType == ContentType.NONE)
                return true;
            string script = panel.Script;
            return panel.ContentType == ContentType.SCRIPT &&
                   (string.IsNullOrWhiteSpace(script) || string.Equals(script, "none", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(script, RenderProxySurfaceScript.ID, StringComparison.Ordinal));
        }

        static void ConfigureProxy(IMyTextPanel panel, long hostId, int x, int y, int hostRotation)
        {
            if (panel == null || panel.MarkedForClose || !IsBlankOrProxy(panel))
                return;
            RenderProxySettings settings = RenderProxySettingsStore.Get(panel);
            settings.HostId = hostId;
            settings.OffsetX = x;
            settings.OffsetY = y;
            RenderProxySettingsStore.Set(panel, settings);
            bool rotated = SetRotationIndex(panel, hostRotation);
            if (rotated)
                RenderProxySession.RunNextFrame(() => SelectProxyScript(panel));
            else
                SelectProxyScript(panel);
        }

        /// <summary>Shows the proxy script on <paramref name="panel"/>.</summary>
        public static void SelectProxyScript(IMyTextPanel panel)
        {
            if (panel == null || panel.MarkedForClose)
                return;
            if (panel.ContentType != ContentType.SCRIPT)
                panel.ContentType = ContentType.SCRIPT;
            if (!string.Equals(panel.Script, RenderProxySurfaceScript.ID, StringComparison.Ordinal))
                panel.Script = RenderProxySurfaceScript.ID;
        }

        static bool TryGetScreenGridFrame(IMyCubeBlock block, int surfaceIndex, out Vector3I right, out Vector3I up,
            out Vector3I forward, out Vector3D center, out double stepX, out double stepY)
        {
            right = Vector3I.Zero;
            up = Vector3I.Zero;
            forward = Vector3I.Zero;
            center = Vector3D.Zero;
            stepX = 1d;
            stepY = 1d;
            if (block == null || block.CubeGrid == null)
                return false;
            MatrixD screen;
            if (!ScreenAreaGeometry.TryGetScreenWorldMatrix(block, surfaceIndex, out screen))
                return false;
            MatrixD inverseGrid = MatrixD.Invert(block.CubeGrid.WorldMatrix);
            center = Vector3D.Transform(screen.Translation, inverseGrid) / block.CubeGrid.GridSize;
            if (!TryGetGridAxis(Vector3D.TransformNormal(screen.Right, inverseGrid), out right) ||
                !TryGetGridAxis(Vector3D.TransformNormal(screen.Up, inverseGrid), out up) ||
                !TryGetGridAxis(Vector3D.TransformNormal(screen.Forward, inverseGrid), out forward))
                return false;
            stepX = BlockSpan(block, right);
            stepY = BlockSpan(block, up);
            return stepX > 0.05d && stepY > 0.05d;
        }

        static double BlockSpan(IMyCubeBlock block, Vector3I axis)
        {
            IMySlimBlock slim = block.SlimBlock;
            if (slim == null)
                return 1d;
            Vector3I min = slim.Min;
            Vector3I max = slim.Max;
            if (axis.X != 0)
                return Math.Abs(max.X - min.X) + 1d;
            if (axis.Y != 0)
                return Math.Abs(max.Y - min.Y) + 1d;
            if (axis.Z != 0)
                return Math.Abs(max.Z - min.Z) + 1d;
            return 1d;
        }

        static bool TryGetGridAxis(Vector3D vector, out Vector3I axis)
        {
            axis = Vector3I.Zero;
            if (vector.LengthSquared() <= 1e-12d)
                return false;
            vector.Normalize();
            double ax = Math.Abs(vector.X);
            double ay = Math.Abs(vector.Y);
            double az = Math.Abs(vector.Z);
            if (ax >= ay && ax >= az)
                axis = new Vector3I(vector.X >= 0d ? 1 : -1, 0, 0);
            else if (ay >= ax && ay >= az)
                axis = new Vector3I(0, vector.Y >= 0d ? 1 : -1, 0);
            else
                axis = new Vector3I(0, 0, vector.Z >= 0d ? 1 : -1);
            return Math.Abs(Dot(vector, axis)) > 0.999d;
        }

        static bool TryRoundCells(double value, out int rounded)
        {
            rounded = (int)Math.Round(value);
            return Math.Abs(value - rounded) <= 0.05d;
        }

        static double Dot(Vector3D vector, Vector3I axis)
        {
            return vector.X * axis.X + vector.Y * axis.Y + vector.Z * axis.Z;
        }
    }
}
