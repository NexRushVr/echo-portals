using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

// Portal bodies are the renderers the installer put on one of the rig's frames (your meshes on FrameA, their copies on
// FrameB): the cut runs in the root bone's local space, and every Echo build step finds the bodies by that root bone.
// Other build tools can move them. Modular Avatar's Mesh Settings (bounds "Set" or "Set or Inherit") sets the root bone and
// bounds of every renderer under it in NDMF's pass (-11000), so an MA outfit, hair or ears was silently never cut.
// Echo records the frame-rooted renderers before any other tool runs (-999998). Right after NDMF (-10990, before VRCFury at
// -10000 and NDMF's optimizing phase at -1025) it puts back what the installer set (root bone, bounds, update when
// offscreen, a probe anchor that was cleared), so everything after sees the installed avatar, as on an avatar without MA.
// It checks again before Echo's first step (90) and at the bounds step (99900). Undoing Modular Avatar Mesh Settings is
// expected and logged; any other change, or a recorded renderer that is gone, is a WARNING in the build log and the check.
// Modular Avatar is found by type name, so this compiles and runs without it.
public static class PortalRootBones
{
    const string MeshSettingsType = "nadena.dev.modular_avatar.core.ModularAvatarMeshSettings";

    sealed class Body
    {
        public SkinnedMeshRenderer r;
        public string path, meshSettings;
        public Transform frame, probe;
        public Bounds bounds;
        public bool offscreen;
        public Mesh mesh; public bool boneless, editorOnly;
        public Transform[] bones;
        public Mesh beforeFury;
        public int slots;
    }

    static GameObject owner;
    static bool building, marked;
    // Optimizers may discard the empty marker after Record.
    static Transform buildRig;
    internal static bool Marked(Transform rig) => rig && (rig == buildRig ? marked : rig.Find(PortalBuilder.NoCloneCopies));
    static void ReadMarker(Transform rig)
    {
        buildRig = rig;
        marked = rig.Find(PortalBuilder.NoCloneCopies);
    }

    static readonly List<Body> bodies = new List<Body>();
    // wearer -> its copies in every copy container, paired once before any tool moves or renames anything
    static Dictionary<SkinnedMeshRenderer, List<SkinnedMeshRenderer>> recordedCopies;
    static readonly HashSet<SkinnedMeshRenderer> recordedWhole = new();
    internal static bool RecordedWhole(Transform root, SkinnedMeshRenderer s) => Current(root) && recordedWhole.Contains(s);

    // the meshes VRCFury bends for your plugs, the outfit bones they share with clothing, and how many plugs that covers
    // (read before Modular Avatar merges outfits and VRCFury replaces the plugs)
    static (HashSet<Renderer> meshes, HashSet<Transform> shared, int count) plugs;
    internal static (HashSet<Renderer> meshes, HashSet<Transform> shared, int count) Plugs(Transform root) => Current(root) ? plugs : default;

    // The objects of the SPS toys' meshes, read with the Planner's rule before VRCFury takes the plugs off. null = not read.
    static HashSet<Transform> toys;
    internal static HashSet<Transform> ToysBefore(Transform root) => Current(root) ? toys : null;

    // The bones of linked outfits (PortalOutfitLinks) that copied bones follow, read before VRCFury renames and moves them.
    // Empty for older installs, which build as before.
    // extra = v0.2.15 gave this bone no link of its own: it took your bone with that name, or the one of the outfit before.
    static readonly Dictionary<Transform, bool> outfitBones = new();
    // everything on the avatar then
    static readonly HashSet<Transform> before = new();
    internal static bool OutfitBone(Transform root, Transform bone, out bool extra)
    {
        extra = false;
        if (!Current(root) || outfitBones.Count == 0) return false;
        // VRCFury's new objects around a linked bone ("[VF..] Chest from Jacket", "Toggle From Jacket") go with that bone.
        while (!before.Contains(bone) && bone.childCount == 1) bone = bone.GetChild(0);
        return outfitBones.TryGetValue(bone, out extra);
    }

