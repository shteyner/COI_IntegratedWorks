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

namespace IntegratedWorks;

public sealed class MillMod : IMod {
    private const string HarmonyId = "IntegratedWorks";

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
        Log.Info("IntegratedWorks: loaded");
    }

    public void RegisterPrototypes(ProtoRegistrator registrator) => registrator.RegisterData<MillData>();
    public void RegisterDependencies(DependencyResolverBuilder depBuilder, ProtosDb protosDb, bool gameWasLoaded) { }
    public void EarlyInit(DependencyResolver resolver) { }
    public void Initialize(DependencyResolver resolver, bool gameWasLoaded) {
        MillUi.Stations = resolver.Resolve<MillStations>();
        MillResearch.Watch(resolver.Resolve<UnlockedProtosDb>());
    }
    public void MigrateJsonConfig(VersionSlim savedVersion, Dict<string, object> savedValues) { }
    public void Dispose() { }

    /// <summary>Every model of a building is made here, the one under the cursor too.</summary>
    private static void DressMill(ILayoutEntityProto proto, GameObject __result, AssetsDb ___m_assetsDb) {
        if (!MillKinds.TryGet(proto, out MillKind kind) || __result == null) return;
        // the model has the parts of all options and what stands in their place; at once, as the game may copy the model right away
        MillMaterials.Dress(__result, ___m_assetsDb, kind.IsCopper);
        foreach (string own in new[] { "base", "stock", "opt_storage", "opt_acid", "yard_acid" }) {         // a copper mill has some parts of its own
            Transform steel = __result.transform.Find(own), copper = __result.transform.Find(own + "_cu");
            Transform other = kind.IsCopper ? steel : copper;
            if (other != null) UnityEngine.Object.DestroyImmediate(other.gameObject);
            if (kind.IsCopper && copper != null) copper.name = own;
        }
        foreach (string part in missing(kind)) {
            Transform there = __result.transform.Find(part);
            if (there != null) UnityEngine.Object.DestroyImmediate(there.gameObject);
        }
        if (kind.Has(MillOption.Storage))                        // the high towers can be clicked too: ore, slag
            foreach ((float x, float width) in new[] { (-90f, 42f), (30f, 42f) }) {
                BoxCollider box = __result.AddComponent<BoxCollider>();
                box.center = new Vector3(x, 40f, -29f);
                box.size = new Vector3(width, 16f, 10f);
            }
        MillLods.Add(__result);
        MillSmoke.Add(__result, ___m_assetsDb, kind);
    }

    /// <summary>Parts of the prefab a mill does not have; their names come from concept/mill.py.</summary>
    private static IEnumerable<string> missing(MillKind kind) {
        if (kind.Has(MillOption.Cleaning)) yield return "bypass";
        else yield return "filter";
        if (!kind.Has(MillOption.Cleaning | MillOption.Acid)) yield return "yard_sulfur";
        yield return kind.Has(MillOption.Storage) ? "stock" : "opt_storage";
        yield return kind.Has(MillOption.Acid) ? "yard_acid" : "opt_acid";         // a steel mill has neither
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

    /// <summary>The parts both mills have get roofs of old copper and other ore in a copper mill.</summary>
    internal static void Dress(GameObject model, AssetsDb assets, bool isCopper) {
        if (s_assets != assets) {                                // the first time, or another game was loaded
            s_assets = assets;
            s_made.Clear();
            s_body = assets.TryGetSharedPrefab(SourcePrefab, out GameObject prefab)
                ? prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                    .FirstOrDefault(m => m != null && m.HasProperty(BodyMap) && m.HasProperty("_EmissionStrength"))
                : null;
            if (s_body == null) Log.Error("IntegratedWorks: the material of the Mega excavator was not found");
        }
        if (s_body == null) return;
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        var other = new Dictionary<string, Material>();
        if (isCopper)
            foreach (Material one in renderers.SelectMany(r => r.sharedMaterials))
                if (one != null && one.name == Prefix + "patina") other[Prefix + "roof"] = one;
                else if (one != null && one.name == Prefix + "cuore") other[Prefix + "ore"] = one;
        foreach (Renderer r in renderers) {
            Material[] all = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < all.Length; i++) {
                if (all[i] == null || !all[i].name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                all[i] = made(other.TryGetValue(all[i].name, out Material instead) ? instead : all[i]);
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
            Log.Warning($"IntegratedWorks: texture {fromSlot} of {from.name} has no place: {slot}");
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
    /// <summary>Mouths of the chimney and of the cooling tower, metres from the middle of the mill: CHIMNEY and COOL in concept/mill.py, less half the depth of the yard.</summary>
    private static readonly Vector3 s_chimney = new Vector3(93.5f, 94f, 21.4f), s_tower = new Vector3(75f, 32f, 40.2f);

    internal static void Add(GameObject model, AssetsDb assets, MillKind kind) {
        // our chimney is about twice as wide as the vanilla one, the cooling tower is as wide
        Add(model, assets, StackPrefab, kind.Has(MillOption.Cleaning) ? MillData.CleanSmoke : MillData.Smoke, s_chimney, 2f);
        if (kind.Has(MillOption.Cooling)) Add(model, assets, TowerPrefab, MillData.Steam, s_tower, 1f);
    }

    private static void Add(GameObject model, AssetsDb assets, string from, string name, Vector3 at, float size) {
        if (model.transform.Find(name) != null) return;
        ParticleSystem source = assets.TryGetSharedPrefab(from, out GameObject prefab)
            ? prefab.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == name) : null;
        if (source == null) {
            Log.Error("IntegratedWorks: no " + name + " in " + from);
            return;
        }
        GameObject smoke = UnityEngine.Object.Instantiate(source.gameObject, model.transform, false);
        smoke.name = name;
        smoke.transform.localPosition = at;
        smoke.transform.localRotation = source.transform.rotation;
        smoke.transform.localScale = source.transform.lossyScale * size;
    }
}
