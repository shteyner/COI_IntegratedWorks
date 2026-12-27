using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mafi;
using Mafi.Base;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Mods;
using Mafi.Core.Prototypes;
using Mafi.Core.Research;
using Mafi.Core.UnlockingTree;
using Mafi.Localization;

namespace IntegratedWorks;

/// <summary>
/// The mills have a research of their own right behind the blast furnaces II and as long as that one. What can be added to a mill
/// comes with the vanilla research of the same machines: each of them brings a technology of ours, and a kind of mill is unlocked
/// when all technologies it needs are there. Everything follows from the technologies, the kinds are set anew whenever something is unlocked.
/// </summary>
internal static class MillResearch {
    internal static readonly ResearchNodeProto.ID Node = new ResearchNodeProto.ID("IntegratedWorks_Research");
    private const string Technology = "IntegratedWorks_Technology_";

    /// <summary>Ore crushing is not here: large crushers come with the blast furnaces II already.</summary>
    private static readonly (MillOption option, ResearchNodeProto.ID node)[] s_nodes = {
        (MillOption.Cleaning, Ids.Research.ExhaustFiltration),
        (MillOption.Electrodes, Ids.Research.CarbonDioxideRecycling),
        (MillOption.Arc, Ids.Research.ArcFurnace2),
        (MillOption.Heat, Ids.Research.PowerGeneration4),
        (MillOption.Cooling, Ids.Research.PowerGeneration4),
        (MillOption.Acid, Ids.Research.IndustrialMixerT2),
        (MillOption.Storage, Ids.Research.Storage4),
        (MillOption.Automation, Ids.Research.Datacenter),
    };

    private static readonly Dictionary<MillOption, (TechnologyProto technology, ResearchNodeProto node)> s_needs = new Dictionary<MillOption, (TechnologyProto, ResearchNodeProto)>();
    private static readonly Action<Proto, bool> s_setUnlocked = (Action<Proto, bool>)Delegate.CreateDelegate(typeof(Action<Proto, bool>),
        AccessTools.PropertySetter(typeof(Proto), nameof(Proto.IsUnlocked)) ?? throw new MissingMethodException("Proto.IsUnlocked"));

    internal static void Register(ProtoRegistrator registrator) {
        ProtosDb db = registrator.PrototypesDb;
        s_needs.Clear();
        ResearchNodeProto parent = db.GetOrThrow<ResearchNodeProto>(Ids.Research.AdvancedSmelting);
        var state = registrator.ResearchNodeProtoBuilder.Start(MillStrings.ResearchName.AsFormatted, Node, parent.ResearchDuration.Months.ToIntRounded());
        (AccessTools.Field(state.GetType(), "Name") ?? throw new MissingFieldException("ProtoBuilderState.Name")).SetValue(state, MillStrings.ResearchName);     // see MillData.start
        TechnologyProto mills = technology(db, MillOption.None, MillStrings.ResearchName, "");
        ResearchNodeProto own = state.Description(MillStrings.ResearchDesc)
            .AddParents(parent)
            .AddMachineToUnlock(new MachineProto.ID(MillData.Works), unlockAllRecipes: true, hideAllRecipeInUi: true)
            .AddMachineToUnlock(new MachineProto.ID(MillData.CopperWorks), unlockAllRecipes: true, hideAllRecipeInUi: true)
            .AddUnit(new ProtoUnlock(mills, hideInUi: true))     // tells that the research was done, not that the save is older than it
            .BuildAndAdd();
        s_needs.Add(MillOption.None, (mills, own));
        place(db, own, parent);

        foreach ((MillOption option, ResearchNodeProto.ID id) in s_nodes) {
            ResearchNodeProto node = db.GetOrThrow<ResearchNodeProto>(id);
            (LocStr name, LocStr _) = MillStrings.Of(option, option == MillOption.Acid);
            LocStr title = LocalizationManager.CreateAlreadyLocalizedFormatted("IntegratedWorks." + option + "__technology", MillStrings.ForMills.Format(name.AsFormatted));
            TechnologyProto brought = technology(db, option, title, MillData.IconOf(option));
            (AccessTools.PropertySetter(typeof(ResearchNodeProto), nameof(ResearchNodeProto.Units)) ?? throw new MissingMethodException("ResearchNodeProto.Units"))
                .Invoke(node, new object[] { node.Units.Add(new ProtoWithIconUnlock(brought)) });
            s_needs.Add(option, (brought, node));
        }
    }

    private static TechnologyProto technology(ProtosDb db, MillOption option, LocStr name, string icon) =>
        db.Add(new TechnologyProto(new Proto.ID(Technology + (option == MillOption.None ? "Mills" : option.ToString())), new Proto.Str(name), new TechnologyProto.Gfx(icon)));

    /// <summary>
    /// The column behind the blast furnaces II has a gap one row too narrow: two vanilla nodes step aside, so that no node touches or covers
    /// another one or a line. Where the tree looks different, in another version or with other mods, they stay and only ours is put there.
    /// </summary>
    private static void place(ProtosDb db, ResearchNodeProto own, ResearchNodeProto parent) {
        own.GridPosition = parent.GridPosition + new Vector2i(4, 2);
        ResearchNodeProto electrolysis = db.GetOrThrow<ResearchNodeProto>(Ids.Research.Electrolysis), storage = db.GetOrThrow<ResearchNodeProto>(Ids.Research.ThermalStorage);
        if (own.GridPosition != new Vector2i(84, 20) || electrolysis.GridPosition != new Vector2i(84, 23) || storage.GridPosition != new Vector2i(84, 27)) return;
        electrolysis.GridPosition = new Vector2i(84, 24);
        storage.GridPosition = new Vector2i(80, 27);
    }

    /// <summary>
    /// The first research that is missing for a mill with these options, null when there is none.
    /// </summary>
    internal static ResearchNodeProto Missing(MillOption options) {
        foreach (KeyValuePair<MillOption, (TechnologyProto technology, ResearchNodeProto node)> need in s_needs)
            if ((need.Key == MillOption.None || (options & need.Key) != 0) && need.Value.technology.IsLocked) return need.Value.node;
        return null;
    }

    internal static void Watch(UnlockedProtosDb unlocked) {
        unlocked.OnUnlockedSetChanged.AddNonSaveable(s_needs, update);
        update();
    }

    /// <summary>A new or an older game has unlocked all kinds at once, as no research names them: they are locked here again.</summary>
    private static void update() {
        foreach ((MachineProto mill, MillKind kind) in MillKinds.All) {
            bool can = Missing(kind.Options) == null;
            if (mill.IsUnlocked != can) s_setUnlocked(mill, can);
        }
    }
}
