using System;
using System.Collections.Generic;
using System.Linq;
using Mafi;
using Mafi.Base;
using Mafi.Base.Prototypes.Trains;
using Mafi.Core;
using Mafi.Core.Buildings.Storages;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Static;
using Mafi.Core.Entities.Static.Layout;
using Mafi.Core.Entities.Validators;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Input;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Core.Simulation;
using Mafi.Core.Terrain;
using Mafi.Core.Trains;
using Mafi.Serialization;

namespace IntegratedWorks;

/// <summary>What the player can do with the station of a mill. Saved as a number, as the game may save commands that wait.</summary>
internal enum MillAction {
    /// <summary>Every missing piece is placed; modules without a product get the usual one.</summary>
    Build,
    Remove,
    /// <summary>Module, product: the number in <see cref="MillStations.Products"/>.</summary>
    SetProduct,
}

public sealed class MillStationCmd : InputCommand {
    public readonly EntityId Mill;
    internal readonly MillAction Action;
    public readonly int Module, Product;

    internal MillStationCmd(EntityId mill, MillAction action, int module = 0, int product = 0) {
        Mill = mill;
        Action = action;
        Module = module;
        Product = product;
    }

    private static readonly Action<object, BlobWriter> s_serialize = (o, w) => ((MillStationCmd)o).SerializeData(w);
    private static readonly Action<object, BlobReader> s_deserialize = (o, r) => ((MillStationCmd)o).DeserializeData(r);

    public static void Serialize(MillStationCmd value, BlobWriter writer) {
        if (writer.TryStartClassSerialization(value)) writer.EnqueueDataSerialization(value, s_serialize);
    }

    protected override void SerializeData(BlobWriter writer) {
        base.SerializeData(writer);
        EntityId.Serialize(Mill, writer);
        writer.WriteInt((int)Action);
        writer.WriteInt(Module);
        writer.WriteInt(Product);
    }

    public new static MillStationCmd Deserialize(BlobReader reader) {
        if (reader.TryStartClassDeserialization(out MillStationCmd obj)) reader.EnqueueDataDeserialization(obj, s_deserialize);
        return obj;
    }

    protected override void DeserializeData(BlobReader reader) {
        base.DeserializeData(reader);
        reader.SetField(this, nameof(Mill), EntityId.Deserialize(reader));
        reader.SetField(this, nameof(Action), (MillAction)reader.ReadInt());
        reader.SetField(this, nameof(Module), reader.ReadInt());
        reader.SetField(this, nameof(Product), reader.ReadInt());
    }
}

/// <summary>
/// The station under the roof of a mill. It is made of vanilla buildings, so nothing of ours goes into the save: what belongs
/// to a mill is found by its place.
/// </summary>
[GlobalDependency(RegistrationMode.AsEverything, false, false)]
public sealed class MillStations : ICommandProcessor<MillStationCmd>, IAction<MillStationCmd> {
    /// <summary>A piece of the station in tiles of the layout of the mill. Rails end at both walls of the hall.</summary>
    private readonly struct Piece {
        internal readonly int X, Width, Depth, Module;
        internal readonly bool IsRail;
        internal Piece(int x, int width, int depth, int module = -1, bool isRail = false) {
            X = x; Width = width; Depth = depth; Module = module; IsRail = isRail;
        }
    }

    /// <summary>The row of the front edge of the station, behind the columns of the roof.</summary>
    private const int Row = MillData.Columns, Root = 1;
    /// <summary>Numbers in <see cref="Products"/>. A save may hold a command that waits, so they do not change. Slag left crushed in 0.0.8 and 0.0.9 only.</summary>
    private const int Ore = 0, Scrap = 1, Limestone = 2, Coal = 3, Slag = 4, Steel = 5, SlagCrushed = 6, OreCrushed = 7, Graphite = 8,
        CopperOre = 9, CopperOreCrushed = 10, CopperScrap = 11, Sand = 12, Sulfur = 13, Acid = 14, Water = 15, Copper = 16;

