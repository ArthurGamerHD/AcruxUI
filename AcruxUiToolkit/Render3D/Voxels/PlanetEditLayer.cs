using System;
using System.Collections.Generic;
using Acrux.Rendering;
using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage.ModAPI;
using VRageMath;

namespace Acrux.Render3D.Voxels
{
    /// <summary>
    /// The parts of a planet the player changed (craters, mines, voxel hands), meshed from the planet's storage
    /// over the terrain drawn from its heightmaps. Edited cells (<see cref="PlanetVoxelEdits"/>) are grouped in
    /// chunks of 16 mesh cells a side; a chunk of level L has voxels of 2^L metres and is drawn within that
    /// level's ring around the camera (200 m, 500 m, 1 km, 2 km, 4 km, 8 km), so the edits beside the camera are
    /// full resolution and far ones coarse. Past the last ring the heightmap terrain stays.
    /// <para>
    /// <see cref="Capture"/> runs on the game thread and only selects chunks and queues work: reading the storage
    /// and meshing run on background tasks, one chunk each, and hand the mesh back on the game thread. A chunk
    /// keeps its older mesh (a coarser level, or from before a change) until the new one is in.
    /// </para>
    /// <para>
    /// The terrain leaves out the ground inside the cells drawn here (<see cref="Cut"/>): a crater is below the
    /// generated surface, which would otherwise cover it.
    /// </para>
    /// </summary>
    internal sealed class PlanetEditLayer : ISceneLayer
    {
        static readonly double[] RingMeters = { 200d, 500d, 1000d, 2000d, 4000d, 8000d };
        // A chunk that split (or is shown) keeps that until the camera is this much past the ring's edge, so a
        // camera on the edge does not flip chunks back and forth.
        const double RING_HYSTERESIS = 1.1d;
        const int MAXIMUM_LEVEL = PlanetVoxelEdits.MAXIMUM_LEVEL;
        const int CELL_SHIFT = PlanetVoxelEdits.CELL_SHIFT;
        const double EVICT_SECONDS = 60d;
        const double RETRY_SECONDS = 20d;
        // Relief lighting as the terrain's (TerrainScene), so the edited ground shades like the ground around it.
        const float RELIEF_STRENGTH = 1.15f;
        const float MINIMUM_SHADE = 0.5f;
        const float MAXIMUM_SHADE = 1.3f;

        sealed class Chunk
        {
            public VoxelMesh Mesh;
            public bool Split;
            public bool Shown;
            public DateTime Seen;
            // The edits' stamp the mesh was read at.
            public int BuiltStamp;
            public DateTime RetryAt;
        }

        struct ChunkKey : IEquatable<ChunkKey>
        {
            public long Planet;
            public long Chunk;

            public bool Equals(ChunkKey other)
            {
                return Planet == other.Planet && Chunk == other.Chunk;
            }

            public override bool Equals(object obj)
            {
                return obj is ChunkKey && Equals((ChunkKey)obj);
            }

            public override int GetHashCode()
            {
                return Planet.GetHashCode() * 397 ^ Chunk.GetHashCode();
            }
        }

        // A background read-and-mesh of one chunk. Written by the task, read by its completion callback.
        sealed class MeshJob
        {
            public ChunkKey Key;
            public PlanetVoxelEdits Edits;
            public IMyStorage Storage;
            public int Level;
            public Vector3I Coord;
            public int Generation;
            public int Priority;
            public double Distance;
            // Set when it starts.
            public int Stamp;
            public HashSet<long> Cells;
            public VoxelMesh Result;
            public bool Failed;
        }

        struct Selected
        {
            public VoxelMesh Mesh;
            public double Distance;
            public int Level;
            public Vector3I Coord;
        }

        sealed class CutCache
        {
            public long Signature;
            public TerrainCut Cut;
        }

