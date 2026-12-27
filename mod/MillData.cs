using System;
using System.Collections.Generic;
using System.Linq;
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

namespace SteelMill;

/// <summary>
/// The mill: one machine of 116 x 52 tiles with a hall over the rails and a yard behind it for what can be added, see
/// <see cref="MillOption"/>. Mills of the first versions are 116 x 40 and stay as they were. Everything a mill needs and makes is
/// the plain sum of the vanilla machines of <see cref="Lines"/> lines, see the constants and <see cref="MillFlow"/>.
/// </summary>
internal sealed class MillData : IModData {
    /// <summary>The mill of the toolbar; with options a number follows, see <see cref="idOf"/>.</summary>
    internal const string Works = "SteelMill_Works";
    /// <summary>The first version: it cannot be built any more, but it stands in saves.</summary>
    internal static readonly MachineProto.ID Mill = new MachineProto.ID("SteelMill_Mill");
    /// <summary>The same with exhaust cleaning.</summary>
    internal static readonly MachineProto.ID CleanMill = new MachineProto.ID("SteelMill_MillClean");

    /// <summary>
    /// Rows from the back to the front: the yard (not in the first version), the plant, seven rows that stay free for a vanilla station (one module is 5 x 7 tiles
    /// and its rails run one tile behind the front edge), a row for the columns of the roof.
    /// </summary>
    internal const int Width = 116, Plant = 32, Strip = 7, Columns = 1, Yard = 12;
    /// <summary>Under the way down for trucks the ground is three tiles deep: the first row and column, and how many. RAMP in concept/mill.py.</summary>
    private const int PitRow = 1, PitRows = 19, PitColumn = 1, PitColumns = 8, PitDepth = 3;
    /// <summary>The roof hangs over whatever is up to five tiles high: a station module or a train.</summary>
    private const int RoofFrom = 5;
    /// <summary>Modules stand at x = 3 + 5 i, the root of the station in front of them at x = 1.</summary>
    internal const int FirstModule = 3, ModuleWidth = 5, Modules = 22, RawModules = 12, SlagModules = 4;
    /// <summary>The last raw modules bring coal, and electrodes for arc furnaces: these are units, so the modules and the ports of the mill are of another type then.</summary>
    internal const int FuelModules = 2;

    /// <summary>
    /// One line is a blast furnace II, an oxygen furnace II and a cooled caster II, all three busy all the time. In 60 s:
    /// 48 crushed ore + 6 limestone + 15 coal = 48 molten iron + 18 slag + 36 exhaust; 48 molten iron + 18 oxygen = 24 molten
    /// steel + 36 exhaust; 24 molten steel + 12 water = 24 steel.
    /// </summary>
    internal const int Lines = 8;
    /// <summary>Shared by the lines: a large crusher does 192 ore in 60 s (only with <see cref="MillOption.Crushing"/>), an air separator 36 oxygen (its nitrogen is let out).</summary>
    internal const int Crushers = 2, Separators = 4;
    /// <summary>Room inside the mill for every product it takes or makes, see <see cref="MillStores"/>.</summary>
    internal const int Stored = 3000;
    /// <summary>The pipe with water comes in at the back, at the pump house: WATER in concept/mill.py.</summary>
    private const int WaterColumn = 114;
    /// <summary>Sulfur leaves at the back too, from its silo: SULFUR in concept/mill.py.</summary>
    private const int SulfurColumn = 109;
    /// <summary>Electrodes come in here for the arc furnaces, or leave when the mill makes more than it takes: GRAPHITE in concept/mill.py.</summary>
    private const int GraphiteColumn = 86;
    /// <summary>
    /// Exhaust cleaning is the vanilla scrubber with limestone: 160 exhaust + 16 water + 3 limestone = 4 sulfur + 3 slag +
    /// 64 carbon dioxide + 16 low steam in 20 s. The 576 exhaust of all lines keep 1.2 of them busy, so there are two. Steam
    /// and carbon dioxide leave through our chimney, and a vanilla smoke stack makes 1 pollution out of 4 carbon dioxide.
    /// </summary>
    internal const int Scrubbers = 2;
    /// <summary>What the automation asks for, 15 server racks, and the workers it sends home: about half of them.</summary>
    private const int Teraflops = 60, WorkersReplaced = 120;

