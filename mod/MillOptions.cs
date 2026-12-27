using System;
using System.Collections.Generic;
using System.Linq;
using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.Recipes;
using Mafi.Core.Prototypes;

namespace IntegratedWorks;

/// <summary>What can be added to a mill. The numbers are parts of ids of buildings in saves: never change them.</summary>
[Flags]
internal enum MillOption {
    None = 0,
    /// <summary>Bag filter and scrubber.</summary>
    Cleaning = 1,
    /// <summary>Graphite out of the carbon dioxide of the scrubber, so there is none without cleaning.</summary>
    Electrodes = 2,
    /// <summary>Electric arc furnaces instead of the blast furnaces.</summary>
    Arc = 4,
    /// <summary>Boiler and turbine on the hot gas.</summary>
    Heat = 8,
    Cooling = 16,
    /// <summary>The mill takes plain ore and crushes it. Without it the ore has to come crushed.</summary>
    Crushing = 32,
    Automation = 64,
    /// <summary>Only a copper mill: acid for the electrolysis out of sulfur and water.</summary>
    Acid = 128,
    /// <summary>Twice the room for ore, slag and the product.</summary>
    Storage = 256,
    All = 511,
}

/// <summary>How a mill works; every one of them is a recipe.</summary>
[Flags]
internal enum MillRun {
    Ore = 0,
    Scrap = 1,
    /// <summary>Only a copper mill: electrolysis in water instead of acid, 13 copper instead of 16.</summary>
    OnWater = 2,
}

/// <summary>A mill with a certain set of options is a building of its own for the game: a switch is an upgrade from one to another.</summary>
internal readonly struct MillKind {
    /// <summary>Makes copper, not steel.</summary>
    internal readonly bool IsCopper;
    internal readonly MillOption Options;

    internal MillKind(MillOption options, bool isCopper = false) {
        Options = options;
        IsCopper = isCopper;
    }

    internal bool Has(MillOption option) => (Options & option) != 0;

    /// <summary>The recipes in their usual order: the first one that has everything is worked. Water comes last, as it wastes copper.</summary>
    internal IEnumerable<MillRun> Runs {
        get {
            yield return MillRun.Ore;
            yield return MillRun.Scrap;
            if (!IsCopper || Has(MillOption.Acid)) yield break;
            yield return MillRun.Ore | MillRun.OnWater;
            yield return MillRun.Scrap | MillRun.OnWater;
        }
    }
}

internal static class MillKinds {
    private static readonly Dictionary<Proto, MillKind> s_kinds = new Dictionary<Proto, MillKind>();
    private static readonly Dictionary<(bool, MillOption), MachineProto> s_protos = new Dictionary<(bool, MillOption), MachineProto>();
    private static readonly Dictionary<RecipeProto, (MillKind, MillRun)> s_runs = new Dictionary<RecipeProto, (MillKind, MillRun)>();

    /// <summary>In the order of the window.</summary>
    internal static readonly MillOption[] Options = {
        MillOption.Cleaning, MillOption.Electrodes, MillOption.Arc, MillOption.Heat, MillOption.Cooling, MillOption.Crushing, MillOption.Acid, MillOption.Storage, MillOption.Automation,
    };

    internal static int Count => s_kinds.Count;
    internal static IEnumerable<(MachineProto mill, MillKind kind)> All => s_kinds.Select(pair => ((MachineProto)pair.Key, pair.Value));

    internal static void Clear() {                               // the game makes all buildings anew for every game it loads
        s_kinds.Clear();
        s_protos.Clear();
        s_runs.Clear();
    }

    internal static void Add(MachineProto proto, MillKind kind) {
        s_kinds.Add(proto, kind);
        s_protos.Add((kind.IsCopper, kind.Options), proto);
    }

    internal static void Add(RecipeProto recipe, MillKind kind, MillRun run) => s_runs.Add(recipe, (kind, run));

    /// <summary>
    /// The recipes of another kind of mill that do the same as these, in the same order. Where the mill no longer makes its acid, water
    /// joins them: there may be no acid yet.
    /// </summary>
    internal static RecipeProto[] Same(MachineProto of, IEnumerable<RecipeProto> recipes) {
        var runs = new List<MillRun>();
        bool hadAcid = false;
        foreach (RecipeProto recipe in recipes) {
            if (!s_runs.TryGetValue(recipe, out (MillKind kind, MillRun run) known)) continue;
            runs.Add(known.run);
            hadAcid |= known.kind.Has(MillOption.Acid);
        }
        if (hadAcid) runs.AddRange(runs.Select(run => run | MillRun.OnWater).ToArray());
        RecipeProto[] own = of.Recipes.AsEnumerable().Where(s_runs.ContainsKey).ToArray();
        RecipeProto find(MillRun run) => own.FirstOrDefault(recipe => s_runs[recipe].Item2 == run);
        return runs.Select(run => find(run) ?? find(run & ~MillRun.OnWater)).Where(recipe => recipe != null).Distinct().ToArray();
    }

    internal static bool TryGet(IProto proto, out MillKind kind) {
        if (proto is Proto key) return s_kinds.TryGetValue(key, out kind);
        kind = default;
        return false;
    }

    internal static bool IsPossible(MillOption options, bool isCopper = true) => (isCopper || (options & MillOption.Acid) == 0) && (options & (MillOption.Electrodes | MillOption.Cleaning)) != MillOption.Electrodes;

    /// <summary>The same mill with other options, null when there is none.</summary>
    internal static MachineProto With(MillKind kind, MillOption options) => s_protos.TryGetValue((kind.IsCopper, options), out MachineProto proto) ? proto : null;