        // Game thread only.
        static readonly Dictionary<ChunkKey, Chunk> Chunks = new Dictionary<ChunkKey, Chunk>();
        static readonly Dictionary<ChunkKey, MeshJob> Running = new Dictionary<ChunkKey, MeshJob>();
        static readonly List<MeshJob> Candidates = new List<MeshJob>();
        static readonly List<MeshJob> Pending = new List<MeshJob>();
        static readonly List<ChunkKey> Expired = new List<ChunkKey>();
        static readonly Dictionary<long, CutCache> Cuts = new Dictionary<long, CutCache>();
        static int _pendingNext;
        static int _generation;

        readonly List<Vector3I> _roots = new List<Vector3I>();
        readonly List<Selected> _selected = new List<Selected>();
        readonly List<Selected> _drawn = new List<Selected>();
        readonly List<VoxelMesh> _meshes = new List<VoxelMesh>();
        readonly SceneTriangleList _triangles = new SceneTriangleList();
        Vector3D[] _transformed = new Vector3D[0];
        Vector3[] _lit = new Vector3[0];
        Vector3[] _normals = new Vector3[0];
        readonly IVoxelMaterialColors _colors;
        SceneCamera _camera;
        Vector3 _light;
        MatrixD _toScene;
        bool _loading;

        // Per capture.
        PlanetVoxelEdits _edits;
        long _planetId;
        Vector3D _cameraVoxel;
        DateTime _now;

        public PlanetEditLayer(IVoxelMaterialColors colors)
        {
            _colors = colors;
        }

        /// <summary>The terrain cells drawn by this layer in the last capture; null when none.</summary>
        public TerrainCut Cut { get; private set; }

        public bool HasContent
        {
            get { return _meshes.Count > 0; }
        }

        // A chunk shown with an older mesh does not count: that scene is complete, only being refined.
        bool Incomplete { get; set; }

        public string PendingWork
        {
            get
            {
                if (_loading || Incomplete)
                    return "planet voxels";
                return _colors != null && _colors.IsLoading ? "voxel colors" : null;
            }
        }

        internal static void ReleaseShared()
        {
            // Tasks still running finish into a generation nobody reads.
            _generation++;
            Running.Clear();
            Pending.Clear();
            _pendingNext = 0;
            Chunks.Clear();
            Cuts.Clear();
        }

        public void Capture(ref SceneCapture capture, MyPlanet planet)
        {
            _meshes.Clear();
            _selected.Clear();
            _drawn.Clear();
            Cut = null;
            Incomplete = false;
            _loading = false;
            _camera = capture.Camera;
            _light = capture.Light;
            _now = DateTime.UtcNow;
            PlanetVoxelEdits.Evict(_now);
            _edits = PlanetVoxelEdits.Get(planet, _now);
            if (_edits == null)
                return;
            if (!_edits.Ready)
            {
                _loading = _edits.Loading;
                return;
            }
            IMyStorage storage = _edits.Storage;
            if (storage == null || storage.Closed || storage.MarkedForClose)
                return;
            if (_colors != null)
                _colors.EnsureStarted();

            _planetId = planet.EntityId;
            _toScene = planet.WorldMatrix * capture.WorldToScene;
            _cameraVoxel = Vector3D.Transform(_camera.Position, MatrixD.Invert(_toScene)) + _edits.Half;
            Candidates.Clear();
            _edits.GetRoots(_roots);
            for (int i = 0; i < _roots.Count; i++)
                SelectChunk(MAXIMUM_LEVEL, _roots[i]);

            // Nearest meshes first: when the budget runs out, the farthest are left to the heightmap terrain.
            _selected.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            int budget = Render3DSettings.Current.VoxelTriangles;
            int triangles = 0;
            long signature = 17;
            for (int i = 0; i < _selected.Count; i++)
            {
                Selected selected = _selected[i];
                int meshTriangles = selected.Mesh.Indices.Length / 3;
                if (triangles + meshTriangles > budget)
                    continue;
                triangles += meshTriangles;
                _meshes.Add(selected.Mesh);
                _drawn.Add(selected);
                // Summed, so the distance order (which changes as the camera moves) does not matter.
                signature += (ChunkId(selected.Level, selected.Coord) * -7046029254386353131L) ^
                             selected.Mesh.GetHashCode();
            }
            Cut = _drawn.Count == 0 ? null : GetCut(signature * 31 + _edits.Stamp);
            _selected.Clear();

            Candidates.Sort((a, b) => a.Priority != b.Priority
                ? a.Priority.CompareTo(b.Priority)
                : a.Distance.CompareTo(b.Distance));
            Pending.Clear();
            Pending.AddRange(Candidates);
            _pendingNext = 0;
            Candidates.Clear();
            StartPending();
            Evict(_now);
            _roots.Clear();
        }

