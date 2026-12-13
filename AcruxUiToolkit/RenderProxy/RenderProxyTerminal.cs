using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Interfaces.Terminal;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRage.Utils;
using VRageMath;

namespace Acrux.Lcd
{
    /// <summary>The proxy's terminal controls, shown on LCD panels that run the proxy script.</summary>
    internal sealed class RenderProxyTerminal : IDisposable
    {
        const string PREFIX = "Acrux_RenderProxy_";

        readonly List<IMyTerminalControl> _controls = new List<IMyTerminalControl>();
        readonly List<IMyCubeGrid> _grids = new List<IMyCubeGrid>();
        readonly List<IMySlimBlock> _blocks = new List<IMySlimBlock>();

        public RenderProxyTerminal()
        {
            var controls = MyAPIGateway.TerminalControls;

            var separator = controls.CreateControl<IMyTerminalControlSeparator, IMyTextPanel>(PREFIX + "Separator");
            separator.Visible = IsProxy;
            _controls.Add(separator);

            var label = controls.CreateControl<IMyTerminalControlLabel, IMyTextPanel>(PREFIX + "Label");
            label.Label = MyStringId.GetOrCompute("Render Proxy");
            label.Visible = IsProxy;
            _controls.Add(label);

            var host = controls.CreateControl<IMyTerminalControlListbox, IMyTextPanel>(PREFIX + "Host");
            host.Title = MyStringId.GetOrCompute("Host screen");
            host.Tooltip = MyStringId.GetOrCompute("The LCD panel this proxy shows part of.");
            host.VisibleRowsCount = 8;
            host.Multiselect = false;
            host.ListContent = ListHosts;
            host.ItemSelected = SelectHost;
            host.Visible = IsProxy;
            _controls.Add(host);

            _controls.Add(CreateOffsetSlider("OffsetX", "Offset X", "Screens to the right of the host (negative: left).",
                true));
            _controls.Add(CreateOffsetSlider("OffsetY", "Offset Y", "Screens below the host (negative: above).",
                false));

            var auto = controls.CreateControl<IMyTerminalControlOnOffSwitch, IMyTextPanel>(PREFIX + "AutoAdjust");
            auto.Title = MyStringId.GetOrCompute("Auto adjust");
            auto.Tooltip = MyStringId.GetOrCompute(
                "Follow the host's rotation and place this proxy from where it sits beside the host.");
            auto.OnText = MyStringId.GetOrCompute("On");
            auto.OffText = MyStringId.GetOrCompute("Off");
            auto.Getter = block => Settings(block).AutoAdjust;
            auto.Setter = (block, value) =>
            {
                RenderProxySettings settings = Settings(block);
                settings.AutoAdjust = value;
                Store(block, settings);
                if (value)
                    RenderProxyLayout.TryApplyAutoOffset(block as IMyTextPanel, false);
            };
            auto.Visible = IsProxy;
            _controls.Add(auto);

            var apply = controls.CreateControl<IMyTerminalControlButton, IMyTextPanel>(PREFIX + "AutoOffset");
            apply.Title = MyStringId.GetOrCompute("Auto offset");
            apply.Tooltip = MyStringId.GetOrCompute(
                "Set the offset from where this panel sits beside the host, and make the blank panels between them proxies too.");
            apply.Action = block =>
            {
                RenderProxyLayout.TryApplyAutoOffset(block as IMyTextPanel, true);
                Refresh();
            };
            apply.Enabled = block => RenderProxyLayout.CanApplyAutoOffset(block as IMyTextPanel);
            apply.Visible = IsProxy;
            _controls.Add(apply);

            controls.CustomControlGetter += AddControls;
        }

        public void Dispose()
        {
            MyAPIGateway.TerminalControls.CustomControlGetter -= AddControls;
            _controls.Clear();
        }

        void AddControls(IMyTerminalBlock block, List<IMyTerminalControl> controls)
        {
            if (block is IMyTextPanel)
                controls.AddRange(_controls);
        }

