using System;
using System.Collections.Generic;
using System.Linq;
using Mafi;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Prototypes;

namespace SteelMill;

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
    All = 127,
}

/// <summary>A mill with a certain set of options is a building of its own for the game: a switch is an upgrade from one to another.</summary>
internal readonly struct MillKind {
    /// <summary>Of the first versions: 116 x 40 tiles, only cleaning can be added.</summary>
    internal readonly bool IsOld;
    internal readonly MillOption Options;

    internal MillKind(bool isOld, MillOption options) {
        IsOld = isOld;
        Options = options;
    }

    internal bool Has(MillOption option) => (Options & option) != 0;
    /// <summary>Metres from the middle of the first mill to the middle of this one: the yard is behind it.</summary>
    internal float Shift => IsOld ? 0f : MillData.Yard;
}

internal static class MillKinds {
    private static readonly Dictionary<Proto, MillKind> s_kinds = new Dictionary<Proto, MillKind>();
    private static readonly Dictionary<(bool, MillOption), MachineProto> s_protos = new Dictionary<(bool, MillOption), MachineProto>();

    /// <summary>In the order of the window.</summary>
    internal static readonly MillOption[] Options = {
        MillOption.Cleaning, MillOption.Electrodes, MillOption.Arc, MillOption.Heat, MillOption.Cooling, MillOption.Crushing, MillOption.Automation,
    };

    internal static void Clear() {                               // the game makes all buildings anew for every game it loads
        s_kinds.Clear();
        s_protos.Clear();
    }

    internal static void Add(MachineProto proto, MillKind kind) {
        s_kinds.Add(proto, kind);
        s_protos.Add((kind.IsOld, kind.Options), proto);
    }

    internal static bool TryGet(IProto proto, out MillKind kind) {
        if (proto is Proto key) return s_kinds.TryGetValue(key, out kind);
        kind = default;
        return false;
    }

    internal static bool IsPossible(MillOption options) => (options & (MillOption.Electrodes | MillOption.Cleaning)) != MillOption.Electrodes;

    /// <summary>The same mill with other options, null when there is none.</summary>
    internal static MachineProto With(MillKind kind, MillOption options) => s_protos.TryGetValue((kind.IsOld, options), out MachineProto proto) ? proto : null;

    /// <summary>One switch turned: electrodes go when the cleaning goes.</summary>
    internal static MillOption Turn(MillOption options, MillOption option) {
        options ^= option;
        return IsPossible(options) ? options : options & ~MillOption.Electrodes;
    }

    /// <summary>Lists of all recipes in the game show only the mill without options: a hundred more would be in the way.</summary>
    internal static bool IsHidden(IProto proto) => TryGet(proto, out MillKind kind) && (kind.IsOld || kind.Options != MillOption.None);
}

/// <summary>
/// What a mill takes and makes in <see cref="Seconds"/>: the plain sum of vanilla machines, rounded in the end. In 60 s one of the
/// <see cref="MillData.Lines"/> lines makes 48 molten iron and turns it into 24 steel in an oxygen furnace II (36 exhaust) and a cooled caster II (12 water).
/// </summary>
internal readonly struct MillFlow {
    internal const int Seconds = 30;
    private const double Lines = MillData.Lines * Seconds / 60.0;

    /// <summary>Plain with <see cref="MillOption.Crushing"/>, else crushed.</summary>
    internal readonly int Ore;
    internal readonly int Scrap, Limestone, Coal, GraphiteIn, Water, Steel, Slag, Sulfur, GraphiteOut, Pollution, Kilowatts;

    internal MillFlow(MillOption options, bool scrap) {
        bool has(MillOption option) => (options & option) != 0;
        double iron = 48 * Lines, limestone = 0, slag = 0, water = 12 * Lines, exhaust = 36 * Lines, steam = 0, graphite = 0, coal = 0;
        if (has(MillOption.Arc)) {                               // arc furnace II: 16 iron take 1 graphite and 2 water, 2 low steam come back
            graphite -= iron / 16;
            water += iron / 8;
            steam += iron / 8;
            exhaust += iron / 16 * (scrap ? 2 : 4);
        } else {                                                 // blast furnace II: 16 iron take 5 coal from ore, 3 from scrap
            coal = iron / 16 * (scrap ? 3 : 5);
            exhaust += iron / 16 * (scrap ? 9 : 12);
        }
        if (!scrap) {
            limestone += iron / 8;
            slag += iron / 16 * 6;
        }
        steam += exhaust / 10;                                   // the boiler or the scrubber: 16 out of 160, both do not add up
        double pollution = exhaust / 2;                          // a vanilla smoke stack makes 1 out of 2 exhaust
        double sulfur = 0;
        if (has(MillOption.Cleaning)) {                          // scrubber: 160 exhaust + 16 water + 3 limestone = 4 sulfur + 3 slag + 64 carbon dioxide
            double runs = exhaust / 160;
            water += 16 * runs;
            limestone += 3 * runs;
            slag += 3 * runs;
            sulfur = 4 * runs;
            pollution = 16 * runs;                               // a vanilla smoke stack makes 1 out of 4 carbon dioxide
            if (has(MillOption.Electrodes)) {                    // chemical plant II: 24 carbon dioxide = 1 graphite
                graphite += Math.Round(64 * runs / 24);
                pollution = 0;
            }
        }
        if (has(MillOption.Cooling)) water /= 4;                 // a large cooling tower gives back 12 of 16
        int kw = MillData.Lines * 200 + MillData.Separators * 400;
        if (has(MillOption.Cleaning)) kw += MillData.Scrubbers * 200;
        if (has(MillOption.Electrodes)) kw += 800;
        if (has(MillOption.Arc)) kw += MillData.Lines * 6000 * (scrap ? 6 : 10) / 10;
        if (has(MillOption.Crushing) && !scrap) kw += MillData.Crushers * 1000;
        if (has(MillOption.Heat)) kw -= (int)Math.Round(steam * 60 / Seconds / 48 * 5000, MidpointRounding.AwayFromZero);       // low-pressure turbine II: 48 steam = 5 MW for 60 s
        Ore = scrap ? 0 : (int)iron;
        Scrap = scrap ? (int)iron : 0;
        Limestone = (int)Math.Ceiling(limestone);
        Coal = (int)coal;
        Water = round(water);
        Steel = (int)(iron / 2);
        Slag = (int)Math.Ceiling(slag);
        Sulfur = round(sulfur);
        GraphiteIn = Math.Max(0, round(-graphite));
        GraphiteOut = Math.Max(0, round(graphite));
        Pollution = round(pollution);
        Kilowatts = Math.Max(0, kw);
    }

    private static int round(double x) => (int)Math.Round(x, MidpointRounding.AwayFromZero);
}
