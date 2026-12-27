// Stand without graphics: does a train drive INTO a building that covers its track and unload there?
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mafi;
using Mafi.Base;
using Mafi.Base.Prototypes.Trains;
using Mafi.Collections;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Static;
using Mafi.Core.Entities.Static.Commands;
using Mafi.Core.Entities.Static.Layout;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.Recipes;
using Mafi.Core.Game;
using Mafi.Core.Mods;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Core.Trains;

public sealed class TestMillMod : IMod {
    public bool IsUiOnly => false;
    public ModManifest Manifest { get; }
    public Option<IConfig> ModConfig => default;
    public ModJsonConfig JsonConfig { get; }
    public TestMillMod(ModManifest m) { Manifest = m; JsonConfig = new ModJsonConfig(this); }
    public void RegisterDependencies(DependencyResolverBuilder b, ProtosDb db, bool l) { }
    public void EarlyInit(DependencyResolver r) { }
    public void Initialize(DependencyResolver r, bool l) { }
    public void MigrateJsonConfig(VersionSlim v, Dict<string, object> d) { }
    public void Dispose() { }

    public void RegisterPrototypes(ProtoRegistrator reg) { }
}

public static partial class Sim {
    static object s_runner; static Mafi.Core.Simulation.SimLoopEvents s_loop;
    static EntitiesManager em; static ProtosDb db; static IConstructionManager constr;
    static object priv(object o, string n) {
        for (Type t = o.GetType(); t != null; t = t.BaseType) {
            var f = t.GetField(n, All | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(o);
            var p = t.GetProperty(n, All | BindingFlags.DeclaredOnly); if (p != null) return p.GetValue(o, null);
        }
        throw new Exception("no " + n);
    }
    static void step() {
        s_runner.GetType().GetMethod("Update", All).Invoke(s_runner, new object[] { (Fix32)priv(s_runner, "SimUpdateDurationMs") });
        s_runner.GetType().GetMethod("BlockUntilSimStepDone", All).Invoke(s_runner, null);
    }
    static void say(string s) { Console.WriteLine(s); }
    static T cmd<T>(T c) where T : Mafi.Core.Input.IInputCommand {
        var sch = Resolver.Resolve<Mafi.Core.Input.IInputScheduler>();
        sch.ScheduleInputCmd(c);
        for (int k = 0; k < 6 && !c.IsProcessed; k++) step();
        return c;
    }

    static readonly System.Diagnostics.Stopwatch s_watch = System.Diagnostics.Stopwatch.StartNew();
    static string s_err;
    /// Puts a building so that its lowest corner is at the tile, returns null when the game refuses.
    static IStaticEntity put(ILayoutEntityProto p, Tile2i corner, int z, Rotation90 rot = default(Rotation90)) {
        var t0 = new TileTransform(new Tile3i(1000, 1000, z), rot);
        var tiles = p.Layout.GetOccupiedTilesRelative(t0).AsEnumerable().ToList();
        int mx = tiles.Min(q => q.RelCoord.X), my = tiles.Min(q => q.RelCoord.Y);
        var c0 = tiles.Count > 0 ? p.Layout.GetOccupiedTilesRelative(t0) : default(ImmutableArray<OccupiedTileRelative>);
        var t = new TileTransform(new Tile3i(corner.X - mx, corner.Y - my, z), rot);
        var before = new HashSet<EntityId>(em.GetAllEntitiesOfType<IStaticEntity>().Select(q => q.Id));
        var c = cmd(new CreateStaticEntityCmd(((StaticEntityProto)p).Id, t));
        s_err = c.ErrorMessage;
        if (c.HasError) return null;
        var e = em.GetAllEntitiesOfType<IStaticEntity>().FirstOrDefault(q => !before.Contains(q.Id) && q.Prototype == p);
        if (e != null && !e.IsConstructed) constr.MarkConstructed(e);
        return e;
    }