    /// <summary>One switch turned: electrodes go when the cleaning goes.</summary>
    internal static MillOption Turn(MillOption options, MillOption option) {
        options ^= option;
        return IsPossible(options) ? options : options & ~MillOption.Electrodes;
    }

    /// <summary>Lists of all recipes in the game show only the mills without options: hundreds more would be in the way.</summary>
    internal static bool IsHidden(IProto proto) => TryGet(proto, out MillKind kind) && kind.Options != MillOption.None;
}

/// <summary>
/// What a mill takes and makes in <see cref="Seconds"/>: the plain sum of vanilla machines, rounded in the end. In 60 s one of the
/// <see cref="MillData.Lines"/> lines makes 48 molten iron and turns it into 24 steel in an oxygen furnace II (36 exhaust) and a cooled caster II (12 water),
/// or 48 molten copper, which two casters II and two electrolysers turn into 48 copper with 12 acid, or into 39 with 12 water.
/// </summary>
internal readonly struct MillFlow {
    internal const int Seconds = 30;
    private const double Lines = MillData.Lines * Seconds / 60.0;

    /// <summary>Plain with <see cref="MillOption.Crushing"/>, else crushed.</summary>
    internal readonly int Ore;
    internal readonly int Scrap, Limestone, Sand, Coal, GraphiteIn, SulfurIn, Acid, Water, Metal, Slag, Sulfur, GraphiteOut, Pollution, Kilowatts;

    internal MillFlow(MillKind kind, MillRun run) {
        bool scrap = (run & MillRun.Scrap) != 0, copper = kind.IsCopper;
        double melt = 48 * Lines, limestone = 0, sand = 0, slag = 0, water = copper ? 0 : 12 * Lines, exhaust = copper ? 0 : 36 * Lines, steam = 0, graphite = 0, coal = 0;
        if (kind.Has(MillOption.Arc)) {                          // arc furnace II: 16 metal take 1 graphite and 2 water, 2 low steam come back
            graphite -= melt / 16;
            water += melt / 8;
            steam += melt / 8;
            exhaust += melt / 16 * (scrap ? 2 : 4);
        } else {                                                 // blast furnace II: 16 metal take 5 coal from ore, 3 from scrap
            coal = melt / 16 * (scrap ? 3 : 5);
            exhaust += melt / 16 * (scrap ? 9 : 12);
        }
        if (!scrap) {
            if (copper) sand += melt / 8;
            else limestone += melt / 8;
            slag += melt / 16 * 6;
        }
        steam += exhaust / 10;                                   // the boiler or the scrubber: 16 out of 160, both do not add up
        double pollution = exhaust / 2;                          // a vanilla smoke stack makes 1 out of 2 exhaust
        double sulfur = 0;
        if (kind.Has(MillOption.Cleaning)) {                     // scrubber: 160 exhaust + 16 water = 4 sulfur + 64 carbon dioxide
            double runs = exhaust / 160;
            water += 16 * runs;
            sulfur = 4 * runs;
            pollution = 16 * runs;                               // a vanilla smoke stack makes 1 out of 4 carbon dioxide
            if (kind.Has(MillOption.Electrodes)) {               // chemical plant II: 24 carbon dioxide = 1 graphite
                graphite += Math.Round(64 * runs / 24);
                pollution = 0;
            }
        }
        if (kind.Has(MillOption.Cooling)) water /= 4;            // a large cooling tower gives back 12 of 16
        double metal = copper ? melt : melt / 2, acid = 0;
        if (copper) {                                            // electrolysis: 16 raw copper + 4 acid = 16 copper, or + 4 water = 13; none of it comes back
            if ((run & MillRun.OnWater) != 0) {
                water += melt / 4;
                metal = melt * 13 / 16;
            } else if (kind.Has(MillOption.Acid)) {              // industrial mixer II: 2 sulfur + 10 water = 12 acid
                double runs = melt / 4 / 12;
                water += 10 * runs;
                sulfur -= 2 * runs;
            } else acid = melt / 4;
        }
        int kw = copper ? MillData.Electrolysers * 400 : MillData.Lines * 200 + MillData.Separators * 400;
        if (kind.Has(MillOption.Acid)) kw += MillData.Mixers * 200;
        if (kind.Has(MillOption.Cleaning)) kw += MillData.Scrubbers * 200;
        if (kind.Has(MillOption.Electrodes)) kw += 800;
        if (kind.Has(MillOption.Arc)) kw += MillData.Lines * 6000 * (scrap ? 6 : 10) / 10;
        if (kind.Has(MillOption.Crushing) && !scrap) kw += MillData.Crushers * 1000;
        if (kind.Has(MillOption.Heat)) kw -= (int)Math.Round(steam * 60 / Seconds / 48 * 5000, MidpointRounding.AwayFromZero);       // low-pressure turbine II: 48 steam = 5 MW for 60 s
        Ore = scrap ? 0 : (int)melt;
        Scrap = scrap ? (int)melt : 0;
        Limestone = (int)Math.Ceiling(limestone);
        Sand = (int)sand;
        Coal = (int)coal;
        Acid = (int)acid;
        Water = round(water);
        Metal = (int)metal;
        Slag = (int)Math.Ceiling(slag);
        SulfurIn = Math.Max(0, round(-sulfur));
        Sulfur = Math.Max(0, round(sulfur));
        GraphiteIn = Math.Max(0, round(-graphite));
        GraphiteOut = Math.Max(0, round(graphite));
        Pollution = round(pollution);
        Kilowatts = Math.Max(0, kw);
    }

    private static int round(double x) => (int)Math.Round(x, MidpointRounding.AwayFromZero);
}
