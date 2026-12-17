using System;
using Adk.Utils;
using System.Collections.Generic;
using Sandbox.Common.ObjectBuilders;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.ModAPI;
using VRage.Game.ObjectBuilders;
using VRage.Game.ObjectBuilders.ComponentSystem;
using VRage.ModAPI;
using VRage.ObjectBuilders;
using VRage.Utils;
using VRageMath;

namespace Acrux.Dialogs
{
    // The game has no API to open its text editor on its own, so this spawns an invisible, unsynchronized cockpit at the
    // player and opens the window of its first screen (Cockpit.OpenWindow keeps it client-side). The screen area's
    // display name is the window's subtitle, so the shared cockpit definition is renamed while the window is open.
    [MySessionComponentDescriptor(MyUpdateOrder.BeforeSimulation)]
    internal sealed class NativeTextBoxSession : MySessionComponentBase
    {
        sealed class Request
        {
            public string Title;
            public string Subtitle;
            public string Text;
            public Action<string> Result;
            public bool ReadOnly;
            public string BaseScreen;
            public IMyCubeGrid Grid;
            public bool WasOpened;
        }

        static readonly MyDefinitionId CockpitId = new MyDefinitionId(typeof(MyObjectBuilder_Cockpit), "SmallBlockCockpit");
        static MyCockpitDefinition _cockpitDefinition;
        static string _originalScreenName;
        static Request _active;

        internal static bool IsOpen => _active != null;

        internal static void Open(string title, string subtitle, string existingText, Action<string> result, bool readOnly)
        {
            Close();
            if (MyAPIGateway.Utilities == null || MyAPIGateway.Utilities.IsDedicated || MyAPIGateway.Gui == null)
                return;
            var request = new Request
            {
                Title = title,
                Subtitle = subtitle ?? string.Empty,
                Text = existingText ?? string.Empty,
                Result = result,
                ReadOnly = readOnly,
                BaseScreen = MyAPIGateway.Gui.ActiveGamePlayScreen,
            };
            _active = request;
            MyAPIGateway.Utilities.InvokeOnGameThread(() => Spawn(request));
        }

        public override void UpdateBeforeSimulation()
        {
            var request = _active;
            if (request == null || request.Grid == null)
                return;

            var position = MyAPIGateway.Session.LocalHumanPlayer?.GetPosition();
            if (position != null)
                request.Grid.SetPosition(position.Value);

            // Opened over a mod screen the cursor is already visible: the text box is closed once that screen is in front again.
            bool isOpen = MyAPIGateway.Gui.IsCursorVisible &&
                          !string.Equals(MyAPIGateway.Gui.ActiveGamePlayScreen, request.BaseScreen, StringComparison.Ordinal);
            if (isOpen || !request.WasOpened)
            {
                request.WasOpened = isOpen;
                return;
            }

            string text = ReadText(request.Grid);
            Close();
            if (request.Result == null)
                return;
            try
            {
                request.Result(text);
            }
            catch (Exception error)
            {
                LogHelper.Log(MyLogSeverity.Error, "Native text box result failed: " + error);
            }
        }

        protected override void UnloadData()
        {
            Close();
            _cockpitDefinition = null;
            _originalScreenName = null;
        }

