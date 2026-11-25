using System;
using System.Collections.Generic;
using Acrux.Render3D.Models;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.Game.WorldEnvironment;
using Sandbox.ModAPI;
using VRage.Game.Entity;
using VRage.ModAPI;
using VRageMath;

namespace Acrux.Render3D.Props
{
    /// <summary>
    /// A planet's environment items of one kind, as the game places them: every environment sector the planet has
    /// loaded around the region (children of the planet entity), each item at its sector's centre plus its own
    /// offset and rotation. An item whose model index is negative was removed (a tree cut down, a plant picked)
    /// and is left out, as the game's own instance buffers leave it. Sectors only exist where the game streams
    /// them in, near players and cameras; farther out the planet's terrain draws bare.
    /// </summary>
    internal abstract class EnvironmentItemLayer : PropLayer
    {
        // A sector's live item list, expanded into props on the paint coordinator: a planet region holds thousands
        // of items, too many to place on the game thread every frame.
        struct SectorItems
        {
            public IReadOnlyList<ItemInfo> Items;
            public Vector3D Center;
            public MeshAsset[] Models;
        }

        // An owner's models by id. The game only appends to its model list (ids are dense), so new ids show up at
        // the end; a model stays null while it is loading, or for good when this layer does not draw it.
        sealed class OwnerModels
        {
            public readonly List<MyPhysicalModelDefinition> Definitions = new List<MyPhysicalModelDefinition>();
            public readonly List<MeshAsset> Models = new List<MeshAsset>();
            public MeshAsset[] Snapshot;
        }

        readonly List<IMyEntity> _entities = new List<IMyEntity>();
        readonly List<MyEntity> _sectors = new List<MyEntity>();
        // By model definition: whether this layer draws it (asked once per definition).
        readonly Dictionary<MyPhysicalModelDefinition, bool> _accepted =
            new Dictionary<MyPhysicalModelDefinition, bool>();
        readonly Dictionary<IMyEnvironmentOwner, OwnerModels> _owners =
            new Dictionary<IMyEnvironmentOwner, OwnerModels>();
        readonly List<SectorItems> _sectorItems = new List<SectorItems>();
        BoundingSphereD _sphere;
        MatrixD _worldToScene;
        bool _expanded;

        // Whether this layer draws items of this model.
        protected abstract bool Accepts(MyPhysicalModelDefinition model);

        protected abstract int TriangleBudget { get; }

        public override bool HasContent
        {
            get { return _sectorItems.Count > 0 || base.HasContent; }
        }

        // Game thread. The sectors of every planet within the region, and the models their items use.
        public void Capture(ref SceneCapture capture)
        {
            BeginCapture(ref capture, TriangleBudget);
            _sectorItems.Clear();
            _expanded = false;
            foreach (OwnerModels models in _owners.Values)
                models.Snapshot = null;
            _sphere = new BoundingSphereD(capture.CenterWorld, capture.Radius);
            _worldToScene = capture.WorldToScene;
            _entities.AddRange(MyAPIGateway.Entities.GetTopMostEntitiesInSphere(ref _sphere));
            for (int e = 0; e < _entities.Count; e++)
            {
                var planet = _entities[e] as MyPlanet;
                if (planet != null && !planet.MarkedForClose && planet.Hierarchy != null)
                    AddPlanet(planet);
            }
            _entities.Clear();
            EndCapture();
        }

        void AddPlanet(MyPlanet planet)
        {
            _sectors.Clear();
            planet.Hierarchy.QuerySphere(ref _sphere, _sectors);
            for (int s = 0; s < _sectors.Count; s++)
            {
                var sector = _sectors[s] as MyEnvironmentSector;
                if (sector == null || sector.IsClosed || sector.MarkedForClose)
                    continue;
                MyEnvironmentDataView view = sector.DataView;
                IMyEnvironmentOwner owner = sector.Owner;
                IReadOnlyList<ItemInfo> items = view == null ? null : view.Items;
                if (owner == null || items == null || items.Count == 0)
                    continue;
                _sectorItems.Add(new SectorItems
                {
                    Items = items,
                    Center = sector.SectorCenter,
                    Models = ModelsOf(owner)
                });
            }
            _sectors.Clear();
        }