        IMyTerminalControl CreateOffsetSlider(string id, string title, string tooltip, bool horizontal)
        {
            var slider = MyAPIGateway.TerminalControls.CreateControl<IMyTerminalControlSlider, IMyTextPanel>(PREFIX + id);
            slider.Title = MyStringId.GetOrCompute(title);
            slider.Tooltip = MyStringId.GetOrCompute(tooltip);
            slider.SetLimits(-RenderProxySettings.MAX_OFFSET, RenderProxySettings.MAX_OFFSET);
            slider.Getter = block =>
            {
                RenderProxySettings settings = Settings(block);
                return horizontal ? settings.OffsetX : settings.OffsetY;
            };
            slider.Setter = (block, value) =>
            {
                RenderProxySettings settings = Settings(block);
                int offset = (int)Math.Round(value);
                if (horizontal)
                    settings.OffsetX = offset;
                else
                    settings.OffsetY = offset;
                Store(block, settings);
            };
            slider.Writer = (block, text) =>
            {
                RenderProxySettings settings = Settings(block);
                text.Append(horizontal ? settings.OffsetX : settings.OffsetY);
            };
            slider.Visible = IsProxy;
            return slider;
        }

        static bool IsProxy(IMyTerminalBlock block)
        {
            return RenderProxyLayout.IsProxyPanel(block as IMyTextPanel);
        }

        static RenderProxySettings Settings(IMyTerminalBlock block)
        {
            return RenderProxySettingsStore.Get(block);
        }

        void Store(IMyTerminalBlock block, RenderProxySettings settings)
        {
            if (RenderProxySettingsStore.Set(block, settings))
                Refresh();
        }

        void Refresh()
        {
            for (int i = 0; i < _controls.Count; i++)
                _controls[i].UpdateVisual();
        }

        void SelectHost(IMyTerminalBlock block, List<MyTerminalControlListBoxItem> selection)
        {
            long hostId = selection.Count > 0 && selection[0].UserData is long ? (long)selection[0].UserData : 0L;
            RenderProxySettings settings = Settings(block);
            settings.HostId = hostId;
            Store(block, settings);
            if (settings.AutoAdjust && hostId != 0L)
                RenderProxyLayout.TryApplyAutoOffset(block as IMyTextPanel, false);
        }

        void ListHosts(IMyTerminalBlock block, List<MyTerminalControlListBoxItem> items,
            List<MyTerminalControlListBoxItem> selected)
        {
            var panel = block as IMyTextPanel;
            if (panel == null)
                return;
            long current = Settings(block).HostId;
            var none = new MyTerminalControlListBoxItem(MyStringId.GetOrCompute("(none)"), MyStringId.NullOrEmpty, 0L);
            items.Add(none);
            if (current == 0L)
                selected.Add(none);

            _grids.Clear();
            if (panel.CubeGrid != null)
                MyAPIGateway.GridGroups.GetGroup(panel.CubeGrid, GridLinkTypeEnum.Logical, _grids);
            if (panel.CubeGrid != null && !_grids.Contains(panel.CubeGrid))
                _grids.Add(panel.CubeGrid);
            for (int g = 0; g < _grids.Count; g++)
            {
                _blocks.Clear();
                _grids[g].GetBlocks(_blocks);
                for (int i = 0; i < _blocks.Count; i++)
                {
                    var candidate = _blocks[i].FatBlock as IMyTextPanel;
                    if (!RenderProxyLayout.IsHostCandidate(panel, candidate) ||
                        !RenderProxyLayout.SameResolution(candidate.TextureSize, panel.TextureSize))
                        continue;
                    var item = new MyTerminalControlListBoxItem(MyStringId.GetOrCompute(candidate.CustomName),
                        MyStringId.GetOrCompute(candidate.CubeGrid.DisplayName), candidate.EntityId);
                    items.Add(item);
                    if (candidate.EntityId == current)
                        selected.Add(item);
                }
            }
            _blocks.Clear();
            _grids.Clear();
        }
    }
}