    private static readonly Piece[] s_pieces = pieces().ToArray();

    private static IEnumerable<Piece> pieces() {
        yield return new Piece(Root, 2, MillData.Strip);         // first: modules join the station of the root
        for (int i = 0; i < MillData.Modules; i++)
            yield return new Piece(MillData.FirstModule + MillData.ModuleWidth * i, MillData.ModuleWidth, MillData.Strip, i);
        for (int x = 0; x < MillData.Width; x++)
            if (x < Root || x >= MillData.FirstModule + MillData.ModuleWidth * MillData.Modules) yield return new Piece(x, 1, 2, isRail: true);
    }

    private readonly EntitiesManager m_entities;
    private readonly EntitiesCreator m_creator;
    private readonly TerrainOccupancyManager m_occupancy;
    private readonly TerrainManager m_terrain;
    private bool m_dug;
    private readonly TrainTracksGraphManager m_tracks;
    private readonly ProtosDb m_protos;
    private readonly IUpgradesManager m_upgrades;
    private readonly EntitiesCloneConfigHelper m_configs;
    /// <summary>Mills whose switch was turned just now; the game is still going through its list of upgrades then.</summary>
    private readonly List<(Machine mill, MillKind from, MillKind to)> m_turned = new List<(Machine, MillKind, MillKind)>();
    private string m_problem;
    private EntityId m_problemMill;

    /// <summary>In the order of the numbers above.</summary>
    internal readonly ProductProto[] Products;
    /// <summary>What the mill itself takes and makes, for its window.</summary>
    internal readonly ProductProto[] Needs, Makes;

    public MillStations(EntitiesManager entities, EntitiesCreator creator, TerrainOccupancyManager occupancy, TerrainManager terrain, TrainTracksGraphManager tracks,
            ProtosDb protos, IConstructionManager construction, IUpgradesManager upgrades, EntitiesCloneConfigHelper configs, ISimLoopEvents simLoop) {
        m_entities = entities;
        m_creator = creator;
        m_occupancy = occupancy;
        m_terrain = terrain;
        m_tracks = tracks;
        m_protos = protos;
        m_upgrades = upgrades;
        m_configs = configs;
        Products = new[] { Ids.Products.IronOre, Ids.Products.IronScrap, Ids.Products.Limestone, Ids.Products.Coal, Ids.Products.Slag, Ids.Products.Steel, Ids.Products.SlagCrushed, Ids.Products.IronOreCrushed, Ids.Products.Graphite,
                Ids.Products.CopperOre, Ids.Products.CopperOreCrushed, Ids.Products.CopperScrap, Ids.Products.Sand, Ids.Products.Sulfur, Ids.Products.Acid, Ids.Products.Water, Ids.Products.Copper }
            .Select(id => protos.GetOrThrow<ProductProto>(id)).ToArray();
        Needs = MillData.Needs.Select(id => protos.GetOrThrow<ProductProto>(id)).ToArray();
        Makes = MillData.Makes.Select(id => protos.GetOrThrow<ProductProto>(id)).ToArray();
        construction.EntityStartedDeconstruction.AddNonSaveable(this, millGoes);     // a finished mill
        entities.StaticEntityRemoved.AddNonSaveable(this, millGoes);                 // one that was never finished
        simLoop.UpdateStart.AddNonSaveable(this, turnStations);
    }

    internal static bool IsMill(IEntity entity) => entity is Machine machine && MillKinds.TryGet(machine.Prototype, out _);
    internal static bool IsRaw(MillKind kind, int module) => module < MillData.RawModules(kind);
    private static bool isBrought(int product) => product != Slag && product != Steel && product != SlagCrushed && product != Copper;
    private static int oreOf(MillKind kind) => kind.IsCopper ? kind.Has(MillOption.Crushing) ? CopperOre : CopperOreCrushed : kind.Has(MillOption.Crushing) ? Ore : OreCrushed;

