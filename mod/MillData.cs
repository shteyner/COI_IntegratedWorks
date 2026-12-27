using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Mafi;
using Mafi.Base;
using Mafi.Core;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Static;
using Mafi.Core.Entities.Static.Layout;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.Recipes;
using Mafi.Core.Mods;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Localization;

namespace IntegratedWorks;

/// <summary>
/// The steel mill and the copper mill: each is one machine of 116 x 52 tiles with a hall over the rails and a yard behind it for what can be added, see
/// <see cref="MillOption"/>. Everything a mill needs and makes is
/// the plain sum of the vanilla machines of <see cref="Lines"/> lines, see the constants and <see cref="MillFlow"/>.
/// </summary>
internal sealed class MillData : IModData {
    /// <summary>The mill of the toolbar; with options a number follows, see <see cref="idOf"/>.</summary>
    internal const string Works = "IntegratedWorks_Steel", CopperWorks = "IntegratedWorks_Copper";

    /// <summary>
    /// Rows from the back to the front: the yard, the plant, seven rows that stay free for a vanilla station (one module is 5 x 7 tiles
    /// and its rails run one tile behind the front edge), a row for the columns of the roof.
    /// </summary>
    internal const int Width = 116, Plant = 32, Strip = 7, Columns = 1, Yard = 12;
    /// <summary>Under the way down for trucks the ground is three tiles deep: the first row and column, and how many. RAMP in concept/mill.py.</summary>
    private const int PitRow = 1, PitRows = 19, PitColumn = 1, PitColumns = 8, PitDepth = 3;
    /// <summary>The roof hangs over whatever is up to five tiles high: a station module or a train.</summary>
    private const int RoofFrom = 5;
    /// <summary>Modules stand at x = 3 + 5 i, the root of the station in front of them at x = 1.</summary>
    internal const int FirstModule = 3, ModuleWidth = 5, Modules = 22;
    /// <summary>These bring coal, and electrodes for arc furnaces: units, so the modules and the ports of the mill are of another type then.</summary>
    internal const int FirstFuel = 10, FuelModules = 2;
    /// <summary>The first modules bring raw materials; a copper mill has one more of them, for acid or water. Then those for slag, the rest is for the product.</summary>
    internal static int RawModules(MillKind kind) => FirstFuel + FuelModules + (kind.IsCopper ? 1 : 0);
    internal const int SlagEnd = 16;

    /// <summary>
    /// One line is a blast furnace II, an oxygen furnace II and a cooled caster II, all three busy all the time. In 60 s:
    /// 48 crushed ore + 6 limestone + 15 coal = 48 molten iron + 18 slag + 36 exhaust; 48 molten iron + 18 oxygen = 24 molten
    /// steel + 36 exhaust; 24 molten steel + 12 water = 24 steel.
    /// </summary>
    internal const int Lines = 8;
    /// <summary>In a copper mill: two casters II and two electrolysers for every line, and industrial mixers II with <see cref="MillOption.Acid"/>.</summary>
    internal const int CopperCasters = 16, Electrolysers = 16, Mixers = 2;
    /// <summary>Shared by the lines: a large crusher does 192 ore in 60 s (only with <see cref="MillOption.Crushing"/>), an air separator 36 oxygen (its nitrogen is let out).</summary>
    internal const int Crushers = 2, Separators = 4;
    /// <summary>Room inside the mill for every product it takes or makes, that of a vanilla storage III, and with <see cref="MillOption.Storage"/> that of a storage IV: see <see cref="MillStores"/>.</summary>
    private const int Stored = 3000, StoredMore = 6000;
    /// <summary>The pipe with water comes in at the back, at the pump house: WATER in concept/mill.py.</summary>
    private const int WaterColumn = 114;
    /// <summary>Sulfur leaves at the back too, from its silo: SULFUR in concept/mill.py.</summary>
    private const int SulfurColumn = 109;
    /// <summary>Electrodes come in here for the arc furnaces, or leave when the mill makes more than it takes: GRAPHITE in concept/mill.py.</summary>
    private const int GraphiteColumn = 86;
    /// <summary>A copper mill can get its acid at the back too: ACID in concept/copper.py.</summary>
    private const int AcidColumn = 112;
    /// <summary>
    /// Exhaust cleaning is the vanilla scrubber: 160 exhaust + 16 water = 4 sulfur + 64 carbon dioxide + 16 low steam. In the game this
    /// takes 40 s, and 20 s with 3 limestone; here it is as fast without, as the player asked for less to bring. The 576 exhaust of all lines keep 1.2 of them busy, so there are two. Steam
    /// and carbon dioxide leave through our chimney, and a vanilla smoke stack makes 1 pollution out of 4 carbon dioxide.
    /// </summary>
    internal const int Scrubbers = 2;
    /// <summary>What the automation asks for, 15 server racks, and the workers it sends home: about half of them.</summary>
    private const int Teraflops = 60, WorkersReplaced = 120;

