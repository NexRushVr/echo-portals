using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

// Modular Avatar's Merge Armature, read by reflection (Echo Portals compiles without Modular Avatar). An outfit with its own
// armature is merged into the avatar's at build: from the Merge Armature object down, each outfit bone whose name, without
// the component's prefix and suffix, is a child of the bone its parent merged into goes into that avatar bone (as in
// Modular Avatar 1.x: same path, not any bone with that name); every other outfit bone (a PhysBone chain of the outfit, a
// bone with another name) stays below its outfit parent.
public static class PortalMergeArmature
{
    const string TypeName = "nadena.dev.modular_avatar.core.ModularAvatarMergeArmature";

    // src belongs to a Merge Armature outfit (the component's own object or below it, inside the avatar). twin = the avatar
    // bone it is merged into, or null for an outfit-only bone.
    public static bool Resolve(Transform src, Transform root, out Transform twin)
    {
        twin = null;
        var merge = Find(src, root);
        // not an outfit, or a Modular Avatar whose Merge Armature this code can't read: the caller keeps its own lookup
        if (!merge || !Readable(merge.GetType()) || !Target(merge, root)) return false;   // (or one without a usable target)
        twin = Twin(src, merge, root);
        return true;
    }

    static bool Readable(Type t) =>
        t.GetProperty("mergeTargetObject", BindingFlags.Public | BindingFlags.Instance)?.PropertyType == typeof(GameObject)
        && t.GetField("prefix", BindingFlags.Public | BindingFlags.Instance)?.FieldType == typeof(string)
        && t.GetField("suffix", BindingFlags.Public | BindingFlags.Instance)?.FieldType == typeof(string);

    internal static bool Is(Transform t) => t.GetComponents<MonoBehaviour>().Any(m => m && m.GetType().FullName == TypeName);

    static Component Find(Transform t, Transform root)
    {
        for (var x = t; x && x != root; x = x.parent)
        {
            var c = x.GetComponents<MonoBehaviour>().FirstOrDefault(m => m && m.GetType().FullName == TypeName);
            if (c) return c;
        }
        return null;
    }

    static Transform Twin(Transform src, Component merge, Transform root)
    {
        if (src == merge.transform) return Target(merge, root);
        var parentTwin = src.parent ? Twin(src.parent, merge, root) : null;
        if (!parentTwin) return null;
        // Modular Avatar doesn't merge the children of an outfit bone that carries a (Unity) constraint
        if (src.parent != merge.transform && src.parent.GetComponents<Component>().Any(c => c is UnityEngine.Animations.IConstraint)) return null;
        string prefix = Field(merge, "prefix") ?? "", suffix = Field(merge, "suffix") ?? "";
        var n = src.name;
        if (!n.StartsWith(prefix, StringComparison.Ordinal) || !n.EndsWith(suffix, StringComparison.Ordinal) || n.Length <= prefix.Length + suffix.Length) return null;
        return parentTwin.Find(n.Substring(prefix.Length, n.Length - prefix.Length - suffix.Length));
    }

    static Transform Target(Component merge, Transform root)
    {
        try
        {
            var go = merge.GetType().GetProperty("mergeTargetObject", BindingFlags.Public | BindingFlags.Instance)?.GetValue(merge) as GameObject;
            if (go && go.transform.IsChildOf(root) && !go.transform.IsChildOf(merge.transform)) return go.transform;
        }
        catch (Exception) { }
        return null;
    }

    static string Field(Component c, string name) =>
        c.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(c) as string;

    // the same place, turn and size in the world (a bone merged onto its twin without any fitting offset)
    public static bool SamePose(Transform a, Transform b)
    {
        if ((a.position - b.position).magnitude > 1e-4f) return false;
        var q = Quaternion.Inverse(b.rotation) * a.rotation;
        if (2f * Mathf.Atan2(new Vector3(q.x, q.y, q.z).magnitude, Mathf.Abs(q.w)) * Mathf.Rad2Deg > 0.01f) return false;
        var s = (b.worldToLocalMatrix * a.localToWorldMatrix).lossyScale;
        return Mathf.Abs(s.x - 1) < 1e-4f && Mathf.Abs(s.y - 1) < 1e-4f && Mathf.Abs(s.z - 1) < 1e-4f;
    }
}