        static void Spawn(Request request)
        {
            if (_active != request)
                return;

            if (_cockpitDefinition == null)
            {
                _cockpitDefinition = MyDefinitionManager.Static.GetCubeBlockDefinition(CockpitId) as MyCockpitDefinition;
                if (_cockpitDefinition == null || _cockpitDefinition.ScreenAreas == null || _cockpitDefinition.ScreenAreas.Count == 0)
                {
                    _cockpitDefinition = null;
                    Fail("cockpit definition " + CockpitId + " not found");
                    return;
                }
                _originalScreenName = _cockpitDefinition.ScreenAreas[0].DisplayName;
            }
            _cockpitDefinition.ScreenAreas[0].DisplayName = request.Subtitle;

            var panel = MyObjectBuilderSerializer.CreateNewObject<MyObjectBuilder_MultiTextPanelComponent>();
            panel.TextPanelsContents = new List<MySerializedTextPanelData>
            {
                new MySerializedTextPanelData { Text = request.Text }
            };

            var block = (MyObjectBuilder_Cockpit)MyObjectBuilderSerializer.CreateNewObject(_cockpitDefinition.Id);
            block.BuildPercent = 1f;
            block.IntegrityPercent = 1f;
            block.Min = Vector3I.Zero;
            block.BlockOrientation = MyBlockOrientation.Identity;
            block.CustomName = string.IsNullOrEmpty(request.Title) ? "notepad.exe" : request.Title;
            block.ComponentContainer = new MyObjectBuilder_ComponentContainer();
            block.ComponentContainer.Components.Add(new MyObjectBuilder_ComponentContainer.ComponentData
            {
                TypeId = "MyMultiTextPanelComponent",
                Component = panel
            });

            var gridBuilder = MyObjectBuilderSerializer.CreateNewObject<MyObjectBuilder_CubeGrid>();
            gridBuilder.GridSizeEnum = _cockpitDefinition.CubeSize;
            gridBuilder.IsStatic = false;
            gridBuilder.Editable = false;
            gridBuilder.DestructibleBlocks = false;
            gridBuilder.CubeBlocks.Add(block);
            var matrix = MyAPIGateway.Session.LocalHumanPlayer?.Character?.PositionComp?.WorldMatrixRef;
            gridBuilder.PositionAndOrientation = new MyPositionAndOrientation(matrix ?? MatrixD.Identity);

            var grid = MyAPIGateway.Entities.CreateFromObjectBuilderAndAdd(gridBuilder) as IMyCubeGrid;
            if (grid == null)
            {
                Fail("text box grid could not be created");
                return;
            }
            grid.Synchronized = false;
            grid.StopPhysicsActivation = true;
            grid.Save = false;
            grid.Render.Visible = false;
            grid.CustomName = "Acrux_NativeTextBox";

            var cockpit = grid.GetCubeBlock(Vector3I.Zero)?.FatBlock as MyCockpit;
            if (cockpit == null)
            {
                grid.Close();
                Fail("text box cockpit could not be created");
                return;
            }

            request.Grid = grid;
            grid.OnMarkForClose += OnGridMarkedForClose;
            cockpit.OpenWindow(!request.ReadOnly, false, true);
        }

        static void OnGridMarkedForClose(IMyEntity entity)
        {
            entity.OnMarkForClose -= OnGridMarkedForClose;
            if (_active != null && _active.Grid == entity)
                Close();
        }

        static void Fail(string reason)
        {
            LogHelper.Log(MyLogSeverity.Warning, "Native text box: " + reason);
            Close();
        }

        static void Close()
        {
            var request = _active;
            _active = null;
            if (_cockpitDefinition != null)
                _cockpitDefinition.ScreenAreas[0].DisplayName = _originalScreenName;
            if (request == null || request.Grid == null)
                return;
            var grid = request.Grid;
            request.Grid = null;
            grid.OnMarkForClose -= OnGridMarkedForClose;
            if (!grid.MarkedForClose)
                grid.Close();
        }

        static string ReadText(IMyCubeGrid grid)
        {
            var builder = grid.GetCubeBlock(Vector3I.Zero)?.FatBlock?.GetObjectBuilderCubeBlock(true);
            if (builder?.ComponentContainer?.Components == null)
                return string.Empty;
            foreach (var component in builder.ComponentContainer.Components)
            {
                if (component.TypeId != "MyMultiTextPanelComponent")
                    continue;
                var panel = component.Component as MyObjectBuilder_MultiTextPanelComponent;
                if (panel?.TextPanelsContents == null || panel.TextPanelsContents.Count == 0)
                    return string.Empty;
                return panel.TextPanelsContents[0].Text ?? string.Empty;
            }
            return string.Empty;
        }
    }
}
