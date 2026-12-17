using System;
using Adk.Utils;
using System.Collections.Generic;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRage.Utils;

namespace Acrux.Lcd
{
    /// <summary>What a proxy panel mirrors: the host panel and the proxy's place next to it, in screens.</summary>
    internal struct RenderProxySettings
    {
        public long HostId;
        public int OffsetX;
        public int OffsetY;
        public bool AutoAdjust;

        public const int MAX_OFFSET = 16;

        public static RenderProxySettings Default
        {
            get { return new RenderProxySettings { AutoAdjust = true }; }
        }

        public bool SameAs(RenderProxySettings other)
        {
            return HostId == other.HostId && OffsetX == other.OffsetX && OffsetY == other.OffsetY &&
                   AutoAdjust == other.AutoAdjust;
        }

        public static int ClampOffset(int offset)
        {
            return Math.Max(-MAX_OFFSET, Math.Min(MAX_OFFSET, offset));
        }
    }

    /// <summary>
    /// Proxy settings kept in the proxy block's storage. A client's change goes to the server, which checks the
    /// sender may use the block, stores it and sends it to every other client; players joining later get it with
    /// the block's storage.
    /// </summary>
    internal static class RenderProxySettingsStore
    {
        // Registered in Data/Acrux_Storage.sbc, or the game does not save it.
        static readonly Guid StorageGuid = new Guid("0a69f110-99ef-4fe0-9cc7-7dc848f7833f");
        const ushort CHANNEL = 47222;
        const byte MESSAGE_VERSION = 1;
        const int MESSAGE_LENGTH = 1 + 8 + 8 + 1 + 1 + 1;

        static readonly Dictionary<long, RenderProxySettings> Cache = new Dictionary<long, RenderProxySettings>();
        static readonly object CacheLock = new object();
        static bool _handlerRegistered;

        /// <summary>Raised on the game thread with the block whose settings changed.</summary>
        public static event Action<IMyEntity> Changed;

        public static void Load()
        {
            if (MyAPIGateway.Multiplayer == null)
                return;
            MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(CHANNEL, OnMessage);
            _handlerRegistered = true;
        }

        public static void Unload()
        {
            if (_handlerRegistered)
                MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(CHANNEL, OnMessage);
            _handlerRegistered = false;
            lock (CacheLock)
                Cache.Clear();
            Changed = null;
        }

        public static RenderProxySettings Get(IMyEntity block)
        {
            if (block == null)
                return RenderProxySettings.Default;
            RenderProxySettings settings;
            lock (CacheLock)
                if (Cache.TryGetValue(block.EntityId, out settings))
                    return settings;
            settings = Read(block);
            lock (CacheLock)
                Cache[block.EntityId] = settings;
            return settings;
        }

        /// <summary>Stores and syncs <paramref name="settings"/>; false when they are unchanged.</summary>
        public static bool Set(IMyEntity block, RenderProxySettings settings)
        {
            if (block == null)
                return false;
            settings.OffsetX = RenderProxySettings.ClampOffset(settings.OffsetX);
            settings.OffsetY = RenderProxySettings.ClampOffset(settings.OffsetY);
            if (Get(block).SameAs(settings))
                return false;

            Apply(block, settings);
            var multiplayer = MyAPIGateway.Multiplayer;
            if (multiplayer != null && multiplayer.MultiplayerActive)
            {
                byte[] message = Encode(block.EntityId, settings);
                if (multiplayer.IsServer)
                    multiplayer.SendMessageToOthers(CHANNEL, message);
                else
                    multiplayer.SendMessageToServer(CHANNEL, message);
            }
            return true;
        }

        static void Apply(IMyEntity block, RenderProxySettings settings)
        {
            lock (CacheLock)
                Cache[block.EntityId] = settings;
            Write(block, settings);
            var changed = Changed;
            if (changed == null)
                return;
            try
            {
                changed(block);
            }
            catch (Exception error)
            {
                LogHelper.Log(MyLogSeverity.Error, "Render proxy settings listener failed: " + error);
            }
        }