// The same question for VRCFury's Armature Link (see PortalSps.ArmatureLinks). Made for one install.
internal sealed class PortalOutfitLinks
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    // VRCFury also looks past these extra bones (made for the Rexouium)
    static readonly string[] Extra = { "ChestUp", "TopFut_L", "TopFut_R", "HeadGRP" };
    readonly Transform root;
    readonly List<(Transform bone, bool below, string extra, Transform to, object link)> links;
    // your bones' names
    readonly HashSet<string> names;
    // Links without any of these names (every bone of the outfit has extra text): the name rule puts their bones nowhere, and
    // the build gives the copy the bones VRCFury really uses (PortalBoneParents.Apply).
    readonly HashSet<Transform> foreign;

    internal PortalOutfitLinks(Transform root, Transform hips)
    {
        this.root = root;
        links = PortalSps.ArmatureLinks(root);
        names = new HashSet<string>(hips.GetComponentsInChildren<Transform>(true).Select(t => t.name));
        foreign = new HashSet<Transform>(links.Select(l => l.bone).Where(b => NamePath(b) == null && !b.GetComponentsInChildren<Transform>(true).Any(t => names.Contains(t.name))));
    }

    // src is an Armature Link's bone or below one. twin = the avatar bone VRCFury puts it on (null = it stays below its outfit
    // parent), pose = where it ends up in that bone's space. false: not linked, or Echo can't tell. The caller goes by name as before.
    internal bool Resolve(Transform src, out Transform twin, out Matrix4x4 pose)
    {
        twin = null; pose = Matrix4x4.identity;
        for (var x = src; x && x != root; x = x.parent)
        {
            var here = links.Where(l => l.bone == x).ToList();
            if (here.Count == 0) continue;
            var l = here[0];
            // Two links reach this bone: which one gets it depends on the order they run in.
            if (here.Count > 1 || foreign.Contains(x) || !l.to || l.to.IsChildOf(l.bone) || x != src && links.Any(o => o.below && o.bone != x && x.IsChildOf(o.bone))) return false;
            At(src, l, out bool linked, out twin);
            if (!linked) twin = null;
            return !linked || Pose(src, twin, l, out pose);
        }
        return false;
    }

    // at = the avatar bone below which VRCFury looks for t's children, linked = t itself goes there
    static void At(Transform t, (Transform bone, bool below, string extra, Transform to, object link) l, out bool linked, out Transform at)
    {
        linked = t == l.bone; at = linked ? l.to : null;
        if (linked || !l.below) return;
        At(t.parent, l, out _, out var up);
        if (!up) return;
        var name = string.IsNullOrWhiteSpace(l.extra) ? t.name : t.name.Replace(l.extra, "");
        at = name.Length == 0 ? up : up.Find(name);
        foreach (var x in Extra)
        {
            if (at) break;
            if (t.name == x) { at = up; return; }
            at = up.Find(x + "/" + name);
            if (!at && up.name == x && up.parent) at = up.parent.Find(name);
        }
        linked = at;
    }

    // VRCFury moves, turns and sizes a linked bone to the avatar bone first, as far as the link says so
    static bool Pose(Transform src, Transform twin, (Transform bone, bool below, string extra, Transform to, object link) l, out Matrix4x4 pose)
    {
        pose = twin.worldToLocalMatrix * src.localToWorldMatrix;
        try
        {
            var f = l.link;
            if (PortalSps.Version(f) is int v and >= 0 and < 7)
            {
                f = JsonUtility.FromJson(JsonUtility.ToJson(f), f.GetType());   // VRCFury updates old data itself: ask it, on a copy
                f.GetType().GetMethod("Upgrade", new[] { typeof(int) }).Invoke(f, new object[] { v });
            }
            T Get<T>(string name) => (T)f.GetType().GetField(name, F).GetValue(f);
            Vector3 p = pose.GetColumn(3), s = pose.lossyScale; var q = pose.rotation;
            if (Get<bool>("alignPosition")) p = Vector3.zero;
            if (Get<bool>("alignRotation")) q = Quaternion.identity;
            if (Get<bool>("forceOneWorldScale")) { var w = twin.lossyScale; s = new Vector3(1 / w.x, 1 / w.y, 1 / w.z); }
            else if (Get<bool>("alignScale")) s = Vector3.one * Factor();
            pose = Matrix4x4.TRS(p, q, s);
            return true;

            float Factor()
            {
                if (!Get<bool>("autoScaleFactor")) return Get<float>("skinRewriteScalingFactor");
                if (!l.below) return 1;
                double k = Mathf.Abs(l.bone.lossyScale.x) / Mathf.Abs(l.to.lossyScale.x);
                if (!Get<bool>("scalingFactorPowersOf10Only")) return (float)k;
                k = Math.Log10(k);
                return (float)Math.Pow(10, k - Math.Floor(k) > 0.75 ? Math.Ceiling(k) : Math.Floor(k));
            }
        }
        catch (Exception) { return false; }   // a VRCFury this code can't read
    }

    // where the name rule put src: from the first bone upwards that has a namesake in your skeleton. null = nowhere
    internal string NamePath(Transform src)
    {
        string path = null;
        for (var x = src; x && x != root; x = x.parent)
        {
            path = path == null ? x.name : x.name + "/" + path;
            if (names.Contains(x.name)) return path;
        }
        return null;
    }

    // as PortalMergeArmature.SamePose, for a pose in bone's space
    internal static bool Same(Transform bone, Matrix4x4 pose)
    {
        var q = pose.rotation; var s = pose.lossyScale;
        return bone.TransformVector(pose.GetColumn(3)).magnitude <= 1e-4f
            && 2f * Mathf.Atan2(new Vector3(q.x, q.y, q.z).magnitude, Mathf.Abs(q.w)) * Mathf.Rad2Deg <= 0.01f
            && Mathf.Abs(s.x - 1) < 1e-4f && Mathf.Abs(s.y - 1) < 1e-4f && Mathf.Abs(s.z - 1) < 1e-4f;
    }
}