    // copies whose Echo face link (VRCFury BlendShape Link) finds their own wearer, decided once right before VRCFury runs
    static HashSet<SkinnedMeshRenderer> linkedCopies;
    // the mesh each portal body and copy had before any tool ran
    static readonly Dictionary<SkinnedMeshRenderer, Mesh> recordedMesh = new Dictionary<SkinnedMeshRenderer, Mesh>();

    static bool Current(Transform root) => owner && root && owner == root.gameObject && (building || Application.isPlaying);
    // the recorded pairs while this avatar builds (and in play mode afterwards, for the check); null otherwise
    public static Dictionary<SkinnedMeshRenderer, List<SkinnedMeshRenderer>> RecordedCopies(Transform root) => Current(root) ? recordedCopies : null;
    // the copies with a working face link in this build (null: not decided, outside a build or before -10990)
    public static HashSet<SkinnedMeshRenderer> LinkedCopies(Transform root) => Current(root) ? linkedCopies : null;
    // wearer and copy had the same mesh before any tool ran (as the installer made them)
    public static bool SameRecordedMesh(Transform root, SkinnedMeshRenderer wearer, SkinnedMeshRenderer copy) =>
        Current(root) && recordedMesh.TryGetValue(wearer, out var a) && recordedMesh.TryGetValue(copy, out var b) && a && a == b;
    internal static (Mesh mesh, Transform[] bones, Mesh beforeFury, int slots) Original(SkinnedMeshRenderer wearer)
    {
        var b = bodies.FirstOrDefault(x => x.r == wearer);
        return b == null ? default : (b.mesh, b.bones, b.beforeFury, b.slots);
    }
    static readonly List<string> notes = new List<string>();

    // what the last build of this avatar had to put back, or couldn't (for the play-mode check)
    public static IReadOnlyList<string> NotesFor(GameObject avatar) => owner && owner == avatar ? notes : (IReadOnlyList<string>)Array.Empty<string>();

    static bool IsFrame(Transform t, Transform rig) => t && rig && (t.name == "FrameA" || t.name == "FrameB") && t.IsChildOf(rig);
    static string P(Transform t, Transform root) => AnimationUtility.CalculateTransformPath(t, root);

    // the Modular Avatar Mesh Settings on this renderer or above it, if any (its path)
    static string MeshSettingsOn(Transform t, Transform root)
    {
        for (var x = t; x; x = x.parent)
        {
            if (x.GetComponents<MonoBehaviour>().Any(m => m && m.GetType().FullName == MeshSettingsType))
                return x == root ? "(avatar root)" : P(x, root);
            if (x == root) break;
        }
        return null;
    }

    internal static void BeginGuard(GameObject avatar)
    {
        ReadMarker(avatar.transform.Find(PortalBuilder.RigName));
        recordedCopies = null;
    }

