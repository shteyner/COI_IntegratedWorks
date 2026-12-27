using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mafi;
using Mafi.Collections;
using Mafi.Core.Entities.Static.Layout;
using Mafi.Core.Game;
using Mafi.Core.Mods;
using Mafi.Core.Prototypes;
using Mafi.Unity;
using Mafi.Unity.Entities.Static;
using UnityEngine;

namespace SteelMill;

public sealed class MillMod : IMod {
    private const string HarmonyId = "SteelMill";

    public bool IsUiOnly => false;
    public ModManifest Manifest { get; }
    public Option<IConfig> ModConfig => default;
    public ModJsonConfig JsonConfig { get; }

    public MillMod(ModManifest manifest) {
        Manifest = manifest;
        JsonConfig = new ModJsonConfig(this);
        var harmony = new Harmony(HarmonyId);
        harmony.UnpatchAll(HarmonyId);                           // the game makes the mod anew for every game it loads
        harmony.Patch(AccessTools.Method(typeof(LayoutEntityModelFactory), nameof(LayoutEntityModelFactory.Create))
            ?? throw new MissingMethodException("LayoutEntityModelFactory.Create"), postfix: new HarmonyMethod(typeof(MillMod), nameof(DressMill)));
        MillStores.Apply(harmony);
        MillUpgrade.Apply(harmony);
        MillUi.Apply(harmony);
        Log.Info("SteelMill: loaded");
    }

    public void RegisterPrototypes(ProtoRegistrator registrator) => registrator.RegisterData<MillData>();
    public void RegisterDependencies(DependencyResolverBuilder depBuilder, ProtosDb protosDb, bool gameWasLoaded) { }
    public void EarlyInit(DependencyResolver resolver) { }
    public void Initialize(DependencyResolver resolver, bool gameWasLoaded) => MillUi.Stations = resolver.Resolve<MillStations>();
    public void MigrateJsonConfig(VersionSlim savedVersion, Dict<string, object> savedValues) { }
    public void Dispose() { }

    /// <summary>Every model of a building is made here, the one under the cursor too.</summary>
    private static void DressMill(ILayoutEntityProto proto, GameObject __result, AssetsDb ___m_assetsDb) {
        if (!MillKinds.TryGet(proto, out MillKind kind) || __result == null) return;
        // the model has the parts of all options and what stands in their place; at once, as the game may copy the model right away
        foreach (string part in missing(kind)) {
            Transform there = __result.transform.Find(part);
            if (there != null) UnityEngine.Object.DestroyImmediate(there.gameObject);
        }
        if (kind.IsOld) {                                        // the model is made for the mill with a yard
            foreach (Transform part in __result.transform) part.localPosition = Vector3.zero;
            BoxCollider[] boxes = __result.GetComponents<BoxCollider>();
            for (int i = 0; i < boxes.Length; i++)
                if (i < 2) boxes[i].center += Vector3.forward * MillData.Yard;
                else UnityEngine.Object.DestroyImmediate(boxes[i]);                                  // the yard
        }
        MillLods.Add(__result);
        MillMaterials.Dress(__result, ___m_assetsDb);
        MillSmoke.Add(__result, ___m_assetsDb, kind);
    }

    /// <summary>Parts of the prefab a mill does not have; their names come from concept/mill.py.</summary>
    private static IEnumerable<string> missing(MillKind kind) {
        if (kind.Has(MillOption.Cleaning)) yield return "bypass";
        else foreach (string part in new[] { "filter", "yard_sulfur" }) yield return part;
        if (kind.IsOld) {
            foreach (string part in new[] { "yard", "yard_sulfur", "arc", "opt_power", "opt_crush", "opt_heat", "opt_electrode", "opt_cool", "opt_server" }) yield return part;
            yield break;
        }
        if (kind.Has(MillOption.Arc)) yield return "blast";
        else foreach (string part in new[] { "arc", "opt_power" }) yield return part;
        if (!kind.Has(MillOption.Electrodes)) yield return "opt_electrode";
        if (!kind.Has(MillOption.Heat)) yield return "opt_heat";
        if (!kind.Has(MillOption.Cooling)) yield return "opt_cool";
        if (!kind.Has(MillOption.Crushing)) yield return "opt_crush";
        if (!kind.Has(MillOption.Automation)) foreach (string part in new[] { "opt_server", "control" }) yield return part;
    }
}