    /// <summary>
    /// Along the train from its tail, a wagon takes two modules. Steel: 4 modules of ore, 4 of scrap, 2 of limestone, 2 of coal, 4 of slag, 6 of steel.
    /// Copper: 4 of ore, 4 of scrap, 2 of sand, 2 of coal, 1 of acid, 3 of slag, 6 of copper; sulfur takes the place of some sand, and the acid
    /// makes room for water, when the mill makes its acid itself. Arc furnaces take electrodes instead of coal.
    /// </summary>
    internal static int UsualProduct(MillKind kind, int module) =>
        module >= MillData.SlagEnd ? kind.IsCopper ? Copper : Steel
        : module >= MillData.RawModules(kind) ? Slag
        : module >= MillData.FirstFuel + MillData.FuelModules ? kind.Has(MillOption.Acid) ? Water : Acid
        : module >= MillData.FirstFuel ? kind.Has(MillOption.Arc) ? Graphite : Coal
        : module < 4 ? oreOf(kind)
        : !kind.IsCopper ? module < 8 ? Scrap : Limestone
        : module < 8 ? CopperScrap : module == 9 && kind.Has(MillOption.Acid) ? Sulfur : Sand;

    /// <summary>What the player can have a raw module bring, in the order of the clicks.</summary>
    internal static int[] Choices(MillKind kind, int module) {
        switch (MillData.ShapeOf(kind, module)) {
            case '#': return new[] { Graphite };
            case '@': return kind.Has(MillOption.Acid) ? new[] { Water } : new[] { Acid, Water };
        }
        var all = new List<int> { oreOf(kind), kind.IsCopper ? CopperScrap : Scrap };
        all.Add(kind.IsCopper ? Sand : Limestone);
        if (!kind.Has(MillOption.Arc)) all.Add(Coal);
        if (kind.Has(MillOption.Acid)) all.Add(Sulfur);
        return all.ToArray();
    }

    /// <summary>What a click on a raw module gives it next.</summary>
    internal int NextRaw(MillKind kind, int module, ProductProto now) {
        int[] order = Choices(kind, module);
        return order[(Array.IndexOf(order, Array.IndexOf(Products, now)) + 1) % order.Length];      // what the mill does not take becomes ore
    }

    /// <summary>A switch was turned: modules with the usual product of the old kind get the usual one of the new kind, ore changes between plain and crushed.</summary>
    internal void MillTurned(Machine mill, MillKind from, MillKind to) => m_turned.Add((mill, from, to));

    /// <summary>Mills built before 0.0.11 stand on flat ground, which would fill the way down for trucks; the game digs only while it builds.</summary>
    private void dig(Machine mill) {
        if (!(mill.ConstructionState is ConstructionState.Constructed or ConstructionState.PreparingUpgrade or ConstructionState.BeingUpgraded) || !MillKinds.TryGet(mill.Prototype, out _)) return;
        var dug = new HashSet<Tile2i>();
        foreach (OccupiedVertexRelative vertex in mill.OccupiedVertices) {
            if (!vertex.TerrainHeightSlim.HasValue || vertex.TerrainHeightSlim.Value.Value >= 0) continue;
            Tile2iAndIndex tile = m_terrain.ExtendTileIndex(mill.CenterTile.Xy + vertex.RelCoord);
            HeightTilesF height = (mill.CenterTile.Height + vertex.TerrainHeightSlim.Value.AsThicknessTilesI).HeightTilesF;
            if (m_terrain.GetHeight(tile.Index) <= height) continue;
            m_terrain.SetHeightPreserveRelativeLayersNoPhysics(tile, height);
            dug.Add(tile.TileCoord);
        }
        foreach (Tile2i corner in dug)                           // their concrete goes too
            for (int i = 0; i < 4; i++) {
                Tile2iAndIndex tile = m_terrain.ExtendTileIndex(corner - new RelTile2i(i & 1, i >> 1));
                if (m_terrain.HasTileSurface(tile.Index)) m_terrain.ClearCustomSurface(tile);
            }
        if (dug.Count > 0) Log.Info($"IntegratedWorks: {dug.Count} points of ground dug out under mill {mill.Id}");
    }

