using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDKBase.Editor.BuildPipeline;

// Fewer constraints: every copied bone follows its wearer bone with a local-space parent constraint (~360 per exit). A
// wearer bone that can never move relative to its parent at runtime doesn't need one: its copy keeps the same local pose
// under its own (followed) parent. At build, after VRCFury (PhysBones and armature links are final), a bone counts as
// MOVING if it is a humanoid bone, an eye-look bone, inside a PhysBone chain, carries a constraint, or is animated by any
// clip of the built controllers (transform curves). Every other copied bone gets its local pose baked and loses its
// constraint.
public static class PortalBoneTrim
{
    // later steps (parts outside the skeleton, rigid parts) still need constraints
    const int Reserve = 300;
    static readonly System.Text.RegularExpressions.Regex MergedId =
        new System.Text.RegularExpressions.Regex(@"(?:\$[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12})+\z");

    // What the last trim kept or added beyond v0.2.12. Outside takes it back if its own parts wouldn't fit otherwise.
    static GameObject extrasOn;
    static readonly List<VRCScaleConstraint> extraScales = new List<VRCScaleConstraint>();
    static readonly List<VRCParentConstraint> extraLinks = new List<VRCParentConstraint>();
    internal static int Extras(GameObject avatar) => extrasOn && extrasOn == avatar ? extraScales.Count(s => s) + extraLinks.Count(c => c) : 0;

    internal static void DropExtras(bool rigid = false)
    {
        var names = extraScales.Where(s => s).Select(s => s.name).Concat(extraLinks.Where(c => c).Select(c => c.name)).Distinct().ToList();
        foreach (var s in extraScales) if (s) UnityEngine.Object.DestroyImmediate(s);
        foreach (var c in extraLinks) if (c) Bake(c);
        extraScales.Clear(); extraLinks.Clear();
        WarnStill(names, rigid);
    }

    internal static void WarnStill(List<string> names, bool rigid = false)
    {
        if (names.Count > 0) Debug.LogWarning("[Portal] These bones won't move or change size on the portal copy: " +
            string.Join(", ", names.Take(8)) + (names.Count > 8 ? $" (+{names.Count - 8} more)" : "") +
            (rigid ? ". Echo can't copy that while rigid parts are ticked in the Planner."
                   : $". The avatar is close to VRChat's limit of {PortalPlanner.ConstraintCap} constraints."));
    }

    internal static void Bake(VRCParentConstraint c)
    {
        var from = c.Sources[0].SourceTransform;
        c.transform.localPosition = from.localPosition; c.transform.localRotation = from.localRotation; c.transform.localScale = from.localScale;
        UnityEngine.Object.DestroyImmediate(c);
    }

    public static string Apply(GameObject avatar) => Apply(avatar, null);

