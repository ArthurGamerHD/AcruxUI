using System;
using Adk.Utils;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.Utils;

namespace Acrux.Lcd
{
    /// <summary>Loads the Render Proxy: settings sync on every machine, terminal controls on players' clients.</summary>
    [MySessionComponentDescriptor(MyUpdateOrder.BeforeSimulation)]
    internal sealed class RenderProxySession : MySessionComponentBase
    {
        struct Scheduled
        {
            public int Frame;
            public Action Action;
        }

        static readonly List<Scheduled> Queue = new List<Scheduled>();
        static readonly List<Scheduled> Due = new List<Scheduled>();
        static readonly object QueueLock = new object();
        static int _frame;
        RenderProxyTerminal _terminal;

        /// <summary>Runs <paramref name="action"/> in the next game update (callers may be on another thread).</summary>
        internal static void RunOnGameThread(Action action)
        {
            RunAfterFrames(0, action);
        }

        internal static void RunNextFrame(Action action)
        {
            RunAfterFrames(1, action);
        }

        internal static void RunAfterFrames(int frames, Action action)
        {
            if (action == null)
                return;
            lock (QueueLock)
                Queue.Add(new Scheduled { Frame = _frame + Math.Max(0, frames), Action = action });
        }

        public override void LoadData()
        {
            RenderProxySettingsStore.Load();
        }

        public override void BeforeStart()
        {
            if (MyAPIGateway.Utilities != null && !MyAPIGateway.Utilities.IsDedicated)
                _terminal = new RenderProxyTerminal();
        }

        protected override void UnloadData()
        {
            if (_terminal != null)
                _terminal.Dispose();
            _terminal = null;
            RenderProxySettingsStore.Unload();
            RenderProxyRegistry.Clear();
            lock (QueueLock)
                Queue.Clear();
            _frame = 0;
        }

        public override void UpdateBeforeSimulation()
        {
            lock (QueueLock)
            {
                for (int i = Queue.Count - 1; i >= 0; i--)
                {
                    if (Queue[i].Frame > _frame)
                        continue;
                    Due.Add(Queue[i]);
                    Queue.RemoveAt(i);
                }
                _frame++;
            }
            for (int i = Due.Count - 1; i >= 0; i--)
            {
                try
                {
                    Due[i].Action();
                }
                catch (Exception error)
                {
                    LogHelper.Log(MyLogSeverity.Error, "Render proxy update failed: " + error);
                }
            }
            Due.Clear();
        }
    }
}
