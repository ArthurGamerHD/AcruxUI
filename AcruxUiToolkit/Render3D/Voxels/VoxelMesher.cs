using System;
using System.Collections.Generic;
using VRage.ModAPI;
using VRage.Voxels;
using VRageMath;

namespace Acrux.Render3D.Voxels
{
    internal sealed class VoxelMesh
    {
        public int Level;
        // Map-local metres, relative to the storage centre (the entity's translation).
        public Vector3[] Positions;
        public Vector3[] Normals;
        public byte[] Materials;
        public int[] Indices;

        public static VoxelMesh Empty(int level)
        {
            return new VoxelMesh
            {
                Level = level,
                Positions = new Vector3[0],
                Normals = new Vector3[0],
                Materials = new byte[0],
                Indices = new int[0]
            };
        }
    }

    internal static class VoxelMesher
    {
        const byte ISO_LEVEL = 127;

        // Surface nets over a storage range: one vertex per cell the surface crosses, at the mean of its edge
        // crossings, and a quad around every sample edge the surface crosses. min/max is the lod-0 voxel range
        // the mesh owns (inclusive, exclusive), read at the given level. keep, when set, is asked for each quad
        // with the lod-0 voxel coordinate of its sample edge; quads it rejects are left out.
        public static VoxelMesh Build(IMyStorage storage, Vector3I size, Vector3I min, Vector3I max, int level,
            Func<Vector3I, bool> keep, out bool failed, out bool uniform)
        {
            failed = false;
            uniform = false;
            VoxelMesh empty = VoxelMesh.Empty(level);

            // Lod-level samples of the whole storage and of the chunk's owned range [own0, own1).
            var samples = new Vector3I(((size.X - 1) >> level) + 1, ((size.Y - 1) >> level) + 1,
                ((size.Z - 1) >> level) + 1);
            Vector3I own0 = new Vector3I(min.X >> level, min.Y >> level, min.Z >> level);
            Vector3I own1 = Vector3I.Min(new Vector3I(
                ((max.X - 1) >> level) + 1, ((max.Y - 1) >> level) + 1, ((max.Z - 1) >> level) + 1), samples);
            // Edges entering the storage from its outside belong to the first chunk along each axis.
            if (own0.X == 0) own0.X = -1;
            if (own0.Y == 0) own0.Y = -1;
            if (own0.Z == 0) own0.Z = -1;
            // Samples needed: one before the owned range to one past it, within the storage.
            Vector3I read0 = Vector3I.Max(own0 - 1, Vector3I.Zero);
            Vector3I read1 = Vector3I.Min(own1, samples - 1);
            if (read1.X < read0.X || read1.Y < read0.Y || read1.Z < read0.Z)
                return empty;

            var data = new MyStorageData();
            try
            {
                if (storage.Closed || storage.MarkedForClose)
                {
                    failed = true;
                    return null;
                }
                // The octree answers "all empty" or "all solid" without generating anything: no surface.
                int margin = 1 << level;
                var box = new BoundingBox(new Vector3(read0 * margin) - margin, new Vector3((read1 + 1) * margin) + margin);
                ContainmentType content = storage.Intersect(ref box, true);
                if (content == ContainmentType.Disjoint || content == ContainmentType.Contains)
                {
                    uniform = true;
                    return empty;
                }
                data.Resize(read0, read1);
                // Pinned, the storage cannot be closed under the read.
                storage.PinAndExecute(() =>
                    storage.ReadRange(data, MyStorageDataTypeFlags.ContentAndMaterial, level, read0, read1));
            }
            catch (Exception)
            {
                // A storage closing under us, or one that cannot serve this level: draw nothing for now.
                failed = true;
                return null;
            }

            // Cells, by their minimum corner sample, from own0 - 1 to own1 - 1.
            Vector3I cellMin = own0 - 1;
            Vector3I cells = own1 - own0 + 1;
            var cellVertex = new int[cells.X * cells.Y * cells.Z];
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var materials = new List<byte>();
            var indices = new List<int>();
            float step = 1 << level;
            // Level samples sit where the game's own mesher puts them: sample p at p * 2^level voxels from the
            // storage corner (MyIsoMesh: PositionScale = 1 << lod).
            Vector3 half = new Vector3(size) * 0.5f;
            var corner = new float[8];

            for (int z = cellMin.Z; z < own1.Z; z++)
            for (int y = cellMin.Y; y < own1.Y; y++)
            for (int x = cellMin.X; x < own1.X; x++)
            {
                int cell = (x - cellMin.X) + cells.X * ((y - cellMin.Y) + cells.Y * (z - cellMin.Z));
                cellVertex[cell] = -1;
                int inside = 0;
                for (int i = 0; i < 8; i++)
                {
                    corner[i] = Content(data, read0, samples, x + (i & 1), y + ((i >> 1) & 1), z + (i >> 2));
                    if (corner[i] > ISO_LEVEL)
                        inside++;
                }
                if (inside == 0 || inside == 8)
                    continue;

                Vector3 sum = Vector3.Zero;
                int crossings = 0;
                for (int a = 0; a < 8; a++)
                {
                    for (int axis = 0; axis < 3; axis++)
                    {
                        int b = a | (1 << axis);
                        if (b == a)
                            continue;
                        bool aInside = corner[a] > ISO_LEVEL;
                        bool bInside = corner[b] > ISO_LEVEL;
                        if (aInside == bInside)
                            continue;
                        float t = (ISO_LEVEL + 0.5f - corner[a]) / (corner[b] - corner[a]);
                        var pa = new Vector3(a & 1, (a >> 1) & 1, a >> 2);
                        var pb = new Vector3(b & 1, (b >> 1) & 1, b >> 2);
                        sum += pa + (pb - pa) * t;
                        crossings++;
                    }
                }
                Vector3 local = new Vector3(x, y, z) + sum / crossings;

                // Content falls toward the outside; its negative gradient is the outward normal.
                Vector3 gradient = new Vector3(
                    corner[1] + corner[3] + corner[5] + corner[7] - corner[0] - corner[2] - corner[4] - corner[6],
                    corner[2] + corner[3] + corner[6] + corner[7] - corner[0] - corner[1] - corner[4] - corner[5],
                    corner[4] + corner[5] + corner[6] + corner[7] - corner[0] - corner[1] - corner[2] - corner[3]);
                Vector3 normal = -gradient;
                if (normal.Normalize() <= 1e-6f)
                    normal = Vector3.Up;

                // The fullest corner's material colors the vertex.
                int fullest = 0;
                for (int i = 1; i < 8; i++)
                {
                    if (corner[i] > corner[fullest])
                        fullest = i;
                }
                byte material = Material(data, read0, read1, x + (fullest & 1), y + ((fullest >> 1) & 1),
                    z + (fullest >> 2));

                cellVertex[cell] = positions.Count;
                positions.Add(local * step - half);
                normals.Add(normal);
                materials.Add(material);
            }

            // A crossed sample edge from (x,y,z) along an axis is shared by the four cells around it.
            for (int z = own0.Z; z < own1.Z; z++)
            for (int y = own0.Y; y < own1.Y; y++)
            for (int x = own0.X; x < own1.X; x++)
            {
                bool here = Content(data, read0, samples, x, y, z) > ISO_LEVEL;
                for (int axis = 0; axis < 3; axis++)
                {
                    int ex = x + (axis == 0 ? 1 : 0);
                    int ey = y + (axis == 1 ? 1 : 0);
                    int ez = z + (axis == 2 ? 1 : 0);
                    if ((Content(data, read0, samples, ex, ey, ez) > ISO_LEVEL) == here)
                        continue;
                    if (keep != null && !keep(new Vector3I(x << level, y << level, z << level)))
                        continue;

                    // The two axes perpendicular to the edge; cells at offsets 0/-1 along each.
                    int u = (axis + 1) % 3;
                    int v = (axis + 2) % 3;
                    int c00 = CellAt(cellVertex, cellMin, cells, x, y, z, u, v, -1, -1);
                    int c10 = CellAt(cellVertex, cellMin, cells, x, y, z, u, v, 0, -1);
                    int c11 = CellAt(cellVertex, cellMin, cells, x, y, z, u, v, 0, 0);
                    int c01 = CellAt(cellVertex, cellMin, cells, x, y, z, u, v, -1, 0);
                    if (c00 < 0 || c10 < 0 || c11 < 0 || c01 < 0)
                        continue;
                    // The rasterizer draws both windings; only the split matters.
                    indices.Add(c00);
                    indices.Add(c10);
                    indices.Add(c11);
                    indices.Add(c00);
                    indices.Add(c11);
                    indices.Add(c01);
                }
            }

            if (keep != null && indices.Count == 0)
                return empty;
            return new VoxelMesh
            {
                Level = level,
                Positions = positions.ToArray(),
                Normals = normals.ToArray(),
                Materials = materials.ToArray(),
                Indices = indices.ToArray()
            };
        }

