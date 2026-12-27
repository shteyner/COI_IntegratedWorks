using System;
using System.Collections.Generic;
using System.Linq;
using Mafi;
using Mafi.Base;
using Mafi.Core;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Factory.Recipes;
using Mafi.Unity.Entities;
using Mafi.Unity.Particles;
using UnityEngine;

namespace IntegratedWorks;

/// <summary>Moves cranes, converters, furnaces and mills while the mill works. The game finds this class by its attribute.</summary>
[GlobalDependency(RegistrationMode.AsAllInterfaces, false, false)]
public sealed class MillMotionFactory : IParticlesControllerFactory {
    public bool TryCreate(EntityMb entityMb, out IParticlesController controller) {
        controller = null;
        if (entityMb.Entity is not Machine machine || !MillKinds.TryGet(machine.Prototype, out _)) return false;
        var motion = new MillMotion(machine, entityMb.transform);
        if (motion.Parts == 0) Log.Error("IntegratedWorks: the model has no moving parts");
        controller = motion;
        return motion.Parts > 0;
    }

    public void Remove(EntityMb entityMb) { }                    // everything belongs to the model
}

internal sealed class MillMotion : IParticlesController {
    private struct Moving {
        internal MillPart Part;
        internal int Index;
        internal Transform There;
        internal Vector3 Place;
        internal bool Visible;
    }

    /// <summary>Seconds from standing still to full speed.</summary>
    private const float Start = 4f;

    private readonly Machine m_mill;
    private readonly Moving[] m_parts;
    private RecipeProto m_recipe;
    private bool m_recipeCrushes, m_simWorks, m_simCrushes, m_works, m_crushes;
    /// <summary>The ore mills have a clock of their own: scrap does not go through them.</summary>
    private float m_time, m_crushTime, m_speed, m_crushSpeed;
    private bool m_shown;
    /// <summary>The body of the mill, near and far: when none of it is in the picture, nothing has to be moved.</summary>
    private readonly Renderer[] m_body;

    internal int Parts => m_parts.Length;

    internal MillMotion(Machine mill, Transform root) {
        m_mill = mill;
        m_time = m_crushTime = mill.Id.Value * 37 % (int)MillPoses.Period;       // two mills do not go in step
        var parts = new List<Moving>();
        foreach (Transform group in root)
            foreach (Transform part in group) {                  // "ladle_3": the ladle of line 3
                int cut = part.name.LastIndexOf('_');
                if (cut < 0 || !int.TryParse(part.name.Substring(cut + 1), out int index) || !Enum.TryParse(part.name.Substring(0, cut), out MillPart kind)) continue;
                parts.Add(new Moving { Part = kind, Index = index, There = part, Place = part.localPosition - MillPoses.At(kind, index, 0f).Offset, Visible = part.gameObject.activeSelf });
            }
        m_parts = parts.ToArray();
        Transform body = root.Find("base");
        m_body = body == null ? new Renderer[0] : new[] { body, body.Find("lod1"), body.Find("lod2") }.Where(t => t != null).Select(t => t.GetComponent<Renderer>()).Where(r => r != null).ToArray();
    }

    public void SimEndUpdate() {
        m_simWorks = m_mill.WorkedThisTick;
        RecipeProto recipe = m_mill.LastRecipeInProgress.ValueOrNull;
        if (recipe != m_recipe) {
            m_recipe = recipe;
            m_recipeCrushes = false;
            if (recipe != null) foreach (RecipeInput input in recipe.AllInputs) m_recipeCrushes |= input.Product.Id == Ids.Products.IronOre || input.Product.Id == Ids.Products.CopperOre;
        }
        m_simCrushes = m_simWorks && m_recipeCrushes;
    }

    public void SyncUpdate() {
        m_works = m_simWorks;
        m_crushes = m_simCrushes;
    }

    public void RenderUpdateAfterSync(GameTime time) { }

    public void RenderUpdate(GameTime time) {
        if (m_shown && (time.IsGamePaused || !m_works && m_speed == 0f && m_crushSpeed == 0f)) return;
        float passed = time.IsGamePaused ? 0f : Time.deltaTime * time.GameSpeedMult;
        advance(ref m_time, ref m_speed, m_works, passed);
        advance(ref m_crushTime, ref m_crushSpeed, m_crushes, passed);
        if (m_shown && m_speed > 0f && !inPicture()) return;
        for (int i = 0; i < m_parts.Length; i++) {
            ref Moving one = ref m_parts[i];
            MillPose pose = MillPoses.At(one.Part, one.Index, one.Part == MillPart.drum ? m_crushTime : m_time);
            bool visible = pose.Visible && (m_speed > 0f || !MillPoses.IsStream(one.Part));
            if (visible != one.Visible) one.There.gameObject.SetActive(one.Visible = visible);
            if (!visible) continue;
            one.There.localPosition = one.Place + pose.Offset;
            one.There.localRotation = pose.Turn;
            one.There.localScale = pose.Scale;
        }
        m_shown = true;
    }

    private bool inPicture() {
        foreach (Renderer one in m_body) if (one.isVisible) return true;
        return m_body.Length == 0;
    }

    private static void advance(ref float clock, ref float speed, bool works, float passed) {
        speed = Mathf.MoveTowards(speed, works ? 1f : 0f, passed / Start);
        clock = Mathf.Repeat(clock + passed * speed, MillPoses.Period);
    }
}