    static int Play(string[] a) {
        s_runner = Resolver.Resolve(typeof(IMod).Assembly.GetType("Mafi.Core.GameLoop.GameRunner", true));
        s_runner.GetType().GetProperty("RunSimulationInBackgroundThread").SetValue(s_runner, false, null);
        s_loop = Resolver.Resolve<Mafi.Core.Simulation.SimLoopEvents>();
        em = Resolver.Resolve<EntitiesManager>(); db = Resolver.Resolve<ProtosDb>(); constr = Resolver.Resolve<IConstructionManager>();
        s_loop.SetSimPause(false); step();
        var unl = Resolver.Resolve<UnlockedProtosDb>();
        { var mp = db.Get<MachineProto>(new MachineProto.ID("IntegratedWorks_Mill")).Value; say("the mill can be built in the loaded save without research: " + mp.IsUnlocked + ", recipes unlocked " + mp.Recipes.AsEnumerable().Count(q => q.IsUnlocked)); }
        foreach (var p in db.All<Proto>().ToList()) if (!unl.IsUnlocked(p)) try { unl.Unlock(p); } catch (Exception) { }
        var ter = Resolver.Resolve<Mafi.Core.Terrain.TerrainManager>();
        say("map " + ter.TerrainWidth + "x" + ter.TerrainHeight + ", trains in the save " + Resolver.Resolve<TrainsManager>().Trains.Count);

        // a free strip
        const int LEN = 262, WID = 46;
        var used = new HashSet<Tile2i>();
        foreach (var e in em.GetAllEntitiesOfType<IStaticEntity>()) foreach (var q in e.OccupiedTiles) used.Add(e.CenterTile.Xy + q.RelCoord);
        Tile2i o = default(Tile2i); int best = -1000000; int z = 0;
        for (int y = 16; y < ter.TerrainHeight - WID - 16; y += 8) for (int x = 16; x < ter.TerrainWidth - LEN - 16; x += 8) {
            int bad = 0, land = 0; double lo0 = 1e9, hi0 = -1e9;
            for (int i = 0; i <= LEN && bad == 0; i += 2) for (int j = 0; j <= WID; j += 2) {
                var t = new Tile2i(x + i, y + j);
                if (used.Contains(t) || used.Contains(t + new RelTile2i(1, 1)) || ter.IsOffLimitsOrInvalid(t)) { bad++; break; }
                { double h = ter.GetHeight(t).Value.ToDouble(); if (h > 1) land++; lo0 = Math.Min(lo0, h); hi0 = Math.Max(hi0, h); }
            }
            int score = 10000 - (int)(100 * (hi0 - lo0)); if (bad == 0 && lo0 > 1 && score > best) { best = score; o = new Tile2i(x, y); z = (int)Math.Round((hi0 + lo0) / 2); }
        }
        if (best == -1000000) { say("no free place"); return 1; }
        for (int i = -4; i <= LEN + 4; i++) for (int j = -4; j <= WID + 4; j++) {
            var t = o + new RelTile2i(i, j); if (ter.IsOffLimitsOrInvalid(t)) continue;
            ter.SetHeightPreserveRelativeLayersNoPhysics(ter.ExtendTileIndex(t), new HeightTilesF(z));
        }
        say("place " + o + ", levelled to " + ter.GetHeight(o + new RelTile2i(50, 20)));

        { double lo = 1e9, hi = -1e9; Tile2i at = o; for (int i = 0; i <= LEN; i++) for (int j = 0; j <= WID; j++) { double v = ter.GetHeight(o + new RelTile2i(i, j)).Value.ToDouble(); lo = Math.Min(lo, v); if (v > hi) { hi = v; at = o + new RelTile2i(i, j); } }
          say("heights " + lo + " .. " + hi + " at " + at + " t=" + s_watch.Elapsed.TotalSeconds.ToString("0")); }
        foreach (int dz in new[] { 0, 1 }) { var tr0 = new TileTransform(new Tile3i(o.X + 92, o.Y + 26, z + dz)); var c0 = cmd(new CreateStaticEntityCmd(db.Get<TrainStationRootProto>(Ids.TrainTracks.TrainStationRoot).Value.Id, tr0)); say("probe root dz " + dz + " " + c0.HasError + " " + c0.ErrorMessage); if (!c0.HasError) { var pe = em.GetAllEntitiesOfType<TrainStationRoot>().First(); constr.MarkConstructed(pe); constr.StartDeconstruction(pe, false, EntityRemoveReason.Remove); constr.MarkDeconstructed(pe); break; } }
        // 1. the mill
        var millProto = db.Get<MachineProto>(new MachineProto.ID("IntegratedWorks_Mill")).Value;
        var millAt = o + new RelTile2i(44, 10);
        var mill = (Machine)put(millProto, millAt, z);
        say("1. mill " + (mill == null ? "REFUSED " + s_err : "built, " + mill.OccupiedTiles.Length + " tiles, ports " + mill.Ports.Length));
        if (mill == null) return 1;

        // 2. station under the roof
        var rootP = db.Get<TrainStationRootProto>(Ids.TrainTracks.TrainStationRoot).Value;
        var modP = db.Get<TrainStationModuleProto>(Ids.TrainTracks.TrainStationLoose).Value;
        var root = (TrainStationRoot)put(rootP, millAt + new RelTile2i(1, 1), z);
        say("2. station root under the roof: " + (root == null ? "REFUSED " + s_err : "built"));
        if (root == null) return 1;
        var mods = new List<TrainStationModule>(); var unitP = db.Get<TrainStationModuleProto>(Ids.TrainTracks.TrainStationUnit).Value;
        for (int i = 0; i < 18; i++) {
            var m = (TrainStationModule)put(i < 14 ? modP : unitP, millAt + new RelTile2i(3 + 5 * i, 1), z);
            if (m == null) say("   module " + i + " REFUSED " + s_err); else mods.Add(m);
        }
        say("   modules built " + mods.Count + ", in the group of the station " + root.Group.Value.StationEntities.Count);
        step(); step();
        say("   modules joined to the mill by a port: " + mods.Count(m => m.Ports.AsEnumerable().Any(p => p.IsConnected && p.ConnectedPort.Value.OwnerEntity == mill)) + " of " + mods.Count
            + ", joined ports of the mill " + mill.Ports.AsEnumerable().Count(p => p.IsConnected) + " of " + mill.Ports.Length);

        // 3. rails and the depot on one axis
        double axis = root.Waypoints.First.Position.Y.ToDouble();
        var trackP = db.Get<TrainTrackProto>(Ids.TrainTracks.GetTrackIdForShape(TrainTrackShapeType.Straight0, false, TrainTrackRadius.Inf, TrainTrackRampType.None, TrainTrackGradeFactor.G0, false)).Value;
        var graph = Resolver.Resolve<TrainTracksGraphManager>();
        var depP = db.All<TrainDepotProto>().First(q => !q.Id.Value.Contains("lec"));
        TrainDepot dep = null;
        for (int dy = -20; dy <= 20 && dep == null; dy++) {       // the corner that brings the exit of the depot onto the axis
            var t0 = new TileTransform(new Tile3i(o.X + 14, millAt.Y + dy, z));
            var w = depP.GetTransformedWaypoints(t0.Transform90RotFlip); double ey = w.Last.Position.Y.ToDouble() + t0.Position.CornerTile3f.Y.ToDouble();
            if (Math.Abs(ey - axis) > 0.01) continue;
            var c = cmd(new CreateStaticEntityCmd(depP.Id, t0)); s_err = c.ErrorMessage;
            dep = em.GetAllEntitiesOfType<TrainDepot>().FirstOrDefault(q => q.CenterTile == t0.Position);
            if (dep != null && !dep.IsConstructed) constr.MarkConstructed(dep);
        }
        say("3. depot " + (dep == null ? "REFUSED " + s_err : "built, exit at " + dep.Waypoints.Last.Position)); if (dep == null) return 1;
        double from = dep.Waypoints.Last.Position.X.ToDouble(), to = root.Waypoints.AsEnumerable().Min(q => q.Position.X.ToDouble());
        double after = mods.Last().Waypoints.AsEnumerable().Max(q => q.Position.X.ToDouble());
        var tracks = new List<TrainTrack>(); int refused = 0;
        Action<double> lay = x => {
            var t = trackP.GetTransformThatPositionsStartAt(new Tile3i((int)Math.Round(x), (int)Math.Floor(axis), z), Rotation90.Deg0, false);
            TrainTrack e; string er;
            if (graph.TryCreateTrainTrack(trackP, t, TrainTrackTrajectoryDirection.Bidirectional, out e, out er)) { constr.MarkConstructed(e); tracks.Add(e); } else { refused++; s_err = er; }
        };
        for (double x = Math.Round(from); x < Math.Round(to) - 0.5; x++) lay(x);
        int before = tracks.Count;
        for (double x = Math.Round(after); x < o.X + LEN - 4; x++) lay(x);
        say("   rails before the mill " + before + ", inside behind the station and after it " + (tracks.Count - before) + ", refused " + refused + (refused > 0 ? " " + s_err : "") + "; axis " + axis + ", first rail " + tracks[0].Waypoints.First.Position);

        // 4. a train as long as the station: locomotive II + 8 loose wagons II
        var ore = db.Get<ProductProto>(Ids.Products.IronOre).Value;
        var tm = Resolver.Resolve<TrainsManager>();
        var loco = db.All<LocomotiveProto>().Where(q => q.CarLength.Value == 10 && !q.Id.Value.ToLower().Contains("elec") && !q.Id.Value.ToLower().Contains("tender")).First();
        var wagon = db.Get<CargoWagonProto>(Ids.Trains.WagonT2Loose).Value;
        var cars = new List<TrainCarDesign> { new TrainCarDesign(loco, false, default(Option<ProductProto>), default(Option<ProductProto>)) };
        // from the head: steel, slag, coal, limestone, four of ore; the locomotive stands at the last two modules
        var steel = db.Get<ProductProto>(Ids.Products.Steel).Value; var slag = db.Get<ProductProto>(Ids.Products.Slag).Value;
        var coal = db.Get<ProductProto>(Ids.Products.Coal).Value; var lime = db.Get<ProductProto>(Ids.Products.Limestone).Value;
        var load = new[] { steel, slag, coal, lime, ore, ore, ore, ore };
        var unitW = db.Get<CargoWagonProto>(Ids.Trains.WagonT2Unit).Value;
        foreach (var q in load) cars.Add(new TrainCarDesign(q == steel ? unitW : wagon, false, q.SomeOption(), q.SomeOption()));
        for (int i = 0; i < mods.Count; i++) {
            var q = i >= 14 ? steel : load[7 - i / 2]; bool ok = mods[i].TryAssignProduct(q); mods[i].SetLoadingUnloading(q == steel || q == slag);
            if (!ok) say("   product not accepted by module " + i);
        }
        var line = Resolver.Resolve<TrainLinesManager>().CreateNewTrainLine();
        var add = cmd(new AddNewScheduleItemToTrainLineCmd(line.Id, root.Id, 10));
        say("4. line made, station added: " + (add.HasError ? add.ErrorMessage : "ok"));
        dep.EnqueueNewTrainConstruction(cars.ToImmutableArray(), line.Id, default(TrainNetworkIdOrNone), Option<Train>.None);
        for (int k = 0; k < 400 && tm.Trains.Count == 0; k++) { dep.TryQuickBuildCurrentTrain(); step(); }
        if (tm.Trains.Count == 0) { say("   train not built"); return 1; }
        var tr = tm.Trains[tm.Trains.Count - 1];
        say("   train " + loco.Id + " + 8 x " + wagon.Id + ", length " + tr.Data.TotalLength);

        s_train = tr; s_mods = mods;
        say("   with the products set, ports of the mill joined: " + mill.Ports.AsEnumerable().Count(p => p.IsConnected) + " of " + mill.Ports.Length);
        // 5. drive
        bool loaded = false; string last = ""; int inside = 0; bool stopped = false; long start = 0;
        for (int i = 0; i < 6000; i++) {
            step();
            foreach (var l in tr.Locomotives) typeof(Locomotive).GetMethods(All).Where(m => m.Name == "Cheat_Refuel" || m.Name == "Cheat_FillFuel").ToList().ForEach(m => { if (m.GetParameters().Length == 0) m.Invoke(l, null); });
            if (tr.IsSpawned && !loaded) {
                loaded = true;
                { int wi = 0; foreach (var cw in tr.CargoWagons) { foreach (var w in cw.SubCars.AsEnumerable().OfType<CargoWagon.SubCargoWagon>()) if (load[wi] != steel && load[wi] != slag) w.SetCargoNoChecks(new ProductQuantity(load[wi], w.Capacity)); wi++; } }
                s_start = start = tr.SubCargoWagons.AsEnumerable().Sum(w => (long)w.Cargo.Quantity.Value);
                say("   " + i + ": left the depot, ore on board " + start);
            }
            string now = tr.StateForUi + (tr.CurrentStation.HasValue ? " at the station" : "");
            if (now != last || i % 600 == 0) {
                double hx = tr.IsSpawned ? tr.GetTrainHeadPosition().X.ToDouble() - millAt.X : double.NaN;
                say("   " + i + ": " + now + ", head at x " + hx.ToString("0.0") + " of the mill (0..96), ore on board " + tr.SubCargoWagons.AsEnumerable().Sum(w => (long)w.Cargo.Quantity.Value)
                    + ", " + stock());
                last = now;
            }
            if (tr.CurrentStation.HasValue) stopped = true;
            if (stopped && tr.SubCargoWagons.AsEnumerable().Any(w => w.Cargo.Quantity.Value > 0 && w.Cargo.Product == steel) && !tr.SubCargoWagons.AsEnumerable().Any(w => w.Cargo.Quantity.Value > 0 && w.Cargo.Product == ore)) { say("   " + i + ": the ore is unloaded, steel is on board; " + stock()); break; }
            if (!tr.CurrentStation.HasValue && stopped) { say("   " + i + ": left the station; " + stock()); break; }
        }
        say("   aligned wagons " + string.Join(" ", tr.CargoWagons.AsEnumerable().Select(w => (w.Position2f.X.ToDouble() - millAt.X).ToString("0.0"))));

        // 6. out on the other side
        tr.SmartNavigateTo(tracks.Last());
        for (int i = 0; i < 3000; i++) {
            step(); double tail = tr.CargoWagons.AsEnumerable().Min(w => w.Position2f.X.ToDouble()) - millAt.X;
            if (i % 300 == 0) say("   " + i + ": " + tr.StateForUi + " last wagon at x " + tail.ToString("0.0"));
            if (tail > 96) { say("6. the whole train left the mill on the other side after " + i + " ticks"); break; }
        }
        for (int k = 0; k < 600; k++) step();
        say("   in the end " + stock());

        // 7. the other way round: a mill over a finished station
        constr.StartDeconstruction(mill, false, EntityRemoveReason.Remove); constr.MarkDeconstructed(mill); step(); step();
        say("7. mill removed " + mill.IsDestroyed + ", station still there " + !root.IsDestroyed);
        var again = put(millProto, millAt, z); say("   mill over the finished station: " + (again == null ? "REFUSED " + s_err : "built"));
        Save("mill"); say("8. saved");
        return 0;
    }
    static string sum(IEnumerable<ProductQuantity> all) { return string.Join(", ", all.Where(q => q.Quantity.Value > 0).GroupBy(q => q.Product.Id.Value).Select(g => g.Key.Replace("Product_", "") + " " + g.Sum(q => (long)q.Quantity.Value))); }
    static string stock() { return "wagons [" + sum(s_train.SubCargoWagons.AsEnumerable().Select(w => w.Cargo)) + "], modules [" + sum(s_mods.Where(m => m.StoredProductQuantity.HasValue).Select(m => m.StoredProductQuantity.Value)) + "]"; }
    static long s_start; static Train s_train; static List<TrainStationModule> s_mods;
    static void Save(string name) {
        using (var f = File.Create(Path.Combine(Path.GetDirectoryName(typeof(Sim).Assembly.Location), name + ".save")))
            Resolver.Resolve<Mafi.Core.SaveGame.SaveManager>().SaveGame(f, Mafi.Core.SaveGame.SaveCompressionType.Gzip);
    }
}