    internal static readonly ProductProto.ID[] Needs = {
        Ids.Products.IronOre, Ids.Products.IronOreCrushed, Ids.Products.IronScrap, Ids.Products.CopperOre, Ids.Products.CopperOreCrushed, Ids.Products.CopperScrap, Ids.Products.Sand,
        Ids.Products.Limestone, Ids.Products.Coal, Ids.Products.Graphite, Ids.Products.Sulfur, Ids.Products.Acid, Ids.Products.Water,
    };
    internal static readonly ProductProto.ID[] Makes = { Ids.Products.Steel, Ids.Products.Copper, Ids.Products.Slag, Ids.Products.Sulfur, Ids.Products.Graphite };
    private static readonly ProductProto.ID[] s_storedMore = {
        Ids.Products.IronOre, Ids.Products.IronOreCrushed, Ids.Products.CopperOre, Ids.Products.CopperOreCrushed, Ids.Products.Slag, Ids.Products.Steel, Ids.Products.Copper,
    };

    internal static int RoomFor(MillKind kind, ProductProto product) => kind.Has(MillOption.Storage) && Array.IndexOf(s_storedMore, product.Id) >= 0 ? StoredMore : Stored;

    /// <summary>The smoke of the vanilla large smoke stack, put on top of ours: see <see cref="MillSmoke"/>.</summary>
    internal const string Smoke = "SmokeDark", CleanSmoke = "SmokeWhite";
    /// <summary>The steam of the vanilla large cooling tower.</summary>
    internal const string Steam = "Steam";

    /// <summary>Loose products and units leave by two ways each, so their ports have to be named.</summary>
    private static string portsFor(int from, int to) => string.Concat(Enumerable.Range(from, to - from).Select(portName));

    /// <summary>The picture on a switch: concept/icon_options.py.</summary>
    internal static string IconOf(MillOption option) => "Assets/IntegratedWorks/Icons/" + (option == MillOption.Cleaning ? "Clean" : option.ToString()) + ".png";

    public void RegisterData(ProtoRegistrator registrator) {
        var tokens = new[] {
            new CustomLayoutToken("{0}", (p, h) => new LayoutTokenSpec(RoofFrom, h, LayoutTileConstraint.None)),
            new CustomLayoutToken("|0|", (p, h) => new LayoutTokenSpec(0, h, LayoutTileConstraint.Ground, -PitDepth)),     // as in the vanilla rocket depot
        };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        MillKinds.Clear();
        s_layouts.Clear();                                       // another game: its tokens belong to other prototypes
        foreach (bool copper in new[] { false, true })
            for (int i = 0; i <= (int)MillOption.All; i++) {
                var options = (MillOption)i;
                if (!MillKinds.IsPossible(options, copper)) continue;
                var kind = new MillKind(options, copper);
                int kw = kind.Runs.Max(run => new MillFlow(kind, run).Kilowatts);
                MachineProto mill = build(registrator, tokens, kind, kw);
                foreach (MillRun run in kind.Runs) addRecipe(registrator, mill, kind, run, kw);       // the player changes their order in the window
            }
        Log.Info($"IntegratedWorks: {MillKinds.Count} kinds of mills with {s_layouts.Count} layouts in {clock.ElapsedMilliseconds} ms");
        s_layouts.Clear();
        MillResearch.Register(registrator);
    }

