using System;
using System.Collections.Generic;
using Adk.Compression.Zip;
using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage.ModAPI;
using VRage.Voxels;
using VRageMath;

namespace Acrux.Render3D.Voxels
{
    /// <summary>
    /// Where a planet's voxels differ from its generator (craters, mining, voxel hands), in cells of 16 voxels:
    /// the storage's octree leaves. The generated terrain is drawn from the heightmaps; only these cells need the
    /// storage itself.
    /// <para>
    /// The game does not let mods ask the storage which leaves are modified (MyStorageBase.IsRangeModified is not
    /// whitelisted), but its saved form lists them: a leaf the player changed is serialized with its voxels, an
    /// untouched one as a provider reference. The save is taken, inflated and scanned once on a background task;
    /// after that the planet's change events keep the cells current.
    /// </para>
    /// </summary>
    internal sealed class PlanetVoxelEdits
    {
        // Cells are the storage's octree leaves: 16 voxels a side.
        public const int CELL_SHIFT = 4;
        // Chunks of the edit layer, by level: a level-L chunk spans 2^L cells a side.
        public const int MAXIMUM_LEVEL = 5;
        // A modified leaf above this lod (a uniform region written at once) is not expanded into cells.
        const int MAXIMUM_EXPANDED_LEAF_LOD = 3;
        // One change touching more cells than this (a storage replaced or reset) re-reads the save instead.
        const long MAXIMUM_CHANGE_CELLS = 32768;
        const int CHANGE_HISTORY = 512;
        const double RETRY_SECONDS = 30d;
        const double EVICT_SECONDS = 600d;

        // Game thread only.
        static readonly Dictionary<long, PlanetVoxelEdits> Planets = new Dictionary<long, PlanetVoxelEdits>();
        static readonly List<long> Expired = new List<long>();
        static int _generation;

        struct Change
        {
            public int Stamp;
            public Vector3I Min;
            public Vector3I Max;
        }

        readonly object _sync = new object();
        // [0] the modified cells, [L] the level-L chunks holding any of them; under _sync.
        readonly HashSet<long>[] _levels = new HashSet<long>[MAXIMUM_LEVEL + 1];
        readonly List<Change> _changes = new List<Change>();
        int _stamp;
        // Anything built at an older stamp is stale whatever it covers (a reload, or history that ran out).
        int _staleBefore;
        bool _reloadWanted;

        readonly MyPlanet _planet;
        MyVoxelBase.StorageChanged _handler;
        IMyStorage _storage;
        DateTime _seen;
        DateTime _retryAt;
        bool _loading;

        public readonly long PlanetId;
        public Vector3I Size { get; private set; }
        // Planet-local metres to storage voxels: voxel = local + Half.
        public Vector3D Half { get; private set; }
        public IMyStorage Storage
        {
            get { return _storage; }
        }

        // The cells have been read from the storage at least once.
        public bool Ready { get; private set; }

        public bool Loading
        {
            get { return _loading; }
        }

        PlanetVoxelEdits(MyPlanet planet)
        {
            _planet = planet;
            PlanetId = planet.EntityId;
            for (int i = 0; i <= MAXIMUM_LEVEL; i++)
                _levels[i] = new HashSet<long>();
        }

        // Game thread.
        public static PlanetVoxelEdits Get(MyPlanet planet, DateTime now)
        {
            if (planet == null || planet.MarkedForClose || planet.Closed)
                return null;
            PlanetVoxelEdits edits;
            if (!Planets.TryGetValue(planet.EntityId, out edits) || !ReferenceEquals(edits._planet, planet))
            {
                if (edits != null)
                    edits.Unsubscribe();
                edits = new PlanetVoxelEdits(planet);
                edits.Subscribe();
                Planets[planet.EntityId] = edits;
            }
            edits._seen = now;
            edits.Refresh(now);
            return edits;
        }

        internal static void ReleaseShared()
        {
            // Loads still running finish into a generation nobody reads.
            _generation++;
            foreach (PlanetVoxelEdits edits in Planets.Values)
                edits.Unsubscribe();
            Planets.Clear();
        }