        // The drawn chunks' cells, rebuilt only when what is drawn changed.
        TerrainCut GetCut(long signature)
        {
            CutCache cache;
            if (Cuts.TryGetValue(_planetId, out cache) && cache.Signature == signature)
                return cache.Cut;
            var cells = new HashSet<long>();
            for (int i = 0; i < _drawn.Count; i++)
                _edits.CopyCells(_drawn[i].Level, _drawn[i].Coord, false, cells);
            TerrainCut cut = cells.Count == 0 ? null : new TerrainCut(cells, _edits.Half);
            Cuts[_planetId] = new CutCache { Signature = signature, Cut = cut };
            return cut;
        }

        static long ChunkId(int level, Vector3I coord)
        {
            return ((long)level << 60) | PlanetVoxelEdits.Pack(coord);
        }

        // Smallest level whose ring reaches this far, or -1 past the last ring.
        static int RingLevel(double distance)
        {
            for (int level = 0; level < RingMeters.Length; level++)
            {
                if (distance <= RingMeters[level])
                    return level;
            }
            return -1;
        }

        // Nearest distance from the camera to the chunk, in metres; false when it is off screen.
        bool ChunkView(int level, Vector3I coord, out double nearest)
        {
            int side = 1 << (level + CELL_SHIFT);
            Vector3D min = new Vector3D(coord) * side;
            Vector3D max = min + side;
            Vector3D closest = Vector3D.Clamp(_cameraVoxel, min, max);
            nearest = Vector3D.Distance(closest, _cameraVoxel);
            Vector3D center = (min + max) * 0.5d - _edits.Half;
            Vector3D scene = Vector3D.Transform(center, _toScene);
            SceneVertex view;
            _camera.ToCameraSpace(ref scene, out view);
            double radiusPixels;
            return _camera.MayBeOnScreen(ref view, side * 0.87d, out radiusPixels);
        }

        Chunk GetChunk(int level, Vector3I coord)
        {
            var key = new ChunkKey { Planet = _planetId, Chunk = ChunkId(level, coord) };
            Chunk chunk;
            if (!Chunks.TryGetValue(key, out chunk))
            {
                chunk = new Chunk();
                Chunks[key] = chunk;
            }
            chunk.Seen = _now;
            return chunk;
        }