    internal static readonly ProductProto.ID[] Needs = { Ids.Products.IronOre, Ids.Products.IronOreCrushed, Ids.Products.IronScrap, Ids.Products.Limestone, Ids.Products.Coal, Ids.Products.Graphite, Ids.Products.Water };
    internal static readonly ProductProto.ID[] Makes = { Ids.Products.Steel, Ids.Products.Slag, Ids.Products.Sulfur, Ids.Products.Graphite };

    /// <summary>The smoke of the vanilla large smoke stack, put on top of ours: see <see cref="MillSmoke"/>.</summary>
    internal const string Smoke = "SmokeDark", CleanSmoke = "SmokeWhite";
    /// <summary>The steam of the vanilla large cooling tower.</summary>
    internal const string Steam = "Steam";

    /// <summary>Loose products and units leave by two ways each, so their ports have to be named.</summary>
    private static readonly string s_slagPorts = string.Concat(Enumerable.Range(RawModules, SlagModules).Select(portName)),
        s_steelPorts = string.Concat(Enumerable.Range(RawModules + SlagModules, Modules - RawModules - SlagModules).Select(portName));

    /// <summary>The picture on a switch: concept/icon_options.py.</summary>
    internal static string IconOf(MillOption option) => "Assets/SteelMill/Icons/" + (option == MillOption.Cleaning ? "Clean" : option.ToString()) + ".png";

    public void RegisterData(ProtoRegistrator registrator) {
        var tokens = new[] {
            new CustomLayoutToken("{0}", (p, h) => new LayoutTokenSpec(RoofFrom, h, LayoutTileConstraint.None)),
            new CustomLayoutToken("|0|", (p, h) => new LayoutTokenSpec(0, h, LayoutTileConstraint.Ground, -PitDepth)),     // as in the vanilla rocket depot
        };
        MillKinds.Clear();
        RegisterOld(registrator, tokens);
        for (int i = 0; i <= (int)MillOption.All; i++) {
            var options = (MillOption)i;
            if (!MillKinds.IsPossible(options)) continue;
            MillFlow ore = new MillFlow(options, false), scrap = new MillFlow(options, true);
            int kw = Math.Max(ore.Kilowatts, scrap.Kilowatts);
            MachineProto mill = build(registrator, tokens, new MillKind(false, options), kw);
            addRecipe(registrator, mill, "SteelMill_OreWorks_" + i, ore, kw, options);           // ore first; the player changes the order in the window
            addRecipe(registrator, mill, "SteelMill_ScrapWorks_" + i, scrap, kw, options);
        }
    }

    private static void addRecipe(ProtoRegistrator registrator, MachineProto mill, string id, MillFlow flow, int kw, MillOption options) {
        bool crushes = (options & MillOption.Crushing) != 0;
        var recipe = registrator.RecipeProtoBuilder.Start(new RecipeProto.ID(id));
        foreach ((int quantity, ProductProto.ID product) in new[] {
            (flow.Ore, crushes ? Ids.Products.IronOre : Ids.Products.IronOreCrushed), (flow.Scrap, Ids.Products.IronScrap), (flow.Limestone, Ids.Products.Limestone), (flow.Coal, Ids.Products.Coal),
            (flow.GraphiteIn, Ids.Products.Graphite), (flow.Water, Ids.Products.Water),
        }) if (quantity > 0) recipe = recipe.AddInput(quantity, product);
        foreach ((int quantity, ProductProto.ID product, string ports) in new[] {
            (flow.Steel, Ids.Products.Steel, s_steelPorts), (flow.Slag, Ids.Products.Slag, s_slagPorts),
            (flow.Sulfur, Ids.Products.Sulfur, "Z"), (flow.GraphiteOut, Ids.Products.Graphite, "Y"),
        }) if (quantity > 0) recipe = recipe.AddOutput(quantity, product, ports);
        if (flow.Pollution > 0) recipe = recipe.AddOutput(flow.Pollution, Ids.Products.PollutedAir);
        if (flow.Kilowatts != kw) recipe = recipe.SetPowerMultiplier(Percent.FromRatio(flow.Kilowatts, kw));
        recipe.BuildAndAdd().BindTo(mill, MillFlow.Seconds.Seconds());
    }

