using UnityEngine;

// Compiled twice: into the mod, and into the Unity project that makes the bundle (copied there by bundle.py), hence the old form of the language.
namespace IntegratedWorks {
    /// <summary>Moving parts of the mill; the names are the ones in concept/mill.py.</summary>
    internal enum MillPart { crane, ladle, rope, converter, steel, pour, slab, drum, lid, wheel, tank_crane, rack, rack_rope, cathodes }

    internal struct MillPose {
        internal Vector3 Offset, Scale;
        internal Quaternion Turn;
        internal bool Visible;
    }

    /// <summary>
    /// The same as pose() in concept/mill.py, in the axes of Unity: along the rails, up, away from the rails; turns go the other way round.
    /// The build of the bundle compares both.
    /// </summary>
    internal static class MillPoses {
        /// <summary>After so many seconds everything is where it was.</summary>
        internal const float Period = 360f;
        /// <summary>One melt, and the way from the converter (y 31.8) to the tundish.</summary>
        private const float Cycle = 40f, AtConverter = 31.8f, AtTundish = 27.4f;

        internal static MillPose At(MillPart part, int i, float t) {
            float u = Mathf.Repeat(t / Cycle + i * 0.375f, 1f), v = u >= 0.3f ? u : u + 1f;     // blowing until 0.42, tapping until 0.62, then to the caster and back
            switch (part) {
                case MillPart.crane:
                    return move(0f, 0f, way(v));
                case MillPart.ladle:
                    return move(0f, height(v), way(v));
                case MillPart.rope:
                    return rope(way(v), height(v) + 6.2f, 21.9f);
                case MillPart.converter:
                    return turn(Vector3.right, 100f * (ease(v, 0.44f, 0.52f) - ease(v, 0.60f, 0.68f)));
                case MillPart.steel:
                    return shown(0.51f < v && v < 0.605f);
                case MillPart.pour:
                    return shown(0.78f < v && v < 0.91f);
                case MillPart.slab:
                case MillPart.cathodes:
                    return move(Mathf.Repeat(t / 15f, 1f) * 119f / 6f, 0f, 0f);     // six slabs in one part: it moves by one gap
                case MillPart.drum:
                    return turn(Vector3.forward, t * (i == 0 ? -72f : 72f));
                case MillPart.wheel:                             // by one mould and back: the hot ones stay under the spoon
                    return turn(Vector3.up, 22.5f * Mathf.Repeat(t / 5f + i * 0.375f, 1f));
                case MillPart.tank_crane:
                    return move(0f, 0f, anodes(v));
                case MillPart.rack:
                    return move(0f, rack(v), anodes(v));
                case MillPart.rack_rope:
                    return rope(anodes(v), rack(v) + 3.4f, 21.9f);
                default: {                                       // arc furnace: melts until 0.57, then lid and electrodes go up and swing away
                    MillPose lid = turn(Vector3.up, 48f * (ease(v, 0.62f, 0.70f) - ease(v, 0.90f, 0.98f)));
                    lid.Offset.y = 1.2f * (ease(v, 0.57f, 0.62f) - ease(v, 0.98f, 1.04f));
                    return lid;
                }
            }
        }

        /// <summary>Steel in the air cannot stand still.</summary>
        internal static bool IsStream(MillPart part) => part == MillPart.steel || part == MillPart.pour;

        private static float way(float v) => AtConverter + (AtTundish - AtConverter) * (ease(v, 0.71f, 0.77f) - ease(v, 0.92f, 0.98f));
        private static float height(float v) => 1.2f + 12f * (ease(v, 0.64f, 0.71f) - ease(v, 0.98f, 1.05f));
        /// <summary>The crane of a copper mill: anodes out of the tank (y 27.8), over the cells, down, and back for the next ones.</summary>
        private static float anodes(float v) => 27.8f - 7.2f * over(v);
        private static float rack(float v) => 0.9f + 8f * (ease(v, 0.32f, 0.42f) - ease(v, 0.58f, 0.66f) + ease(v, 0.78f, 0.86f) - ease(v, 1f, 1.1f)) + 2f * over(v);
        private static float over(float v) => ease(v, 0.42f, 0.56f) - ease(v, 0.86f, 1f);
        private static float ease(float u, float a, float b) {
            float k = Mathf.Clamp01((u - a) / (b - a));
            return k * k * (3f - 2f * k);
        }

        private static MillPose move(float x, float y, float z) => new MillPose { Offset = new Vector3(x, y, z), Scale = Vector3.one, Turn = Quaternion.identity, Visible = true };

        private static MillPose turn(Vector3 axis, float degrees) {
            MillPose pose = move(0f, 0f, 0f);
            pose.Turn = Quaternion.AngleAxis(-degrees, axis);
            return pose;
        }

        private static MillPose shown(bool visible) {
            MillPose pose = move(0f, 0f, 0f);
            pose.Visible = visible;
            return pose;
        }

        /// <summary>One metre long in the model.</summary>
        private static MillPose rope(float z, float from, float to) {
            MillPose pose = move(0f, from, z);
            pose.Scale.y = to - from;
            return pose;
        }
    }
}