        // Draws a chunk, or its children where the camera is inside a finer ring and they are ready; queues
        // the meshes missing on the way. A chunk stays drawn until all of its visible children have meshes, so
        // splitting never opens holes.
        void SelectChunk(int level, Vector3I coord)
        {
            double nearest;
            if (!ChunkView(level, coord, out nearest))
                return;
            Chunk chunk = GetChunk(level, coord);
            int ring = RingLevel(chunk.Shown ? nearest / RING_HYSTERESIS : nearest);
            if (ring < 0)
            {
                chunk.Shown = false;
                return;
            }
            chunk.Shown = true;
            int wanted = RingLevel(chunk.Split ? nearest / RING_HYSTERESIS : nearest);
            chunk.Split = level > 0 && wanted >= 0 && wanted < level;
            if (chunk.Split)
            {
                bool ready = true;
                for (int i = 0; i < 8; i++)
                {
                    Vector3I child = Child(coord, i);
                    double childNearest;
                    if (!_edits.HasChunk(level - 1, child) || !ChunkView(level - 1, child, out childNearest))
                        continue;
                    Chunk childChunk = GetChunk(level - 1, child);
                    if (childChunk.Mesh != null)
                        continue;
                    ready = false;
                    // Refinement: this chunk's coarser mesh covers the child meanwhile. Without a mesh of its own
                    // the chunk is meshed first (below), so edits load coarse-to-fine.
                    if (chunk.Mesh != null)
                        Queue(childChunk, level - 1, child, 1, childNearest);
                }
                if (ready)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3I child = Child(coord, i);
                        if (_edits.HasChunk(level - 1, child))
                            SelectChunk(level - 1, child);
                    }
                    return;
                }
            }