        // Game thread, once per capture.
        public static void Evict(DateTime now)
        {
            Expired.Clear();
            foreach (KeyValuePair<long, PlanetVoxelEdits> pair in Planets)
            {
                PlanetVoxelEdits edits = pair.Value;
                if (edits._planet.MarkedForClose || edits._planet.Closed ||
                    (now - edits._seen).TotalSeconds > EVICT_SECONDS)
                    Expired.Add(pair.Key);
            }
            for (int i = 0; i < Expired.Count; i++)
            {
                Planets[Expired[i]].Unsubscribe();
                Planets.Remove(Expired[i]);
            }
            Expired.Clear();
        }

        void Subscribe()
        {
            _handler = OnRangeChanged;
            _planet.RangeChanged += _handler;
        }

        void Unsubscribe()
        {
            if (_handler != null)
                _planet.RangeChanged -= _handler;
            _handler = null;
        }

        void Refresh(DateTime now)
        {
            IMyStorage storage = _planet.Storage;
            if (storage == null || storage.Closed || storage.MarkedForClose)
                return;
            bool reload = false;
            // A new storage (streamed in again, replaced): what was read belongs to the old one.
            if (!ReferenceEquals(storage, _storage))
            {
                _storage = storage;
                Size = storage.Size;
                Half = new Vector3D(storage.Size) * 0.5d;
                Ready = false;
                reload = true;
            }
            // The load in flight reads the old storage; its result is dropped and this one starts after it.
            if (_loading)
                return;
            lock (_sync)
            {
                reload |= _reloadWanted;
                _reloadWanted = false;
            }
            if (!reload && (Ready || now < _retryAt))
                return;
            StartLoad(storage);
        }

        void StartLoad(IMyStorage storage)
        {
            _loading = true;
            int generation = _generation;
            int startStamp;
            lock (_sync)
                startStamp = _stamp;
            List<long> leaves = null;
            bool ok = false;
            try
            {
                MyAPIGateway.Parallel.StartBackground(
                    () => ok = TryReadModifiedLeaves(storage, out leaves),
                    () => FinishLoad(storage, generation, startStamp, ok, leaves));
            }
            catch (Exception)
            {
                _loading = false;
                _retryAt = DateTime.UtcNow.AddSeconds(RETRY_SECONDS);
            }
        }

        // Game thread: the load's completion callback.
        void FinishLoad(IMyStorage storage, int generation, int startStamp, bool ok, List<long> leaves)
        {
            _loading = false;
            if (generation != _generation || !ReferenceEquals(storage, _storage))
                return;
            if (!ok)
            {
                _retryAt = DateTime.UtcNow.AddSeconds(RETRY_SECONDS);
                return;
            }
            lock (_sync)
            {
                for (int i = 0; i <= MAXIMUM_LEVEL; i++)
                    _levels[i].Clear();
                for (int i = 0; i < leaves.Count; i++)
                    AddLeaf(leaves[i]);
                // Changes since the save was taken are not in it.
                for (int i = 0; i < _changes.Count; i++)
                {
                    if (_changes[i].Stamp > startStamp)
                        AddCells(_changes[i].Min, _changes[i].Max);
                }
                _stamp++;
                _staleBefore = _stamp;
            }
            Ready = true;
        }

        // Any thread: the planet raises it from whichever thread changed the storage.
        void OnRangeChanged(MyVoxelBase map, Vector3I minimum, Vector3I maximum, MyStorageDataTypeFlags data)
        {
            Vector3I min = Vector3I.Max(minimum, Vector3I.Zero) >> CELL_SHIFT;
            Vector3I max = Vector3I.Max(maximum, Vector3I.Zero) >> CELL_SHIFT;
            Vector3I extent = max - min + 1;
            long cells = (long)extent.X * extent.Y * extent.Z;
            lock (_sync)
            {
                if (cells > MAXIMUM_CHANGE_CELLS)
                {
                    _reloadWanted = true;
                    return;
                }
                _stamp++;
                if (_changes.Count >= CHANGE_HISTORY)
                {
                    _staleBefore = _changes[0].Stamp + 1;
                    _changes.RemoveAt(0);
                }
                _changes.Add(new Change { Stamp = _stamp, Min = min, Max = max });
                // Material-only changes (paint) re-mesh what is drawn but do not make generated ground "edited".
                if ((data & MyStorageDataTypeFlags.Content) != 0)
                    AddCells(min, max);
            }
        }

