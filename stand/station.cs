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
        if (Environment.GetEnvironmentVariable("OLD") != null) return Old();
        var unl = Resolver.Resolve<UnlockedProtosDb>();
        if (Environment.GetEnvironmentVariable("DUMP") != null) return Dump();
        if (Environment.GetEnvironmentVariable("RESEARCH") != null) return Research(unl);
        string millId = Environment.GetEnvironmentVariable("MILL") ?? "IntegratedWorks_Steel";         // or MILL=IntegratedWorks_Copper
        { var mp = db.Get<MachineProto>(new MachineProto.ID(millId)).Value; say("the mill can be built in the loaded save without research: " + mp.IsUnlocked + ", recipes unlocked " + mp.Recipes.AsEnumerable().Count(q => q.IsUnlocked)); }
        { var all = db.All<MachineProto>().Where(q => q.Id.Value.StartsWith(Cu ? "IntegratedWorks_Copper" : "IntegratedWorks_Steel")).ToList(); say("kinds of the mill: " + all.Count + ", unlocked " + all.Count(q => q.IsUnlocked) + ", recipes unlocked " + all.Sum(q => q.Recipes.AsEnumerable().Count(w => w.IsUnlocked)) + ", in the toolbar " + string.Join(" ", db.All<MachineProto>().Where(q => q.Id.Value.StartsWith("IntegratedWorks_") && q.Graphics.Categories.IsNotEmpty).Select(q => q.Id.Value))); }
        foreach (var p in db.All<Proto>().ToList()) if (!unl.IsUnlocked(p)) try { unl.Unlock(p); } catch (Exception) { }
        var ter = Resolver.Resolve<Mafi.Core.Terrain.TerrainManager>();
        say("map " + ter.TerrainWidth + "x" + ter.TerrainHeight + ", trains in the save " + Resolver.Resolve<TrainsManager>().Trains.Count);

        // a free strip
        int LEN = Environment.GetEnvironmentVariable("TURNS") != null ? 120 : 300, WID = LEN == 120 ? 104 : 64;
        var used = new HashSet<Tile2i>();
        foreach (var e in em.GetAllEntitiesOfType<IStaticEntity>()) foreach (var q in e.OccupiedTiles) used.Add(e.CenterTile.Xy + q.RelCoord);
        Tile2i o = default(Tile2i); int best = -1000000; int z = 0;
        var hint = (Environment.GetEnvironmentVariable("PLACE") ?? "").Split(',');          // "x,y" found by an earlier run on the same save: the search takes half a minute
        int givenx = hint.Length == 2 ? int.Parse(hint[0]) : 0, giveny = hint.Length == 2 ? int.Parse(hint[1]) : 0;
        int step0 = LEN == 120 ? 16 : 8; for (int y = giveny > 0 ? giveny : 48; y < (giveny > 0 ? giveny + 1 : ter.TerrainHeight - WID - 48); y += step0) for (int x = givenx > 0 ? givenx : 48; x < (givenx > 0 ? givenx + 1 : ter.TerrainWidth - LEN - 48); x += step0) {
            int bad = 0, land = 0; double lo0 = 1e9, hi0 = -1e9;
            for (int i = 0; i <= LEN && bad == 0; i += 2) for (int j = 0; j <= WID; j += 2) {
                var t = new Tile2i(x + i, y + j);
                if (used.Contains(t) || used.Contains(t + new RelTile2i(1, 1)) || ter.IsOffLimitsOrInvalid(t)) { bad++; break; }
                { double h = ter.GetHeight(t).Value.ToDouble(); if (h > 1) land++; lo0 = Math.Min(lo0, h); hi0 = Math.Max(hi0, h); }
            }
            int score = 10000 - (int)(100 * (hi0 - lo0)); if (bad == 0 && lo0 > 1 && score > best) { best = score; o = new Tile2i(x, y); z = (int)Math.Round((hi0 + lo0) / 2); }
        }
        if (best == -1000000) { say("no free place"); return 1; }
        int M = LEN == 120 ? 40 : 4; for (int i = -M; i <= LEN + M; i++) for (int j = -M; j <= WID + M; j++) {
            var t = o + new RelTile2i(i, j); if (ter.IsOffLimitsOrInvalid(t)) continue;
            ter.SetHeightPreserveRelativeLayersNoPhysics(ter.ExtendTileIndex(t), new HeightTilesF(z));
        }
        say("place " + o + ", levelled to " + ter.GetHeight(o + new RelTile2i(50, 20)));

        { double lo = 1e9, hi = -1e9; Tile2i at = o; for (int i = 0; i <= LEN; i++) for (int j = 0; j <= WID; j++) { double v = ter.GetHeight(o + new RelTile2i(i, j)).Value.ToDouble(); lo = Math.Min(lo, v); if (v > hi) { hi = v; at = o + new RelTile2i(i, j); } }
          say("heights " + lo + " .. " + hi + " at " + at + " t=" + s_watch.Elapsed.TotalSeconds.ToString("0")); }
        foreach (int dz in new[] { 0, 1 }) { var tr0 = new TileTransform(new Tile3i(o.X + 92, o.Y + 26, z + dz)); var c0 = cmd(new CreateStaticEntityCmd(db.Get<TrainStationRootProto>(Ids.TrainTracks.TrainStationRoot).Value.Id, tr0)); say("probe root dz " + dz + " " + c0.HasError + " " + c0.ErrorMessage); if (!c0.HasError) { var pe = em.GetAllEntitiesOfType<TrainStationRoot>().First(); constr.MarkConstructed(pe); constr.StartDeconstruction(pe, false, EntityRemoveReason.Remove); constr.MarkDeconstructed(pe); break; } }
        // 1. the mill
        var millProto = db.Get<MachineProto>(new MachineProto.ID(millId)).Value;
        var millAt = o + new RelTile2i(44, 10);
        var mill = (Machine)put(millProto, millAt, z);
        say("1. mill " + (mill == null ? "REFUSED " + s_err : "built, " + mill.OccupiedTiles.Length + " tiles, ports " + mill.Ports.Length));
        if (mill == null) return 1;
        Pit(mill, "after building");

        if (Environment.GetEnvironmentVariable("PERF") != null) return Perf(mill, o, z, LEN, WID);

        // 2. station under the roof, placed by the mod itself with one command
        var millMod = AppDomain.CurrentDomain.GetAssemblies().First(q => q.GetName().Name == "IntegratedWorks");
        var stations = Resolver.Resolve(millMod.GetType("IntegratedWorks.MillStations", true));
        Func<Machine, int, int, int, string> act = (mm, action, module, product) => {
            var ct = millMod.GetType("IntegratedWorks.MillStationCmd", true).GetConstructors(All)[0];
            var c = (Mafi.Core.Input.InputCommand<bool>)ct.Invoke(new object[] { mm.Id, Enum.ToObject(millMod.GetType("IntegratedWorks.MillAction", true), action), module, product });
            cmd(c); return c.HasError ? c.ErrorMessage : "ok";
        };
        Func<Machine, int, TrainStationModule> moduleAt = (mm, i) => (TrainStationModule)stations.GetType().GetMethod("ModuleAt", All).Invoke(stations, new object[] { mm, i });
        Func<Machine, string> count = mm => { var ar = new object[] { mm, 0, 0 }; stations.GetType().GetMethod("Count", All).Invoke(stations, ar); return ar[1] + " placed, " + ar[2] + " ready"; };
        Action finish = () => { foreach (var q in em.GetAllEntitiesOfType<IEntityWithTrainTrack>().OfType<IStaticEntity>().ToList()) if (!q.IsConstructed) constr.MarkConstructed(q); };
        if (Environment.GetEnvironmentVariable("TURNS") != null) return Turns(millProto, mill, o, z, act, moduleAt, count, finish);
        say("2. one click: " + act(mill, 0, 0, 0) + ", " + count(mill)); finish(); say("   " + count(mill));
        if (Environment.GetEnvironmentVariable("KEEP") != null) { Pit(mill, "before saving"); for (int i = 0; i < 20; i++) step(); Save("kept"); say("saved with the mill"); return 0; }
        if (Environment.GetEnvironmentVariable("SHOW") != null) return Show(mill, millAt, z, act, finish);
        if (Environment.GetEnvironmentVariable("WORK") != null) return Work(mill, millAt);
        if (Environment.GetEnvironmentVariable("UPGRADE") != null) return Upgrade(mill);
        if (Environment.GetEnvironmentVariable("SCRAP") != null) return Scrap(mill, moduleAt);
        if (Environment.GetEnvironmentVariable("STORAGE") != null) { free(true); insta(false); Storage(mill, int.Parse(Environment.GetEnvironmentVariable("KIND") ?? "0")); return 0; }
        if (Environment.GetEnvironmentVariable("SYSTEMS") != null && Cu) return CopperSystems(mill, moduleAt, act);
        if (Environment.GetEnvironmentVariable("SYSTEMS") != null) return Systems(mill, millAt, moduleAt, act);
        if (Environment.GetEnvironmentVariable("NUMBERS") != null) return Numbers(mill);
        if (Environment.GetEnvironmentVariable("ELEC") != null) return Electric(mill, millAt, z, count, act, finish);
        var root = em.GetAllEntitiesOfType<TrainStationRoot>().First(q => mill.OccupiedTiles.AsEnumerable().Any(w => mill.CenterTile.Xy + w.RelCoord == q.CenterTile.Xy));
        var mods = Enumerable.Range(0, 22).Select(i => moduleAt(mill, i)).ToList();
        say("   modules " + mods.Count(q => q != null) + ", in the group of the station " + root.Group.Value.StationEntities.Count);
        for (int i = 0; i < 22; i++) say("   module " + i + ": " + mods[i].StoredProduct.Value.Id + (mods[i].IsForLoading ? " load" : " unload"));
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
        double from = dep.Waypoints.Last.Position.X.ToDouble(), to = millAt.X;
        double after = mods.Last().Waypoints.AsEnumerable().Max(q => q.Position.X.ToDouble());
        var tracks = new List<TrainTrack>(); int refused = 0;
        Action<double> lay = x => {
            var t = trackP.GetTransformThatPositionsStartAt(new Tile3i((int)Math.Round(x), (int)Math.Floor(axis), z), Rotation90.Deg0, false);
            TrainTrack e; string er;
            if (graph.TryCreateTrainTrack(trackP, t, TrainTrackTrajectoryDirection.Bidirectional, out e, out er)) { constr.MarkConstructed(e); tracks.Add(e); } else { refused++; s_err = er; }
        };
        for (double x = Math.Round(from); x < Math.Round(to) - 0.5; x++) lay(x);
        int before = tracks.Count;
        after = millAt.X + 116; for (double x = Math.Round(after); x < o.X + LEN - 4; x++) lay(x);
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
        var load = new[] { steel, steel, slag, slag, coal, lime, ore, ore, ore, ore };
        var unitW = db.Get<CargoWagonProto>(Ids.Trains.WagonT2Unit).Value;
        foreach (var q in load) cars.Add(new TrainCarDesign(q == steel ? unitW : wagon, false, q.SomeOption(), q.SomeOption()));
        var line = Resolver.Resolve<TrainLinesManager>().CreateNewTrainLine();
        var add = cmd(new AddNewScheduleItemToTrainLineCmd(line.Id, root.Id, 10));
        say("4. line made, station added: " + (add.HasError ? add.ErrorMessage : "ok"));
        dep.EnqueueNewTrainConstruction(cars.ToImmutableArray(), line.Id, default(TrainNetworkIdOrNone), Option<Train>.None);
        for (int k = 0; k < 400 && tm.Trains.Count == 0; k++) { dep.TryQuickBuildCurrentTrain(); step(); }
        if (tm.Trains.Count == 0) { say("   train not built"); return 1; }
        var tr = tm.Trains[tm.Trains.Count - 1];
        say("   train " + loco.Id + " + 10 x " + wagon.Id + ", length " + tr.Data.TotalLength);

        s_train = tr; s_mods = mods;
        say("   with the products set, ports of the mill joined: " + mill.Ports.AsEnumerable().Count(p => p.IsConnected) + " of " + mill.Ports.Length);
        // 5. drive
        bool loaded = false; string last = ""; int inside = 0; bool stopped = false; long start = 0;
        for (int i = 0; i < 9000; i++) {
            step();
            foreach (var l in tr.Locomotives) typeof(Locomotive).GetMethods(All).Where(m => m.Name == "Cheat_Refuel" || m.Name == "Cheat_FillFuel").ToList().ForEach(m => { if (m.GetParameters().Length == 0) m.Invoke(l, null); });
            if (tr.IsSpawned && !loaded) {
                loaded = true;
                { int wi = 0; foreach (var cw in tr.CargoWagons) { foreach (var w in cw.SubCars.AsEnumerable().OfType<CargoWagon.SubCargoWagon>()) if (load[wi] != steel && load[wi] != slag) w.SetCargoNoChecks(new ProductQuantity(load[wi], w.Capacity)); wi++; } }
                s_start = start = tr.SubCargoWagons.AsEnumerable().Sum(w => (long)w.Cargo.Quantity.Value);
                say("   " + i + ": left the depot, ore on board " + start);
                Decide(mill, root, tr);
            }
            string now = tr.StateForUi + (tr.CurrentStation.HasValue ? " at the station" : "");
            if (now != last || i % 600 == 0) {
                double hx = tr.IsSpawned ? tr.GetTrainHeadPosition().X.ToDouble() - millAt.X : double.NaN;
                say("   " + i + ": " + now + ", head at x " + hx.ToString("0.0") + " of the mill (0..116), ore on board " + tr.SubCargoWagons.AsEnumerable().Sum(w => (long)w.Cargo.Quantity.Value)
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
            if (tail > 116) { say("6. the whole train left the mill on the other side after " + i + " ticks"); break; }
        }
        for (int k = 0; k < 600; k++) step();
        say("   in the end " + stock());

        // 7. the mill goes: the station goes with it, the rails outside stay
        tr.SmartNavigateTo(tracks.Last());
        say("   before the mill goes the train is " + tr.StateForUi + ", its last wagon at x " + (tr.CargoWagons.AsEnumerable().Min(w => w.Position2f.X.ToDouble()) - millAt.X).ToString("0.0"));
        constr.StartDeconstruction(mill, false, EntityRemoveReason.Remove); step(); step();
        say("7. mill goes: root " + root.ConstructionState + ", modules " + string.Join(" ", mods.GroupBy(q => q.ConstructionState).Select(g => g.Key + " " + g.Count())) + ", rails outside untouched " + tracks.Count(q => q.IsConstructed) + " of " + tracks.Count);
        Save("mill"); say("8. saved");
        return 0;
    }
    static void cheat(object o, string name, params object[] v) { o.GetType().GetMethod(name, All).Invoke(o, v); }
    /// Everything the mill needs is there: what does it really take, make and let into the air in 60 s?
    static int Work(Machine mill, Tile2i at) {
        cheat(Resolver.Resolve<Mafi.Core.Factory.ElectricPower.ElectricityManager>(), "Cheat_IgnoreMissingPower", true);
        cheat(Resolver.Resolve<Mafi.Core.Population.WorkersManager>(), "Cheat_IgnoreMissingWorkers", true);
        foreach (var p in mill.Ports.AsEnumerable()) if (p.Name == 'W') say("port of water: " + p.Position + " (mill from " + at + "), looks " + p.Direction + ", " + p.Type + ", " + p.ShapePrototype.Id);
        say("needs " + mill.Prototype.ElectricityConsumed + ", workers " + mill.Prototype.Costs.Workers + ", maintenance " + mill.Prototype.Costs.Maintenance.MaintenancePerMonth + ", price " + mill.Prototype.Costs.BaseConstructionCost);
        var air = Resolver.Resolve<Mafi.Core.Environment.AirPollutionManager>();
        Func<string> state = () => string.Join(", ", ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<object>().Concat(((System.Collections.IEnumerable)buffers(mill, "m_outputBuffers")).Cast<object>()).Cast<IProductBufferReadOnly>().Select(q => q.Product.Id.Value.Replace("Product_", "") + " " + q.Quantity + "/" + q.Capacity));
        say("empty: " + mill.CurrentState + "; " + state());
        foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.Capacity);
        say("filled: " + state());
        Func<string> sums = () => string.Join(" ", air.Stats.GetType().BaseType.GetProperties(All).Where(q => q.PropertyType == typeof(QuantityLarge)).Select(q => q.Name + " " + q.GetValue(air.Stats, null)));
        say("air before: " + sums());
        var loop = Resolver.Resolve<Mafi.Core.Simulation.ISimLoopEvents>();
        var modules = em.GetAllEntitiesOfType<TrainStationModule>().ToList();
        long from = loop.CurrentStep.Value; int k = 0; var marks = new[] { 5, 595, 1195, 4800 };
        say(Totals(mill));
        for (int i = 0; i < 6000 && k < marks.Length; i++) {
            step(); long t = loop.CurrentStep.Value - from;
            if (t >= marks[k]) { k++; say("tick " + t + " (steps of the stand " + (i + 1) + "): " + mill.CurrentState + "; " + state() + "; modules [" + sum(modules.Where(m => m.StoredProductQuantity.HasValue).Select(m => m.StoredProductQuantity.Value)) + "]; air " + sums()); }
        }
        say(Totals(mill));
        // no train comes: raw materials are filled up again and again until there is no room for what the mill makes
        from = loop.CurrentStep.Value; int n = 0;
        do { foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.UsableCapacity); step(); n++; } while (n < 2500 && (n < 5 || mill.CurrentState == Machine.State.Working));
        say("no trains: " + mill.CurrentState + " after " + (loop.CurrentStep.Value - from) / 10 + " s; " + state()); say(Totals(mill));
        // the player demolishes the modules of steel: the station must not count the mill for it any more
        var steelM = modules.Where(m => m.StoredProduct.HasValue && m.StoredProduct.Value.Id == Ids.Products.Steel).Skip(1).ToList(); foreach (var m in steelM) { constr.StartDeconstruction(m, false, EntityRemoveReason.Remove); constr.MarkDeconstructed(m); } step(); step();
        say("one module of steel left: " + Totals(mill));
        return 0;
    }
    /// Exhaust cleaning is added while the mill works, runs for 60 s and is taken away again.
    static int Upgrade(Machine mill) {
        cheat(Resolver.Resolve<Mafi.Core.Factory.ElectricPower.ElectricityManager>(), "Cheat_IgnoreMissingPower", true);
        cheat(Resolver.Resolve<Mafi.Core.Population.WorkersManager>(), "Cheat_IgnoreMissingWorkers", true);
        var manager = Resolver.Resolve<Mafi.Core.Entities.Static.IUpgradesManager>(); var loop = Resolver.Resolve<Mafi.Core.Simulation.ISimLoopEvents>();
        var air = Resolver.Resolve<Mafi.Core.Environment.AirPollutionManager>(); var modules = em.GetAllEntitiesOfType<TrainStationModule>().ToList();
        Func<long> smoke = () => (long)Convert.ToDouble(air.Stats.GetType().BaseType.GetProperties(All).First(q => q.Name == "Lifetime").GetValue(air.Stats, null).ToString());
        Func<string, int> all = p => mill.GetOutputQuantityFor(db.Get<ProductProto>(new ProductProto.ID("Product_" + p)).Value).Value + modules.Where(m => m.StoredProduct.HasValue && m.StoredProduct.Value.Id.Value == "Product_" + p).Sum(m => m.CurrentQuantity.Value);
        Func<string, int> raw = p => mill.GetInputQuantityFor(db.Get<ProductProto>(new ProductProto.ID("Product_" + p)).Value).Value;
        Func<string> what = () => mill.Prototype.Id.Value + " " + mill.ConstructionState + " " + mill.CurrentState + ", recipes " + string.Join("+", mill.RecipesAssigned.AsEnumerable().Select(q => q.Id.Value)) + ", ports " + mill.Ports.AsEnumerable().Count(q => q.IsConnected) + "/" + mill.Ports.Length
            + "; in " + string.Join(" ", new[] { "IronOre", "Limestone", "Coal", "Water" }.Select(q => q + " " + raw(q))) + "; out with modules " + string.Join(" ", new[] { "Steel", "Slag", "Sulfur" }.Select(q => q + " " + all(q))) + "; air " + smoke();
        Action<int> run = ticks => { long t0 = loop.CurrentStep.Value; while (loop.CurrentStep.Value - t0 < ticks) step(); };
        Action fill = () => { foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.UsableCapacity); };
        Action<MachineProto> turn = to => {
            string why; say("-> " + to.Id + ": possible " + ((IUpgradableEntity)mill).CanReplaceWith(to, null, out var err) + " " + err + ", next tier " + ((MachineProto)mill.Prototype).Upgrade.NextTier + ", previous " + ((MachineProto)mill.Prototype).Upgrade.PreviousTier);
            var c = cmd(new ReplaceEntityCmd(mill, to)); say("   command " + (c.HasError ? c.ErrorMessage : "ok") + ": " + mill.ConstructionState);
            EntityConstructionProgress st; if (((UpgradesManager)manager).TryGetConstructionState(mill, out st)) say("   to be brought " + string.Join(", ", st.Buffers.AsEnumerable().Select(q => q.Capacity + " " + q.Product.Id.Value)));
            run(24); say("   while waiting: " + what()); if (mill.ConstructionState == ConstructionState.Constructed) { step(); return; }
            say("   finished " + ((UpgradesManager)manager).TryFinishUpgradeImmediately(mill, false, out why) + " " + why); step(); step();
        };
        if (Environment.GetEnvironmentVariable("UPGRADE") == "2") insta(false);          // materials have to be brought
        fill(); run(600); say("before: " + what());
        var clean = kind(1); var plain = mill.Prototype;
        say("clean one: unlocked " + clean.IsUnlocked + ", power " + clean.ElectricityConsumed + ", workers " + clean.Costs.Workers + ", maintenance " + clean.Costs.Maintenance.MaintenancePerMonth + ", price " + clean.Costs.BaseConstructionCost);
        if (Environment.GetEnvironmentVariable("UPGRADE") == "2") {                      // the button pressed twice: called off with the kind it is now
            cmd(new ReplaceEntityCmd(mill, clean)); run(24); var c2 = mill.ConstructionState; var off = cmd(new ReplaceEntityCmd(mill, (MachineProto)mill.Prototype)); run(24);
            say("called off: " + c2 + " -> " + (off.HasError ? off.ErrorMessage : "ok") + ", " + what());
        }
        turn(clean); say("after: " + what());
        foreach (var p in mill.Ports.AsEnumerable()) if (p.Name == 'Z' || p.Name == 'W') say("   port " + p.Name + " at x " + (p.Position.X - mill.CenterTile.X) + ", y " + (p.Position.Y - mill.CenterTile.Y) + " from the middle, looks " + p.Direction + ", " + p.Type + ", " + p.ShapePrototype.Id);
        fill(); run(100); int r0 = raw("IronOre"), l0 = raw("Limestone"), c0 = raw("Coal"), w0 = raw("Water"), s0 = all("Steel"), g0 = all("Slag"), u0 = all("Sulfur"); long a0 = smoke();
        run(600); say("60 s of work: ore " + (r0 - raw("IronOre")) + ", limestone " + (l0 - raw("Limestone")) + ", coal " + (c0 - raw("Coal")) + ", water " + (w0 - raw("Water")) + " -> steel " + (all("Steel") - s0) + ", slag " + (all("Slag") - g0) + ", sulfur " + (all("Sulfur") - u0) + ", pollution " + (smoke() - a0));
        foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_outputBuffers")).Cast<Machine.MachineOutputBuffer>()) say("   " + q.Product.Id.Value + " " + q.Quantity + "/" + q.Capacity + ", trucks may take it: " + q.IsRegisteredToLogistics + " (" + mill.LogisticsOutputMode + ")");
        say(Totals(mill)); Save("clean" + (Cu ? "_cu" : ""));
        var helper = Resolver.Resolve<EntitiesCloneConfigHelper>(); var cfg = helper.CreateConfigFrom(mill);
        turn(plain); say("back: " + what()); say(Totals(mill));
        mill.ApplyConfig(cfg); step(); say("settings of a clean mill copied: " + what());
        foreach (int from in new[] { 1, 256 }) {                                         // another order, and one recipe only
            turn(kind(from)); var list = mill.RecipesAssigned.AsEnumerable().ToList(); mill.ClearAssignedRecipes(); mill.AssignRecipes(from == 1 ? list.AsEnumerable().Reverse() : list.Skip(1).Take(1)); step(); var other = helper.CreateConfigFrom(mill); string was = string.Join(">", mill.RecipesAssigned.AsEnumerable().Select(q => q.Id.Value));
            turn(plain); mill.ClearAssignedRecipes(); mill.AssignRecipes(plain.Recipes.AsEnumerable()); fill(); step(); mill.ApplyConfig(other); step(); say("settings copied: " + was + " -> " + what());
        }
        return 0;
    }
    /// The wires over the station: rails outside, then "electrify" on everything; where do the poles stand under the roof?
    static int Electric(Machine mill, Tile2i at, int z, Func<Machine, string> count, Func<Machine, int, int, int, string> act, Action finish) {
        var graph = Resolver.Resolve<TrainTracksGraphManager>();
        var trackP = db.Get<TrainTrackProto>(Ids.TrainTracks.GetTrackIdForShape(TrainTrackShapeType.Straight0, false, TrainTrackRadius.Inf, TrainTrackRampType.None, TrainTrackGradeFactor.G0, false)).Value;
        double axis = em.GetAllEntitiesOfType<TrainStationRoot>().First(q => mill.OccupiedTiles.AsEnumerable().Any(w => mill.CenterTile.Xy + w.RelCoord == q.CenterTile.Xy)).Waypoints.First.Position.Y.ToDouble();
        int bad = 0; foreach (int x in Enumerable.Range(-12, 12).Concat(Enumerable.Range(116, 12))) {
            TrainTrack e; string er; var t = trackP.GetTransformThatPositionsStartAt(new Tile3i(at.X + x, (int)Math.Floor(axis), z), Rotation90.Deg0, false);
            if (graph.TryCreateTrainTrack(trackP, t, TrainTrackTrajectoryDirection.Bidirectional, out e, out er)) constr.MarkConstructed(e); else { bad++; s_err = er; }
        }
        say("rails outside refused " + bad + " " + s_err + "; axis of the rails " + (axis - at.Y) * 2 + " m from the front edge of the layout");
        Func<List<IEntityWithTrainTrack>> all = () => em.GetAllEntitiesOfType<IEntityWithTrainTrack>().Where(q => { var c = ((IStaticEntity)q).CenterTile; return c.X >= at.X - 13 && c.X <= at.X + 130 && c.Y >= at.Y && c.Y < at.Y + 9; }).ToList();
        var type = AppDomain.CurrentDomain.GetAssemblies().First(q => q.GetName().Name == "Mafi.TrainsDlc").GetType("Mafi.TrainsDlc.ToggleTracksElectrificationCommand", true);
        Action<bool> toggle = off => {
            var before = all(); int can = 0; var why = new List<string>();
            if (!off) foreach (var q in before) { Option<Lyst<Tile2i>> tiles; var v = graph.CanElectrify(q, out tiles, true); if (v.IsError) why.Add(v.ErrorMessage); else can++; }
            var c = (Mafi.Core.Input.InputCommand)Activator.CreateInstance(type, All, null, new object[] { before.Select(q => ((IEntity)q).Id).ToImmutableArray(), false, off, default(ImmutableArray<EntityConfigData>) }, null);
            Resolver.Resolve<Mafi.Core.Input.IInputScheduler>().ScheduleInputCmd(c); for (int i = 0; i < 10; i++) step();
            say((off ? "wires off" : "electrify: allowed " + can + " of " + before.Count + " " + string.Join(" / ", why.Distinct())) + "; command " + (c.IsProcessed ? "done " : "NOT DONE ") + c.ErrorMessage);
            foreach (var q in all()) { string w; var u = (UpgradesManager)Resolver.Resolve<Mafi.Core.Entities.Static.IUpgradesManager>(); if (!((IStaticEntity)q).IsConstructed) { try { u.TryFinishUpgradeImmediately((IUpgradableEntity)q, false, out w); } catch (Exception e) { say(e.Message); } } }
            for (int i = 0; i < 30; i++) step();
            say("   electrified " + all().Count(q => q.TrackProto.ElectrificationType == ElectrificationType.WithPoles) + " of " + all().Count + ", station " + count(mill));
        };
        Action poles = () => {
            var ps = em.GetAllEntitiesOfType<TrainTrackPole>().Where(q => q.CenterTile.X >= at.X - 14 && q.CenterTile.X <= at.X + 130 && q.CenterTile.Y >= at.Y - 3 && q.CenterTile.Y < at.Y + 9).OrderBy(q => q.PolePosition.X.ToDouble()).ToList();
            say("   poles " + ps.Count + ": " + string.Join(" ", ps.Select(q => "(" + ((q.PolePosition.X.ToDouble() - at.X) * 2).ToString("0.0") + "; " + ((q.PolePosition.Y.ToDouble() - at.Y) * 2).ToString("0.0") + "; z " + ((q.PolePosition.Z.ToDouble() - z) * 2).ToString("0.0") + "; turn " + q.PoleInfoRel.Rotation.ToAngleDegrees1f() + ")")));
        };
        toggle(false); poles();
        Save("elec"); toggle(true); poles(); toggle(false);
        say("station taken away: " + act(mill, 1, 0, 0) + ", " + count(mill)); return 0;
    }
    /// Two recipes: ore first, scrap when there is no ore, then the player puts scrap first; the same with exhaust cleaning. Ore comes through four modules only.
    static int Scrap(Machine mill, Func<Machine, int, TrainStationModule> moduleAt) {
        cheat(Resolver.Resolve<Mafi.Core.Factory.ElectricPower.ElectricityManager>(), "Cheat_IgnoreMissingPower", true);
        cheat(Resolver.Resolve<Mafi.Core.Population.WorkersManager>(), "Cheat_IgnoreMissingWorkers", true);
        var loop = Resolver.Resolve<Mafi.Core.Simulation.ISimLoopEvents>(); var air = Resolver.Resolve<Mafi.Core.Environment.AirPollutionManager>(); var modules = em.GetAllEntitiesOfType<TrainStationModule>().ToList();
        Func<long> smoke = () => (long)Convert.ToDouble(air.Stats.GetType().BaseType.GetProperties(All).First(q => q.Name == "Lifetime").GetValue(air.Stats, null).ToString());
        say("modules " + string.Join(" ", Enumerable.Range(0, 22).Select(i => moduleAt(mill, i).StoredProduct.Value.Id.Value.Replace("Product_", ""))));
        Func<string, ProductProto> pp = p => db.Get<ProductProto>(new ProductProto.ID("Product_" + p)).Value;
        Action<int> run = ticks => { long t0 = loop.CurrentStep.Value; while (loop.CurrentStep.Value - t0 < ticks) step(); };
        Func<IEnumerable<ProductBuffer>> ins = () => ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>();
        var raws = new[] { "IronOre", "IronScrap", "Limestone", "Coal", "Water" }; var outs = new[] { "Steel", "Slag", "Sulfur" };
        Func<int[]> now = () => raws.Select(q => mill.GetInputQuantityFor(pp(q)).Value).Concat(outs.Select(q => mill.GetOutputQuantityFor(pp(q)).Value + modules.Where(m => m.StoredProduct.HasValue && m.StoredProduct.Value == pp(q)).Sum(m => m.CurrentQuantity.Value))).ToArray();
        Action<string> measure = name => {
            run(100); foreach (var q in modules) { var b = q.Buffer.ValueOrNull as ProductBuffer; if (b != null) b.RemoveAsMuchAs(b.Quantity); }
            var a = now(); long s = smoke(); var power = new HashSet<string>(); long t0 = loop.CurrentStep.Value; while (loop.CurrentStep.Value - t0 < 600) { step(); power.Add(mill.PowerRequired.ToString()); }
            var b2 = now(); say(name + ": " + mill.CurrentState + ", order " + string.Join(">", mill.RecipesAssigned.AsEnumerable().Select(q => q.Id.Value.Replace("IntegratedWorks_", ""))) + "; 60 s: " + string.Join(" ", raws.Concat(outs).Select((q, i) => q + " " + (b2[i] - a[i]))) + ", pollution " + (smoke() - s) + ", power " + string.Join("/", power));
        };
        Action<string, bool> stock2 = (p, full) => { foreach (var q in ins()) if (q.Product == pp(p)) { if (full) q.StoreAsMuchAs(q.UsableCapacity); else q.RemoveAsMuchAs(q.Quantity); } };
        var plain = (MachineProto)mill.Prototype; var clean = kind(1);
        foreach (var to in new[] { plain, clean }) {
            if (mill.Prototype != to) { var c = cmd(new ReplaceEntityCmd(mill, to)); step(); step(); say("-> " + mill.Prototype.Id + (c.HasError ? " " + c.ErrorMessage : "") + ", order kept: " + string.Join(">", mill.RecipesAssigned.AsEnumerable().Select(q => q.Id.Value))); mill.ReorderRecipe(1, 0); }
            foreach (var q in raws) stock2(q, true); measure("both are there");
            foreach (var q in raws) stock2(q, true); stock2("IronOre", false); measure("no ore");
            foreach (var q in raws) stock2(q, true); mill.ReorderRecipe(1, 0); measure("scrap first");
        }
        // back to the plain one with scrap first, then ore only through its four modules, each filled as if a train stood there all the time
        cmd(new ReplaceEntityCmd(mill, plain)); step(); step(); say("back, order kept: " + string.Join(">", mill.RecipesAssigned.AsEnumerable().Select(q => q.Id.Value)));
        mill.ReorderRecipe(1, 0); foreach (var q in raws) stock2(q, true); stock2("IronOre", false); stock2("IronScrap", false); int brought = 0; long from = loop.CurrentStep.Value;
        while (loop.CurrentStep.Value - from < 600) { for (int i = 0; i < 4; i++) { var b = (ProductBuffer)moduleAt(mill, i).Buffer.Value; int had = b.Quantity.Value; b.StoreAsMuchAs(b.UsableCapacity); brought += b.Quantity.Value - had; } step(); }
        say("four modules of ore let through in 60 s: " + brought + " (the mill needs 384); " + Totals(mill)); Save("scrap");
        return 0;
    }
    /// Trains come only below half of the store: the modules are empty all the time, only the stores of the mill change.
    static void Decide(Machine mill, TrainStationRoot root, Train tr) {
        var none = Set<ProductProto>.Empty; var ore = db.Get<ProductProto>(Ids.Products.IronOre).Value; var steel = db.Get<ProductProto>(Ids.Products.Steel).Value;
        var inputs = ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>().ToList(); var outputs = ((System.Collections.IEnumerable)buffers(mill, "m_outputBuffers")).Cast<ProductBuffer>().ToList();
        Func<string> ask = () => { root.Group.Value.ComputeStorageTotals(root.ArrivalRules[ore], true); return root.Group.Value.ComputeArrivalAllowed(root, tr, none, none, none, false, false, false).ToString(); };
        foreach (var r in root.ArrivalRules.Values.ToList()) root.SetThresholdFor(r.Product, r.IsForLoading ? 50.Percent() : r.Product == ore ? 50.Percent() : Percent.Zero);
        foreach (var q in inputs) q.StoreAsMuchAs(q.Capacity);
        string r1 = "raw materials full, no steel: " + ask();
        var o = inputs.First(q => q.Product == ore); o.RemoveAsMuchAs(new Quantity(1500)); string r2 = "ore 1500 of 4920: " + ask();
        o.StoreAsMuchAs(o.Capacity); var st = outputs.First(q => q.Product == steel); st.StoreAsMuchAs(new Quantity(2000)); string r3 = "ore full, steel 2000 of 4440: " + ask();
        st.StoreAsMuchAs(new Quantity(500)); string r4 = "steel 2500 of 4440: " + ask();
        say("DECISION at 50 %: " + r1 + "; " + r2 + "; " + r3 + "; " + r4);
        foreach (var q in inputs.Concat(outputs)) q.RemoveAsMuchAs(q.Quantity);
        foreach (var r in root.ArrivalRules.Values.ToList()) root.SetThresholdFor(r.Product, 100.Percent());
    }
    /// What the station thinks it has, against the modules and the mill counted by hand.
    static string Totals(Machine mill) {
        var root = em.GetAllEntitiesOfType<TrainStationRoot>().First(); var group = root.Group.Value; var parts = new List<string>();
        foreach (var rule in root.ArrivalRules.Values) {
            var all = group.ComputeStorageTotals(rule, true); var own = group.StationEntities.AsEnumerable().Select(q => q.Station).OfType<ITrainStationModule>().Where(m => m.StoredProduct == rule.Product).ToList();
            int have = own.Sum(m => m.CurrentQuantity.Value), room = own.Sum(m => m.Capacity.Value);
            int inMill = (rule.IsForLoading ? mill.GetOutputQuantityFor(rule.Product) : mill.GetInputQuantityFor(rule.Product)).Value, millRoom = (rule.IsForLoading ? mill.GetOutputCapacityFor(rule.Product) : mill.GetInputCapacityFor(rule.Product)).Value;
            bool active; int net = (rule.IsForLoading ? group.GetNetworkSupply(rule.Product, out active) : group.GetNetworkDemand(rule.Product, out active)).Value;
            parts.Add(rule.Product.Id.Value.Replace("Product_", "") + (rule.IsForLoading ? " load " : " unload ") + all.stored + "/" + all.capacity + " = modules " + have + "/" + room + " + mill " + inMill + "/" + millRoom + (all.stored.Value == have + inMill && all.capacity.Value == room + millRoom ? " OK" : " WRONG") + ", network " + net);
        }
        return "STATION: " + string.Join("; ", parts);
    }
    static readonly string[] RAWS = { "IronOre", "IronOreCrushed", "IronScrap", "CopperOre", "CopperOreCrushed", "CopperScrap", "Sand", "Limestone", "Coal", "Graphite", "Sulfur", "Acid", "Water" }, OUTS = { "Steel", "Copper", "Slag", "SlagCrushed", "Sulfur", "Graphite" };
    static readonly bool Cu = (Environment.GetEnvironmentVariable("MILL") ?? "").StartsWith("IntegratedWorks_Copper");
    static ProductProto product(string p) { return db.Get<ProductProto>(new ProductProto.ID("Product_" + p)).Value; }
    static MachineProto kind(int options) { return db.Get<MachineProto>(new MachineProto.ID((Cu ? "IntegratedWorks_Copper" : "IntegratedWorks_Steel") + (options == 0 ? "" : "_" + options))).Value; }
    static readonly string[] NAMES = { "cleaning", "electrodes", "arc", "heat", "cooling", "crushing", "automation", "acid", "storage" };
    static string names(int o) { return o == 0 ? "nothing" : string.Join("+", NAMES.Where((n, i) => (o >> i & 1) == 1)); }
    static bool possible(int o) { return (o & 3) != 2 && (Cu || (o & 128) == 0); }
    /// Everything about the steel mills, to compare two builds of the mod.
    static int Dump() {
        foreach (var m in db.All<MachineProto>().Where(q => q.Id.Value.StartsWith("IntegratedWorks_") && !q.Id.Value.StartsWith("IntegratedWorks_Copper")).OrderBy(q => q.Id.Value)) {
            int o; if (int.TryParse(m.Id.Value.Split('_').Last(), out o) && o > 127) continue;
            say("DUMP " + m.Id + " " + m.ElectricityConsumed + " " + m.ComputingConsumed + " " + m.Costs.Workers + " " + m.Costs.Maintenance.MaintenancePerMonth + " " + m.Costs.Maintenance.Product.Id + " " + m.Costs.BaseConstructionCost + " tiles " + m.Layout.LayoutTiles.Length + " " + m.Graphics.IconPath
                + " ports " + string.Join(" ", m.Ports.AsEnumerable().Select(q => q.Name + "" + q.RelativePosition + q.Shape.Id + q.Type)));
            foreach (var r in m.Recipes.AsEnumerable()) say("DUMP   " + r.Id + ": " + string.Join(" ", r.AllInputs.AsEnumerable().Select(q => q.Quantity + q.Product.Id.Value)) + " -> " + string.Join(" ", r.AllOutputs.AsEnumerable().Select(q => q.Quantity + q.Product.Id.Value)) + " " + r.PowerMultiplier);
        }
        return 0;
    }
    static RecipeProto vanilla(string id) { return db.Get<RecipeProto>(new RecipeProto.ID(id)).Value; }
    /// The copper chain once more, straight from the recipes of the game: what 60 s have to take and give without heat recovery and cooling.
    static string Theory(int o, RecipeProto r) {
        var sum = new Dictionary<string, double>(); Func<string, double> has = p => { double v; return sum.TryGetValue(p, out v) ? v : 0; };
        Action<RecipeProto, double> work = (q, n) => { foreach (var i in q.AllInputs.AsEnumerable()) sum[i.Product.Id.Value.Replace("Product_", "")] = has(i.Product.Id.Value.Replace("Product_", "")) - n * i.Quantity.Value; foreach (var i in q.AllOutputs.AsEnumerable()) sum[i.Product.Id.Value.Replace("Product_", "")] = has(i.Product.Id.Value.Replace("Product_", "")) + n * i.Quantity.Value; };
        Func<MachineProto.ID, string, string, RecipeProto> find = (m, i, u) => db.Get<MachineProto>(m).Value.Recipes.AsEnumerable().First(q => q.AllInputs.AsEnumerable().Any(w => w.Product == product(i)) && q.AllOutputs.AsEnumerable().Any(w => w.Product == product(u)));
        bool scrap = r.AllInputs.AsEnumerable().Any(q => q.Product == product("CopperScrap")), acid = (o & 128) != 0 || r.AllInputs.AsEnumerable().Any(q => q.Product == product("Acid"));
        var f = find((o & 4) != 0 ? Ids.Machines.ArcFurnace2 : Ids.Machines.SmeltingFurnaceT2, scrap ? "CopperScrap" : "CopperOreCrushed", "MoltenCopper");
        double melt = f.AllOutputs.AsEnumerable().First(q => q.Product == product("MoltenCopper")).Quantity.Value; work(f, 384 / melt);
        var c = find(Ids.Machines.CasterT2, "MoltenCopper", "ImpureCopper"); work(c, 384.0 / c.AllInputs.AsEnumerable().First(q => q.Product == product("MoltenCopper")).Quantity.Value);
        var e = find(Ids.Machines.CopperElectrolysis, acid ? "Acid" : "Water", "Copper"); work(e, 24);
        if ((o & 128) != 0) { var x = find(Ids.Machines.IndustrialMixerT2, "Sulfur", "Acid"); work(x, -has("Acid") / x.AllOutputs.AsEnumerable().First(q => q.Product == product("Acid")).Quantity.Value); }
        double air = has("Exhaust") / 2;
        if ((o & 1) != 0) { double n = has("Exhaust") / 160; sum["Water"] = has("Water") - 16 * n; sum["Sulfur"] = has("Sulfur") + 4 * n; air = 16 * n; if ((o & 2) != 0) { sum["Graphite"] = has("Graphite") + 64 * n / 24; air = 0; } }
        sum["PollutedAir"] = air; string bad = "";
        foreach (var p in new[] { "CopperScrap", "Sand", "Limestone", "Coal", "Graphite", "Sulfur", "Acid", "Water", "Copper", "Slag", "PollutedAir" }) {
            if (p == "Water" && (o & 16) != 0) continue;
            double got = 2 * (r.AllOutputs.AsEnumerable().Where(q => q.Product.Id.Value.EndsWith("_" + p)).Sum(q => (double)q.Quantity.Value) - r.AllInputs.AsEnumerable().Where(q => q.Product == product(p)).Sum(q => (double)q.Quantity.Value));
            if (Math.Abs(got - has(p)) > (p == "Limestone" || p == "Slag" ? 2 : 1.01)) bad += " " + p + " " + got + ", the game " + has(p).ToString("0.0");
        }
        foreach (var p in new[] { "MoltenCopper", "ImpureCopper" }) if (Math.Abs(has(p)) > 0.01) bad += " left " + p + " " + has(p);
        return bad;
    }
    /// A save to look at in the real game: both mills side by side with every system, full stores, at work without power, workers and maintenance.
    static int Show(Machine steel, Tile2i at, int z, Func<Machine, int, int, int, string> act, Action finish) {
        var manager = (UpgradesManager)Resolver.Resolve<Mafi.Core.Entities.Static.IUpgradesManager>(); string why;
        var copper = (Machine)put(db.Get<MachineProto>(new MachineProto.ID("IntegratedWorks_Copper")).Value, at + new RelTile2i(126, 0), z); say("copper mill " + (copper == null ? "REFUSED " + s_err : "built")); if (copper == null) return 1;
        free(true); say("station " + act(copper, 0, 0, 0)); finish();
        foreach (var m in new[] { steel, copper }) {
            cmd(new ReplaceEntityCmd(m, db.Get<MachineProto>(new MachineProto.ID(m == steel ? "IntegratedWorks_Steel_383" : "IntegratedWorks_Copper_511")).Value)); manager.TryFinishUpgradeImmediately(m, false, out why); for (int i = 0; i < 5; i++) step();
        }
        run(100); foreach (var q in em.GetAllEntitiesOfType<TrainStationModule>().ToList()) if (!q.IsConstructed) manager.TryFinishUpgradeImmediately(q, false, out why);
        run(20); foreach (var m in new[] { steel, copper }) foreach (var q in ((System.Collections.IEnumerable)buffers(m, "m_inputBuffers")).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.UsableCapacity);
        run(300); foreach (var m in new[] { steel, copper }) say(m.Prototype.Id + " " + m.ConstructionState + " " + m.CurrentState + " at " + m.CenterTile + "; " + Totals(m));
        // where the camera stands after loading, and what the keys 7, 8 and 9 show: the server building, the oxygen tanks, the dish on the control room
        var cam = Resolver.Resolve<Mafi.Core.UiState.UiCameraState>();
        Func<double, double, double, int, int, double, Mafi.Core.UiState.UiCameraState.Pose> pose = (x, y, h, yaw, pitch, far) => {          // metres of the drawing, tiles above the ground, degrees, tiles
            double back = h / Math.Tan(pitch * Math.PI / 180), r = yaw * Math.PI / 180;
            return new Mafi.Core.UiState.UiCameraState.Pose(new Tile2f((at.X + x / 2 - Math.Sin(r) * back).ToFix32(), (at.Y + y / 2 + Math.Cos(r) * back).ToFix32()), new HeightTilesF(z), new RelTile1f((far + h / Math.Sin(pitch * Math.PI / 180)).ToFix32()), yaw.Degrees(), pitch.Degrees()); };
        cam.CameraPose = pose(236, 52, 0, 205, 35, 150);
        cam.SavedPoses[0] = pose(211, 92, 5.5, 204, 28, 24); cam.SavedPoses[1] = pose(210, 53, 5, 207, 48, 30); cam.SavedPoses[2] = pose(209.6, 48.6, 12.7, 46, 28, 22);
        Save("show"); say("saved"); return 0;
    }
    /// Extended storage: rooms, price, and what happens to a full store when it is taken down.
    static void Storage(Machine mill, int o) {
        Func<string, Mafi.Collections.Lyst<ProductBuffer>> none = null; var manager = (UpgradesManager)Resolver.Resolve<Mafi.Core.Entities.Static.IUpgradesManager>();
        Func<string> rooms = () => string.Join(", ", ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<object>().Concat(((System.Collections.IEnumerable)buffers(mill, "m_outputBuffers")).Cast<object>()).Cast<IProductBufferReadOnly>().Select(q => q.Product.Id.Value.Replace("Product_", "") + " " + q.Quantity + "/" + q.Capacity));
        Action finish = () => { string why; manager.TryFinishUpgradeImmediately(mill, false, out why); for (int i = 0; i < 5; i++) step(); };
        Action fill = () => { foreach (var n in new[] { "m_inputBuffers", "m_outputBuffers" }) foreach (var q in ((System.Collections.IEnumerable)buffers(mill, n)).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.UsableCapacity); };
        if (mill.Prototype != kind(o)) { cmd(new ReplaceEntityCmd(mill, kind(o))); finish(); } fill(); say("STORAGE before: " + mill.Prototype.Id + ": " + rooms());
        cmd(new ReplaceEntityCmd(mill, kind(o | 256))); OngoingReplacementData d; if (manager.TryGetPendingUpgrade(mill, out d)) say("   price " + string.Join(", ", d.State.Buffers.AsEnumerable().Select(q => q.Capacity + " " + q.Product.Id.Value)));
        finish(); say("   built: " + mill.Prototype.Id + ": " + rooms()); fill(); say("   filled: " + rooms()); say("   " + Totals(mill)); Save("storage" + (Cu ? "_cu" : ""));
        cmd(new ReplaceEntityCmd(mill, kind(o))); finish(); say("   taken down: " + mill.Prototype.Id + " " + mill.CurrentState + ": " + rooms()); run(300); say("   30 s later: " + mill.CurrentState + ": " + rooms());
    }
    /// The switches of a copper mill and its station.
    static int CopperSystems(Machine mill, Func<Machine, int, TrainStationModule> moduleAt, Func<Machine, int, int, int, string> act) {
        var manager = (UpgradesManager)Resolver.Resolve<Mafi.Core.Entities.Static.IUpgradesManager>();
        Func<string> station = () => string.Join(" ", Enumerable.Range(0, 22).Select(i => moduleAt(mill, i)).GroupBy(m => (m.StoredProduct.HasValue ? m.StoredProduct.Value.Id.Value.Replace("Product_", "") : "NOTHING") + (m.IsForLoading ? " load" : " unload")).Select(g => g.Count() + " " + g.Key));
        Func<string> what = () => mill.Prototype.Id.Value + " " + mill.ConstructionState + " " + mill.CurrentState + ", recipes " + string.Join(">", mill.RecipesAssigned.AsEnumerable().Select(q => q.Id.Value.Replace("IntegratedWorks_", ""))) + ", ports joined " + string.Join("", mill.Ports.AsEnumerable().Where(q => q.IsConnected).Select(q => q.Name)) + " of " + mill.Ports.Length + ", behind " + string.Join(" ", mill.Prototype.Ports.AsEnumerable().Where(q => q.RelativePosition.Y > 20).Select(q => q.Name + "@" + (q.RelativePosition.X + 58) + q.Shape.Id + q.Type));
        Action fill = () => { foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.UsableCapacity); };
        Action<int> turn = o => { var c = cmd(new ReplaceEntityCmd(mill, kind(o))); string why; manager.TryFinishUpgradeImmediately(mill, false, out why); for (int i = 0; i < 5; i++) step(); run(100);
            foreach (var m in Enumerable.Range(0, 22).Select(i => moduleAt(mill, i)).Where(q => !q.IsConstructed)) manager.TryFinishUpgradeImmediately(m, false, out why); run(20); fill(); run(150); say(names(o) + (c.HasError ? " ERROR " + c.ErrorMessage : "") + ": " + what()); say("   station " + station()); };
        free(true); insta(false); fill(); run(200); say("new: " + what()); say("   station " + station());
        turn(128); turn(128 | 1); turn(1); turn(0); turn(4); turn(4 | 128 | 1); turn(4 | 2 | 1 | 16);
        say("module 12 on water: " + act(mill, 2, 12, 15) + "; " + station()); turn(4 | 128); say("acid where it is made: " + act(mill, 2, 12, 14)); turn(4);
        turn(511); turn(0); say("module 9 limestone without cleaning: " + act(mill, 2, 9, 2) + ", iron ore: " + act(mill, 2, 0, 0) + "; " + station()); say("the button puts it right: " + act(mill, 0, 0, 0) + "; " + station());
        // acid runs out: water takes over
        foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>()) if (q.Product == product("Acid")) q.RemoveAsMuchAs(q.Quantity);
        run(600); say("without acid: " + mill.CurrentState + ", works on " + mill.LastRecipeInProgress); say(Totals(mill)); Save("copper"); Storage(mill, 0); return 0;
    }
    static void free(bool computing) {
        cheat(Resolver.Resolve<Mafi.Core.Factory.ElectricPower.ElectricityManager>(), "Cheat_IgnoreMissingPower", true);
        cheat(Resolver.Resolve<Mafi.Core.Population.WorkersManager>(), "Cheat_IgnoreMissingWorkers", true);
        cheat(Resolver.Resolve<Mafi.Core.Maintenance.MaintenanceManager>(), "Cheat_IgnoreMissingMaintenance", true);
        cheat(Resolver.Resolve<Mafi.Core.Factory.ComputingPower.ComputingManager>(), "Cheat_IgnoreMissingComputing", computing);
    }
    static void run(int ticks) { var loop = Resolver.Resolve<Mafi.Core.Simulation.ISimLoopEvents>(); long t0 = loop.CurrentStep.Value; while (loop.CurrentStep.Value - t0 < ticks) step(); }
    static string per60(RecipeProto r) { return string.Join(" ", r.AllInputs.AsEnumerable().Select(q => q.Quantity.Value * 2 + " " + q.Product.Id.Value.Replace("Product_", ""))) + " -> " + string.Join(" ", r.AllOutputs.AsEnumerable().Select(q => q.Quantity.Value * 2 + " " + q.Product.Id.Value.Replace("Product_", ""))); }
    /// Every kind of mill works for 60 s with ore and for 60 s with scrap: what goes in and out against its recipe. PART=0..3 of 4.
    static int Numbers(Machine mill) {
        free(true); int part = int.Parse(Environment.GetEnvironmentVariable("NUMBERS")), done = 0, wrong = 0;
        var air = Resolver.Resolve<Mafi.Core.Environment.AirPollutionManager>(); var modules = em.GetAllEntitiesOfType<TrainStationModule>().ToList();
        Func<long> smoke = () => (long)Convert.ToDouble(air.Stats.GetType().BaseType.GetProperties(All).First(q => q.Name == "Lifetime").GetValue(air.Stats, null).ToString());
        if (Cu) { int seen = 0, off = 0; for (int o = 0; o < 512; o++) if (possible(o)) foreach (var q in kind(o).Recipes.AsEnumerable()) { seen++; string bad = Theory(o, q); if (bad != "") { off++; if (off < 12) say("NOT AS IN THE GAME " + q.Id + bad); } } say("recipes against those of the game " + seen + ", not the same " + off); }
        int parts = int.Parse(Environment.GetEnvironmentVariable("PARTS") ?? "4"), at = 0;
        for (int o = 0; o < 512; o++) {
            if (!possible(o) || (o & 256) != 0 && (o & 63) != 0) continue; if (at++ % parts != part && part >= 0) continue;
            var to = kind(o); if (mill.Prototype != to) { var c = cmd(new ReplaceEntityCmd(mill, to)); step(); step(); if (mill.Prototype != to) { say(names(o) + ": NOT TURNED " + c.ErrorMessage); wrong++; continue; } }
            int n = Cu && (o & 128) == 0 ? 4 : 2; if (to.Recipes.Count != n) { say(names(o) + ": recipes " + to.Recipes.Count); wrong++; }
            mill.AssignRecipes(to.Recipes.AsEnumerable()); if (mill.RecipesAssigned.Count != n) { say(names(o) + ": recipes assigned " + mill.RecipesAssigned.Count); wrong++; }
            for (int k = 0; k < n; k++) {
                var recipe = to.Recipes[k]; bool scrap = recipe.AllInputs.AsEnumerable().Any(q => q.Product.Id == Ids.Products.IronScrap || q.Product.Id == Ids.Products.CopperScrap); if (scrap != (k % 2 == 1)) say("ORDER of recipes");
                foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>()) if (!recipe.AllInputs.AsEnumerable().Any(w => w.Product == q.Product)) q.RemoveAsMuchAs(q.Quantity); else q.StoreAsMuchAs(q.UsableCapacity);
                run(330); foreach (var q in modules) { var b = q.Buffer.ValueOrNull as ProductBuffer; if (b != null) b.RemoveAsMuchAs(b.Quantity); }
                foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_outputBuffers")).Cast<ProductBuffer>()) q.RemoveAsMuchAs(q.Quantity);
                Func<Dictionary<string, long>> now = () => { var d = new Dictionary<string, long>(); foreach (var p in RAWS) d["in " + p] = mill.GetInputQuantityFor(product(p)).Value; foreach (var p in OUTS) d["out " + p] = mill.GetOutputQuantityFor(product(p)).Value + modules.Where(m => m.StoredProduct.HasValue && m.StoredProduct.Value == product(p) && m.IsForLoading).Sum(m => m.CurrentQuantity.Value); d["out PollutedAir"] = smoke(); return d; };
                var a = now(); var power = new HashSet<int>(); var loop = Resolver.Resolve<Mafi.Core.Simulation.ISimLoopEvents>(); long t0 = loop.CurrentStep.Value; while (loop.CurrentStep.Value - t0 < 600) { step(); power.Add(mill.PowerRequired.Value); }
                var b2 = now(); string bad = "";
                foreach (var p in RAWS) { long want = -2 * recipe.AllInputs.AsEnumerable().Where(q => q.Product == product(p)).Sum(q => (long)q.Quantity.Value), got = b2["in " + p] - a["in " + p]; if (want != got) bad += " in " + p + " " + got + " instead of " + want; }
                foreach (var p in OUTS.Concat(new[] { "PollutedAir" })) { long want = 2 * recipe.AllOutputs.AsEnumerable().Where(q => q.Product.Id.Value.EndsWith("_" + p)).Sum(q => (long)q.Quantity.Value), got = b2["out " + p] - a["out " + p]; if (want != got) bad += " out " + p + " " + got + " instead of " + want; }
                done++; if (bad != "" || mill.CurrentState != Machine.State.Working) { wrong++; say("WRONG " + names(o) + " " + recipe.Id + ": " + mill.CurrentState + bad); }
                if ((o & o - 1) == 0 || o == 3 || o == 7 || o == 127 || o == 63 || o == 12 || o == 11 || o == 129 || o == 132) say(names(o) + ": " + per60(recipe) + ", power " + string.Join("/", power) + (scrap ? "" : ", workers " + to.Costs.Workers + ", maintenance " + to.Costs.Maintenance.MaintenancePerMonth + " " + to.Costs.Maintenance.Product.Id + ", computing " + to.ComputingConsumed + ", price " + to.Costs.BaseConstructionCost
                    + ", ports behind " + string.Join(" ", to.Ports.AsEnumerable().Where(q => q.RelativePosition.Y > 20).Select(q => q.Name + "@" + (q.RelativePosition.X + 58)))));
            }
        }
        say("kinds and recipes measured " + done + ", WRONG " + wrong + " t=" + s_watch.Elapsed.TotalSeconds.ToString("0")); return 0;
    }
    /// The switches as the window presses them: during works, back again; the station follows; a save in the middle.
    static int Systems(Machine mill, Tile2i at, Func<Machine, int, TrainStationModule> moduleAt, Func<Machine, int, int, int, string> act) {
        free(false); var manager = (UpgradesManager)Resolver.Resolve<Mafi.Core.Entities.Static.IUpgradesManager>();
        Func<string> what = () => { OngoingReplacementData d; return mill.Prototype.Id.Value + " " + mill.ConstructionState + (manager.TryGetPendingUpgrade(mill, out d) ? " -> " + ((Proto)d.NewProto).Id.Value + " needs " + string.Join(", ", d.State.Buffers.AsEnumerable().Select(q => q.Quantity + "/" + q.Capacity + " " + q.Product.Id.Value.Replace("Product_", ""))) : "") + ", " + mill.CurrentState; };
        Func<string> station = () => string.Join(" ", Enumerable.Range(0, 22).Select(i => moduleAt(mill, i)).GroupBy(m => m.StoredProduct.Value.Id.Value.Replace("Product_", "") + (m.IsForLoading ? " load" : " unload")).Select(g => g.Count() + " " + g.Key));
        Action<int> press = o => { var c = cmd(new ReplaceEntityCmd(mill, kind(o))); say("press for " + names(o) + ": " + (c.HasError ? c.ErrorMessage : "ok") + "; " + what()); };
        Action finish = () => { string why; manager.TryFinishUpgradeImmediately(mill, false, out why); step(); step(); step(); say("   modules at work: " + Enumerable.Range(0, 22).Select(i => moduleAt(mill, i)).Count(q => !q.IsConstructed)); run(150); say("   modules at work later: " + Enumerable.Range(0, 22).Select(i => moduleAt(mill, i)).Count(q => !q.IsConstructed) + ", ports joined " + string.Join("", mill.Ports.AsEnumerable().Where(q => q.IsConnected).Select(q => q.Name)) + ", module 11 holds " + moduleAt(mill, 11).CurrentQuantity + " " + moduleAt(mill, 11).Prototype.Id); say("   finished: " + what() + "; station " + station()); };
        Action fill = () => { foreach (var q in ((System.Collections.IEnumerable)buffers(mill, "m_inputBuffers")).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.UsableCapacity); };
        insta(false); fill(); run(300); say("before: " + what() + "; station " + station());
        press(1); run(48); press(1 | 16); run(48); say("   works while waiting: " + what()); press(16); press(0); say("   called off: " + what());
        press(1 | 2 | 32); finish(); fill(); run(120); say("   runs: " + what());
        act(mill, 2, 10, 0); say("the player gives module 10 ore; station " + station());
        press(1 | 2 | 32 | 4); finish(); fill(); run(120); say("   runs: " + what());
        { var g = moduleAt(mill, 11); int had = mill.GetInputQuantityFor(product("Graphite")).Value; ((ProductBuffer)g.Buffer.Value).StoreAsMuchAs(new Quantity(100)); run(200);
          say("graphite from module 11: left in it " + g.CurrentQuantity + ", the mill " + had + " -> " + mill.GetInputQuantityFor(product("Graphite")) + ", one more click: " + act(mill, 2, 11, 1)); }
        foreach (var q in db.All<TrainStationModuleProto>().Where(q => !q.IsRadiationShielded)) say("kind of module: " + q.Id + " " + q.ProductType + " " + q.ElectrificationType);
        press(4 | 8); finish(); fill(); run(120); say("   runs: " + what());
        press(4 | 8 | 64); finish(); fill(); run(120); say("   without computing: " + what() + ", needs " + mill.Prototype.ComputingConsumed);
        free(true); run(60); say("   with computing: " + what() + ", workers " + mill.Prototype.Costs.Workers);
        press(8 | 64); run(24); say("saved in the middle: " + what()); Save("systems"); finish();
        say(Totals(mill));
        // the statistics of the game: entries of its private type, made by hand, go through the mod
        { var view = AppDomain.CurrentDomain.GetAssemblies().First(q => q.GetName().Name == "Mafi.Unity").GetType("Mafi.Unity.Ui.Statistics.ProductRecipeBreakdownView", true); var field = view.GetField("m_recipesByProduct", All); var dict = Activator.CreateInstance(field.FieldType);
          var pair = field.FieldType.GetGenericArguments()[1]; var listT = pair.GetGenericArguments()[0]; var entryT = listT.GetGenericArguments()[0]; object l1 = Activator.CreateInstance(listT), l2 = Activator.CreateInstance(listT);
          var machines = db.All<MachineProto>().Where(q => q.RecipeBindings.Count > 0 && (q.Id.Value.StartsWith("IntegratedWorks_") || q.Id == Ids.Machines.ArcFurnace2)).ToList();
          var add = listT.GetMethods().First(q => q.Name == "Add" && q.GetParameters().Length == 1 && q.GetParameters()[0].ParameterType == entryT);
          foreach (var q in machines) { add.Invoke(l1, new[] { Activator.CreateInstance(entryT, q, q.RecipeBindings[0], 1) }); add.Invoke(l2, new[] { Activator.CreateInstance(entryT, q, q.RecipeBindings[1], 1) }); }
          field.FieldType.GetMethods().First(q => q.Name == "Add" && q.GetParameters().Length == 2).Invoke(dict, new[] { product("Steel"), Activator.CreateInstance(pair, l1, l2) });
          AppDomain.CurrentDomain.GetAssemblies().First(q => q.GetName().Name == "IntegratedWorks").GetType("IntegratedWorks.MillUi", true).GetMethod("CleanStatistics", All).Invoke(null, new[] { dict });
          say("lists of recipes: machines " + machines.Count + ", left " + string.Join(" ", ((System.Collections.IEnumerable)l1).Cast<object>().Concat(((System.Collections.IEnumerable)l2).Cast<object>()).Select(q => ((MachineProto)entryT.GetField("Machine").GetValue(q)).Id.Value))); }
        // a mill of the toolbar that is still being built takes a switch too
        var c2 = cmd(new CreateStaticEntityCmd(mill.Prototype.Id, mill.Transform)); say("a second one on the same place: " + (c2.HasError ? "refused" : "ALLOWED"));
        return 0;
    }
    static object buffers(Machine m, string name) { object v = priv(m, name); var e = v.GetType().GetMethods(All).First(q => q.Name == "ToArray" && q.GetParameters().Length == 0); return e.Invoke(v, null); }
    /// The ground under the way down for trucks: as deep as the layout says, and nothing slides into it.
    static void Pit(Machine m, string when) {
        var ter = Resolver.Resolve<Mafi.Core.Terrain.TerrainManager>(); int deep = 0, wrong = 0, flat = 0, surfaces = 0; double lo = 0, hi = 0;
        foreach (var v in m.OccupiedVertices) { if (!v.TerrainHeightSlim.HasValue) continue; int want = v.TerrainHeightSlim.Value.Value; var t = ter.ExtendTileIndex(m.CenterTile.Xy + v.RelCoord); double h = ter.GetHeight(t.Index).Value.ToDouble() - m.CenterTile.Z;
            if (want < 0) { deep++; if (ter.HasTileSurface(t.Index)) surfaces++; } else flat++; lo = Math.Min(lo, h); hi = Math.Max(hi, h); if (Math.Abs(h - want) > 0.05) wrong++; }
        say("pit " + when + ": " + deep + " deep points, " + flat + " flat, not as wanted " + wrong + ", ground " + lo.ToString("0.00") + " .. " + hi.ToString("0.00") + ", with concrete " + surfaces + ", collapsed " + m.IsDestroyed);
    }
    /// A save made with an earlier version, the mill stands in it.
    static int Old() {
        foreach (var m in em.GetAllEntitiesOfType<Machine>().Where(q => q.Prototype.Id.Value.StartsWith("IntegratedWorks_")).ToList()) Pit(m, "after loading");
        for (int i = 0; i < 100; i++) step();
        foreach (var m in em.GetAllEntitiesOfType<Machine>().Where(q => q.Prototype.Id.Value.StartsWith("IntegratedWorks_")).ToList()) Pit(m, "ten seconds later");
        foreach (var m in em.GetAllEntitiesOfType<Machine>().Where(q => q.Prototype.Id.Value.StartsWith("IntegratedWorks_"))) say("mill " + m.Transform + " " + m.ConstructionState + " " + m.CurrentState + ", ports joined " + m.Ports.AsEnumerable().Count(p => p.IsConnected) + " of " + m.Ports.Length + ", tiles " + m.OccupiedTiles.Length);
        say("pieces of stations " + em.GetAllEntitiesOfType<IEntityWithTrainTrack>().Count());
        foreach (var m in em.GetAllEntitiesOfType<Machine>().Where(q => q.Prototype.Id.Value.StartsWith("IntegratedWorks_"))) say("stores " + string.Join(", ", ((System.Collections.IEnumerable)buffers(m, "m_inputBuffers")).Cast<object>().Concat(((System.Collections.IEnumerable)buffers(m, "m_outputBuffers")).Cast<object>()).Cast<IProductBufferReadOnly>().Select(q => q.Product.Id.Value + " " + q.Quantity + "/" + q.Capacity)) + "; " + Totals(m));
        Save("again"); say("saved again");
        { var asm = AppDomain.CurrentDomain.GetAssemblies().First(q => q.GetName().Name == "IntegratedWorks"); var st = Resolver.Resolve(asm.GetType("IntegratedWorks.MillStations", true)); var m = em.GetAllEntitiesOfType<Machine>().First(q => q.Prototype.Id.Value.StartsWith("IntegratedWorks_"));
          Func<string> look = () => { var ar = new object[] { m, 0, 0 }; st.GetType().GetMethod("Count", All).Invoke(st, ar); return ar[1] + " placed, " + ar[2] + " ready; " + string.Join(" ", em.GetAllEntitiesOfType<TrainStationModule>().GroupBy(q => q.StoredProduct.ValueOrNull + " " + q.Prototype.Id).Select(g => g.Count() + " " + g.Key)) + "; ports joined " + m.Ports.AsEnumerable().Count(q => q.IsConnected); };
          say("station " + look()); say("the button: " + (st.GetType().GetMethod("Build", All).Invoke(st, new object[] { m }) ?? "ok")); for (int i = 0; i < 300; i++) step(); say("station " + look()); }
        var old = em.GetAllEntitiesOfType<Machine>().First(q => q.Prototype.Id.Value.StartsWith("IntegratedWorks_"));
        constr.StartDeconstruction(old, false, EntityRemoveReason.Remove); for (int i = 0; i < 20; i++) step();
        say("demolished: mill gone " + old.IsDestroyed + " " + old.ConstructionState + ", pieces of the station " + string.Join(" ", em.GetAllEntitiesOfType<IEntityWithTrainTrack>().OfType<IStaticEntity>().GroupBy(q => q.ConstructionState).Select(g => g.Key + " " + g.Count())));
        return 0;
    }
    /// How long a tick of the simulation takes: nothing built, the mill, the vanilla machines and storages it stands for. No conveyors, pipes and trucks between them.
    static int Perf(Machine mill, Tile2i o, int z, int LEN, int WID) {
        bool full = Environment.GetEnvironmentVariable("PERF") == "2"; free(true);
        var update = s_runner.GetType().GetMethod("Update", All); var wait = s_runner.GetType().GetMethod("BlockUntilSimStepDone", All); var dt = new object[] { (Fix32)priv(s_runner, "SimUpdateDurationMs") };
        var list = new List<Machine> { mill };
        Action refill = () => { foreach (var m in list) { foreach (var q in ((System.Collections.IEnumerable)buffers(m, "m_inputBuffers")).Cast<ProductBuffer>()) q.StoreAsMuchAs(q.UsableCapacity); foreach (var q in ((System.Collections.IEnumerable)buffers(m, "m_outputBuffers")).Cast<ProductBuffer>()) q.RemoveAsMuchAs(q.Quantity); } };
        Func<string, double> time = name => {
            for (int i = 0; i < 400; i++) { if (i % 10 == 0) refill(); step(); }
            var all = new List<double>(); int working = 0, seen = 0; GC.Collect(); var w = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < 3000; i++) { if (i % 10 == 0) refill(); w.Restart(); update.Invoke(s_runner, dt); wait.Invoke(s_runner, null); all.Add(w.Elapsed.TotalMilliseconds * 1000); if (i % 100 == 0) foreach (var m in list) { seen++; if (m.CurrentState == Machine.State.Working) working++; } }
            all.Sort(); double mean = all.Take(2700).Average();
            say("PERF " + name + ": tick median " + all[1500].ToString("0") + " us, mean without the slowest tenth " + mean.ToString("0") + " us; machines " + list.Count + ", working " + (seen == 0 ? 0 : 100 * working / seen) + " %"); return mean; };
        Action<IStaticEntity> kill = e => { constr.StartDeconstruction(e, false, EntityRemoveReason.Remove); if (!e.IsDestroyed) constr.MarkDeconstructed(e); };
        var proto = kind(full ? 127 : 0); if (mill.Prototype != proto) { cmd(new ReplaceEntityCmd(mill, proto)); step(); step(); say("mill " + mill.Prototype.Id); }
        double with1 = time("mill"); var tr = mill.Transform; kill(mill); list.Clear(); step(); double none1 = time("nothing");
        // shelves of machines
        int x = 2, y = 2, high = 0, refused = 0; var made = new List<IStaticEntity>();
        Action<string, int, string> add = (id, n, recipe) => { var p = (ILayoutEntityProto)db.All<StaticEntityProto>().First(q => q.Id.Value == id); for (int i = 0; i < n; i++) {
            var tiles = p.Layout.GetOccupiedTilesRelative(new TileTransform(new Tile3i(1000, 1000, z), default(Rotation90))).AsEnumerable().ToList(); int w = tiles.Max(q => q.RelCoord.X) - tiles.Min(q => q.RelCoord.X) + 1, h = tiles.Max(q => q.RelCoord.Y) - tiles.Min(q => q.RelCoord.Y) + 1;
            if (x + w > LEN - 2) { x = 2; y += high + 1; high = 0; } var e = put(p, o + new RelTile2i(x, y), z); if (e == null) { refused++; say("REFUSED " + id + " " + s_err); continue; } x += w + 1; high = Math.Max(high, h); made.Add(e);
            if (e is Machine m) { list.Add(m); foreach (var q in m.RecipesAssigned.AsEnumerable().ToList()) if (q.Id.Value != recipe) m.RemoveAssignedRecipe(q); var want = m.Prototype.Recipes.AsEnumerable().FirstOrDefault(q => q.Id.Value == recipe); if (want == null) { say(id + " has no " + recipe + ": " + string.Join(" ", m.Prototype.Recipes.AsEnumerable().Select(q => q.Id.Value))); } else if (m.RecipesAssigned.Count == 0) m.AssignRecipe(want); }
            else if (e is Mafi.Core.Buildings.Storages.Storage st) { st.AssignProduct(product(recipe)); } } };
        if (full) add(Ids.Machines.ArcFurnace2.Value, 8, Ids.Recipes.IronSmeltingArc.Value); else add(Ids.Machines.SmeltingFurnaceT2.Value, 8, Ids.Recipes.IronSmeltingT2.Value);
        add(Ids.Machines.OxygenFurnaceT2.Value, 8, Ids.Recipes.SteelSmeltingT2.Value); add(Ids.Machines.CasterCooledT2.Value, 8, Ids.Recipes.SteelCastingCooled.Value);
        add(Ids.Machines.AirSeparator.Value, 4, Ids.Recipes.AirSeparation.Value); if (!full) add(Ids.Machines.SmokeStackLarge.Value, 1, Ids.Recipes.SmokeStackExhaust.Value);
        foreach (var p in full ? new[] { "IronOre", "Limestone", "Slag", "Sulfur" } : new[] { "IronOre", "IronScrap", "Limestone", "Coal", "Slag" }) add(Ids.Buildings.StorageLooseT3.Value, 1, p);
        add(Ids.Buildings.StorageUnitT3.Value, 1, "Steel"); if (full) add(Ids.Buildings.StorageUnitT3.Value, 1, "Graphite"); add(Ids.Buildings.StorageFluidT3.Value, 1, "Water");
        if (full) { add(Ids.Machines.CrusherLarge.Value, 2, Ids.Recipes.IronOreCrushing.Value); add(Ids.Machines.ChemicalPlant2.Value, 2, Ids.Recipes.GraphiteProductionCo2.Value); add(Ids.Machines.CoolingTowerT2.Value, 1, db.Get<MachineProto>(Ids.Machines.CoolingTowerT2).Value.Recipes[0].Id.Value);
            var filter = db.All<MachineProto>().First(q => q.Recipes.AsEnumerable().Any(w => w.Id == Ids.Recipes.ExhaustFiltering)); add(filter.Id.Value, 2, Ids.Recipes.ExhaustFiltering.Value); add(Ids.Machines.SmokeStackLarge.Value, 1, Ids.Recipes.SmokeStackCarbonDioxide.Value);
            foreach (var q in db.All<StaticEntityProto>().Where(q => q.Id == Ids.Machines.TurbineLowPressT2 || q.Id == Ids.Machines.PowerGeneratorT2 || q.Id.Value == "DataCenter")) say("kind of " + q.Id + ": " + q.GetType().Name); }
        say("PERF vanilla placed " + made.Count + ", refused " + refused);
        double with2 = time("vanilla"); foreach (var e in made) kill(e); list.Clear(); step(); double none2 = time("nothing again");
        var again = (Machine)put(proto, new Tile2i(o.X + 44, o.Y + 10), z); list.Add(again); double with3 = time("mill again");
        say("PERF RESULT " + (full ? "all options" : "no options") + ": mill " + (with1 - none1).ToString("0") + " / " + (with3 - none2).ToString("0") + " us a tick, vanilla " + (with2 - (none1 + none2) / 2).ToString("0") + " us a tick"); return 0;
    }
    /// What the research tree says about the mills, and what it unlocks step by step.
    static int Research(UnlockedProtosDb unl) {
        var rm = Resolver.Resolve<Mafi.Core.Research.ResearchManager>();
        foreach (var n in rm.AllNodes.AsEnumerable()) say("NODE " + n.Proto.Id + " " + n.Proto.GridPosition.X + " " + n.Proto.GridPosition.Y + " " + n.Proto.ResearchDuration.Months.ToIntRounded() + " " + string.Join(",", n.Proto.Parents.AsEnumerable().Select(q => q.Id.Value)));
        Func<string, Mafi.Core.Research.ResearchNode> node = id => rm.AllNodes.AsEnumerable().First(q => q.Proto.Id.Value == id);
        Func<bool, List<MachineProto>> kinds = copper => db.All<MachineProto>().Where(q => q.Id.Value.StartsWith(copper ? "IntegratedWorks_Copper" : "IntegratedWorks_Steel")).ToList();
        Func<string> open = () => "steel " + kinds(false).Count(q => q.IsUnlocked) + " of " + kinds(false).Count + ", copper " + kinds(true).Count(q => q.IsUnlocked) + " of " + kinds(true).Count + ", recipes of the plain ones " + db.Get<MachineProto>(new MachineProto.ID("IntegratedWorks_Steel")).Value.Recipes.AsEnumerable().Count(q => q.IsUnlocked) + "/" + db.Get<MachineProto>(new MachineProto.ID("IntegratedWorks_Copper")).Value.Recipes.AsEnumerable().Count(q => q.IsUnlocked);
        string own = "IntegratedWorks_Research"; var ownNode = node(own);
        say("own node '" + ownNode.Proto.Strings.Name + "': " + ownNode.Proto.Strings.DescShort + " | " + ownNode.State + ", cost " + ownNode.ScienceCost + " against " + node("ResearchAdvancedSmelting").ScienceCost + ", lab " + ownNode.LabRequired + ", at " + ownNode.GridPosition + ", icons " + ownNode.Proto.Graphics.IconsProtos.Length);
        string[] later = { "ResearchExhaustFiltration", "ResearchCarbonDioxideRecycling", "ResearchArcFurnace2", "ResearchPowerGeneration4", "ResearchIndustrialMixerT2", "ResearchStorage4", "ResearchDatacenter" };
        if (Environment.GetEnvironmentVariable("RESEARCH") == "2") {         // the save has all of the vanilla research done: take back what the systems need
            foreach (string id in later) { var n = node(id); foreach (string part in new[] { "State", "TimesResearched" }) { object v = part == "State" ? (object)Mafi.Core.Research.ResearchNodeState.NotResearched : 0; var pr = n.GetType().GetProperty(part, All); if (pr != null) pr.SetValue(n, v, null); else n.GetType().GetField(part, All).SetValue(n, v); } ((Lyst<Mafi.Core.Research.ResearchNode>)priv(rm, "m_researchedNodes")).Remove(n); }
            unl.Lock(db.All<Mafi.Core.Research.TechnologyProto>().Where(q => q.Id.Value.StartsWith("IntegratedWorks")).ToList());
        }
        Func<string, bool> can = id => db.Get<MachineProto>(new MachineProto.ID("IntegratedWorks_" + id)).Value.IsUnlocked;
        say("at the start: " + open());
        var there = em.GetAllEntitiesOfType<Machine>().FirstOrDefault(q => q.Prototype.Id.Value.StartsWith("IntegratedWorks_"));
        if (there != null) { say("a mill of the save: " + there.Prototype.Id + " " + there.ConstructionState + " " + there.CurrentState); }
        Func<int, string> turn = o => { var c = cmd(new ReplaceEntityCmd(there, db.Get<MachineProto>(new MachineProto.ID("IntegratedWorks_Steel" + (o == 0 ? "" : "_" + o))).Value)); return (c.HasError ? "refused" : "taken"); };
        if (there != null && there.Prototype.Id.Value.StartsWith("IntegratedWorks_Steel")) say("switch to cleaning before any research: " + turn(1));
        foreach (string id in new[] { own }.Concat(later)) {
            var n = node(id); bool had = n.State == Mafi.Core.Research.ResearchNodeState.Researched;
            if (!had) ((Mafi.Core.Research.IResearchNodeFriend)n).ResearchOneLevelAndApply(unl, Resolver.Resolve<Mafi.Core.UnlockingTree.INodeUnlocker>(), Resolver.Resolve<Mafi.Core.PropertiesDb.IPropertiesDb>());
            step(); say((had ? "had  " : "done ") + id + " '" + n.Proto.Strings.Name + "' brings " + string.Join("; ", n.Units.AsEnumerable().Where(q => !q.HideInUI).OfType<Mafi.Core.UnlockingTree.ProtoUnlock>().SelectMany(q => q.UnlockedProtos.AsEnumerable()).Where(q => q.Id.Value.StartsWith("IntegratedWorks")).Select(q => q.Strings.Name + "")) + " -> " + open() + "; with cleaning " + can("Steel_1") + ", and electrodes " + can("Steel_3") + ", arc " + can("Steel_4") + ", crushing " + can("Steel_32") + ", acid " + can("Copper_128") + ", all " + can("Copper_511"));
            if (there != null && there.Prototype.Id.Value.StartsWith("IntegratedWorks_Steel")) { if (id == own) say("   cleaning " + turn(1)); if (id == "ResearchExhaustFiltration") say("   arc " + turn(4)); }
            if (id == "ResearchArcFurnace2" && Environment.GetEnvironmentVariable("RESEARCH") == "2") { Save("half"); say("saved half way"); return 0; }
        }
        return 0;
    }
    static void insta(bool on) { cmd(new Mafi.Core.Utils.SetInstaBuildCmd(on)); say("instant building " + constr.IsInstaBuildEnabled); }
    /// Every way the mill can be turned: one click, ports, change of a product, removal, the click again.
    static int Turns(MachineProto proto, Machine first, Tile2i o, int z, Func<Machine, int, int, int, string> act, Func<Machine, int, TrainStationModule> moduleAt, Func<Machine, string> count, Action finish) {
        Action<IStaticEntity> kill = e => { if (e.IsDestroyed) return; if (e.ConstructionState != ConstructionState.InDeconstruction) constr.StartDeconstruction(e, false, EntityRemoveReason.Remove); if (!e.IsDestroyed) constr.MarkDeconstructed(e); };
        kill(first); step(); insta(false);
        for (int k = 0; k < 8; k++) {
            var t = new TileTransform(new Tile3i(o.X + 60, o.Y + 52, z), new Rotation90(k % 4), k >= 4);
            var c = cmd(new CreateStaticEntityCmd(proto.Id, t));
            if (c.HasError) { say(t + ": mill REFUSED " + c.ErrorMessage); continue; }
            var mill = em.GetAllEntitiesOfType<Machine>().First(q => q.Prototype == proto);
            string r = "turn " + k % 4 + (k >= 4 ? " mirrored" : "") + ": " + act(mill, 0, 0, 0) + ", " + count(mill);
            constr.MarkConstructed(mill); finish(); step(); step();
            r += " -> " + count(mill) + ", ports " + mill.Ports.AsEnumerable().Count(p => p.IsConnected) + "/22";
            var roots = em.GetAllEntitiesOfType<TrainStationRoot>().ToList(); r += ", group " + roots[roots.Count - 1].Group.Value.StationEntities.Count;
            var pieces = em.GetAllEntitiesOfType<IEntityWithTrainTrack>().OfType<IStaticEntity>().ToList();
            var graph = Resolver.Resolve<TrainTracksGraphManager>(); var all = new Set<IEntityWithTrainTrack>(); graph.GetTrackGroup((IEntityWithTrainTrack)roots[roots.Count - 1], all); r += ", one track of " + all.Count;
            r += "; change " + act(mill, 2, 3, 2) + " " + moduleAt(mill, 3).StoredProduct.Value.Id + " load " + moduleAt(mill, 3).IsForLoading + ", steel slot " + act(mill, 2, 17, 0);
            r += "; again " + act(mill, 0, 0, 0) + " " + count(mill) + " " + moduleAt(mill, 3).StoredProduct.Value.Id;
            r += "; remove " + act(mill, 1, 0, 0) + ", going " + pieces.Count(q => q.ConstructionState == ConstructionState.InDeconstruction || q.IsDestroyed) + "/" + pieces.Count;
            r += "; click while going " + act(mill, 0, 0, 0) + ", going " + pieces.Count(q => q.ConstructionState == ConstructionState.InDeconstruction);
            finish(); step();
            constr.StartDeconstruction(mill, false, EntityRemoveReason.Remove); step();
            r += "; mill goes, going " + pieces.Count(q => q.ConstructionState == ConstructionState.InDeconstruction || q.IsDestroyed) + "/" + pieces.Count;
            foreach (var q in pieces) kill(q); kill(mill); step();
            say(r + " t=" + s_watch.Elapsed.TotalSeconds.ToString("0"));
        }
        // a mill that is not finished
        { var c = cmd(new CreateStaticEntityCmd(proto.Id, new TileTransform(new Tile3i(o.X + 60, o.Y + 52, z)))); var mill = em.GetAllEntitiesOfType<Machine>().First(q => q.Prototype == proto);
          say("unfinished mill " + mill.ConstructionState + ": " + act(mill, 0, 0, 0) + " " + count(mill)); mill.StartDeconstructionIfCan(); for (int i = 0; i < 20; i++) step();
          say("   cancelled: mill destroyed " + mill.IsDestroyed + ", pieces left " + em.GetAllEntitiesOfType<IEntityWithTrainTrack>().OfType<IStaticEntity>().Count(q => q.ConstructionState != ConstructionState.InDeconstruction)); }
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