            if (chunk.Mesh == null)
            {
                if (_now >= chunk.RetryAt)
                {
                    Incomplete = true;
                    Queue(chunk, level, coord, 0, nearest);
                }
                return;
            }
            if (_edits.ChangedSince(chunk.BuiltStamp, level, coord))
                Queue(chunk, level, coord, 2, nearest);
            _selected.Add(new Selected { Mesh = chunk.Mesh, Distance = nearest, Level = level, Coord = coord });
        }

        static Vector3I Child(Vector3I coord, int i)
        {
            return new Vector3I(coord.X * 2 + (i & 1), coord.Y * 2 + ((i >> 1) & 1), coord.Z * 2 + (i >> 2));
        }

        void Queue(Chunk chunk, int level, Vector3I coord, int priority, double distance)
        {
            if (_now < chunk.RetryAt)
                return;
            var key = new ChunkKey { Planet = _planetId, Chunk = ChunkId(level, coord) };
            if (Running.ContainsKey(key))
                return;
            Candidates.Add(new MeshJob
            {
                Key = key,
                Edits = _edits,
                Storage = _edits.Storage,
                Level = level,
                Coord = coord,
                Generation = _generation,
                Priority = priority,
                Distance = distance
            });
        }

        static void StartPending()
        {
            while (Running.Count < Render3DSettings.Current.VoxelJobs && _pendingNext < Pending.Count)
            {
                MeshJob job = Pending[_pendingNext++];
                if (job.Generation == _generation && !Running.ContainsKey(job.Key))
                    Start(job);
            }
            if (_pendingNext >= Pending.Count)
            {
                Pending.Clear();
                _pendingNext = 0;
            }
        }

        static void Start(MeshJob job)
        {
            // The task reads its own copy: the edits' cells change on whichever thread edits the planet.
            job.Stamp = job.Edits.Stamp;
            job.Cells = new HashSet<long>();
            job.Edits.CopyCells(job.Level, job.Coord, true, job.Cells);
            Running[job.Key] = job;
            try
            {
                MyAPIGateway.Parallel.StartBackground(() => BuildMesh(job), () => Finish(job));
            }
            catch (Exception)
            {
                Running.Remove(job.Key);
            }
        }

        // Background.
        static void BuildMesh(MeshJob job)
        {
            int side = 1 << (job.Level + CELL_SHIFT);
            Vector3I size = job.Edits.Size;
            Vector3I min = job.Coord * side;
            Vector3I max = Vector3I.Min(min + side, size);
            HashSet<long> cells = job.Cells;
            // Quads a little past the edited cells overlap the terrain around them instead of leaving a crack
            // where the heightmap and the voxels meet; at least as far as the terrain's cut reaches.
            int margin = Math.Max(TerrainCut.PROBE_METERS + 1, 1 << job.Level);
            bool uniform;
            job.Result = VoxelMesher.Build(job.Storage, size, min, max, job.Level,
                p => Touches(cells, p, margin), out job.Failed, out uniform);
        }

        static bool Touches(HashSet<long> cells, Vector3I voxel, int margin)
        {
            Vector3I a = Vector3I.Max(voxel - margin, Vector3I.Zero) >> CELL_SHIFT;
            Vector3I b = Vector3I.Max(voxel + margin, Vector3I.Zero) >> CELL_SHIFT;
            for (int z = a.Z; z <= b.Z; z++)
            for (int y = a.Y; y <= b.Y; y++)
            for (int x = a.X; x <= b.X; x++)
            {
                if (cells.Contains(PlanetVoxelEdits.Pack(new Vector3I(x, y, z))))
                    return true;
            }
            return false;
        }

        // Game thread: the task's completion callback.
        static void Finish(MeshJob job)
        {
            MeshJob running;
            if (!Running.TryGetValue(job.Key, out running) || !ReferenceEquals(running, job))
                return;
            Running.Remove(job.Key);
            Chunk chunk;
            if (job.Generation == _generation && ReferenceEquals(job.Edits.Storage, job.Storage) &&
                Chunks.TryGetValue(job.Key, out chunk))
            {
                // A failed read (a storage closing, or still streaming in) keeps any mesh shown and is tried
                // again later.
                if (job.Failed || job.Result == null)
                {
                    chunk.RetryAt = DateTime.UtcNow.AddSeconds(RETRY_SECONDS);
                }
                else
                {
                    chunk.Mesh = job.Result;
                    chunk.BuiltStamp = job.Stamp;
                }
            }
            StartPending();
        }

        static void Evict(DateTime now)
        {
            Expired.Clear();
            foreach (KeyValuePair<ChunkKey, Chunk> pair in Chunks)
            {
                if ((now - pair.Value.Seen).TotalSeconds > EVICT_SECONDS)
                    Expired.Add(pair.Key);
            }
            for (int i = 0; i < Expired.Count; i++)
                Chunks.Remove(Expired[i]);
            Expired.Clear();
        }

        static readonly Vector3 NeutralColor = new Vector3(0.42f, 0.40f, 0.38f);

        public void Build()
        {
            _triangles.Clear();
            for (int i = 0; i < _meshes.Count; i++)
            {
                VoxelMesh mesh = _meshes[i];
                int count = mesh.Positions.Length;
                if (_transformed.Length < count)
                {
                    _transformed = new Vector3D[count];
                    _lit = new Vector3[count];
                    _normals = new Vector3[count];
                }
                for (int v = 0; v < count; v++)
                {
                    // Mesh positions are planet-local: relative to the storage centre, the planet's centre.
                    Vector3D local = (Vector3D)mesh.Positions[v];
                    _transformed[v] = Vector3D.Transform(local, _toScene);
                    Vector3 normal = (Vector3)Vector3D.TransformNormal((Vector3D)mesh.Normals[v], _toScene);
                    normal.Normalize();
                    _normals[v] = normal;
                    Vector3 up = (Vector3)Vector3D.TransformNormal(local, _toScene);
                    if (up.Normalize() <= 1e-6f)
                        up = normal;
                    float shade = MathHelper.Clamp(
                        1f + RELIEF_STRENGTH * (Vector3.Dot(normal, _light) - Vector3.Dot(up, _light)),
                        MINIMUM_SHADE, MAXIMUM_SHADE);
                    _lit[v] = (_colors == null ? NeutralColor : _colors.Get(mesh.Materials[v])) * shade;
                }

                int[] indices = mesh.Indices;
                for (int t = 0; t + 2 < indices.Length; t += 3)
                {
                    if (IsBackFace(indices[t], indices[t + 1], indices[t + 2]))
                        continue;
                    SceneVertex a;
                    SceneVertex b;
                    SceneVertex c;
                    _camera.ToCameraSpace(ref _transformed[indices[t]], out a);
                    _camera.ToCameraSpace(ref _transformed[indices[t + 1]], out b);
                    _camera.ToCameraSpace(ref _transformed[indices[t + 2]], out c);
                    a.Attribute = _lit[indices[t]];
                    b.Attribute = _lit[indices[t + 1]];
                    c.Attribute = _lit[indices[t + 2]];
                    _triangles.Add(ref _camera, ref a, ref b, ref c);
                }
            }
            _triangles.Bin(_camera.Height);
        }

        // The ground is a closed surface seen from outside: a triangle facing away from the camera is behind the
        // front one. The face normal is oriented by the vertex normals (outward), whatever the index winding.
        bool IsBackFace(int i0, int i1, int i2)
        {
            Vector3D p0 = _transformed[i0];
            Vector3D face = Vector3D.Cross(_transformed[i1] - p0, _transformed[i2] - p0);
            double outward = Vector3D.Dot(face, (Vector3D)(_normals[i0] + _normals[i1] + _normals[i2]));
            if (outward == 0d)
                return false;
            double toward = Vector3D.Dot(face, p0 - _camera.Position);
            return outward > 0d ? toward > 0d : toward < 0d;
        }

        public void Draw(PixelCanvas canvas, float[] depthBuffer, int firstRow, int endRow)
        {
            if (_triangles.Count == 0 || depthBuffer == null)
                return;
            SceneRasterizer.DrawGouraud(canvas, depthBuffer, _triangles, firstRow, endRow);
        }
    }

    /// <summary>
    /// Planet cells whose ground another layer draws from the voxels: the terrain leaves its heightmap surface
    /// out there. Immutable; shared by the frames that draw the same chunks.
    /// </summary>
    internal sealed class TerrainCut
    {
        // The heightmap and the voxel surface differ by a few metres: ground that far above an edited cell still
        // counts, or a sliver of generated ground would stay over a crater's rim. Ground below one needs no cut:
        // what was added there is drawn over it.
        public const int PROBE_METERS = 4;
        const double CELL_METERS = 1 << PlanetVoxelEdits.CELL_SHIFT;

        readonly HashSet<long> _cells;
        readonly Vector3D _half;

        // Planet-local metres, grown by the probe.
        public readonly BoundingBoxD Bounds;

        public TerrainCut(HashSet<long> cells, Vector3D half)
        {
            _cells = cells;
            _half = half;
            var min = new Vector3I(int.MaxValue);
            var max = new Vector3I(int.MinValue);
            foreach (long key in cells)
            {
                Vector3I cell = PlanetVoxelEdits.Unpack(key);
                min = Vector3I.Min(min, cell);
                max = Vector3I.Max(max, cell);
            }
            Bounds = new BoundingBoxD(new Vector3D(min) * CELL_METERS - half - PROBE_METERS,
                new Vector3D(max + 1) * CELL_METERS - half + PROBE_METERS);
        }

        // Any thread: the set is never written after construction.
        public bool Covers(Vector3D local)
        {
            if (local.X < Bounds.Min.X || local.Y < Bounds.Min.Y || local.Z < Bounds.Min.Z ||
                local.X > Bounds.Max.X || local.Y > Bounds.Max.Y || local.Z > Bounds.Max.Z)
                return false;
            double radius = local.Length();
            if (radius <= 1d)
                return false;
            return Contains(local) || Contains(local - local * (PROBE_METERS / radius));
        }

        bool Contains(Vector3D local)
        {
            Vector3D voxel = (local + _half) / CELL_METERS;
            if (voxel.X < 0d || voxel.Y < 0d || voxel.Z < 0d)
                return false;
            return _cells.Contains(PlanetVoxelEdits.Pack(
                new Vector3I((int)Math.Floor(voxel.X), (int)Math.Floor(voxel.Y), (int)Math.Floor(voxel.Z))));
        }
    }
}