    public static void Record(GameObject avatar)
    {
        PortalBuildClips.Begin(avatar);
        PortalRigid.Begin(avatar);
        owner = avatar; bodies.Clear(); notes.Clear(); recordedCopies = null; linkedCopies = null; recordedMesh.Clear(); building = false;
        var root = avatar.transform;
        var rig = root.Find(PortalBuilder.RigName);
        recordedWhole.Clear(); plugs = default; toys = null; outfitBones.Clear(); before.Clear();
        if (!rig) return;
        if (rig != buildRig) ReadMarker(rig);
        if (PortalCheck.AaoWarning(avatar) is string warning) notes.Add(warning);
        bool EditorOnly(Transform t) { for (var x = t; x && x != root; x = x.parent) if (x.CompareTag("EditorOnly") || PortalBuilder.DeletedDuringUpload(x)) return true; return false; }
        foreach (var r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!IsFrame(r.rootBone, rig))
            {
                if (!r.transform.IsChildOf(rig) && PortalBuilder.Whole(r)) recordedWhole.Add(r);
                continue;
            }
            var bones = r.bones;
            bodies.Add(new Body
            {
                r = r, path = P(r.transform, root), frame = r.rootBone, probe = r.probeAnchor, bounds = r.localBounds,
                offscreen = r.updateWhenOffscreen, mesh = r.sharedMesh, boneless = bones.Length == 0, bones = bones, slots = r.sharedMaterials.Length,
                meshSettings = MeshSettingsOn(r.transform, root), editorOnly = EditorOnly(r.transform),
            });
        }
        // pair every wearer with its copies now, while names and parents are as installed (by name; RecordedCopies is null)
        var wearers = bodies.Where(b => b.frame.name == "FrameA" && !b.r.transform.IsChildOf(rig)).Select(b => b.r).ToList();
        var containers = PortalExits.Copies(rig);
        recordedCopies = PortalBuilder.CopiesByWearer(containers, wearers, root);
        PortalMirror.ReadRest(rig, wearers);
        if (!marked)
        {
            var retired = PortalInstaller.RetirePuppets(rig, containers, recordedCopies);
            bodies.RemoveAll(b => retired.Contains(b.r)); // Enforce must not put the retired frames back
        }
        foreach (var b in bodies) recordedMesh[b.r] = b.mesh;
        building = true;
        if (PortalRigid.HasSelection(rig)) PortalRigid.Capture(rig);
        var orphans = OrphanCopies(avatar);
        if (orphans.Count > 0)
            Warn("WARNING: these copies have no portal body on your avatar any more, so their part of you is never cut: " +
                 string.Join("; ", orphans) + ". Remove Echo Portals from the avatar and install it again.");
        var added = PortalInstaller.NewParts(avatar, rig, planning: false);
        if (added.Count > 0)
            Warn("These parts need portal copies. " + string.Join(", ", added.Select(s => P(s.transform, root))) + ". " + PortalInstaller.OutfitHelp);
        var found = PortalBuilder.Plugs(root).Where(p => !p.transform.IsChildOf(rig) && !EditorOnly(p.transform) && !PortalBuilder.EchoPuppet(p.transform, root)).ToArray();
        var shared = PortalSps.SharedOutfitBones(root, found);
        if (shared.Count > 0) plugs = (PortalSps.PlugMeshes(found), shared, found.Length);
        foreach (var spot in rig.Cast<Transform>().Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.name, @"^Spot(A|B\d*|C[AB]\d+)$") && !t.GetComponent<VRC.SDK3.Dynamics.Constraint.Components.VRCParentConstraint>()))
            Warn($"WARNING: {spot.name} lost the constraint that puts its portal in your hand (Undo after Install can do that), so you can't place that portal. Remove Echo Portals from the avatar and install it again.");
        var anim = avatar.GetComponent<Animator>();
        var own = PortalInstaller.OwnOutfitBones(avatar);
        if (own != false && anim && anim.isHuman && anim.GetBoneTransform(HumanBodyBones.Hips) is Transform hips)
            try
            {
                var links = new PortalOutfitLinks(root, hips);
                var seen = new HashSet<string>();
                foreach (var t in PortalBoneParents.Followed(rig).Select(c => c.Sources[0].SourceTransform).Where(t => !t.IsChildOf(hips)).Distinct())
                    if (!PortalMergeArmature.Resolve(t, root, out _) && links.Resolve(t, out _, out _))
                        outfitBones[t] = links.NamePath(t) is string path && (path == t.name || !seen.Add(path)) && !PortalRigid.Carries(avatar, t);   // a ticked part on it always had its own links
                if (own == null && !outfitBones.ContainsValue(true)) outfitBones.Clear();   // the install record is missing: an old install normally has none of those links
                if (outfitBones.Count > 0) before.UnionWith(root.GetComponentsInChildren<Transform>(true));
            }
            catch (Exception e) { Debug.LogWarning("[Portal] Echo couldn't read the outfits' links: " + e.Message); }
        try
        {
            var toy = PortalBuilder.Toys(root, true);
            toys = new HashSet<Transform>(root.GetComponentsInChildren<Renderer>(true).Where(r => !r.transform.IsChildOf(rig)
                && !(r is SkinnedMeshRenderer s && !s.sharedMesh) && toy(r)).Select(r => r.transform));
        }
        catch (Exception e) { Debug.LogWarning("[Portal] Echo couldn't tell which meshes are SPS toys, so the check may list a toy: " + e.Message); }
    }

    internal static void RegisterLate(GameObject avatar, SkinnedMeshRenderer wearer, List<SkinnedMeshRenderer> copies)
    {
        if (!Current(avatar.transform) || recordedCopies == null) throw new InvalidOperationException("portal bodies weren't recorded for this build");
        recordedCopies.Add(wearer, copies);
        foreach (var r in copies.Prepend(wearer))
        {
            recordedMesh[r] = r.sharedMesh;
            bodies.Add(new Body { r = r, path = P(r.transform, avatar.transform), frame = r.rootBone, probe = r.probeAnchor,
                bounds = r.localBounds, offscreen = r.updateWhenOffscreen, mesh = r.sharedMesh });
        }
    }

    // Exit 1's copies that no wearer portal body (root bone FrameA) pairs with, and what their wearer's root bone is now.
    public static List<string> OrphanCopies(GameObject avatar)
    {
        var list = new List<string>();
        var root = avatar.transform;
        var rig = root.Find(PortalBuilder.RigName);
        var copyRoot = rig ? rig.Find("PortalB/Copy") : null;
        if (!copyRoot) return list;
        var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => !s.transform.IsChildOf(rig)).ToList();
        var wearers = skins.Where(s => IsFrame(s.rootBone, rig) && s.rootBone.name == "FrameA").ToList();
        var pairs = PortalBuilder.CopyPairs(copyRoot, wearers, root);
        var paired = new HashSet<SkinnedMeshRenderer>(pairs.Values);
        if (Current(root) && recordedCopies != null)
            paired.UnionWith(recordedCopies.Values.SelectMany(cs => cs)); // includes wearers merged during the build
        foreach (var c in copyRoot.Cast<Transform>().Select(PortalBuilder.CopySkin))
        {
            if (!c || paired.Contains(c)) continue;
            // the skin it was made for: same qualified name, else same name (rooted somewhere else now)
            var was = skins.Where(s => !wearers.Contains(s)).FirstOrDefault(s => PortalBuilder.QualifiedName(s.transform, root) == c.name)
                      ?? skins.Where(s => !wearers.Contains(s)).FirstOrDefault(s => s.name == c.name && s.sharedMesh == c.sharedMesh);
            // a portal body of that name that has no copy here (renamed or moved after install), or one that has its own copy
            var named = wearers.Where(s => c.name == s.name || c.name.StartsWith(s.name + " (", StringComparison.Ordinal)).ToList();
            var unpaired = named.FirstOrDefault(s => !pairs.ContainsKey(s));
            list.Add(was ? $"'{c.name}' (your '{P(was.transform, root)}' has root bone '{(was.rootBone ? was.rootBone.name : "none")}', not FrameA)"
                   : unpaired ? $"'{c.name}' (check the mesh on '{P(unpaired.transform, root)}')"
                   : named.Count > 0 ? $"'{c.name}' (the mesh it was made for is gone; or, if a parent was renamed, it was made for your '{P(named[0].transform, root)}', which now uses another copy of that name)"
                   : $"'{c.name}' (no mesh of that name found)");
        }
        return list;
    }

    // Put back what changed since Record. Returns the renderers it moved back and the ones that are gone.
    static (List<(Body b, string was)> moved, List<Body> lost) Enforce(GameObject avatar, bool keepPuppetFrames = false)
    {
        var moved = new List<(Body, string)>(); var lost = new List<Body>();
        if (!owner || owner != avatar) return (moved, lost);
        var rig = avatar.transform.Find(PortalBuilder.RigName);
        foreach (var b in bodies)
        {
            if (!b.r) { lost.Add(b); continue; }   // destroyed / merged by another tool
            bool rootBone = b.r.rootBone != b.frame;
            // Echo Easy can rebuild a recorded mesh on its own FrameA at 99450.
            if (rootBone && keepPuppetFrames && b.r.rootBone && b.r.rootBone.name == "FrameA" && OnPuppetFrame(b.r, avatar.transform))
                rootBone = false;
            // a cleared anchor would light the mesh at its root bone (the frame, metres away); an anchor set to another bone
            // (MA Mesh Settings, VRCFury's Anchor Override Fix) is the avatar's own lighting choice and stays
            bool probe = b.probe && !b.r.probeAnchor;
            // MA re-skins a mesh without bones to its old root bone (our frame): it would be drawn at the frame
            bool reskinned = b.boneless && b.r.bones.Any(x => x && rig && x.IsChildOf(rig));
            if (!rootBone && !probe && !reskinned) continue;
            var was = rootBone ? (b.r.rootBone ? $"root bone '{b.r.rootBone.name}'" : "no root bone") : probe ? "probe anchor cleared" : "skinned to the frame";
            if (reskinned) { b.r.bones = new Transform[0]; b.r.sharedMesh = b.mesh; }
            if (rootBone || reskinned) { b.r.rootBone = b.frame; b.r.localBounds = b.bounds; b.r.updateWhenOffscreen = b.offscreen; }
            if (probe) b.r.probeAnchor = b.probe;
            moved.Add((b, was));
        }
        bodies.RemoveAll(b => !b.r);   // name each lost renderer once
        return (moved, lost);
    }

    static void Warn(string message)
    {
        notes.Add(message);
        Debug.LogWarning("[Portal] " + message);
    }

    static void Lost(List<Body> lost, string when)
    {
        var tagged = lost.Where(b => b.editorOnly).ToList();
        if (tagged.Count > 0)
        {
            // You may wear a duplicate of a part you marked as a backup. If the duplicate has fewer copies, the backup's copies stay.
            // The clone's and full portaling's own meshes use FrameA too.
            var rig = owner ? owner.transform.Find(PortalBuilder.RigName) : null;
            bool Worn(Body b, int count) => bodies.Any(o => o.r && !o.editorOnly && o.frame && o.frame.name == "FrameA" && o.mesh == b.mesh &&
                !(rig && o.r.transform.IsChildOf(rig)) && !PortalInstaller.PuppetRow.IsMatch(o.path) && (!recordedCopies.TryGetValue(o.r, out var its) || its.Count < count));
            var copies = new HashSet<SkinnedMeshRenderer>();
            var hidden = new HashSet<Body>();
            if (recordedCopies != null)
                foreach (var b in tagged)
                {
                    if (!recordedCopies.TryGetValue(b.r, out var cs) || cs.Count == 0 || Worn(b, cs.Count)) continue;
                    hidden.Add(b);
                    copies.UnionWith(cs.Where(c => c));
                    recordedCopies.Remove(b.r);
                }
            if (rig) PortalInstaller.RetireCopies(rig, copies);
            bodies.RemoveAll(b => copies.Contains(b.r));   // Enforce must not put the hidden copies' frames back
            const string reason = "WARNING: The build removed these parts because they are marked EditorOnly or Delete During Upload. ";
            if (hidden.Count > 0) Warn(reason + string.Join(", ", hidden.Select(b => b.path)) + ". Their portal copies are hidden too. Remove the mark to keep them.");
            var backups = tagged.Where(b => !hidden.Contains(b)).ToList();
            if (backups.Count > 0) Warn(reason + string.Join(", ", backups.Select(b => b.path)) + ". Remove the mark to keep them.");
        }
        // Echo Easy rebuilds some of its clones' meshes during the build. They aren't yours.
        var other = lost.Where(b => !b.editorOnly && !PortalInstaller.PuppetRow.IsMatch(b.path)).ToList();
        if (other.Count > 0)
            Warn($"WARNING: Another tool removed or merged these parts {when}. {string.Join(", ", other.Select(b => b.path))}. Turn off mesh merging for them.");
    }

    // the build is over (PortalLog.End: the last build callback, or an Echo step that stopped it): the recorded pairs are
    // for this build (and the play-mode check) only; edits outside a build pair copies by name again
    public static void EndBuild() { building = false; buildRig = null; }

    // right after NDMF (Modular Avatar runs there)
    public static void AfterNdmf(GameObject avatar)
    {
        var (moved, lost) = Enforce(avatar);
        foreach (var b in bodies) if (b.r) b.beforeFury = b.r.sharedMesh;
        var ma = moved.Where(m => m.b.meshSettings != null).ToList();
        if (ma.Count > 0)
        {
            var line = $"root bones: {ma.Count} portal renderers put back on Echo's frame after Modular Avatar Mesh Settings " +
                       $"({string.Join(", ", ma.Select(m => m.b.meshSettings).Distinct())}) moved them; their portal bounds are set at the end: " +
                       string.Join(", ", ma.Select(m => $"{m.b.path} ({m.was})"));
            notes.Add(line);
            Debug.Log("[Portal] " + line);
        }
        var other = moved.Where(m => m.b.meshSettings == null).ToList();
        if (other.Count > 0)
            Warn("WARNING: during NDMF (before VRCFury) something other than Modular Avatar Mesh Settings changed these portal " +
                 "renderers; Echo put its frame back: " + string.Join(", ", other.Select(m => $"{m.b.path} ({m.was})")));
        Lost(lost, "during NDMF (before VRCFury)");
    }

    // Right before VRCFury, on the hierarchy it will see: which copies have a face link that finds their own wearer
    // (VRCFury's BlendShape Link takes the shortest path of that name, PortalBuilder.LinkFindsOtherSkin). The mirror
    // (99800) copies the wearer's blendshape animations to every other copy. A link of Echo's that would find another
    // mesh or the copy itself (an older install, or a rename or move since installing) is emptied for this build.
    public static void DecideLinks(GameObject avatar)
    {
        if (!owner || owner != avatar || recordedCopies == null) return;
        var root = avatar.transform;
        var rig = root.Find(PortalBuilder.RigName);
        var wearerOf = new Dictionary<SkinnedMeshRenderer, SkinnedMeshRenderer>();
        foreach (var kv in recordedCopies) if (kv.Key) foreach (var c in kv.Value) if (c) wearerOf[c] = kv.Key;
        var works = new Dictionary<SkinnedMeshRenderer, bool>();
        bool Works(SkinnedMeshRenderer w) => works.TryGetValue(w, out var ok) ? ok : works[w] = !PortalBuilder.LinkFindsOtherSkin(w, root, rig);
        var linked = new HashSet<SkinnedMeshRenderer>();
        var dropped = new List<string>();
        foreach (var copyRoot in PortalExits.Copies(rig))
        {
            var broken = new List<SkinnedMeshRenderer>();
            foreach (var (_, baseName, skins) in PortalGuides.Links(copyRoot))
                foreach (var s in skins)
                {
                    if (!s || !wearerOf.TryGetValue(s, out var w) || !w) continue;   // not a copy Echo paired: left as it is
                    if (w.name == baseName && Works(w)) linked.Add(s);
                    else broken.Add(s);
                }
            if (broken.Count == 0) continue;
            PortalGuides.Unlink(copyRoot, broken, false);
            dropped.AddRange(broken.Select(s => P(s.transform, root)));
        }
        linkedCopies = linked;
        if (dropped.Count > 0)
        {
            var line = $"face links: {dropped.Count} of Echo's links would find another mesh of that name or the copy itself, so " +
                       "this build leaves them out and copies the wearer's blendshape animations instead (reinstall to clean them up): " +
                       string.Join(", ", dropped);
            notes.Add(line);
            Debug.Log("[Portal] " + line);
        }
    }

    // later checks: nothing should move them any more
    public static void Verify(GameObject avatar, string when, bool keepPuppetFrames = false)
    {
        var (moved, lost) = Enforce(avatar, keepPuppetFrames);
        if (moved.Count > 0)
            Warn($"WARNING: {when}, something changed these portal renderers again; Echo put its frame back: " +
                 string.Join(", ", moved.Select(m => $"{m.b.path} ({m.was})")));
        Lost(lost, when);
    }

    // Both Echo Easy's copied FrameA and our final frame live inside the mesh's own Puppet.
    static bool OnPuppetFrame(SkinnedMeshRenderer skin, Transform root) =>
        skin.rootBone && PortalBuilder.EchoPuppet(skin.transform, root) is Transform puppet && skin.rootBone.IsChildOf(puppet);

    // Renderers outside the rig that wear a cut portal material but aren't portal bodies (for the check).
    public static List<string> CutButNotBodies(GameObject avatar)
    {
        var root = avatar.transform;
        var rig = root.Find(PortalBuilder.RigName);
        if (!rig) return new List<string>();
        return root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(s => !s.transform.IsChildOf(rig) && !(IsFrame(s.rootBone, rig) && s.rootBone.name == "FrameA")
                        && s.sharedMaterials.Any(m => m && PortalShaders.Cut(m) != null) && !OnPuppetFrame(s, root))
            .Select(s => $"{P(s.transform, root)} (root bone '{(s.rootBone ? s.rootBone.name : "none")}')").ToList();
    }
}

