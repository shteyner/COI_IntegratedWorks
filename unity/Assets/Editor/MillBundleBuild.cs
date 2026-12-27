using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SteelMill.Editor {
    /// <summary>MillExport/mill.bin (concept/export_mill.py) -> prefab and bundle. Materials "SM_name" only carry textures.</summary>
    public static class MillBundleBuild {
        private const string Dir = "Assets/SteelMill", Bundle = "steel_mill";
        private static readonly Dictionary<string, Material> s_materials = new Dictionary<string, Material>();

        public static void Build() {
            AssetDatabase.Refresh();
            foreach (string sub in new[] { "Meshes", "Materials" }) {
                AssetDatabase.DeleteAsset(Dir + "/" + sub);
                AssetDatabase.CreateFolder(Dir, sub);
            }
            foreach (string path in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir + "/Textures" }).Select(AssetDatabase.GUIDToAssetPath)) {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                bool normal = path.EndsWith("_normal.png"), ms = path.EndsWith("_ms.png");
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !normal && !ms;
                imp.alphaSource = ms ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            // one prefab: the mill with a yard; for a mill of the first version the mod takes the yard away and moves the rest back
            GameObject all = Read();
            foreach (Transform part in all.transform) part.localPosition = new Vector3(0f, 0f, -Shift);
            AddBox(all, new Vector3(0f, 16f, 8f - Shift), new Vector3(232f, 32f, 64f));         // the plant only: under the roof the station is to be clicked
            AddBox(all, new Vector3(93.5f, 63f, 33.4f - Shift), new Vector3(9f, 64f, 9f));
            AddBox(all, new Vector3(0f, 6f, 40f), new Vector3(232f, 12f, 24f));                 // the yard, last
            // pictures: nothing added, everything added; the mod takes away the parts a mill does not have
            Preview(all, "none", "filter", "yard_sulfur", "arc", "opt_power", "opt_crush", "opt_heat", "opt_electrode", "opt_cool", "opt_server", "control");
            Preview(all, "all", "bypass", "blast");
            const string prefab = Dir + "/SteelMill.prefab";
            PrefabUtility.SaveAsPrefabAsset(all, prefab);
            Object.DestroyImmediate(all);
            AssetDatabase.DeleteAsset(Dir + "/SteelMillWorks.prefab");
            Mark(AssetImporter.GetAtPath(prefab));
            foreach (string name in new[] { "Mill", "MillClean", "Clean", "Electrodes", "Arc", "Heat", "Cooling", "Crushing", "Automation" }) {
                var icon = (TextureImporter)AssetImporter.GetAtPath(Dir + "/Icons/" + name + ".png");
                icon.textureType = TextureImporterType.Default;
                icon.alphaIsTransparency = true;
                icon.mipmapEnabled = false;
                icon.npotScale = TextureImporterNPOTScale.None;
                icon.textureCompression = TextureImporterCompression.Uncompressed;
                icon.wrapMode = TextureWrapMode.Clamp;
                Mark(icon);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (!EditorApplication.ExecuteMenuItem("Assets/[MaFi] Build asset bundles"))
                throw new System.InvalidOperationException("The MaFi bundle command was not found.");
        }

        /// <summary>Half of the yard, metres: the middle of the footprint moves back by it.</summary>
        private const float Shift = 12f;

        private static void AddBox(GameObject to, Vector3 center, Vector3 size) {
            var box = to.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        private static void Mark(AssetImporter imp) {
            imp.assetBundleName = Bundle;
            imp.SaveAndReimport();
        }

        private static GameObject Read() {
            var root = new GameObject("SteelMill");
            int tris = 0;
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(Application.dataPath, "..", "MillExport", "mill.bin")))) {
                string Str() => Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32()));
                Vector3 Vec() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int count = r.ReadInt32(); count > 0; count--) {
                    string name = Str();
                    int subs = r.ReadInt32();
                    var pos = new List<Vector3>();
                    var normals = new List<Vector3>();
                    var uv = new List<Vector2>();
                    var indices = new List<int[]>();
                    var used = new List<Material>();
                    for (int s = 0; s < subs; s++) {
                        used.Add(MaterialFor(Str()));
                        int start = pos.Count, n = r.ReadInt32();
                        for (int v = 0; v < n; v++) {
                            pos.Add(Vec());
                            normals.Add(Vec());
                            uv.Add(new Vector2(r.ReadSingle(), r.ReadSingle()));
                        }
                        var index = new int[r.ReadInt32()];
                        for (int t = 0; t < index.Length; t++) index[t] = start + r.ReadInt32();
                        indices.Add(index);
                        tris += index.Length / 3;
                    }
                    var mesh = new Mesh { name = "Mill_" + name };
                    if (pos.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.SetVertices(pos);
                    mesh.SetNormals(normals);
                    mesh.SetUVs(0, uv);
                    mesh.subMeshCount = subs;
                    for (int s = 0; s < subs; s++) mesh.SetTriangles(indices[s], s);
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh, $"{Dir}/Meshes/{name}.asset");
                    var go = new GameObject(name);
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = used.ToArray();
                }
            }
            Debug.Log($"MILL {root.transform.childCount} objects, {tris} triangles");
            return root;
        }

        private static Material MaterialFor(string name) {
            if (s_materials.TryGetValue(name, out Material m)) return m;
            Texture2D Tex(string suffix) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/SM_{name}_{suffix}.png") is Texture2D t && t != null
                ? t : throw new FileNotFoundException(name + "_" + suffix);
            m = new Material(Shader.Find("Standard")) { name = "SM_" + name };
            m.SetTexture("_MainTex", Tex("albedo"));
            m.SetTexture("_BumpMap", Tex("normal"));
            m.SetTexture("_MetallicGlossMap", Tex("ms"));
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICGLOSSMAP");
            AssetDatabase.CreateAsset(m, $"{Dir}/Materials/SM_{name}.mat");
            return s_materials[name] = m;
        }

        /// <summary>Pictures of the prefab with one-sided faces, as the game draws them, into the folder MILL_PREVIEW.</summary>
        private static void Preview(GameObject mill, string name, params string[] missing) {
            string dir = System.Environment.GetEnvironmentVariable("MILL_PREVIEW");
            if (string.IsNullOrEmpty(dir)) return;
            GameObject one = Object.Instantiate(mill);
            foreach (string part in missing) Object.DestroyImmediate(one.transform.Find(part).gameObject);
            mill.SetActive(false);
            var views = new[] { new Vector3(190f, 110f, -200f), new Vector3(-180f, 120f, 210f), new Vector3(150f, 60f, 130f), new Vector3(112f, 128f, -14f), new Vector3(138f, 17f, -72f) };       // the last two: top of the chimney, corner of the gate
            var targets = new[] { new Vector3(0f, 18f, -8f), new Vector3(0f, 12f, 10f), new Vector3(75f, 14f, 30f), new Vector3(93.5f, 90f, 21.4f), new Vector3(114f, 7f, -48f) };
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(48f, -25f, 0f);
            RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.52f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.farClipPlane = 1000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.6f, 0.65f);
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            for (int i = 0; i < views.Length; i++) {
                cam.transform.position = views[i];
                cam.transform.LookAt(targets[i]);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                File.WriteAllBytes(Path.Combine(dir, "unity_" + name + "_" + i + ".png"), tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(sun.gameObject);
            Object.DestroyImmediate(one);
            mill.SetActive(true);
        }
    }
}