        static int CellAt(int[] cellVertex, Vector3I cellMin, Vector3I cells, int x, int y, int z, int u, int v,
            int du, int dv)
        {
            int px = x, py = y, pz = z;
            if (u == 0) px += du; else if (u == 1) py += du; else pz += du;
            if (v == 0) px += dv; else if (v == 1) py += dv; else pz += dv;
            px -= cellMin.X;
            py -= cellMin.Y;
            pz -= cellMin.Z;
            if (px < 0 || py < 0 || pz < 0 || px >= cells.X || py >= cells.Y || pz >= cells.Z)
                return -1;
            return cellVertex[px + cells.X * (py + cells.Y * pz)];
        }

        // A sample by its storage-wide lod coordinates; outside the storage it is empty.
        static float Content(MyStorageData data, Vector3I read0, Vector3I samples, int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= samples.X || y >= samples.Y || z >= samples.Z)
                return 0f;
            return data.Content(x - read0.X, y - read0.Y, z - read0.Z);
        }

        static byte Material(MyStorageData data, Vector3I read0, Vector3I read1, int x, int y, int z)
        {
            x = Math.Max(read0.X, Math.Min(read1.X, x)) - read0.X;
            y = Math.Max(read0.Y, Math.Min(read1.Y, y)) - read0.Y;
            z = Math.Max(read0.Z, Math.Min(read1.Z, z)) - read0.Z;
            var point = new Vector3I(x, y, z);
            return data.Material(ref point);
        }
    }
}