        // Under _sync.
        void AddCells(Vector3I min, Vector3I max)
        {
            for (int z = min.Z; z <= max.Z; z++)
            for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++)
                AddCell(new Vector3I(x, y, z));
        }

        void AddCell(Vector3I cell)
        {
            for (int level = 0; level <= MAXIMUM_LEVEL; level++)
            {
                if (!_levels[level].Add(Pack(cell >> level)) && level > 0)
                    break;
            }
        }

        // A content leaf key (MyCellCoord.PackId64: lod in the top 4 bits, then 20 bits per axis X, Y, Z): a leaf
        // of lod L spans 16 << L voxels.
        void AddLeaf(long key)
        {
            int lod = (int)((ulong)key >> 60);
            if (lod > MAXIMUM_EXPANDED_LEAF_LOD)
                return;
            var coord = new Vector3I((int)((key >> 40) & 0xFFFFF), (int)((key >> 20) & 0xFFFFF), (int)(key & 0xFFFFF));
            Vector3I min = coord << lod;
            Vector3I max = min + ((1 << lod) - 1);
            AddCells(min, max);
        }

        public int Stamp
        {
            get
            {
                lock (_sync)
                    return _stamp;
            }
        }

        public static long Pack(Vector3I c)
        {
            return ((long)(c.X & 0xFFFFF) << 40) | ((long)(c.Y & 0xFFFFF) << 20) | (long)(c.Z & 0xFFFFF);
        }

        public static Vector3I Unpack(long key)
        {
            return new Vector3I((int)((key >> 40) & 0xFFFFF), (int)((key >> 20) & 0xFFFFF), (int)(key & 0xFFFFF));
        }

        public void GetRoots(List<Vector3I> into)
        {
            into.Clear();
            lock (_sync)
            {
                foreach (long key in _levels[MAXIMUM_LEVEL])
                    into.Add(Unpack(key));
            }
        }

        public bool HasChunk(int level, Vector3I chunk)
        {
            lock (_sync)
                return _levels[level].Contains(Pack(chunk));
        }

        // A chunk built at that stamp no longer shows its voxels.
        public bool ChangedSince(int stamp, int level, Vector3I chunk)
        {
            Vector3I min = chunk << level;
            Vector3I max = min + ((1 << level) - 1);
            lock (_sync)
            {
                if (stamp < _staleBefore)
                    return true;
                for (int i = _changes.Count - 1; i >= 0; i--)
                {
                    Change change = _changes[i];
                    if (change.Stamp <= stamp)
                        break;
                    if (change.Min.X <= max.X && change.Max.X >= min.X && change.Min.Y <= max.Y &&
                        change.Max.Y >= min.Y && change.Min.Z <= max.Z && change.Max.Z >= min.Z)
                        return true;
                }
            }
            return false;
        }

        // The modified cells of a chunk, grown by one cell around it when margin is set.
        public void CopyCells(int level, Vector3I chunk, bool margin, HashSet<long> into)
        {
            lock (_sync)
            {
                if (margin)
                {
                    Vector3I min = (chunk << level) - 1;
                    Vector3I max = ((chunk + 1) << level);
                    // The ring around the chunk, cell by cell; its inside comes from the walk below.
                    for (int z = min.Z; z <= max.Z; z++)
                    for (int y = min.Y; y <= max.Y; y++)
                    for (int x = min.X; x <= max.X; x++)
                    {
                        if (x > min.X && x < max.X && y > min.Y && y < max.Y && z > min.Z && z < max.Z)
                        {
                            x = max.X - 1;
                            continue;
                        }
                        var cell = new Vector3I(x, y, z);
                        if (cell.X >= 0 && cell.Y >= 0 && cell.Z >= 0 && _levels[0].Contains(Pack(cell)))
                            into.Add(Pack(cell));
                    }
                }
                CollectCells(level, chunk, into);
            }
        }

        // Under _sync: walks down through the chunks that hold modified cells.
        void CollectCells(int level, Vector3I chunk, HashSet<long> into)
        {
            long key = Pack(chunk);
            if (!_levels[level].Contains(key))
                return;
            if (level == 0)
            {
                into.Add(key);
                return;
            }
            for (int i = 0; i < 8; i++)
                CollectCells(level - 1,
                    new Vector3I(chunk.X * 2 + (i & 1), chunk.Y * 2 + ((i >> 1) & 1), chunk.Z * 2 + (i >> 2)), into);
        }