    /// <summary>Mills of the first versions with the recipes they had.</summary>
    private static void RegisterOld(ProtoRegistrator registrator, CustomLayoutToken[] tokens) {
        int power = Lines * 200 + Crushers * 1000 + Separators * 400;
        MachineProto clean = build(registrator, tokens, new MillKind(true, MillOption.Cleaning), power + Scrubbers * 200), mill = build(registrator, tokens, new MillKind(true, MillOption.None), power);
        mill.SetNextTier(clean);
        // a sixth of what the lines do in 60 s
        registrator.RecipeProtoBuilder.Start(new RecipeProto.ID("SteelMill_Steel"))
            .AddInput(Lines * 48 / 6, Ids.Products.IronOre).AddInput(Lines * 6 / 6, Ids.Products.Limestone)
            .AddInput(Lines * 15 / 6, Ids.Products.Coal).AddInput(Lines * 12 / 6, Ids.Products.Water)
            .AddOutput(Lines * 24 / 6, Ids.Products.Steel).AddOutput(Lines * 18 / 6, Ids.Products.Slag)
            .AddOutput(Lines * (36 + 36) / 6 / 2, Ids.Products.PollutedAir)              // a vanilla smoke stack makes 1 out of 2 exhaust
            .BuildAndAdd().BindTo(mill, 10.Seconds());
        // a third, with 192 exhaust = 1.2 runs of the scrubber: + 19.2 water, 3.6 limestone, 4.8 sulfur, 3.6 slag, 19.2 pollution, rounded
        registrator.RecipeProtoBuilder.Start(new RecipeProto.ID("SteelMill_SteelClean"))
            .AddInput(Lines * 48 / 3, Ids.Products.IronOre).AddInput(Lines * 6 / 3 + 4, Ids.Products.Limestone)
            .AddInput(Lines * 15 / 3, Ids.Products.Coal).AddInput(Lines * 12 / 3 + 19, Ids.Products.Water)
            .AddOutput(Lines * 24 / 3, Ids.Products.Steel).AddOutput(Lines * 18 / 3 + 4, Ids.Products.Slag, s_slagPorts)
            .AddOutput(5, Ids.Products.Sulfur, "Z").AddOutput(19, Ids.Products.PollutedAir)
            .BuildAndAdd().BindTo(clean, 20.Seconds());
        // the second recipe of both: the blast furnace II takes 16 scrap + 3 coal = 16 molten iron + 9 exhaust in 20 s, no limestone,
        // no slag, and the crushers stand still. 72 + 96 exhaust in 20 s, 1.05 runs of the scrubber
        registrator.RecipeProtoBuilder.Start(new RecipeProto.ID("SteelMill_ScrapSteel"))
            .AddInput(Lines * 16, Ids.Products.IronScrap).AddInput(Lines * 3, Ids.Products.Coal).AddInput(Lines * 12 / 3, Ids.Products.Water)
            .AddOutput(Lines * 24 / 3, Ids.Products.Steel).AddOutput(Lines * (9 + 12) / 2, Ids.Products.PollutedAir)
            .SetPowerMultiplier(withoutCrushers(mill))
            .BuildAndAdd().BindTo(mill, 20.Seconds());
        registrator.RecipeProtoBuilder.Start(new RecipeProto.ID("SteelMill_ScrapSteelClean"))
            .AddInput(Lines * 16, Ids.Products.IronScrap).AddInput(3, Ids.Products.Limestone)
            .AddInput(Lines * 3, Ids.Products.Coal).AddInput(Lines * 12 / 3 + 17, Ids.Products.Water)
            .AddOutput(Lines * 24 / 3, Ids.Products.Steel).AddOutput(3, Ids.Products.Slag, s_slagPorts)
            .AddOutput(4, Ids.Products.Sulfur, "Z").AddOutput(17, Ids.Products.PollutedAir)
            .SetPowerMultiplier(withoutCrushers(clean))
            .BuildAndAdd().BindTo(clean, 20.Seconds());
    }

    private static Percent withoutCrushers(MachineProto mill) {
        int all = mill.ElectricityConsumed.Value;
        return Percent.FromRatio(all - Crushers * 1000, all);
    }

    /// <summary>Recipes of all kinds of mill stand in the same order: ore, scrap.</summary>
    internal static RecipeProto SameRecipe(MachineProto of, RecipeProto recipe) =>
        of.Recipes.AsEnumerable().First(own => own.AllInputs.AsEnumerable().Any(i => i.Product.Id == Ids.Products.IronScrap)
            == recipe.AllInputs.AsEnumerable().Any(i => i.Product.Id == Ids.Products.IronScrap));