    // A late optional pass trims only its own links. Leave all earlier results and the world/local relays alone.
    internal static string Apply(GameObject avatar, List<VRCParentConstraint> links,
        List<VRCParentConstraint> existing = null, List<VRCScaleConstraint> scales = null, Action<int> projected = null)
    {
        var root = avatar.transform;
        var rig = root.Find(PortalBuilder.RigName);
        if (!rig) return "no rig";
        var d = avatar.GetComponent<VRCAvatarDescriptor>();
        var moving = new HashSet<Transform>();

        var anim = avatar.GetComponent<Animator>();
        if (anim && anim.isHuman)
            foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
                if (b != HumanBodyBones.LastBone && anim.GetBoneTransform(b) is Transform t) moving.Add(t);
        if (d.enableEyeLook)
        {
            var e = d.customEyeLookSettings;
            moving.Add(e.leftEye); moving.Add(e.rightEye);
            if (e.eyelidType == VRCAvatarDescriptor.EyelidType.Bones)   // VRChat moves eyelid bones for blinking
                foreach (var t in new[] { e.upperLeftEyelid, e.upperRightEyelid, e.lowerLeftEyelid, e.lowerRightEyelid }) moving.Add(t);
        }
        if (d.lipSync == VRC.SDKBase.VRC_AvatarDescriptor.LipSyncStyle.JawFlapBone) moving.Add(d.lipSyncJawBone);   // jaw-flap lip sync

        int pbs = 0;
        foreach (var pb in avatar.GetComponentsInChildren<VRCPhysBoneBase>(true))
        {
            if (pb.transform.IsChildOf(rig)) continue;
            var start = pb.rootTransform ? pb.rootTransform : pb.transform;
            foreach (var t in start.GetComponentsInChildren<Transform>(true)) moving.Add(t);
            pbs++;
        }
        // constraints move their TARGET (VRCFury's limb scaling puts scale constraints elsewhere and retargets them at bones)
        var scaled = new HashSet<Transform>();
        foreach (var c in avatar.GetComponentsInChildren<VRCConstraintBase>(true))
        {
            if (c.transform.IsChildOf(rig)) continue;
            var target = c.TargetTransform ? c.TargetTransform : c.transform;
            moving.Add(target);
            if (c is VRCScaleConstraint) scaled.Add(target);
        }
        foreach (var c in avatar.GetComponentsInChildren<Component>(true).OfType<UnityEngine.Animations.IConstraint>()) moving.Add(((Component)c).transform);

        int curves = 0;
        // bones only an Animator of their own moves (wings, a tail), and the ones it scales
        var own = new HashSet<Transform>();
        var ownScaled = new HashSet<Transform>();
        void Scan(IEnumerable<AnimationClip> clips, Transform from, HashSet<Transform> into, HashSet<Transform> sizes)
        {
            foreach (var clip in clips)
                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                {
                    if (b.type != typeof(Transform)) continue;
                    var t = b.path.Length == 0 ? from : from.Find(b.path);
                    if (t && into.Add(t)) curves++;
                    if (t && b.propertyName.StartsWith("m_LocalScale", StringComparison.Ordinal)) sizes.Add(t);
                }
        }
        Scan(PortalBuildClips.Clips(d), root, moving, scaled);
        // a prop can have its own Animator (a rifle's bolt)
        foreach (var a in avatar.GetComponentsInChildren<Animator>(true))
            if (a.transform != root && !a.transform.IsChildOf(rig) && a.runtimeAnimatorController && (links != null || !PortalBuilder.EchoPuppet(a.transform, root)))
                Scan(a.runtimeAnimatorController.animationClips.Where(x => x), a.transform, links != null ? moving : own, links != null ? scaled : ownScaled);
        moving.Remove(null);

        // copied bones: a local-space parent constraint with one source, a wearer transform of the same name, under an
        // exit's Flip (PortalSps' own build copies and the hips copy follow rig objects, so they stay untouched)
        // exits' Flip, clone exits' Flip, clone bodies' Body
        var flips = PortalExits.All(rig).Concat(PortalExits.Clones(rig)).Concat(PortalExits.FullParts(rig)).SelectMany(e => new[] { e.Find("Flip"), e.Find("Body") }).Where(f => f).ToList();
        if (existing != null) links.AddRange(existing);
        int removed = 0, kept = 0, scaleAdded = 0;
        // New since v0.2.13. Used only while there is plenty of room below VRChat's limit.
        bool full = links == null && projected == null;
        if (full) { extrasOn = avatar; extraScales.Clear(); extraLinks.Clear(); }
        VRCScaleConstraint AddScale(VRCParentConstraint c, Transform from)
        {
            // a parent constraint carries no scale: limb scaling would make the copy's arms / legs a few % off (1.5 cm at the hand)
            var sc = c.gameObject.AddComponent<VRCScaleConstraint>();
            sc.Sources.Add(new VRCConstraintSource(from, 1f, Vector3.zero, Vector3.zero));
            sc.SolveInLocalSpace = true; sc.GlobalWeight = 1; sc.Locked = true; sc.IsActive = true;
            return sc;
        }
        foreach (var c in links ?? (IEnumerable<VRCParentConstraint>)rig.GetComponentsInChildren<VRCParentConstraint>(true))
        {
            if (!flips.Any(f => c.transform.IsChildOf(f)) || !c.SolveInLocalSpace || c.Sources.Count != 1) continue;
            var src = c.Sources[0].SourceTransform;
            bool rigid = existing?.Contains(c) == true;
            if (!src || src.IsChildOf(rig) || !src.IsChildOf(root)) continue;
            // VRCFury renames linked bones, and copies with the same name. Older installs keep their constraints as before.
            bool renamed = src.name != c.transform.name && !rigid;
            if (renamed && !PortalRootBones.OutfitBone(root, src, out _))
            {
                // Modular Avatar adds an ID to the name of a merged outfit bone. Its link stays; only its size was missing.
                if (full && (scaled.Contains(src) || ownScaled.Contains(src)) && !c.GetComponent<VRCScaleConstraint>() &&
                    MergedId.Replace(src.name, "") == c.transform.name) extraScales.Add(AddScale(c, src));
                continue;
            }
            bool addScale = (scaled.Contains(src) || (rigid || links != null) && src.GetComponent<UnityEngine.Animations.ScaleConstraint>()) && !c.GetComponent<VRCScaleConstraint>();
            if (projected != null)
            {
                if (addScale) scaleAdded++;
                if (!moving.Contains(src) && !(renamed && own.Contains(src))) removed++;
                continue;
            }
            if (addScale && !(renamed && full))
            {
                var sc = AddScale(c, src);
                if (rigid) scales.Add(sc);
                scaleAdded++;
            }
            else if (full && (addScale || ownScaled.Contains(src)) && !c.GetComponent<VRCScaleConstraint>()) extraScales.Add(AddScale(c, src));
            if (rigid || moving.Contains(src) || renamed && own.Contains(src)) { kept++; continue; }
            if (full && own.Contains(src)) { extraLinks.Add(c); continue; }
            Bake(c);
            removed++;
        }
        int total = avatar.GetComponentsInChildren<VRCConstraintBase>(true).Length;
        // With rigid parts this runs early, and how many constraints come later isn't known yet.
        bool early = PortalRigid.Get(avatar)?.spaces != null;
        if (full)
        {
            // The outfit bones' links that v0.2.15 didn't have don't count here, they are the first to go (PortalBoneParents.Release).
            int extra = PortalBoneParents.Followed(rig).Count(c => PortalRootBones.OutfitBone(root, c.Sources[0].SourceTransform, out bool x) && x);
            if (Extras(avatar) > 0 && (early || total - extra +
                avatar.GetComponentsInChildren<Component>(true).OfType<UnityEngine.Animations.IConstraint>().Count() > PortalPlanner.ConstraintCap - Reserve))
            {
                removed += extraLinks.Count;
                DropExtras(rigid: early);
                total = avatar.GetComponentsInChildren<VRCConstraintBase>(true).Length;
            }
            kept += extraLinks.Count; scaleAdded += extraScales.Count;
        }
        projected?.Invoke(total + scaleAdded - removed);
        return $"[Portal] bone trim: {removed} copied-bone constraints removed (static wearer bones), {kept} kept (moving: humanoid, {pbs} PhysBones, constraints, {curves} clip-animated transforms); {scaleAdded} scale constraints added (limb scaling on {scaled.Count} bones); avatar now {total} constraints";
    }
}

public sealed class PortalBoneTrimBuild : IVRCSDKPreprocessAvatarCallback
{
    public int callbackOrder => 99870;   // after VRCFury / mirror / shader patch, before bounds (99900)
    public bool OnPreprocessAvatar(GameObject avatar)
    {
        if (!avatar.transform.Find(PortalBuilder.RigName)) return true;
        if (PortalRigid.Get(avatar)?.spaces != null) return true;
        try { Debug.Log(PortalBoneTrim.Apply(avatar)); }
        catch (Exception e)
        {
            if (PortalRigid.Active(avatar)) { PortalLog.Failed("rigid bone trim", e); return false; }
            Debug.LogWarning("[Portal] bone trim skipped (all constraints kept): " + e.Message);
        }
        return true;
    }
}
