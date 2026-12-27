using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace IntegratedWorks.Editor {
    /// <summary>MillExport/mill.bin and mill_copper.bin (concept/export_mill.py) -> prefab and bundle. Materials "SM_name" only carry textures.</summary>
    public static class MillBundleBuild {
        private const string Dir = "Assets/IntegratedWorks", Bundle = "integrated_works";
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
                imp.maxTextureSize = 512;                                   // as most buildings of the game; 1024 took four times the memory
                imp.SaveAndReimport();
            }
            // one prefab: the footprint has the yard in it, the model comes from Blender without
            GameObject all = Read("mill.bin", ""), copper = Read("mill_copper.bin", "_cu");
            foreach (GameObject mill in new[] { all, copper })
                foreach (Transform part in mill.transform) part.localPosition = new Vector3(0f, 0f, -Shift);
            Transform[] own = copper.transform.Cast<Transform>().ToArray();
            Share(all, copper);
            all.SetActive(false);
            copper.SetActive(false);
            // pictures: nothing added, everything added; the mod takes away the parts a mill does not have
            foreach ((GameObject mill, string picture) in new[] { (all, ""), (copper, "copper_") }) {
                Preview(mill, picture + "none", "filter", "yard_sulfur", "arc", "opt_power", "opt_crush", "opt_heat", "opt_electrode", "opt_cool", "opt_server", "control", "opt_storage", "opt_acid");
                Preview(mill, picture + "all", "bypass", "blast", "stock", "yard_acid");
            }
            all.SetActive(true);
            // one prefab, so that nothing is there twice: "base_cu" takes the place of "base" in a copper mill, see MillMod.cs
            foreach (Transform part in own) {
                part.SetParent(all.transform, false);
                part.name += "_cu";
            }
            Object.DestroyImmediate(copper);
            AddBox(all, new Vector3(0f, 16f, 8f - Shift), new Vector3(232f, 32f, 64f));         // the plant only: under the roof the station is to be clicked
            AddBox(all, new Vector3(93.5f, 63f, 33.4f - Shift), new Vector3(9f, 64f, 9f));
            AddBox(all, new Vector3(0f, 6f, 40f), new Vector3(232f, 12f, 24f));                 // the yard, last
            const string prefab = Dir + "/IntegratedWorks.prefab";
            PrefabUtility.SaveAsPrefabAsset(all, prefab);
            Object.DestroyImmediate(all);
            Mark(AssetImporter.GetAtPath(prefab));
            AssetDatabase.DeleteAsset(Dir + "/CopperMill.prefab");
            AssetDatabase.DeleteAsset(Dir + "/IntegratedWorksWorks.prefab");
            foreach (string name in new[] { "Mill", "MillClean", "Copper", "CopperClean", "Clean", "Electrodes", "Arc", "Heat", "Cooling", "Crushing", "Automation", "Acid", "Storage" }) {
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

        /// <summary>A copper mill has the furnaces, the yard and most systems of the steel mill, with roofs of old copper and other ore.</summary>
        private static void Share(GameObject steel, GameObject copper) {
            var other = new Dictionary<Material, Material> { { MaterialFor("roof"), MaterialFor("patina") }, { MaterialFor("ore"), MaterialFor("cuore") } };
            foreach (Transform part in steel.transform)
                if (copper.transform.Find(part.name) == null) Object.Instantiate(part.gameObject, copper.transform, false).name = part.name;
            foreach (MeshRenderer one in copper.GetComponentsInChildren<MeshRenderer>(true))
                one.sharedMaterials = one.sharedMaterials.Select(m => other.TryGetValue(m, out Material to) ? to : m).ToArray();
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

        private static GameObject Read(string file, string suffix) {
            var root = new GameObject(file);
            int tris = 0, moving = 0, draws = 0;
            float off = 0f;
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(Application.dataPath, "..", "MillExport", file)))) {
                string Str() => Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32()));
                Vector3 Vec() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                void Shape(string name, out Mesh mesh, out Material[] materials) {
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
                    mesh = new Mesh { name = "Mill_" + name };
                    if (pos.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.SetVertices(pos);
                    mesh.SetNormals(normals);
                    mesh.SetUVs(0, uv);
                    mesh.subMeshCount = subs;
                    for (int s = 0; s < subs; s++) mesh.SetTriangles(indices[s], s);
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh, $"{Dir}/Meshes/{name}{suffix}.asset");
                    materials = used.ToArray();
                }
                GameObject Add(string name, Transform to, Mesh mesh, Material[] materials) {
                    var go = new GameObject(name);
                    go.transform.SetParent(to, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = materials;
                    return go;
                }
                for (int count = r.ReadInt32(); count > 0; count--) {
                    string name = Str();
                    Shape(name, out Mesh mesh, out Material[] materials);
                    Transform group = Add(name, root.transform, mesh, materials).transform;
                    string line = $"MILL {name}: {materials.Length} materials, triangles {mesh.triangles.Length / 3}";
                    for (int level = 1; level <= Thin.Length; level++) {                    // the same from afar, without what is thinner than a pixel there
                        Mesh less = Without(mesh, materials, Thin[level - 1], out Material[] left);
                        less.name = "Mill_" + name + "_lod" + level;
                        AssetDatabase.CreateAsset(less, $"{Dir}/Meshes/{name}{suffix}_lod{level}.asset");
                        Add("lod" + level, group, less, left);
                        line += $" -> {less.triangles.Length / 3} ({left.Length} materials)";
                    }
                    Debug.Log(line);
                    foreach (MeshFilter one in group.GetComponentsInChildren<MeshFilter>()) Pack(one.sharedMesh);
                    for (int kinds = r.ReadInt32(); kinds > 0; kinds--) {                   // what moves with this group: MillMotion.cs finds it by the names
                        string kind = Str();
                        var part = (MillPart)System.Enum.Parse(typeof(MillPart), kind);
                        var places = new Vector3[r.ReadInt32()];
                        for (int i = 0; i < places.Length; i++) {
                            places[i] = Vec();
                            foreach (float t in new[] { 0f, 7.3f, 21.9f }) {
                                var there = new Matrix4x4();
                                for (int k = 0; k < 16; k++) there[k] = r.ReadSingle();
                                off = Mathf.Max(off, Distance(MillPoses.At(part, i, t), there));
                            }
                        }
                        Shape(kind, out Mesh own, out Material[] ownMaterials);
                        Pack(own);
                        for (int i = 0; i < places.Length; i++) {
                            GameObject go = Add(kind + "_" + i, group, own, ownMaterials);
                            MillPose pose = MillPoses.At(part, i, 0f);
                            go.transform.localPosition = places[i] + pose.Offset;
                            go.transform.localRotation = pose.Turn;
                            go.transform.localScale = pose.Scale;
                            go.SetActive(pose.Visible);
                            if (own.bounds.size.magnitude < 6f || MillPoses.IsStream(part)) go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            moving++;
                            draws += ownMaterials.Length;
                        }
                    }
                }
            }
            Debug.Log($"MILL {root.transform.childCount} objects with {root.GetComponentsInChildren<MeshRenderer>(true).Sum(x => x.sharedMaterials.Length)} materials, {moving} moving parts with {draws}, {tris} triangles, poses differ from Blender by {off:0.00000}");
            if (off > 0.01f) throw new System.InvalidOperationException("MillPoses.cs and pose() in concept/mill.py do not agree");
            return root;
        }

        /// <summary>How far a pose is from the one Blender has, by the corners of a cube of a metre; hidden things have no size there.</summary>
        private static float Distance(MillPose pose, Matrix4x4 there) {
            if (!pose.Visible) return ((Vector3)there.GetColumn(0)).magnitude;
            Matrix4x4 here = Matrix4x4.TRS(pose.Offset, pose.Turn, pose.Scale);
            float most = 0f;
            for (int i = 0; i < 8; i++) {
                var corner = new Vector3(i & 1, i >> 1 & 1, i >> 2);
                most = Mathf.Max(most, (here.MultiplyPoint3x4(corner) - there.MultiplyPoint3x4(corner)).magnitude);
            }
            return most;
        }

        /// <summary>Metres: what is left out of the two models for far away, see MillLods in the mod.</summary>
        private static readonly float[] Thin = { 0.15f, 0.5f };

        /// <summary>The mesh without its thin pieces. A piece is what hangs together; it is as thick as its surface over four times its length, which is true for beams that stand askew too.</summary>
        private static Mesh Without(Mesh mesh, Material[] materials, float thin, out Material[] left) {
            Vector3[] pos = mesh.vertices;
            var parent = Enumerable.Range(0, pos.Length).ToArray();
            int Root(int v) {
                while (parent[v] != v) v = parent[v] = parent[parent[v]];
                return v;
            }
            var first = new Dictionary<Vector3, int>();
            for (int v = 0; v < pos.Length; v++)
                if (first.TryGetValue(pos[v], out int same)) parent[v] = same;
                else first.Add(pos[v], v);
            var subs = Enumerable.Range(0, mesh.subMeshCount).Select(mesh.GetTriangles).ToArray();
            foreach (int[] tris in subs)
                for (int t = 0; t < tris.Length; t += 3) {
                    parent[Root(tris[t + 1])] = Root(tris[t]);
                    parent[Root(tris[t + 2])] = Root(tris[t]);
                }
            var area = new float[pos.Length];
            var box = new Bounds[pos.Length];
            foreach (int[] tris in subs)
                for (int t = 0; t < tris.Length; t += 3) {
                    int r = Root(tris[t]);
                    if (area[r] == 0f) box[r] = new Bounds(pos[tris[t]], Vector3.zero);
                    area[r] += Vector3.Cross(pos[tris[t + 1]] - pos[tris[t]], pos[tris[t + 2]] - pos[tris[t]]).magnitude / 2f + 1e-9f;
                    for (int k = 0; k < 3; k++) box[r].Encapsulate(pos[tris[t + k]]);
                }
            var keep = new List<int[]>();
            var used = new List<Material>();
            for (int s = 0; s < subs.Length; s++) {
                var tris = new List<int>();
                for (int t = 0; t < subs[s].Length; t += 3) {
                    int r = Root(subs[s][t]);
                    if (area[r] / (4f * Mathf.Max(0.01f, box[r].size.magnitude)) >= thin) tris.AddRange(new[] { subs[s][t], subs[s][t + 1], subs[s][t + 2] });
                }
                if (tris.Count == 0) continue;
                keep.Add(tris.ToArray());
                used.Add(materials[s]);
            }
            var map = new Dictionary<int, int>();                // vertices in use only
            foreach (int[] tris in keep)
                for (int t = 0; t < tris.Length; t++) {
                    if (!map.TryGetValue(tris[t], out int v)) map.Add(tris[t], v = map.Count);
                    tris[t] = v;
                }
            int[] old = map.OrderBy(p => p.Value).Select(p => p.Key).ToArray();
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uv = mesh.uv;
            var less = new Mesh { indexFormat = old.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            less.SetVertices(old.Select(v => pos[v]).ToArray());
            less.SetNormals(old.Select(v => normals[v]).ToArray());
            less.SetTangents(old.Select(v => tangents[v]).ToArray());
            less.SetUVs(0, old.Select(v => uv[v]).ToArray());
            less.subMeshCount = keep.Count;
            for (int s = 0; s < keep.Count; s++) less.SetTriangles(keep[s], s);
            less.RecalculateBounds();
            left = used.ToArray();
            return less;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct Corner {
            public Vector3 Place;
            public short NormalX, NormalY, NormalZ, NormalW;
            public sbyte TangentX, TangentY, TangentZ, TangentW;
            public Vector2 Uv;
        }

        /// <summary>32 bytes for a vertex instead of 48, and no second copy in the memory of the processor: nobody reads the mesh in the game.</summary>
        private static void Pack(Mesh mesh) {
            Vector3[] pos = mesh.vertices, normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uv = mesh.uv;
            short S(float v) => (short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * short.MaxValue);
            sbyte B(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * sbyte.MaxValue);
            var corners = new Corner[pos.Length];
            for (int v = 0; v < pos.Length; v++)
                corners[v] = new Corner { Place = pos[v], NormalX = S(normals[v].x), NormalY = S(normals[v].y), NormalZ = S(normals[v].z),
                    TangentX = B(tangents[v].x), TangentY = B(tangents[v].y), TangentZ = B(tangents[v].z), TangentW = B(tangents[v].w), Uv = uv[v] };
            mesh.SetVertexBufferParams(corners.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetVertexBufferData(corners, 0, 0, corners.Length);
            mesh.RecalculateBounds();
            var asset = new SerializedObject(mesh);
            asset.FindProperty("m_IsReadable").boolValue = false;
            asset.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(mesh);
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
            foreach (string part in missing) if (one.transform.Find(part) is Transform there && there != null) Object.DestroyImmediate(there.gameObject);
            MillLods.Add(one);
            one.SetActive(true);
            var views = new[] { new Vector3(190f, 110f, -200f), new Vector3(-180f, 120f, 210f), new Vector3(150f, 60f, 130f), new Vector3(112f, 128f, -14f), new Vector3(138f, 17f, -72f),
                new Vector3(-115f, 24f, 81f), new Vector3(-32f, 70f, 100f), new Vector3(-50f, 47f, 74f), new Vector3(158f, 44f, 62f), new Vector3(150f, 34f, -92f), new Vector3(-146f, 24f, -92f) };       // top of the chimney, corner of the gate, way down, open bays, furnaces, oxygen plant, both ends of the station
            var targets = new[] { new Vector3(0f, 18f, -8f), new Vector3(0f, 12f, 10f), new Vector3(75f, 14f, 30f), new Vector3(93.5f, 90f, 21.4f), new Vector3(114f, 7f, -48f),
                new Vector3(-105.5f, -1.5f, 34f), new Vector3(-17f, 11f, -3f), new Vector3(-16f, 12f, 12f), new Vector3(106f, 19f, 16f), new Vector3(96f, 8f, -40f), new Vector3(-104f, 6f, -44f) };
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
        }
    }
}
