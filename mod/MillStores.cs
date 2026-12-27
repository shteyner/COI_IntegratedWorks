using System;
using HarmonyLib;
using Mafi;
using Mafi.Collections;
using Mafi.Core;
using Mafi.Core.Entities.Static;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Products;
using Mafi.Core.Trains;

namespace IntegratedWorks;

/// <summary>
/// The stores inside a mill: every product has its room, and a train station joined to the mill counts them as its own
/// when it decides whether to call a train. Nothing of this goes into the save.
/// </summary>
internal static class MillStores {
    internal static void Apply(Harmony harmony) {
        // the game knows only a multiple of the recipe, one for all products; it asks again after every load
        foreach (Type buffer in new[] { typeof(Machine.MachineInputBuffer), typeof(Machine.MachineOutputBuffer) })
            harmony.Patch(AccessTools.DeclaredMethod(buffer, "UpdateCapacity") ?? throw new MissingMethodException(buffer.Name + ".UpdateCapacity"),
                prefix: new HarmonyMethod(typeof(MillStores), nameof(SetCapacity)));
        // the only place where the game sums up what a station has: for lines, for networks and for the window of the station
        harmony.Patch(AccessTools.DeclaredMethod(typeof(TrainStationGroup), "updateStorageTotals") ?? throw new MissingMethodException("TrainStationGroup.updateStorageTotals"),
            postfix: new HarmonyMethod(typeof(MillStores), nameof(CountStores)));
    }

    private static bool SetCapacity(ProductBuffer __instance, Machine ___m_entity) {
        if (!MillKinds.TryGet(___m_entity.Prototype, out MillKind kind)) return true;
        __instance.ForceNewCapacityTo(new Quantity(MillData.RoomFor(kind, __instance.Product)));
        return false;
    }

    /// <summary>
    /// The game counts storages joined to the modules by ports; a mill joined the same way is counted here. A module that
    /// unloads trains sees what the mill still can take, one that loads them what the mill has made.
    /// </summary>
    private static void CountStores(TrainStationGroup __instance, ref LystStruct<(ProductProto, StoredAndCapacity)> ___m_storageTotalsCache) {
        Lyst<(Machine, ProductProto)> counted = null;            // a mill counts once for a product, however many modules it has
        foreach (TrainStationGroup.StationAndDirection piece in __instance.StationEntities) {
            if (!(piece.Station is ITrainStationModule module) || !module.IsEnabled || !(module.StoredProduct.ValueOrNull is ProductProto product)) continue;
            if (!(millOf(module) is Machine mill) || !mill.IsEnabled) continue;
            if (counted == null) counted = new Lyst<(Machine, ProductProto)>();
            if (counted.Contains((mill, product))) continue;
            counted.Add((mill, product));
            var stores = module.IsForLoading
                ? new StoredAndCapacity(mill.GetOutputQuantityFor(product), mill.GetOutputCapacityFor(product))
                : new StoredAndCapacity(mill.GetInputQuantityFor(product), mill.GetInputCapacityFor(product));
            for (int i = 0; i < ___m_storageTotalsCache.Count; i++)
                if (___m_storageTotalsCache[i].Item1 == product)
                    ___m_storageTotalsCache[i] = (product, ___m_storageTotalsCache[i].Item2.Add(stores));
        }
    }

    private static Machine millOf(ITrainStationModule module) {
        if (!(module is Mafi.Core.Ports.IEntityWithPorts entity)) return null;
        foreach (var port in entity.Ports)
            if (port.IsConnected && MillStations.IsMill(port.ConnectedPort.Value.OwnerEntity)) return (Machine)port.ConnectedPort.Value.OwnerEntity;
        return null;
    }
}