    /// <summary>
    /// The game names a building after its id, "SteelMill_Mill__name", and then refuses our translation: a string of a mod has to
    /// start with "SteelMill.". The id cannot change, saves hold it, so the builder gets our own string instead.
    /// </summary>
    private static MachineProtoBuilder.MachineProtoBuilderStateBase start(ProtoRegistrator registrator, MillKind kind) {
        LocStr name = !kind.IsOld ? MillStrings.WorksName : kind.Has(MillOption.Cleaning) ? MillStrings.CleanName : MillStrings.MillName;
        LocStr desc = !kind.IsOld ? MillStrings.WorksDesc : kind.Has(MillOption.Cleaning) ? MillStrings.CleanDesc : MillStrings.MillDesc;
        var state = registrator.MachineProtoBuilder.Start(name.AsFormatted, idOf(kind));
        (AccessTools.Field(state.GetType(), "Name") ?? throw new MissingFieldException("ProtoBuilderState.Name")).SetValue(state, name);
        return state.Description(desc);
    }

    private static MachineProto.ID idOf(MillKind kind) => kind.IsOld ? kind.Has(MillOption.Cleaning) ? CleanMill : Mill
        : new MachineProto.ID(kind.Options == MillOption.None ? Works : Works + "_" + (int)kind.Options);

    /// <summary>The sum of the vanilla prices of all machines of the kind.</summary>
    private static EntityCostsTpl.Builder costs(MillKind kind) {
        bool arc = kind.Has(MillOption.Arc);
        int crushers = kind.IsOld || kind.Has(MillOption.Crushing) ? Crushers : 0;
        int cp2 = Separators * 100, cp3 = Lines * (60 + 40) + crushers * 120, cp4 = 0, concrete = 40, electronics = 0, electronics3 = 0;
        int workers = Lines * (6 + 2) + crushers * 6 + Separators * 6;
        int upkeep = Lines * 6 + crushers * 8 + Separators * 6, upkeep2 = 0;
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
            .SetLayout(new EntityLayoutParams(null, tokens), createLayout(kind))
            .SetPrefabPath("Assets/SteelMill/SteelMill.prefab")
            .SetCustomIconPath(kind.Has(MillOption.Cleaning) ? "Assets/SteelMill/Icons/MillClean.png" : "Assets/SteelMill/Icons/Mill.png");
        if (kind.Has(MillOption.Cooling)) state = state.AddParticleParams(ParticlesParams.Loop(Steam));
        if (kind.Has(MillOption.Automation)) state = state.SetComputingConsumption(Computing.FromTFlops(Teraflops));
        state = kind.IsOld || kind.Options != MillOption.None ? state.SetNoCategory() : state.SetCategories(Ids.ToolbarCategories.Smelting_Iron);
        MachineProto mill = state.BuildAndAdd();
        MillKinds.Add(mill, kind);
        return mill;
    }

    private static string[] createLayout(MillKind kind) {
        var ore = new MillFlow(kind.Options, false);
        string graphite = kind.IsOld ? "   " : ore.GraphiteIn > 0 ? "Xv#" : ore.GraphiteOut > 0 ? "^#Y" : "   ";
        var rows = new List<string> { string.Concat(Enumerable.Range(0, Width).Select(x =>
            x == WaterColumn ? "Wv@" : x == SulfurColumn && kind.Has(MillOption.Cleaning) ? "^~Z" : x == GraphiteColumn ? graphite : "   ")) };
        for (int y = 0; y < Plant + (kind.IsOld ? 0 : Yard); y++) {
            bool pit = !kind.IsOld && y >= PitRow && y < PitRow + PitRows;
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

    /// <summary>Whether the module handles units, not loose products.</summary>
    internal static bool IsForUnits(MillKind kind, int module) =>
        module >= RawModules ? module >= RawModules + SlagModules : module >= RawModules - FuelModules && kind.Has(MillOption.Arc);

    private static char portName(int module) => (char)('A' + module);

    /// <summary>One port for every module: raw materials in, slag out, steel out. The first port of a module is its second tile.</summary>
    private static string Port(int x, MillKind kind) {
        int k = x - FirstModule - 1;
        if (k < 0 || k % ModuleWidth != 0 || k / ModuleWidth >= Modules) return null;
        int module = k / ModuleWidth;
        char name = portName(module);
        return module < RawModules ? name + (IsForUnits(kind, module) ? "#^" : "~^") : module < RawModules + SlagModules ? "v~" + name : "v#" + name;
    }
}