    private static void addRecipe(ProtoRegistrator registrator, MachineProto mill, MillKind kind, MillRun run, int kw) {
        var flow = new MillFlow(kind, run);
        bool crushes = kind.Has(MillOption.Crushing);
        int raw = RawModules(kind);
        string name = ((run & MillRun.Scrap) != 0 ? "Scrap" : "Ore") + ((run & MillRun.OnWater) != 0 ? "Water" : "");
        var recipe = registrator.RecipeProtoBuilder.Start(new RecipeProto.ID("IntegratedWorks_" + (kind.IsCopper ? "Copper" + name : name + "Works") + "_" + (int)kind.Options));
        foreach ((int quantity, ProductProto.ID product) in new[] {
            (flow.Ore, kind.IsCopper ? crushes ? Ids.Products.CopperOre : Ids.Products.CopperOreCrushed : crushes ? Ids.Products.IronOre : Ids.Products.IronOreCrushed),
            (flow.Scrap, kind.IsCopper ? Ids.Products.CopperScrap : Ids.Products.IronScrap), (flow.Limestone, Ids.Products.Limestone), (flow.Sand, Ids.Products.Sand), (flow.Coal, Ids.Products.Coal),
            (flow.GraphiteIn, Ids.Products.Graphite), (flow.SulfurIn, Ids.Products.Sulfur), (flow.Acid, Ids.Products.Acid), (flow.Water, Ids.Products.Water),
        }) if (quantity > 0) recipe = recipe.AddInput(quantity, product);
        foreach ((int quantity, ProductProto.ID product, string ports) in new[] {
            (flow.Metal, kind.IsCopper ? Ids.Products.Copper : Ids.Products.Steel, portsFor(SlagEnd, Modules)), (flow.Slag, Ids.Products.Slag, portsFor(raw, SlagEnd)),
            (flow.Sulfur, Ids.Products.Sulfur, "Z"), (flow.GraphiteOut, Ids.Products.Graphite, "Y"),
        }) if (quantity > 0) recipe = recipe.AddOutput(quantity, product, ports);
        if (flow.Pollution > 0) recipe = recipe.AddOutput(flow.Pollution, Ids.Products.PollutedAir);
        if (flow.Kilowatts != kw) recipe = recipe.SetPowerMultiplier(Percent.FromRatio(flow.Kilowatts, kw));
        recipe.BuildAndAdd().BindTo(mill, MillFlow.Seconds.Seconds());
        MillKinds.Add(mill.Recipes.Last(), kind, run);
    }

    /// <summary>
    /// The game names a building after its id, "IntegratedWorks_Steel__name", and then refuses our translation: a string of a mod has to
    /// start with "IntegratedWorks.". The id cannot change, saves hold it, so the builder gets our own string instead.
    /// </summary>
    private static MachineProtoBuilder.MachineProtoBuilderStateBase start(ProtoRegistrator registrator, MillKind kind) {
        LocStr name = kind.IsCopper ? MillStrings.CopperName : MillStrings.WorksName;
        LocStr desc = kind.IsCopper ? MillStrings.CopperDesc : MillStrings.WorksDesc;
        var state = registrator.MachineProtoBuilder.Start(name.AsFormatted, idOf(kind));
        (AccessTools.Field(state.GetType(), "Name") ?? throw new MissingFieldException("ProtoBuilderState.Name")).SetValue(state, name);
        return state.Description(desc);
    }

    private static MachineProto.ID idOf(MillKind kind) =>
        new MachineProto.ID((kind.IsCopper ? CopperWorks : Works) + (kind.Options == MillOption.None ? "" : "_" + (int)kind.Options));

