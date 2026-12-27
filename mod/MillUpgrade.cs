using System;
using System.Linq;
using HarmonyLib;
using Mafi.Collections;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core.Entities;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.Recipes;

namespace IntegratedWorks;

/// <summary>
/// The game upgrades a mill by itself, but keeps only a recipe with the very same products. With exhaust cleaning sulfur is
/// added, so the mill would stand without a recipe: here it gets the one of its new kind. The same with every other option, and
/// when it is taken away. The station follows: ore comes crushed or not, and arc furnaces take graphite instead of coal.
/// </summary>
internal static class MillUpgrade {
    internal static void Apply(Harmony harmony) {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Machine), "OnUpgradeDone") ?? throw new MissingMethodException("Machine.OnUpgradeDone"),
            prefix: new HarmonyMethod(typeof(MillUpgrade), nameof(TakeRecipes)), postfix: new HarmonyMethod(typeof(MillUpgrade), nameof(TurnStation)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Machine), nameof(Machine.ApplyConfig)) ?? throw new MissingMethodException("Machine.ApplyConfig"),
            postfix: new HarmonyMethod(typeof(MillUpgrade), nameof(CheckRecipes)));
    }

    /// <summary>The new kind is already set, the stores are still there: the game then keeps what is in them.</summary>
    private static void TakeRecipes(Machine __instance, Lyst<RecipeProto> ___m_recipesAssigned) {
        if (!MillStations.IsMill(__instance) || ___m_recipesAssigned.Count == 0) return;      // the player may have taken the recipe away
        RecipeProto[] same = MillKinds.Same(__instance.Prototype, ___m_recipesAssigned);       // the player's order stays
        ___m_recipesAssigned.Clear();
        foreach (RecipeProto recipe in same) ___m_recipesAssigned.Add(recipe);
    }

    private static void TurnStation(Machine __instance, IEntityProto oldProto) {
        if (MillKinds.TryGet(oldProto, out MillKind from) && MillKinds.TryGet(__instance.Prototype, out MillKind to)) MillUi.Stations?.MillTurned(__instance, from, to);
    }

    /// <summary>Settings copied from a mill of another kind: the game leaves the recipes alone then, as for it they are different buildings.</summary>
    private static void CheckRecipes(Machine __instance, EntityConfigData data, Lyst<RecipeProto> ___m_recipesAssigned) {
        if (!MillStations.IsMill(__instance) || !(data.Prototype.ValueOrNull is MachineProto from) || from == __instance.Prototype
            || !MillKinds.TryGet(from, out MillKind kind) || !MillKinds.TryGet(__instance.Prototype, out MillKind own) || kind.IsCopper != own.IsCopper || !(data.GetRecipesIncludingLocked() is ImmutableArray<RecipeProto> recipes)) return;
        ___m_recipesAssigned.Clear();                            // AssignRecipes only adds, and then looks after the stores
        __instance.AssignRecipes(MillKinds.Same(__instance.Prototype, recipes.AsEnumerable()));
    }
}