/// <summary>
/// The bundle cannot carry the shaders of the game: its materials "SM_name" only hold textures, which go onto copies of the
/// body material of the Mega excavator. The same way as in the bucket wheel excavator mod.
/// </summary>
internal static class MillMaterials {
    private const string SourcePrefab = "Assets/Base/Vehicles/ExcavatorT3.prefab", Prefix = "SM_", BodyMap = "_MetalEmissSmoothMap";

    private static readonly Dictionary<string, Material> s_made = new Dictionary<string, Material>();
    private static AssetsDb s_assets;
    private static Material s_body;

    internal static void Dress(GameObject model, AssetsDb assets) {
        if (s_assets != assets) {                                // the first time, or another game was loaded
            s_assets = assets;
            s_made.Clear();
            s_body = assets.TryGetSharedPrefab(SourcePrefab, out GameObject prefab)
                ? prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                    .FirstOrDefault(m => m != null && m.HasProperty(BodyMap) && m.HasProperty("_EmissionStrength"))
                : null;
            if (s_body == null) Log.Error("SteelMill: the material of the Mega excavator was not found");
        }
        if (s_body == null) return;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) {
            Material[] all = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < all.Length; i++) {
                if (all[i] == null || !all[i].name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                all[i] = made(all[i]);
                changed = true;
            }
            if (changed) r.sharedMaterials = all;
        }
    }

    private static Material made(Material placeholder) {
        if (s_made.TryGetValue(placeholder.name, out Material m) && m != null) return m;
        m = new Material(s_body) { name = "Mill" + placeholder.name };       // must not look like a placeholder
        setTexture(m, "_MainTex", placeholder, "_MainTex");
        setTexture(m, "_BumpMap", placeholder, "_BumpMap");
        setTexture(m, BodyMap, placeholder, "_MetallicGlossMap");
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        s_made[placeholder.name] = m;
        return m;
    }

    private static void setTexture(Material to, string slot, Material from, string fromSlot) {
        Texture texture = from.HasProperty(fromSlot) ? from.GetTexture(fromSlot) : null;
        if (texture == null || !to.HasProperty(slot)) {
            Log.Warning($"SteelMill: texture {fromSlot} of {from.name} has no place: {slot}");
            return;
        }
        to.SetTexture(slot, texture);
        to.SetTextureScale(slot, Vector2.one);
        to.SetTextureOffset(slot, Vector2.zero);
    }
}

/// <summary>
/// The smoke over the chimney is the one of the vanilla large smoke stack, the steam that of the vanilla cooling tower. The game itself starts and stops it with the machine,
/// as <see cref="MillData"/> names it in the particle parameters.
/// </summary>
internal static class MillSmoke {
    private const string StackPrefab = "Assets/Base/Machines/Waste/SmokeStackLarge.prefab", TowerPrefab = "Assets/Base/Machines/PowerPlant/CoolingTowerT2.prefab";
    /// <summary>Mouths of the chimney and of the cooling tower, metres from the middle of the first mill: CHIMNEY and COOL in concept/mill.py.</summary>
    private static readonly Vector3 s_chimney = new Vector3(93.5f, 94f, 33.4f), s_tower = new Vector3(75f, 32f, 52.2f);

    internal static void Add(GameObject model, AssetsDb assets, MillKind kind) {
        Vector3 shift = Vector3.back * kind.Shift;
        // our chimney is about twice as wide as the vanilla one, the cooling tower is as wide
        Add(model, assets, StackPrefab, kind.Has(MillOption.Cleaning) ? MillData.CleanSmoke : MillData.Smoke, s_chimney + shift, 2f);
        if (kind.Has(MillOption.Cooling)) Add(model, assets, TowerPrefab, MillData.Steam, s_tower + shift, 1f);
    }

    private static void Add(GameObject model, AssetsDb assets, string from, string name, Vector3 at, float size) {
        if (model.transform.Find(name) != null) return;
        ParticleSystem source = assets.TryGetSharedPrefab(from, out GameObject prefab)
            ? prefab.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == name) : null;
        if (source == null) {
            Log.Error("SteelMill: no " + name + " in " + from);
            return;
        }
        GameObject smoke = UnityEngine.Object.Instantiate(source.gameObject, model.transform, false);
        smoke.name = name;
        smoke.transform.localPosition = at;
        smoke.transform.localRotation = source.transform.rotation;
        smoke.transform.localScale = source.transform.lossyScale * size;
    }
}