        // Game thread: MeshAssets loads and caches only there.
        MeshAsset[] ModelsOf(IMyEnvironmentOwner owner)
        {
            OwnerModels models;
            if (!_owners.TryGetValue(owner, out models))
            {
                models = new OwnerModels();
                _owners[owner] = models;
            }
            if (models.Snapshot != null)
                return models.Snapshot;

            while (models.Definitions.Count <= short.MaxValue)
            {
                MyPhysicalModelDefinition next = owner.GetModelForId((short)models.Definitions.Count);
                if (next == null)
                    break;
                models.Definitions.Add(next);
                models.Models.Add(null);
            }
            for (int id = 0; id < models.Definitions.Count; id++)
            {
                if (models.Models[id] != null)
                    continue;
                MyPhysicalModelDefinition definition = models.Definitions[id];
                if (IsAccepted(definition))
                    models.Models[id] = Resolve(definition.Model);
            }
            models.Snapshot = models.Models.ToArray();
            return models.Snapshot;
        }

        // Paint coordinator, before the props are selected.
        protected override void Expand()
        {
            if (_expanded)
                return;
            _expanded = true;
            double radiusSquared = _sphere.Radius * _sphere.Radius;
            for (int s = 0; s < _sectorItems.Count; s++)
            {
                try
                {
                    AddSector(_sectorItems[s], radiusSquared);
                }
                catch (Exception)
                {
                    // A sector switching its detail on the game's workers swaps or refills its item list under
                    // us: what was placed stays, the rest is read again next frame.
                }
            }
        }

        void AddSector(SectorItems sector, double radiusSquared)
        {
            IReadOnlyList<ItemInfo> items = sector.Items;
            MeshAsset[] models = sector.Models;
            int count = items.Count;
            for (int i = 0; i < count; i++)
            {
                ItemInfo item = items[i];
                if (item.ModelIndex < 0 || item.ModelIndex >= models.Length)
                    continue;
                MeshAsset model = models[item.ModelIndex];
                if (model == null)
                    continue;
                Vector3D world = sector.Center + item.Position;
                if (Vector3D.DistanceSquared(world, _sphere.Center) > radiusSquared)
                    continue;
                MatrixD itemToWorld = MatrixD.CreateFromQuaternion(item.Rotation);
                itemToWorld.Translation = world;
                MatrixD toScene = itemToWorld * _worldToScene;
                Add(model, ref toScene, Vector3.One, PropTint.Textured);
            }
        }

        bool IsAccepted(MyPhysicalModelDefinition definition)
        {
            bool accepted;
            if (!_accepted.TryGetValue(definition, out accepted))
            {
                accepted = !string.IsNullOrEmpty(definition.Model) && Accepts(definition);
                _accepted[definition] = accepted;
            }
            return accepted;
        }
    }

    /// <summary>Trees and bushes: every environment item that is not foraged.</summary>
    internal sealed class VegetationLayer : EnvironmentItemLayer
    {
        protected override string PendingDescription
        {
            get { return "vegetation models"; }
        }

        protected override int TriangleBudget
        {
            get { return Render3DSettings.Current.VegetationTriangles; }
        }

        protected override bool Accepts(MyPhysicalModelDefinition model)
        {
            return !(model is MyForageableDefinition);
        }
    }

    /// <summary>The plants, mushrooms and other items a player can forage, until they are picked.</summary>
    internal sealed class ForageableLayer : EnvironmentItemLayer
    {
        protected override string PendingDescription
        {
            get { return "forageable models"; }
        }

        protected override int TriangleBudget
        {
            get { return Render3DSettings.Current.ForageableTriangles; }
        }

        protected override bool Accepts(MyPhysicalModelDefinition model)
        {
            return model is MyForageableDefinition;
        }
    }
}