    private void turnStations() {
        if (!m_dug) {                                            // the first step after the game was loaded
            m_dug = true;
            foreach (Machine mill in m_entities.GetAllEntitiesOfType<Machine>().ToList()) dig(mill);
        }
        if (m_turned.Count == 0) return;
        foreach ((Machine mill, MillKind from, MillKind to) in m_turned) if (!mill.IsDestroyed) turnStation(mill, from, to);
        m_turned.Clear();
    }

    private void turnStation(Machine mill, MillKind from, MillKind to) {
        for (int i = 0; i < MillData.Modules; i++) {
            int usual = UsualProduct(to, i), before = UsualProduct(from, i);
            if (!(ModuleAt(mill, i) is TrainStationModule module)) continue;
            if (!isRight(to, i, module)) {
                if (!swap(to, i, module)) {
                    m_problem = "a module for " + Products[usual].Strings.Name.TranslatedString + " could not be put in place";
                    m_problemMill = mill.Id;
                }
                continue;
            }
            int now = productOf(module);
            if (now == before) {
                if (usual != before) assign(module, usual);
            } else if (insteadOf(to, i, now) is int right) {     // the player gave it ore: of the kind the mill takes
                assign(module, right);
            }
        }
    }

    /// <summary>Whether the module is for units or loose products as its port of the mill is.</summary>
    private static bool isRight(MillKind kind, int module, TrainStationModule there) => there.ProductType.Equals(typeFor(kind, module));
    private static ProductType typeFor(MillKind kind, int module) {
        char shape = MillData.ShapeOf(kind, module);
        return shape == '#' ? CountableProductProto.ProductType : shape == '@' ? FluidProductProto.ProductType : LooseProductProto.ProductType;
    }

    /// <summary>What a module has to hold instead, null when it is right: plain and crushed ore, crushed slag, which no mill makes any more, and what a copper mill has no use for.</summary>
    private static int? insteadOf(MillKind kind, int module, int product) {
        if (product == SlagCrushed) return Slag;
        if (product == Ore || product == OreCrushed || product == CopperOre || product == CopperOreCrushed) return product == oreOf(kind) ? (int?)null : oreOf(kind);
        return kind.IsCopper && product >= 0 && IsRaw(kind, module) && !Choices(kind, module).Contains(product) ? UsualProduct(kind, module) : (int?)null;
    }
    private int productOf(TrainStationModule there) => Array.IndexOf(Products, there.StoredProduct.ValueOrNull);

    /// <summary>The game turns a module into one of the other type as it does an upgrade; both cost the same, so no materials are needed.</summary>
    private bool swap(MillKind kind, int module, TrainStationModule there) {
        TrainStationModuleProto proto = m_protos.All<TrainStationModuleProto>().Where(p => p.ProductType.Equals(typeFor(kind, module)) && p.IsRadiationShielded == there.IsRadiationShielded
            && p.ElectrificationType == there.Prototype.ElectrificationType).OrderBy(p => p.Id.Value.StartsWith(Ids.TrainTracks.TrainStationUnit.Value) || p.Id.Value.StartsWith(Ids.TrainTracks.TrainStationLoose.Value) ? 0 : 1).FirstOrDefault();
        if (proto == null) return false;
        int product = UsualProduct(kind, module);
        EntityConfigData config = m_configs.CreateConfigFrom(there).CreateCopyWithNewProto(proto);
        config.Transform = null;                                 // it stays where it is
        config.SetStorageStoredProduct(Products[product]);
        config.SetBool("IsForLoading", !isBrought(product));     // as TrainStationModule.AddToConfig
        return m_upgrades.TryStartUpgrade(there, proto, config, true);
    }

