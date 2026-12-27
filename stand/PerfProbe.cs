using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Text.RegularExpressions; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace IntegratedWorks.Editor {
    /// The mill against the vanilla buildings it stands for, in one empty scene of the editor: draws, triangles, memory and time of a frame. Run by stand/perf.py.
    public static class PerfProbe {
        const string Dir = @"C:\Program Files (x86)\Steam\steamapps\common\Captain of Industry\AssetBundles";
        static readonly string[] Bundles = { "blastfurnacet2_", "oxygenfurnacet2_", "casterwithcoolingt2_", "airseparator_", "smokestacklarge_", "looset3_", "unitt3_", "gast3_", "arcfurnacet2_", "crushert2_", "filtrationstation_", "coolingtowert2_", "reformert2_", "datacenter_", "turbinelp2_", "turbinelowpresst2_", "generatort2_", "powergeneratort2_", "rack_", "excavatort3_", "metal" };
        static readonly (string name, int count, float y)[] Plain = { ("blastfurnacet2", 8, 60), ("oxygenfurnacet2", 8, 35), ("casterwithcoolingt2", 8, 10), ("airseparator", 4, 90), ("smokestacklarge", 0, 90), ("looset3", 5, -20), ("unitt3", 1, -20), ("gast3", 1, -20) };
        static readonly (string name, int count, float y)[] Full = { ("arcfurnacet2", 8, 60), ("oxygenfurnacet2", 8, 35), ("casterwithcoolingt2", 8, 10), ("airseparator", 4, 90), ("smokestacklarge", 0, 90), ("looset3", 4, -20), ("unitt3", 2, -20), ("gast3", 1, -20),
            ("crushert2", 2, 120), ("filtrationstation", 2, 120), ("coolingtowert2", 1, 120), ("reformert2", 2, 120), ("turbinelp2", 2, 120), ("generatort2", 1, 120), ("datacenter", 1, 145) };
        static readonly Dictionary<string, GameObject> s_prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<Material, Material> s_mats = new Dictionary<Material, Material>();
        static int s_stacks = int.Parse(Environment.GetEnvironmentVariable("STACKS") ?? "1");

        static Material plain(Material m) {
            if (m == null) return null;
            if (s_mats.TryGetValue(m, out var s)) return s;
            s = new Material(Shader.Find("Standard")) { name = m.name, enableInstancing = true };
            foreach (string p in m.GetTexturePropertyNames()) { var t = m.GetTexture(p); if (t == null || t.dimension != TextureDimension.Tex2D) continue;
                if (p == "_MainTex" || p.Contains("lbedo") || p == "_BaseMap") s.mainTexture = t;
                if (p.Contains("Bump") || p.Contains("ormal")) { s.SetTexture("_BumpMap", t); s.EnableKeyword("_NORMALMAP"); }
                if (p.Contains("Metal")) { s.SetTexture("_MetallicGlossMap", t); s.EnableKeyword("_METALLICGLOSSMAP"); } }
            return s_mats[m] = s;
        }
        static string s_batches;
        class Set { public GameObject Root; public int Draws, Objects; public long Tris; public List<Mesh> Meshes = new List<Mesh>(); public List<Texture> Textures = new List<Texture>(); }

        static void count(Set set, IEnumerable<Renderer> all, IEnumerable<Material> original) {
            set.Meshes.AddRange(all.Select(r => r.GetComponent<MeshFilter>()?.sharedMesh).Where(m => m != null));
            foreach (var m in original.Where(m => m != null)) foreach (string p in m.GetTexturePropertyNames()) if (m.GetTexture(p) is Texture t && t != null) set.Textures.Add(t);
        }
        static long tris(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; }

        /// As the game does it: one mesh for every material of a building, the same for all of its copies; far away the model for that distance.
        static Set vanilla((string name, int count, float y)[] what, float ppm) {
            var set = new Set { Root = new GameObject("vanilla") }; var x = new Dictionary<float, float>();
            foreach (var (name, count0, y) in what) {
                int n = name == "smokestacklarge" ? s_stacks : count0; if (n == 0) continue;
                if (!s_prefabs.TryGetValue(name, out var prefab)) { UnityEngine.Debug.Log("PERF no prefab " + name); continue; }
                List<Renderer> all = prefab.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer && r.GetComponent<MeshFilter>()?.sharedMesh != null).ToList();
                var group = prefab.GetComponent<LODGroup>();
                if (group != null) { var lods = group.GetLODs(); int k = 0; float[] def = { 32, 16, 8, 4, 2, 1, 0.5f };
                    float ppmOf(int i) { foreach (var r in lods[i].renderers) if (r != null) { var m = Regex.Match(r.gameObject.name, "_([0-9]+(.[0-9]+)?)ppm"); if (m.Success) return float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture); } return def[Math.Min(i, 6)]; }
                    while (k < lods.Length - 1 && ppm < ppmOf(k)) k++; all = lods[k].renderers.Where(r => r is MeshRenderer && r.GetComponent<MeshFilter>()?.sharedMesh != null).ToList(); }
                else all = all.Where(r => !Regex.IsMatch(r.name + r.transform.parent?.name, "LOD[1-9]")).ToList();
                var mats = all.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList(); count(set, all, mats);
                var anim = prefab.GetComponentInChildren<Animator>(true) != null; set.Draws += mats.Count * (anim ? 2 : 1); long own = all.Sum(r => tris(r.GetComponent<MeshFilter>().sharedMesh)); set.Tris += own * n; set.Objects += n;
                UnityEngine.Debug.Log($"PERF   {n} x {name}: at {ppm:0.0} px/m {own} triangles, {mats.Count} materials, animated {anim}, readable {all.All(r => r.GetComponent<MeshFilter>().sharedMesh.isReadable)}");
                var meshes = new Dictionary<Material, Mesh>();
                bool can = all.All(r => r.GetComponent<MeshFilter>().sharedMesh.isReadable);
                if (can) foreach (var m in mats) { var ci = new List<CombineInstance>(); foreach (var r in all) for (int i = 0; i < r.sharedMaterials.Length; i++) if (r.sharedMaterials[i] == m && i < r.GetComponent<MeshFilter>().sharedMesh.subMeshCount) ci.Add(new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, subMeshIndex = i, transform = prefab.transform.worldToLocalMatrix * r.transform.localToWorldMatrix }); var mesh = new Mesh { indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(ci.ToArray(), true, true); meshes[m] = mesh; }
                for (int i = 0; i < n; i++) { if (!x.ContainsKey(y)) x[y] = -90; var at = new Vector3(x[y] + (n == 8 ? 0 : 5), 0, y - 45f); x[y] += n == 8 ? 24 : 26;
                    if (can) foreach (var m in mats) { var go = new GameObject(name); go.transform.SetParent(set.Root.transform); go.transform.position = at; go.AddComponent<MeshFilter>().sharedMesh = meshes[m]; go.AddComponent<MeshRenderer>().sharedMaterial = plain(m); }
                    else foreach (var r in all) { var go = new GameObject(name); go.transform.SetParent(set.Root.transform); go.transform.SetPositionAndRotation(at + r.transform.position - prefab.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale; go.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; go.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials.Select(plain).ToArray(); } }
            }
            return set;
        }
        static Material s_body; static readonly Dictionary<Material, Material> s_real = new Dictionary<Material, Material>();
        /// The material the mod makes in the game: a copy of the body of the Mega excavator with our textures.
        static Material real(Material m, bool instancing) { if (!s_real.TryGetValue(m, out var s)) { s = new Material(s_body); s.SetTexture("_MainTex", m.GetTexture("_MainTex")); s.SetTexture("_BumpMap", m.GetTexture("_BumpMap")); s.SetTexture("_MetalEmissSmoothMap", m.GetTexture("_MetallicGlossMap")); if (s.HasProperty("_Color")) s.color = Color.white; s_real[m] = s; } s.enableInstancing = instancing; return s; }
        static Set mill(bool full, float ppm, int look) {
            var set = new Set { Root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/IntegratedWorks/IntegratedWorks.prefab")) };
            foreach (string part in full ? new[] { "bypass", "blast" } : new[] { "filter", "yard_sulfur", "arc", "opt_power", "opt_crush", "opt_heat", "opt_electrode", "opt_cool", "opt_server", "control" }) UnityEngine.Object.DestroyImmediate(set.Root.transform.Find(part).gameObject);
            MillLods.Add(set.Root); var group = set.Root.GetComponent<LODGroup>(); var lods = group.GetLODs(); int k = ppm >= 4f ? 0 : ppm >= 1.7f ? 1 : 2;
            var all = lods[k].renderers.Where(r => r.gameObject.activeInHierarchy).ToList(); count(set, all, all.SelectMany(r => r.sharedMaterials).Distinct());
            set.Draws = all.Sum(r => r.sharedMaterials.Length); set.Objects = all.Count; set.Tris = all.Sum(r => tris(r.GetComponent<MeshFilter>().sharedMesh));
            foreach (var r in lods.SelectMany(l => l.renderers).Distinct()) r.enabled = lods[k].renderers.Contains(r); UnityEngine.Object.DestroyImmediate(group);
            foreach (var r in all) r.sharedMaterials = r.sharedMaterials.Select(m => look == 2 ? plain(m) : real(m, look == 1)).ToArray();
            return set;
        }
        public static void Run() {
            UnityEngine.Debug.Log("PERF device " + SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsDeviceType);
            AssetBundle.UnloadAllAssetBundles(true);
            foreach (string f in Directory.GetFiles(Dir).Where(p => Bundles.Any(n => Path.GetFileName(p).StartsWith(n)))) { var b = AssetBundle.LoadFromFile(f); if (b == null) continue; foreach (string a in b.GetAllAssetNames().Where(a => a.EndsWith(".prefab"))) { var p = b.LoadAsset<GameObject>(a); if (p != null) s_prefabs[Path.GetFileNameWithoutExtension(a)] = p; } }
            UnityEngine.Debug.Log("PERF prefabs " + string.Join(" ", s_prefabs.Keys));
            if (s_prefabs.TryGetValue("excavatort3", out var ex)) s_body = ex.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && m.HasProperty("_MetalEmissSmoothMap") && m.HasProperty("_EmissionStrength")); if (ex != null) foreach (var m in ex.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_MetalEmissSmoothMap")).Distinct()) UnityEngine.Debug.Log($"PERF body {m.name} shader {m.shader.name} supported {m.shader.isSupported} instancing {m.shader.keywordSpace.keywordNames.Contains("INSTANCING_ON")} on {m.enableInstancing} passes {m.passCount}");
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowCascades = 4; QualitySettings.shadowDistance = 600; QualitySettings.shadowResolution = ShadowResolution.VeryHigh; QualitySettings.vSyncCount = 0; QualitySettings.lodBias = 1;
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.farClipPlane = 4000; cam.fieldOfView = 60; cam.renderingPath = RenderingPath.Forward; var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 }; cam.targetTexture = rt; var tiny = new Texture2D(1, 1);
            (double cpu, double all) time() { var cpu = new List<double>(); var whole = new List<double>(); for (int i = 0; i < 90; i++) { var w = Stopwatch.StartNew(); cam.Render(); double c = w.Elapsed.TotalMilliseconds; RenderTexture.active = rt; tiny.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); double a = w.Elapsed.TotalMilliseconds; if (i >= 15) { cpu.Add(c); whole.Add(a); } } cpu.Sort(); whole.Sort(); s_batches = UnityStats.batches + " batches, " + UnityStats.setPassCalls + " passes"; return (cpu[cpu.Count / 2], whole[whole.Count / 2]); }
            string outDir = Environment.GetEnvironmentVariable("PERF_OUT");
            foreach (float dist in new[] { 170f, 300f, 700f }) {
                float ppm = 1080f / (2f * dist * Mathf.Tan(30f * Mathf.Deg2Rad)); cam.transform.position = new Vector3(-40f, dist * 0.7f, 10f + dist * 0.72f); cam.transform.LookAt(new Vector3(0, 8, 10));
                var empty = time();
                foreach (bool full in new[] { false, true }) for (int side = 0; side < 4; side++) { if (side == 1) continue;
                    var set = side < 3 ? mill(full, ppm, side) : vanilla(full ? Full : Plain, ppm); var t = time();
                    if (outDir != null) { RenderTexture.active = rt; var shot = new Texture2D(1920, 1080, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); File.WriteAllBytes($"{outDir}/perf_{dist}_{(full ? "full" : "plain")}_{new[] { "game", "inst", "mill", "vanilla" }[side]}.png", shot.EncodeToPNG()); }
                    long mem(IEnumerable<UnityEngine.Object> os) => os.Distinct().Sum(o => o is Mesh me ? Enumerable.Range(0, me.vertexBufferCount).Sum(q => (long)me.GetVertexBufferStride(q) * me.vertexCount) + Enumerable.Range(0, me.subMeshCount).Sum(q => (long)me.GetIndexCount(q)) * (me.indexFormat == IndexFormat.UInt32 ? 4 : 2)
                        : o is Texture2D tx ? (long)(tx.width * (long)tx.height * (tx.format == TextureFormat.DXT1 || tx.format == TextureFormat.BC4 ? 0.5 : tx.format == TextureFormat.DXT5 || tx.format == TextureFormat.BC7 || tx.format == TextureFormat.BC5 ? 1 : 4) * 4 / 3) : 0);         // on the card; the editor itself keeps more
                    UnityEngine.Debug.Log($"PERF {dist} m ({ppm:0.0} px/m) {(full ? "all options" : "no options")} {new[] { "MILL body material", "MILL body instanced", "MILL    standard", "VANILLA standard" }[side]}: draws {set.Draws}, triangles {set.Tris}, CPU {t.cpu - empty.cpu:0.00} ms, whole frame {t.all - empty.all:0.00} ms, textures {mem(set.Textures) >> 20} MB, meshes {mem(set.Meshes) >> 20} MB, objects {set.Objects}, {s_batches}, texture sizes {string.Join(" ", set.Textures.Distinct().GroupBy(q => q.width + "/" + q.mipmapCount + "/" + (q as Texture2D)?.format).Select(g => g.Count() + "x" + g.Key))}");
                    UnityEngine.Object.DestroyImmediate(set.Root);
                } }
            AssetBundle.UnloadAllAssetBundles(true);
        }
    }
}