        static void OnMessage(ushort channel, byte[] data, ulong sender, bool fromServer)
        {
            long blockId;
            RenderProxySettings settings;
            if (!TryDecode(data, out blockId, out settings))
                return;
            IMyEntity entity;
            if (!MyAPIGateway.Entities.TryGetEntityById(blockId, out entity))
                return;
            var block = entity as IMyTerminalBlock;
            if (block == null || block.MarkedForClose)
                return;

            var multiplayer = MyAPIGateway.Multiplayer;
            if (multiplayer.IsServer && !fromServer)
            {
                long identityId = MyAPIGateway.Players.TryGetIdentityId(sender);
                if (identityId == 0L || !block.HasPlayerAccess(identityId))
                    return;
                Apply(block, settings);
                // SendMessageToOthers skips only the server, so the sender gets its own change back; it is unchanged there.
                multiplayer.SendMessageToOthers(CHANNEL, Encode(blockId, settings));
                return;
            }
            if (fromServer && !Get(block).SameAs(settings))
                Apply(block, settings);
        }

        static RenderProxySettings Read(IMyEntity block)
        {
            string text;
            if (block.Storage == null || !block.Storage.TryGetValue(StorageGuid, out text) || string.IsNullOrEmpty(text))
                return RenderProxySettings.Default;
            // "1|host|x|y|auto"
            string[] parts = text.Split('|');
            RenderProxySettings settings = RenderProxySettings.Default;
            int version;
            if (parts.Length < 5 || !int.TryParse(parts[0], out version) || version != 1)
                return settings;
            long host;
            int x;
            int y;
            if (long.TryParse(parts[1], out host))
                settings.HostId = host;
            if (int.TryParse(parts[2], out x))
                settings.OffsetX = RenderProxySettings.ClampOffset(x);
            if (int.TryParse(parts[3], out y))
                settings.OffsetY = RenderProxySettings.ClampOffset(y);
            settings.AutoAdjust = parts[4] != "0";
            return settings;
        }

        static void Write(IMyEntity block, RenderProxySettings settings)
        {
            if (block.Storage == null)
                block.Storage = new MyModStorageComponent();
            block.Storage[StorageGuid] = "1|" + settings.HostId + "|" + settings.OffsetX + "|" + settings.OffsetY + "|" +
                                         (settings.AutoAdjust ? "1" : "0");
        }

        static byte[] Encode(long blockId, RenderProxySettings settings)
        {
            var data = new byte[MESSAGE_LENGTH];
            data[0] = MESSAGE_VERSION;
            WriteLong(data, 1, blockId);
            WriteLong(data, 9, settings.HostId);
            data[17] = unchecked((byte)(sbyte)settings.OffsetX);
            data[18] = unchecked((byte)(sbyte)settings.OffsetY);
            data[19] = settings.AutoAdjust ? (byte)1 : (byte)0;
            return data;
        }

        static bool TryDecode(byte[] data, out long blockId, out RenderProxySettings settings)
        {
            blockId = 0L;
            settings = RenderProxySettings.Default;
            if (data == null || data.Length != MESSAGE_LENGTH || data[0] != MESSAGE_VERSION)
                return false;
            blockId = ReadLong(data, 1);
            settings.HostId = ReadLong(data, 9);
            settings.OffsetX = RenderProxySettings.ClampOffset(unchecked((sbyte)data[17]));
            settings.OffsetY = RenderProxySettings.ClampOffset(unchecked((sbyte)data[18]));
            settings.AutoAdjust = data[19] != 0;
            return true;
        }

        static void WriteLong(byte[] data, int offset, long value)
        {
            for (int i = 0; i < 8; i++)
                data[offset + i] = (byte)(value >> (8 * i));
        }

        static long ReadLong(byte[] data, int offset)
        {
            long value = 0L;
            for (int i = 0; i < 8; i++)
                value |= (long)data[offset + i] << (8 * i);
            return value;
        }
    }
}