        // Background: the storage's saved form, inflated, scanned for its modified content leaves.
        static bool TryReadModifiedLeaves(IMyStorage storage, out List<long> leaves)
        {
            leaves = null;
            try
            {
                byte[] compressed = null;
                storage.PinAndExecute(s =>
                {
                    byte[] saved;
                    s.Save(out saved);
                    compressed = saved;
                });
                if (compressed == null || compressed.Length < 2 || compressed[0] != 0x1F || compressed[1] != 0x8B)
                    return false;
                byte[] raw = Zlib.InflateGzip(compressed);
                var found = new List<long>();
                if (!StorageSaveReader.TryReadContentLeaves(raw, found))
                    return false;
                leaves = found;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Reads the content leaf keys out of a voxel storage's serialized form (MyStorageBase.GetData and
    /// MyOctreeStorage.SaveInternal): the type name "Octree", the file version, the access grid lod, then chunks
    /// (7-bit encoded type, version and size), ending with EndOfFile.
    /// </summary>
    internal static class StorageSaveReader
    {
        const int CHUNK_MACRO_CONTENT_NODES = 3;
        const int CHUNK_CONTENT_LEAF_OCTREE = 6;
        const int CHUNK_END_OF_FILE = 0xFFFF;
        const int MACRO_NODE_BYTES = 17;
        // MyOctreeStorage: macro node coordinates are 5 lods below the access grid's.
        const int MACRO_NODE_LOD_OFFSET = 5;

        public static bool TryReadContentLeaves(byte[] raw, List<long> leaves)
        {
            int position = 0;
            int nameLength;
            if (!Read7Bit(raw, ref position, out nameLength) || nameLength != 6 || position + 6 > raw.Length ||
                raw[position] != 'O' || raw[position + 1] != 'c' || raw[position + 2] != 't' ||
                raw[position + 3] != 'r' || raw[position + 4] != 'e' || raw[position + 5] != 'e')
                return false;
            position += 6;
            int fileVersion;
            if (!Read7Bit(raw, ref position, out fileVersion))
                return false;
            int accessLod = -1;
            if (fileVersion == 2)
            {
                if (position + 2 > raw.Length)
                    return false;
                accessLod = raw[position] | (raw[position + 1] << 8);
                position += 2;
            }
            else if (fileVersion != 1)
            {
                return false;
            }

            while (true)
            {
                int type, version, size;
                if (!Read7Bit(raw, ref position, out type) || !Read7Bit(raw, ref position, out version) ||
                    !Read7Bit(raw, ref position, out size) || size < 0)
                    return false;
                if (type == CHUNK_END_OF_FILE)
                    return true;
                if (type == CHUNK_MACRO_CONTENT_NODES)
                {
                    // The node count is in the size, but each node at the access grid's lod is followed by a
                    // two-byte access time the size does not count.
                    if (version != 2)
                        return false;
                    int count = size / MACRO_NODE_BYTES;
                    for (int i = 0; i < count; i++)
                    {
                        if (position + MACRO_NODE_BYTES > raw.Length)
                            return false;
                        long key = ReadInt64(raw, position);
                        position += MACRO_NODE_BYTES;
                        int lod = (int)((ulong)key >> 60) + MACRO_NODE_LOD_OFFSET;
                        if (lod == accessLod)
                            position += 2;
                    }
                    continue;
                }
                if (position + size > raw.Length)
                    return false;
                if (type == CHUNK_CONTENT_LEAF_OCTREE)
                {
                    // Version 3 and later: a 64-bit key, then the leaf's voxels.
                    if (version < 3 || size < 8)
                        return false;
                    leaves.Add(ReadInt64(raw, position));
                }
                position += size;
            }
        }

        static bool Read7Bit(byte[] raw, ref int position, out int value)
        {
            value = 0;
            int shift = 0;
            while (position < raw.Length && shift < 35)
            {
                byte b = raw[position++];
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                    return true;
                shift += 7;
            }
            return false;
        }

        static long ReadInt64(byte[] raw, int position)
        {
            long value = 0;
            for (int i = 7; i >= 0; i--)
                value = (value << 8) | raw[position + i];
            return value;
        }
    }
}