    /// <summary>The module of the station at this place, null when there is none.</summary>
    internal TrainStationModule ModuleAt(Machine mill, int module) => find(mill, s_pieces[1 + module]) as TrainStationModule;

    /// <summary>How many pieces are there, and how many of them are ready to work.</summary>
    internal void Count(Machine mill, out int placed, out int built) {
        placed = built = 0;
        MillKinds.TryGet(mill.Prototype, out MillKind kind);
        foreach (Piece piece in s_pieces) {
            if (!(find(mill, piece) is StaticEntity entity)) continue;
            if (piece.Module >= 0 && entity.IsConstructed && (!isRight(kind, piece.Module, (TrainStationModule)entity) || insteadOf(kind, piece.Module, productOf((TrainStationModule)entity)) != null)) continue;        // the button puts the right one there
            placed++;
            if (entity.IsConstructed) built++;
        }
    }

    internal static int Pieces => s_pieces.Length;

    /// <summary>What did not work the last time, null when all is well.</summary>
    internal string ProblemOf(Machine mill) => mill.Id == m_problemMill ? m_problem : null;

    /// <summary>Whether the player has researched everything the station is made of.</summary>
    internal bool IsUnlocked(MillKind kind) => s_pieces.Select(piece => protoFor(piece, kind)).Distinct().All(proto => proto.IsUnlocked);

    public void Invoke(MillStationCmd cmd) {
        string error = null;
        if (!m_entities.TryGetEntity(cmd.Mill, out Machine mill) || !IsMill(mill)) error = "the mill was not found";
        else if (cmd.Action == MillAction.Build) error = Build(mill);
        else if (cmd.Action == MillAction.Remove) error = Remove(mill);
        else if (!MillKinds.TryGet(mill.Prototype, out MillKind kind) || cmd.Module < 0 || !IsRaw(kind, cmd.Module) || cmd.Product < 0 || cmd.Product >= Products.Length || !isBrought(cmd.Product)) error = "no such module or product";
        else if (!(ModuleAt(mill, cmd.Module) is TrainStationModule module)) error = "the module is not built";
        else if (!assign(module, cmd.Product)) error = "the module does not take this product";
        m_problem = error;                                       // the window shows it until the next command
        m_problemMill = cmd.Mill;
        if (error == null) cmd.SetResultSuccess();
        else cmd.SetResultError("Integrated Works: " + error);
    }

    /// <summary>Returns what was in the way, null when the whole station stands.</summary>
    internal string Build(Machine mill) {
        if (mill.ConstructionState is ConstructionState.InDeconstruction or ConstructionState.PendingDeconstruction or ConstructionState.Deconstructed) return "the mill is being demolished";
        string error = null;
        MillKinds.TryGet(mill.Prototype, out MillKind kind);
        foreach (Piece piece in s_pieces) {
            StaticEntity there = find(mill, piece);
            if (there == null) {
                there = place(mill, piece, kind, out string refused);
                if (there == null) {
                    error = error ?? refused;
                    if (piece.X == Root) return error;           // no station without its root
                    continue;
                }
            } else if (there.ConstructionState == ConstructionState.InDeconstruction || there.ConstructionState == ConstructionState.PendingDeconstruction) {
                there.AbortDeconstruction();
            }
            if (!(there is TrainStationModule module)) continue;
            if (!isRight(kind, piece.Module, module)) {
                if (!swap(kind, piece.Module, module)) error = error ?? "a module cannot be replaced now";
            } else if (insteadOf(kind, piece.Module, productOf(module)) is int right) assign(module, right);
            else if (module.StoredProduct.IsNone) assign(module, UsualProduct(kind, piece.Module));
        }
        return error;
    }

    internal string Remove(Machine mill) {
        string error = null;
        foreach (Piece piece in s_pieces.Reverse()) {            // the root last
            if (!(find(mill, piece) is StaticEntity entity)) continue;
            EntityValidationResult can = m_entities.CanRemoveEntity(entity, EntityRemoveReason.Remove);
            if (can.IsError) error = error ?? can.ErrorMessage;
            else entity.StartDeconstructionIfCan();
        }
        return error;
    }