    /// <summary>The sum of the vanilla prices of all machines of the kind.</summary>
    private static EntityCostsTpl.Builder costs(MillKind kind) {
        bool arc = kind.Has(MillOption.Arc);
        int crushers = kind.Has(MillOption.Crushing) ? Crushers : 0;
        int cp = 0, cp2 = 0, cp3 = crushers * 120, cp4 = 0, steel = 0, concrete = 40, electronics = 0, electronics3 = 0;
        int workers = crushers * 6, upkeep = crushers * 8, upkeep2 = 0;
        if (kind.IsCopper) {                                     // casters II, electrolysers
            cp += Electrolysers * 30;
            cp2 += CopperCasters * 40;
            steel += CopperCasters * 20;
            workers += CopperCasters * 2 + Electrolysers * 5;
            upkeep += Electrolysers * 4;
        } else {                                                 // oxygen furnaces II, cooled casters II, air separators
            cp2 += Separators * 100;
            cp3 += Lines * (60 + 40);
            workers += Lines * (6 + 2) + Separators * 6;
            upkeep += Lines * 6 + Separators * 6;
        }
        if (kind.Has(MillOption.Acid)) {                         // industrial mixers II
            cp3 += Mixers * 40;
            workers += Mixers * 4;
            upkeep += Mixers * 4;
        }
        if (kind.Has(MillOption.Storage)) cp3 += 3 * (120 - 60);  // ore, slag and the product: each from a storage III to a storage IV
        if (arc) {                                               // arc furnaces II
            cp4 += Lines * 140;
            workers += Lines * 14;
            upkeep2 += Lines * 8;
        } else {                                                 // blast furnaces II
            cp3 += Lines * 180;
            workers += Lines * 18;
            upkeep += Lines * 6;
        }
        if (kind.Has(MillOption.Cleaning)) {                     // filtration stations
            cp2 += Scrubbers * 80;
            workers += Scrubbers * 8;
            upkeep += Scrubbers * 4;
        }
        if (kind.Has(MillOption.Electrodes)) {                   // 2 chemical plants II
            cp4 += 2 * 60;
            workers += 2 * 14;
            upkeep2 += 2 * 4;
        }
        if (kind.Has(MillOption.Heat)) {                         // 2 low-pressure turbines II and a large generator
            cp4 += 2 * 60 + 40;
            electronics += 180;
            workers += 2 * 2;
            upkeep += 6;
            upkeep2 += 2 * 2;
        }
        if (kind.Has(MillOption.Cooling)) {                      // large cooling tower
            cp3 += 80;
            concrete += 200;
        }
        if (kind.Has(MillOption.Automation)) {                   // the building of a data center; the servers themselves are the player's
            cp4 += 120;
            electronics3 += 40;
            workers -= WorkersReplaced;
        }
        EntityCostsTpl.Builder all = Costs.Build.CP3(cp3).CP2(cp2).Concrete(concrete).Workers(workers);
        if (cp > 0) all = all.CP(cp);
        if (steel > 0) all = all.Steel(steel);
        if (cp4 > 0) all = all.CP4(cp4);
        if (electronics > 0) all = all.Electronics(electronics);
        if (electronics3 > 0) all = all.Electronics3(electronics3);
        // a building takes one kind of maintenance: one of the second counts as two of the first
        return arc ? all.MaintenanceT2(upkeep2 + upkeep / 2) : all.MaintenanceT1((Fix32)(upkeep + upkeep2 * 2));
    }

    private static MachineProto build(ProtoRegistrator registrator, CustomLayoutToken[] tokens, MillKind kind, int kilowatts) {
        var state = start(registrator, kind)
            .SetCost(costs(kind))
            .SetElectricityConsumption(kilowatts.Kw())
            .AddParticleParams(ParticlesParams.Loop(kind.Has(MillOption.Cleaning) ? CleanSmoke : Smoke))
            .UseAllRecipesAtStartOrAfterUnlock()
            .SetPrefabPath("Assets/IntegratedWorks/IntegratedWorks.prefab")
            .SetCustomIconPath("Assets/IntegratedWorks/Icons/" + (kind.IsCopper ? "Copper" : "Mill") + (kind.Has(MillOption.Cleaning) ? "Clean" : "") + ".png");
        setLayout(state, tokens, createLayout(kind));
        if (kind.Has(MillOption.Cooling)) state = state.AddParticleParams(ParticlesParams.Loop(Steam));
        if (kind.Has(MillOption.Automation)) state = state.SetComputingConsumption(Computing.FromTFlops(Teraflops));
        state = kind.Options != MillOption.None ? state.SetNoCategory() : state.SetCategories(kind.IsCopper ? Ids.ToolbarCategories.Smelting_Copper : Ids.ToolbarCategories.Smelting_Iron);
        MachineProto mill = state.BuildAndAdd();
        MillKinds.Add(mill, kind);
        return mill;
    }

