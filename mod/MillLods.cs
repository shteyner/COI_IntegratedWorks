using System.Collections.Generic;
using UnityEngine;

// Compiled twice, as MillPoses.cs.
namespace IntegratedWorks {
    /// <summary>
    /// The model for far away. The game does this for its own buildings from their names; ours is much longer, and Unity measures the distance to the middle, so
    /// the full model stays until a metre is four pixels: the near end of the mill is always complete.
    /// </summary>
    internal static class MillLods {
        /// <summary>Pixels per metre at which the next model comes. The first one lacks what is thinner than 0.15 m, the second 0.5 m: MillBundleBuild.cs.</summary>
        private static readonly float[] s_until = { 4f, 1.7f };
        /// <summary>Metres; only to keep the numbers below under 1.</summary>
        private const float Size = 100f;

        internal static void Add(GameObject model) {
            var near = new List<Renderer>();
            var middle = new List<Renderer>();
            var far = new List<Renderer>();
            foreach (Transform group in model.transform) {
                if (!group.TryGetComponent(out MeshRenderer all)) continue;
                near.Add(all);
                foreach (Transform part in group) {
                    if (!part.TryGetComponent(out MeshRenderer own)) continue;
                    if (part.name == "lod1") middle.Add(own);
                    else if (part.name == "lod2") far.Add(own);
                    else {                                       // moving parts: only the large ones are seen from afar
                        near.Add(own);
                        bool big = own.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off;
                        if (big) middle.Add(own);
                        if (big && !part.name.StartsWith("ladle") && !part.name.StartsWith("rack")) far.Add(own);
                    }
                }
            }
            LODGroup lods = model.AddComponent<LODGroup>();
            lods.SetLODs(new[] { new LOD(share(0), near.ToArray()), new LOD(share(1), middle.ToArray()), new LOD(0f, far.ToArray()) });
            lods.RecalculateBounds();
            lods.size = Size;
        }

        private static float share(int level) => Size * s_until[level] / Mathf.Max(Screen.height, 768);
    }
}