    private void millGoes(IStaticEntity entity) {
        if (IsMill(entity) && Remove((Machine)entity) is string error) Log.Warning("IntegratedWorks: a part of the station stays: " + error);
    }

    private bool assign(TrainStationModule module, int product) {
        if (!module.TryAssignProduct(Products[product])) return false;
        module.SetLoadingUnloading(!isBrought(product));
        return true;
    }

    private IStaticEntityProto protoFor(Piece piece, MillKind kind) => m_protos.GetOrThrow<StaticEntityProto>(
        piece.IsRail ? Ids.TrainTracks.GetTrackIdForShape(TrainTrackShapeType.Straight0, false, TrainTrackRadius.Inf, TrainTrackRampType.None, TrainTrackGradeFactor.G0, false)
        : piece.Module < 0 ? Ids.TrainTracks.TrainStationRoot
        : MillData.ShapeOf(kind, piece.Module) == '#' ? Ids.TrainTracks.TrainStationUnit
        : MillData.ShapeOf(kind, piece.Module) == '@' ? Ids.TrainTracks.TrainStationFluid : Ids.TrainTracks.TrainStationLoose);

    /// <summary>What stands at the place of the piece, if it can be this piece: also an electrified one.</summary>
    private StaticEntity find(Machine mill, Piece piece) {
        Tile2i tile = mill.Prototype.Layout.Transform(new RelTile2i(piece.X, Row), mill.Transform);
        if (!m_occupancy.TryGetOccupyingEntityAt(tile.ExtendZ(mill.Transform.Position.Z), out StaticEntity there, id => id == mill.Id)) return null;
        bool fits = piece.IsRail ? there is TrainTrack : piece.Module < 0 ? there is TrainStationRoot : there is TrainStationModule;
        return fits ? there : null;
    }

    private StaticEntity place(Machine mill, Piece piece, MillKind kind, out string error) {
        var proto = (LayoutEntityProto)protoFor(piece, kind);
        if (!proto.TryCheckUnlocked(out error)) return null;
        TileTransform t = transformOf(mill, piece, proto);
        if (proto is TrainTrackProto rail) return m_tracks.TryCreateTrainTrack(rail, t, TrainTrackTrajectoryDirection.Bidirectional, out TrainTrack track, out error) ? track : null;
        if (!m_creator.TryCreateStaticEntity(proto, t, out StaticEntity entity, out error)) return null;
        EntityValidationResult added = m_entities.TryAddEntity(entity);
        if (!added.IsError) return entity;
        ((IEntityFriend)entity).Destroy();
        error = added.ErrorMessage;
        return null;
    }

    /// <summary>Turns the piece with the mill and moves it so that it covers its own tiles.</summary>
    private static TileTransform transformOf(Machine mill, Piece piece, LayoutEntityProto proto) {
        TileTransform m = mill.Transform;
        EntityLayout layout = mill.Prototype.Layout;
        Tile2i a = layout.Transform(new RelTile2i(piece.X, Row), m), b = layout.Transform(new RelTile2i(piece.X + piece.Width - 1, Row + piece.Depth - 1), m);
        bool flip = m.IsReflected && !piece.IsRail;
        int x = int.MaxValue, y = int.MaxValue;
        foreach (OccupiedTileRelative tile in proto.Layout.GetOccupiedTilesRelative(new TileTransform(Tile3i.Zero, m.Rotation, flip))) {
            x = Math.Min(x, tile.RelCoord.X);
            y = Math.Min(y, tile.RelCoord.Y);
        }
        return new TileTransform(new Tile3i(Math.Min(a.X, b.X) - x, Math.Min(a.Y, b.Y) - y, m.Position.Z), m.Rotation, flip);
    }
}