    /// <summary>
    /// Hundreds of kinds share a few layouts, only the ports at the back differ. The game reads 6000 tiles again for every building,
    /// which took ten seconds and more than a gigabyte, so a layout that was read once is given to all of its kinds.
    /// </summary>
    private static void setLayout(MachineProtoBuilder.MachineProtoBuilderStateBase state, CustomLayoutToken[] tokens, string[] layout) {
        FieldInfo field = AccessTools.Field(state.GetType(), "m_layout") ?? throw new MissingFieldException("LayoutEntityBuilderState.m_layout");
        string text = string.Join("\n", layout);
        if (s_layouts.TryGetValue(text, out object known)) {
            field.SetValue(state, known);
            return;
        }
        _ = state.SetLayout(new EntityLayoutParams(null, tokens), layout);
        s_layouts.Add(text, field.GetValue(state));
    }

    private static readonly Dictionary<string, object> s_layouts = new Dictionary<string, object>();

    private static string[] createLayout(MillKind kind) {
        var ore = new MillFlow(kind, MillRun.Ore);
        string graphite = ore.GraphiteIn > 0 ? "Xv#" : ore.GraphiteOut > 0 ? "^#Y" : "   ";
        var rows = new List<string> { string.Concat(Enumerable.Range(0, Width).Select(x =>
            x == WaterColumn ? "Wv@" : x == GraphiteColumn ? graphite
            : x == SulfurColumn && kind.Has(MillOption.Acid) ? "Zv~" : x == SulfurColumn && kind.Has(MillOption.Cleaning) ? "^~Z"
            : x == AcidColumn && kind.IsCopper && !kind.Has(MillOption.Acid) ? (ore.GraphiteIn > 0 ? "Yv@" : "Xv@") : "   ")) };      // no other letter is left
        for (int y = 0; y < Plant + Yard; y++) {
            bool pit = y >= PitRow && y < PitRow + PitRows;
            rows.Add(string.Concat(Enumerable.Range(0, Width).Select(x => pit && x >= PitColumn && x < PitColumn + PitColumns ? "|9|" : "[9]")));
        }
        for (int y = 0; y < Strip; y++) {
            var row = new StringBuilder();
            for (int x = 0; x < Width; x++) row.Append(y == 0 && Port(x, kind) is string port ? port : "{8}");
            rows.Add(row.ToString());
        }
        var front = new StringBuilder();                         // columns every five tiles, see build_rail_hall in concept/mill.py
        for (int x = 0; x < Width; x++) front.Append(x % 5 == 0 ? "[8]" : "{8}");
        rows.Add(front.ToString());
        return rows.ToArray();
    }

    /// <summary>What a module and its port of the mill are made for, as the game writes it in layouts: # units, ~ loose products, @ fluids.</summary>
    internal static char ShapeOf(MillKind kind, int module) =>
        module >= SlagEnd || module >= FirstFuel && module < FirstFuel + FuelModules && kind.Has(MillOption.Arc) ? '#'
        : kind.IsCopper && module == RawModules(kind) - 1 ? '@' : '~';

    private static char portName(int module) => (char)('A' + module);

    /// <summary>One port for every module: raw materials in, slag and the product out. The first port of a module is its second tile.</summary>
    private static string Port(int x, MillKind kind) {
        int k = x - FirstModule - 1;
        if (k < 0 || k % ModuleWidth != 0 || k / ModuleWidth >= Modules) return null;
        int module = k / ModuleWidth;
        char name = portName(module), shape = ShapeOf(kind, module);
        return module < RawModules(kind) ? $"{name}{shape}^" : $"v{shape}{name}";
    }
}