// before VRCFury, NDMF (Modular Avatar) and any optimizer: which renderers are portal bodies
public sealed class PortalRootBonesRecord : IVRCSDKPreprocessAvatarCallback
{
    public int callbackOrder => -999998;   // after the build log (-1000000) and the pre-check (-999999)
    public bool OnPreprocessAvatar(GameObject avatar)
    {
        var rig = avatar.transform.Find(PortalBuilder.RigName);
        if (!rig) return true;
        if (rig.localScale != Vector3.one)
        {
            // the frames, the copies and the cut all scale with the avatar; the rig's own scale would move them apart
            Debug.LogWarning($"[Portal] The '{rig.name}' object is scaled in your scene. This build uses scale 1. To change the rings, use Size in the menu.");
            rig.localScale = Vector3.one;
        }
        try { PortalInstaller.RestoreWhole(avatar, rig); }
        catch (Exception e) { PortalLog.Failed("restoring rigid parts", e); return false; }
        try { PortalRootBones.Record(avatar); }
        catch (Exception e) { Debug.LogWarning("[Portal] WARNING: couldn't record the portal renderers: " + e.Message); }
        try { PortalInstaller.MatchMaterialReferences(avatar); }
        catch (Exception e) { Debug.LogWarning("[Portal] Check your material switches in Play Mode. Echo couldn't match them: " + e.Message); }
        return true;
    }
}

// right after NDMF's main pass (-11000: Modular Avatar), before VRCFury (-10000)
public sealed class PortalRootBonesAfterNdmf : IVRCSDKPreprocessAvatarCallback
{
    public int callbackOrder => -10990;
    public bool OnPreprocessAvatar(GameObject avatar)
    {
        if (!avatar.transform.Find(PortalBuilder.RigName)) return true;
        try { PortalRootBones.AfterNdmf(avatar); }
        catch (Exception e) { Debug.LogWarning("[Portal] WARNING: couldn't check the portal renderers after NDMF: " + e.Message); }
        try { PortalSize.RebindForBuild(avatar); }
        catch (Exception e) { Debug.LogWarning("[Portal] Check Size and Full portaling in Play Mode. Echo couldn't update the outfit paths: " + e.Message); }
        // without a decision the mirror decides by name at 99800, as before
        try { PortalRootBones.DecideLinks(avatar); }
        catch (Exception e) { Debug.LogWarning("[Portal] WARNING: couldn't check the face links: " + e.Message); }
        return true;
    }
}
