using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

// Echo Portals: one-click install / remove on any humanoid avatar.
// Install records everything it changes outside its own rig (renderer materials / root bones / bounds, Full Controller
// controllers) in <work>/install-record.json, so Remove puts the avatar back exactly as it was.
public static class PortalInstaller
{
    public const string WorkRoot = PortalPaths.Generated;

    [Serializable] class SkinRecord { public string path, mesh; public string[] mats; public string rootBone; public string probe; public bool explicitAnchors, rootIsAvatar, probeIsAvatar; public bool offscreen; public Vector3 boundsCenter, boundsSize; }
    [Serializable] class ControllerRecord { public string path; public int component; public int slot; public string controller; }
    [Serializable] internal sealed class Rest { public string path; public bool active, enabled; }
    [Serializable] class InstallRecord
    {
        public string avatar, installId;
        public List<SkinRecord> skins = new();
        public List<ControllerRecord> controllers = new();
        public List<Rest> resting = new();
        public int outfitBones;   // 1 = the copied bones of linked outfits are where VRCFury puts the outfits' bones (PortalOutfitLinks)
    }

    static GameObject Selected()
    {
        var go = Selection.activeGameObject;
        var d = go ? go.GetComponentInParent<VRCAvatarDescriptor>(true) : null;
        return d ? d.gameObject : null;
    }

    // VRCFury consumes the toggle and replaces materials before step 90. Keep the validated
    // snapshot on that build object only, including for the later rest pose and play mode check.
    sealed class Snapshot
    {
        public string work, problem, plannerKey;
        public InstallRecord record;
        public bool strict, renamed, fromMaterials, untraced;
        public HashSet<string> materialFolders;
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameObject, Snapshot> builds = new();

    internal static void BeginBuild(GameObject avatar)
    {
        PortalRootBones.BeginGuard(avatar);
        builds.Remove(avatar);
        var snapshot = Read(avatar);
        builds.Add(avatar, snapshot);
        if (snapshot.problem != null)
            Debug.LogWarning("[Echo Portals] " + snapshot.problem + " This build uses the older lookup rules.", avatar);
        try { if (snapshot.strict && PortalGuard.Repairable(avatar)) RetireMissing(avatar); }
        catch (Exception e) { Debug.LogWarning("[Portal] Couldn't check old outfit copies. " + e.Message); }
        try { snapshot.plannerKey = PortalPlanner.SourceKey(avatar); }
        catch (Exception e) { Debug.LogWarning("[Echo Portals] Couldn't identify this build for Planner. " + e.Message); }
    }

    internal static bool PublicCopies(Transform root) => builds.TryGetValue(root.gameObject, out var build) && !build.strict;

    internal static string PlannerKey(GameObject avatar) => builds.TryGetValue(avatar, out var build) ? build.plannerKey : null;

    static string GeneratedFolder(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith(WorkRoot + "/", StringComparison.Ordinal)) return null;
        int end = path.IndexOf('/', WorkRoot.Length + 1);
        return end < 0 ? null : path.Substring(0, end);
    }

    internal static bool HasId(string folder) => folder != null && Regex.IsMatch(folder, @"/EP-[0-9a-f]{32}$");

    public static string WorkFolder(GameObject root) =>
        builds.TryGetValue(root, out var build) ? build.work : ResolveFolder(root, out _);

    internal static string RefreshFolder(GameObject root)
    {
        var work = ResolveFolder(root, out _, requireReference: true);
        return HasId(work) && IdFolder(root) != work ? null : work;
    }

    static string ResolveFolder(GameObject root, out bool conflict, bool requireReference = false)
    {
        conflict = false;
        var rig = root.transform.Find(PortalBuilder.RigName);
        if (!rig) return null;
        // Different Clips generations are fine. Cross-check the install IDs of
        // independent rig references before trusting any one override.
        var refs = new List<string>();
        void Add(UnityEngine.Object asset)
        {
            if (asset && GeneratedFolder(AssetDatabase.GetAssetPath(asset)) is string folder) refs.Add(folder);
        }
        foreach (var (host, _, clip) in PortalMenu.Clips(rig.gameObject))
            if (clip && (System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(clip)) is "PortalOn.anim" or "Size.anim" or "Reach.anim"
                || PortalMenu.FuryName(host) is "Portal/Portal On" or "Portal/Size" or "Portal/Reach")) Add(clip);
        foreach (var x in FullControllers(rig.gameObject))
            if (x.comp.transform == rig && x.ctrl && System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(x.ctrl)) is "CloneView.controller" or "FullPortal.controller") Add(x.ctrl);
        if (refs.Count < 2)
        {
            var materials = PortalExits.Copies(rig).SelectMany(c => c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                .Concat(PortalBuilder.Wearers(root.transform, rig)).SelectMany(s => s.sharedMaterials)
                .Where(m => m && AssetDatabase.GetAssetPath(m).Contains("/Mats/")).Distinct();
            foreach (var m in materials) Add(m);
        }
        if (refs.Any(HasId))
        {
            conflict = refs.Distinct().Skip(1).Any();
            return conflict ? null : refs[0]; // Never fall back to a same-named avatar for an ID install.
        }
        return refs.FirstOrDefault() ?? (requireReference ? null : $"{WorkRoot}/{Safe(root.name)}");
    }

    internal static void Message(string text)
    {
        if (Application.isBatchMode) Debug.Log("[Echo Portals] " + text);
        else EditorUtility.DisplayDialog("Echo Portals", Short(text), "OK");
    }

    internal static bool Ask(string text, string yes) => EditorUtility.DisplayDialog("Echo Portals", Short(text), yes, "Cancel");

    // Unity makes the window as tall as the text: with a long list the buttons would sit below the screen.
    static string Short(string text)
    {
        const int most = 24, longest = 300;
        var lines = text.Split('\n');
        var shown = lines.Take(most).Select(l => l.Length > longest ? l.Substring(0, longest) + "..." : l).ToList();
        if (lines.Length > most) shown.Add($"... and {lines.Length - most} more lines.");
        if (lines.Length > most || lines.Any(l => l.Length > longest))
        {
            Debug.Log("[Echo Portals] " + text);
            shown.Add("The Console shows the full list.");
        }
        return string.Join("\n", shown);
    }

    [MenuItem("Tools/Echo Portals/Install on selected avatar")]
    static void InstallMenu()
    {
        var root = Selected();
        if (!root) { Message("Select your avatar (the object with the VRC Avatar Descriptor) first."); return; }
        try
        {
            var report = InstallOrSay(root);
            Debug.Log(report);
            var warnings = string.Join("\n\n", report.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("WARNING")));
            Message("Installed. Menu: Portal." + (warnings.Length > 0 ? "\n\n" + warnings : ""));
        }
        catch (Exception e) { Debug.LogError("[Echo Portals] " + e); Message(e.Message); }
    }

    [MenuItem("Tools/Echo Portals/Remove from selected avatar")]
    static void RemoveMenu()
    {
        var root = Selected();
        if (!root) { Message("Select the avatar first."); return; }
        var result = Remove(root);
        Debug.Log(result);
        if (!Application.isBatchMode) Message(result);
    }

    internal static string EditProblem(Transform rig)
    {
        if (!rig) return null;
        if (PrefabUtility.IsPartOfPrefabInstance(rig) && !PrefabUtility.IsAddedGameObjectOverride(rig.gameObject))
            return "This avatar gets its portals from a base prefab. Open the base prefab in Prefab Mode to change the layout. This affects all its instances.";
        return EditorUtility.IsPersistent(rig) ? "Open the avatar in Prefab Mode to change its portals." : null;
    }

    static bool ExplainPrefab(Transform rig)
    {
        var problem = EditProblem(rig);
        if (problem == null) return false;
        Message(problem);
        return true;
    }

    [MenuItem("Tools/Echo Portals/Add another orange exit")]
    static void AddExitMenu()
    {
        var root = Selected();
        var rig = root ? root.transform.Find(PortalBuilder.RigName) : null;
        if (!rig) { Message("Select an avatar that has Echo Portals installed."); return; }
        if (ExplainPrefab(rig)) return;
        int n = PortalExits.All(rig).Count + 1;
        if (n > PortalExits.Max) { Message($"{PortalExits.Max} orange exits is the most (each one is a full body copy)."); return; }
        if (PortalExits.BodyCopies(rig) + 1 > PortalExits.MaxCopies) { Message($"No room: {PortalExits.MaxCopies} body copies in all is the most (each orange exit is one, the clone is two, full portaling is one). {PortalPlanner.MenuPath} shows what fits."); return; }
        try { var f = PortalPlanner.Folders(root, rig); Debug.Log("[Echo Portals] " + PortalExits.Add(root, n, f.clips, f.mats, f.swaps)); Message($"Orange exit {n} added. Turn on Portal > Exit {n}, then use Portal > Place B{n} (left hand)."); }
        catch (Exception e) { Debug.LogError("[Echo Portals] " + e); Message(e.Message); }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
    }

    [MenuItem("Tools/Echo Portals/Add a clone with its own portals")]
    static void AddCloneMenu()
    {
        var root = Selected();
        var rig = root ? root.transform.Find(PortalBuilder.RigName) : null;
        if (!rig) { Message("Select an avatar that has Echo Portals installed."); return; }
        if (ExplainPrefab(rig)) return;
        if (rig.Find("Clone1")) { Message($"{PortalClone.Max} clone is the most (each one is two full body copies)."); return; }
        if (PortalExits.BodyCopies(rig) + 2 > PortalExits.MaxCopies) { Message($"No room: {PortalExits.MaxCopies} body copies in all is the most (each orange exit is one, the clone is two, full portaling is one). Use {PortalPlanner.MenuPath} to drop an orange exit first."); return; }
        try { var f = PortalPlanner.Folders(root, rig); Debug.Log("[Echo Portals] " + PortalClone.Add(root, 1, f.clips, f.mats, f.swaps)); Message("Clone added. Menu: Portal > Clone 1."); }
        catch (Exception e) { Debug.LogError("[Echo Portals] " + e); Message(e.Message); }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
    }

    [MenuItem("Tools/Echo Portals/Add full portaling (the way back too)")]
    static void AddFullMenu()
    {
        var root = Selected();
        var rig = root ? root.transform.Find(PortalBuilder.RigName) : null;
        if (!rig) { Message("Select an avatar that has Echo Portals installed."); return; }
        if (ExplainPrefab(rig)) return;
        if (PortalFull.Installed(rig)) { Message("Full portaling is already on this avatar."); return; }
        if (PortalExits.BodyCopies(rig) + 1 > PortalExits.MaxCopies) { Message($"No room: {PortalExits.MaxCopies} body copies in all is the most (each orange exit is one, the clone is two, full portaling is one). Use {PortalPlanner.MenuPath} to drop an orange exit first."); return; }
        try { var f = PortalPlanner.Folders(root, rig); Debug.Log("[Echo Portals] " + PortalFull.Add(root, f.clips, f.mats, f.swaps)); Message("Full portaling added. Menu: Portal > Full portaling.\nOne ring at a time: while something of yours is in orange, blue doesn't cut you."); }
        catch (Exception e) { Debug.LogError("[Echo Portals] " + e); Message(e.Message); }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
    }

    [MenuItem("Tools/Echo Portals/Check selected avatar (play mode)")]
    static void CheckMenu()
    {
        var root = Selected();
        if (!root || !EditorApplication.isPlaying)
        {
            var warning = root && root.transform.Find(PortalBuilder.RigName) ? PortalCheck.AaoWarning(root) : null;
            Message((warning != null ? warning + "\n\n" : "") + "Enter play mode (so VRCFury builds the avatar), then select it.");
            return;
        }
        Debug.Log("[Echo Portals] check\n" + PortalCheck.Run(root));
    }

    // bones the rig, the hand placement and the window use
    static readonly HumanBodyBones[] Needed =
    {
        HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal,
        HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal,
    };
    // the palm's direction: the little finger, or the ring finger on hands without one
    static readonly (HumanBodyBones little, HumanBodyBones ring)[] Outer =
    {
        (HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftRingProximal), (HumanBodyBones.RightLittleProximal, HumanBodyBones.RightRingProximal),
    };

    internal static string InstallOrSay(GameObject root)
    {
        if (root.transform.Find(PortalBuilder.RigName)) return Install(root);   // refuses: it's already there
        try { return Install(root); }
        catch (Exception e) when (root.transform.Find(PortalBuilder.RigName))
        {
            throw new InvalidOperationException("Install stopped halfway. Remove Echo Portals from the avatar before you try again.\n\n" + e.Message, e);
        }
    }

    public static string Install(GameObject root)
    {
        var anim = root.GetComponent<Animator>();
        if (!anim || !anim.isHuman) throw new Exception("the avatar needs a humanoid Animator");
        if (Type.GetType("VF.Model.VRCFury, VRCFury") == null) throw new Exception("VRCFury isn't installed in this project");
        if (root.transform.Find(PortalBuilder.RigName)) throw new Exception("Echo Portals is already installed on this avatar");
        var missing = Needed.Concat(Outer.Where(o => !anim.GetBoneTransform(o.ring)).Select(o => o.little)).Where(b => !anim.GetBoneTransform(b)).ToArray();
        if (missing.Length > 0) throw new Exception("the avatar's humanoid rig needs these bones mapped (Rig tab of the model's import settings): " + string.Join(", ", missing));
        // a Poiyomi body that 0.2.5 and older cut but Thry can't lock: refuse before anything changes (never leave it uncut in silence)
        // (only skins the builder can make portal bodies: not EditorOnly, not without a mesh, not SPS toys)
        var cant = PortalBuilder.BodySkins(root).SelectMany(s => s.sharedMaterials).Where(m => m).Distinct()
            .Select(PortalPoiyomi.CantLock).Where(w => w != null).ToList();
        if (cant.Count > 0) throw new Exception(string.Join("; ", cant.Take(6)) + (cant.Count > 6 ? $" (+{cant.Count - 6} more)" : ""));
        PortalThry.ValidateIfPresent();
        var id = "EP-" + Guid.NewGuid().ToString("N");
        var work = $"{WorkRoot}/{id}";
        if (System.IO.Directory.Exists(work) || AssetDatabase.IsValidFolder(work))
            throw new InvalidOperationException("This folder is already in use. Try Install again.");
        var record = new InstallRecord { avatar = root.name, installId = id, outfitBones = 1 };

        foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // Capture the same two switches the builder copies.
            var path = AnimationUtility.CalculateTransformPath(s.transform, root.transform);
            record.resting.Add(new Rest {
                path = path, active = s.gameObject.activeSelf,
                enabled = s.enabled && PortalBuilder.ActiveUnder(s.transform.parent, root.transform)
            });
            record.skins.Add(new SkinRecord
            {
                path = path,
                mesh = Ref(s.sharedMesh), mats = s.sharedMaterials.Select(Ref).ToArray(),
                rootBone = s.rootBone ? AnimationUtility.CalculateTransformPath(s.rootBone, root.transform) : null,
                explicitAnchors = true, rootIsAvatar = s.rootBone == root.transform, probeIsAvatar = s.probeAnchor == root.transform,
                probe = s.probeAnchor ? AnimationUtility.CalculateTransformPath(s.probeAnchor, root.transform) : null,
                offscreen = s.updateWhenOffscreen, boundsCenter = s.localBounds.center, boundsSize = s.localBounds.size,
            });
        }
        foreach (var (comp, index, slot, ctrl) in FullControllers(root))
            record.controllers.Add(new ControllerRecord { path = AnimationUtility.CalculateTransformPath(comp.transform, root.transform), component = index, slot = slot, controller = Ref(ctrl) });
        Save(work, record);   // saved first: a failed install can still be removed

        var log = new System.Text.StringBuilder();
        log.AppendLine(PortalBuilder.Build(root, work + "/Mats"));
        log.AppendLine(PortalMenu.Add(root, work + "/Clips"));
        log.AppendLine(PortalGuides.ArrowsToggle(root, work + "/Clips"));
        log.AppendLine(PortalPlacement.Apply(root, 0.12f, work + "/Clips"));
        log.AppendLine(PortalWindow.Build(root, clipFolder: work + "/Clips"));
        log.AppendLine(PortalCloneView.Build(root, work + "/Clips"));
        log.AppendLine(PortalDirection.Apply(root, work + "/Clips"));
        log.AppendLine(PortalSize.Apply(root, work + "/Clips"));
        foreach (var skin in PortalBuilder.Wearers(root.transform, root.transform.Find(PortalBuilder.RigName)))
            if (PrefabUtility.IsPartOfPrefabInstance(skin)) PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
        EditorUtility.SetDirty(root);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        foreach (var w in log.ToString().Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("WARNING"))) Debug.LogWarning("[Echo Portals] " + w);
        return "[Echo Portals] installed on " + root.name + "\n" + log;
    }

    internal static bool GeneratedMaterial(Material m)
    {
        if (!m) return false;
        var file = AssetDatabase.GetAssetPath(m);
        return file.StartsWith(WorkRoot + "/", StringComparison.OrdinalIgnoreCase) ||
               file.StartsWith(PortalPaths.BuildCache + "/", StringComparison.OrdinalIgnoreCase);
    }

    static (Transform bone, Transform probe) Anchors(Transform root, SkinnedMeshRenderer s, SkinRecord r)
    {
        // Old JSON wrote both null and the avatar root as "". Only trust a matching prefab source.
        var source = r.explicitAnchors ? null : PrefabUtility.GetCorrespondingObjectFromSource(s);
        var original = source ? PrefabUtility.GetCorrespondingObjectFromSource(root) : null;
        Transform Resolve(string path, bool avatar, Transform prefab) => !string.IsNullOrEmpty(path) ? root.Find(path)
            : avatar || original && prefab == original ? root : null;
        return (Resolve(r.rootBone, r.rootIsAvatar, source ? source.rootBone : null),
                Resolve(r.probe, r.probeIsAvatar, source ? source.probeAnchor : null));
    }

    // For a build: the original only where the slot still has Echo's install copy (its exit copy has the same name).
    // A material you set later stays, also a duplicate of Echo's.
    static Material[] BuildMaterials(Transform root, SkinnedMeshRenderer s, SkinRecord r, List<(Transform container, SkinnedMeshRenderer wearer, SkinnedMeshRenderer copy)> copies)
    {
        var mats = s.sharedMaterials;
        var paired = copies.Where(c => c.wearer == s).Select(c => c.copy.sharedMaterials).ToList();
        var folder = (IdFolder(root.gameObject) ?? WorkRoot) + "/";
        bool Installed(int i) => !mats[i] || AssetDatabase.GetAssetPath(mats[i]).StartsWith(folder, StringComparison.Ordinal) &&
            (paired.Count == 0 || paired.Any(c => i < c.Length && c[i] && c[i].name == mats[i].name));
        for (int i = 0; i < mats.Length && i < (r?.mats?.Length ?? 0); i++)
            if (Installed(i) && Load<Material>(r.mats[i]) is Material saved && saved) mats[i] = saved;
        return mats;
    }

    // keepYours: a material you set after installing stays (not Echo's, and not a copy of Echo's)
    static Material[] Materials(Material[] mats, SkinRecord r, List<string> missing, bool keepYours)
    {
        if (r?.mats == null) return mats;
        if (mats.Length < r.mats.Length) Array.Resize(ref mats, r.mats.Length);
        for (int i = 0; i < r.mats.Length; i++)
        {
            if (keepYours && mats[i] && !GeneratedMaterial(mats[i]) && PortalShaders.Cut(mats[i]) == null) continue;
            var saved = Load<Material>(r.mats[i]);
            if (saved) mats[i] = saved;
            else if (!string.IsNullOrEmpty(r.mats[i]))
            {
                var hint = mats[i];
                var name = hint ? System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(hint)) : "";
                missing.Add($"{r.path} material {i + 1} ({name} {r.mats[i]})");
            }
        }
        return mats;
    }

    static void Restore(Transform root, SkinnedMeshRenderer s, SkinRecord r, Material[] mats)
    {
        (s.rootBone, s.probeAnchor) = Anchors(root, s, r);
        s.updateWhenOffscreen = r.offscreen; s.localBounds = new Bounds(r.boundsCenter, r.boundsSize);
        s.sharedMaterials = mats;
    }

    static bool CopyName(string path, string name)
    {
        if (string.IsNullOrEmpty(path)) return false;
        int i = path.LastIndexOf('/');
        var leaf = path.Substring(i + 1);
        return name == leaf || name == $"{leaf} ({(i < 0 ? "root" : path.Substring(0, i).Replace("/", " - "))})";
    }

    // The avatar's own record first. Its toggle clip only helps after a rename (avatars can share clips).
    static string RecordFile(GameObject avatar)
    {
        var file = $"{WorkRoot}/{Safe(avatar.name.Replace("(Clone)", "").Trim())}/install-record.json";
        var on = System.IO.File.Exists(file) ? null : PortalMenu.ToggleClip(avatar, "Portal/Portal On");
        return on ? System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(on))) + "/install-record.json" : file;
    }

    static Snapshot Read(GameObject avatar, bool removing = false)
    {
        if (!removing && builds.TryGetValue(avatar, out var build)) return build;
        var info = new Snapshot();
        try
        {
            var work = ResolveFolder(avatar, out bool conflict);
            if (removing && !avatar.transform.Find(PortalBuilder.RigName))
            {
                // Use the public name lookup first. Borrowed materials can only suggest a record.
                // A record from before a reinstall is still there by name, so an ID install the avatar wears goes first.
                work = $"{WorkRoot}/{Safe(avatar.name)}";
                var folders = avatar.GetComponentsInChildren<Renderer>(true).SelectMany(s => s.sharedMaterials).Where(m => m).Distinct()
                    .Select(m => AssetDatabase.GetAssetPath(m)).Concat(FullControllers(avatar).Where(x => x.ctrl).Select(x => AssetDatabase.GetAssetPath(x.ctrl)))
                    .Select(GeneratedFolder).Where(f => f != null).Distinct().ToList();
                info.untraced = !folders.Contains(work);   // nothing of that install left on the avatar: already removed?
                if (!System.IO.File.Exists(work + "/install-record.json") || !folders.Contains(work) && folders.Any(HasId))
                {
                    if (folders.Count != 1)
                    {
                        info.problem = folders.Count == 0 ? "Can't find an install record by name or materials."
                            : "The materials point to different installs. For an older install, give the avatar its original name. Otherwise bring Portal back from a backup.";
                        return info;
                    }
                    info.fromMaterials = true;
                    work = folders[0];
                }
            }
            if (conflict) info.problem = "The portal files point to different installs.";
            else if (HasId(work) || removing)
            {
                bool strict = HasId(work);
                info.work = strict || info.fromMaterials ? work : $"{WorkRoot}/{Safe(avatar.name)}";
                var file = info.work + "/install-record.json";
                if (!System.IO.File.Exists(file))
                {
                    info.renamed = !strict && work != info.work && System.IO.File.Exists(work + "/install-record.json");
                    info.problem = info.renamed
                        ? $"This older install used '{System.IO.Path.GetFileName(work)}'. Give the avatar its original name before removing Echo."
                        : "The install record is missing.";
                }
                else
                {
                    var record = JsonUtility.FromJson<InstallRecord>(System.IO.File.ReadAllText(file));
                    if (record?.skins == null || record.skins.Count == 0 && record.controllers?.Count == 0 || record.skins.Any(s => s?.path == null || s.mats == null)
                        || record.controllers == null || record.controllers.Any(c => c?.path == null)) throw new FormatException();
                    if (strict ? work == WorkRoot + "/" + record.installId : string.IsNullOrEmpty(record.installId))
                    {
                        info.record = record;
                        info.strict = strict;
                        return info;
                    }
                    info.problem = "The install record doesn't match this avatar.";
                }
            }
        }
        catch (Exception) { info.problem = "Can't read the install record."; }
        if (removing) return info;

        // A build can still use the public lookup if the ID or controller rows broke.
        try
        {
            var file = RecordFile(avatar);
            info.work = System.IO.Path.GetDirectoryName(file).Replace('\\', '/');
            if (System.IO.File.Exists(file))
            {
                var record = JsonUtility.FromJson<InstallRecord>(System.IO.File.ReadAllText(file));
                if (string.IsNullOrEmpty(record?.installId) || info.work == WorkRoot + "/" + record.installId && info.work == ResolveFolder(avatar, out _))
                    info.record = record;
            }
        }
        catch (Exception) { } // Other lookups still run without a whole-part record.
        return info;
    }

    internal static bool? OwnOutfitBones(GameObject avatar) => Read(avatar).record is { } r ? r.outfitBones > 0 : (bool?)null;   // null = no record

    internal static List<Rest> Resting(GameObject avatar) =>
        Read(avatar) is { problem: null } info ? info.record?.resting : null;

    internal static Dictionary<string, string> RecordedRootBones(GameObject avatar)
    {
        if (!builds.TryGetValue(avatar, out var build) || !build.strict) return PortalLegacy.RecordedRootBones(avatar);
        return build.record.skins.Where(s => !string.IsNullOrEmpty(s.rootBone))
            .GroupBy(s => s.path).ToDictionary(g => g.Key, g => g.First().rootBone);
    }

    internal static string UpgradeProblem(GameObject avatar) => Read(avatar).problem;
    internal static string IdFolder(GameObject avatar) => Read(avatar) is { strict: true } info ? info.work : null;

    internal static void RememberFolders(GameObject avatar, HashSet<string> folders)
    {
        if (builds.TryGetValue(avatar, out var build) && build.strict) build.materialFolders = folders;
    }

    internal static HashSet<string> MaterialFolders(GameObject avatar) =>
        builds.TryGetValue(avatar, out var build) ? build.materialFolders : null;

    static List<SkinRecord> SkinRecords(GameObject avatar) => Read(avatar).record?.skins ?? new List<SkinRecord>();

    // Exit slots retain the recorded order when the wearer exchanges materials.
    // Refresh creates a private subfolder for each new variant, preserving the filename.
    static Dictionary<string, string> ExitSources(string folder, SkinnedMeshRenderer exit, SkinRecord row)
    {
        var sources = new Dictionary<string, string>();
        if (!exit || row?.mats == null) return sources;
        var copies = exit.sharedMaterials;
        var prefix = folder + "Copy/";
        for (int i = 0; i < copies.Length && i < row.mats.Length; i++)
        {
            if (!copies[i]) continue;
            var path = AssetDatabase.GetAssetPath(copies[i]);
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var file = System.IO.Path.GetFileName(path);
            if (path != prefix + file && !Regex.IsMatch(path.Substring(prefix.Length), @"^Refresh(?: [0-9]+)?/[^/]+\.mat\z")) continue;
            var id = row.mats[i];
            sources[file] = sources.TryGetValue(file, out var prior) && prior != id ? null : id;
        }
        return sources;
    }

    // Before NDMF, while slots still refer to install assets.
    internal static void MatchMaterialReferences(GameObject avatar)
    {
        if (!PortalGuard.Repairable(avatar)) return;
        const string ma = "nadena.dev.modular_avatar.core.";
        var swap = Type.GetType(ma + "ModularAvatarMaterialSwap, nadena.dev.modular-avatar.core");
        if (swap == null || !avatar.GetComponentInChildren(swap, true)) return;
        var pairs = PortalRootBones.RecordedCopies(avatar.transform);
        if (pairs == null || pairs.Count == 0) return;
        var tools = avatar.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c &&
            c.GetType().GetInterface(ma + "IModularAvatarMaterialChanger") != null).ToList();
        if (!tools.Any(t => t.GetType().FullName == ma + "ModularAvatarMaterialSwap")) return;
        var setters = new HashSet<(Renderer, int)>();
        GameObject Resolve(object obj, Component owner) =>
            obj?.GetType().GetMethod("Get", new[] { typeof(Component) }).Invoke(obj, new object[] { owner }) as GameObject;
        var rules = new List<(MonoBehaviour tool, Transform scope, Material from, Material to, bool missing)>();
        foreach (var tool in tools)
        {
            var type = tool.GetType();
            if (type.FullName == ma + "ModularAvatarMaterialSetter")
            {
                foreach (var row in (System.Collections.IEnumerable)type.GetProperty("Objects").GetValue(tool))
                {
                    var target = Resolve(row.GetType().GetField("Object").GetValue(row), tool);
                    if (target) setters.Add((target.GetComponent<Renderer>(), (int)row.GetType().GetField("MaterialIndex").GetValue(row)));
                }
                continue;
            }
            if (type.FullName != ma + "ModularAvatarMaterialSwap") return; // unknown slot writer
            var scope = Resolve(type.GetProperty("Root").GetValue(tool), tool);
            using var so = new SerializedObject(tool);
            var list = so.FindProperty("m_swaps");
            for (int i = 0; i < list.arraySize; i++)
            {
                var p = list.GetArrayElementAtIndex(i);
                var to = p.FindPropertyRelative("To");
                rules.Add((tool, scope ? scope.transform : avatar.transform, p.FindPropertyRelative("From").objectReferenceValue as Material,
                    to.objectReferenceValue as Material, !to.objectReferenceValue && to.objectReferenceInstanceIDValue != 0));
            }
        }

        if (!rules.Any(r => r.from)) return;
        var info = Read(avatar);
        var records = info.record?.skins;
        if (info.work == null || records == null) return;
        var folder = info.work + "/Mats/";
        var originals = records.SelectMany(r => r.mats ?? Array.Empty<string>()).Where(id => !string.IsNullOrEmpty(id))
            .Distinct().ToDictionary(id => id, Load<Material>);
        var byPath = records.ToLookup(r => r.path);
        var byName = originals.Values.Where(m => m).ToLookup(m => PortalLegacy.Stem(m.name));
        var targets = new Dictionary<Material, Material>();
        var plans = new List<(int row, Material wearer)[]>();
        var blocked = new HashSet<(int row, Material wearer)>();
        var other = avatar.GetComponentsInChildren<Renderer>(true).Except(pairs.Keys).Except(pairs.Values.SelectMany(v => v))
            .SelectMany(r => r.sharedMaterials.Where(m => m).Select(m => (m, r))).ToLookup(x => x.m, x => x.r);
        foreach (var pair in pairs)
        {
            var skin = pair.Key;
            var scope = Enumerable.Range(0, rules.Count).Where(j => skin.transform.IsChildOf(rules[j].scope)).ToArray();
            if (scope.Length == 0) continue;
            var exit = pair.Value.FirstOrDefault(c => c && c.rootBone && c.rootBone.name == "FrameB");
            var path = AnimationUtility.CalculateTransformPath(skin.transform, avatar.transform);
            var rows = byPath[path].ToList();
            if (rows.Count == 0 && exit) rows = records.Where(r => CopyName(r.path, exit.name)).ToList();
            var mats = skin.sharedMaterials;
            var sources = ExitSources(folder, exit, rows.Count == 1 ? rows[0] : null);
            foreach (var w in mats.Where(m => m).Distinct())
            {
                var file = w.name + ".mat";
                if (AssetDatabase.GetAssetPath(w) != folder + file) continue;
                if (!sources.TryGetValue(file, out var id) || string.IsNullOrEmpty(id) ||
                    !originals.TryGetValue(id, out var src) || !src || Ref(src) != id ||
                    byName[PortalLegacy.Stem(w.name)].Count(o => PortalLegacy.Fits(o, w.name)) != 1 || !PortalLegacy.Fits(src, w.name) ||
                    PortalShaders.Cut(w) == null)
                {
                    foreach (var j in scope) blocked.Add((j, w));
                    continue;
                }
                var hits = scope.Where(j => rules[j].from == src || rules[j].from == w).ToArray();
                var plan = hits.Where(j => rules[j].from == src).Select(j => (row: j, wearer: w)).ToArray();
                if (plan.Length == 0) continue;
                // A later reset must never supersede an explicit prepared control. Appending in
                // the same component would also reverse its priority.
                int last = plan.Last().row;
                bool unsafeSlot = hits.Any(j => rules[j].missing || rules[j].from == w && (j < last || rules[j].tool == rules[last].tool))
                    || setters.Count > 0 && Enumerable.Range(0, mats.Length).Any(i => mats[i] == w &&
                        (setters.Contains((skin, i)) || pair.Value.Any(c => setters.Contains((c, i)))));
                if (!unsafeSlot && plan.All(p => rules[p.row].to == src || rules[p.row].to == w)) continue;
                plans.Add(plan);
                if (unsafeSlot || hits.Any(j => PortalSwapBuild.UnsafeTarget(rules[j].to)) ||
                    plan.Any(p => other[w].Any(r => r.transform.IsChildOf(rules[p.row].scope))))
                { blocked.UnionWith(plan); continue; }
                foreach (var p in plan)
                {
                    var to = rules[p.row].to;
                    if (!to || to == src || to == w) continue;
                    if (!targets.ContainsKey(to)) targets[to] = PortalSwapBuild.SwapTarget(to, folder);
                    if (!targets[to]) { blocked.UnionWith(plan); break; }
                }
            }
        }
        // One added From affects every use in scope. Propagate refusals through shared rows.
        int count;
        do
        {
            count = blocked.Count;
            foreach (var plan in plans.Where(p => p.Any(blocked.Contains))) blocked.UnionWith(plan);
        } while (blocked.Count != count);
        if (blocked.Count > 0) Debug.LogWarning("[Portal] Left some material switches unchanged. Unlock the Poiyomi materials you switch to, then check the switches' scope, names and shaders in Play Mode.");
        foreach (var group in plans.SelectMany(p => p).Distinct().Except(blocked).OrderBy(p => p.row).GroupBy(p => rules[p.row].tool))
        {
            using var so = new SerializedObject(group.Key);
            var list = so.FindProperty("m_swaps");
            foreach (var (j, w) in group)
            {
                var rule = rules[j];
                var added = list.GetArrayElementAtIndex(list.arraySize++);
                added.FindPropertyRelative("From").objectReferenceValue = w;
                added.FindPropertyRelative("To").objectReferenceValue = !rule.to ? null : rule.to == rule.from || rule.to == w ? w : targets[rule.to];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static List<SkinnedMeshRenderer> WholeCandidates(Transform root, Transform rig)
    {
        var wearers = PortalBuilder.Wearers(root, rig);
        if (PortalRootBones.Marked(rig)) wearers.RemoveAll(w => PortalBuilder.EchoPuppet(w.transform, root));
        return wearers;
    }

    static Dictionary<SkinnedMeshRenderer, SkinRecord> WholeRecords(GameObject avatar, Transform rig,
        out List<(Transform container, SkinnedMeshRenderer wearer, SkinnedMeshRenderer copy)> retire)
    {
        retire = new();
        var rows = new Dictionary<SkinnedMeshRenderer, SkinRecord>();
        var root = avatar.transform;
        var wearers = WholeCandidates(root, rig);
        var whole = wearers.Where(PortalBuilder.Whole).ToList();
        var containers = PortalExits.Copies(rig);
        var info = Read(avatar);
        bool Orphan(SkinnedMeshRenderer c) => !info.strict && PortalBuilder.Whole(c) && !wearers.Any(w => w.sharedMesh == c.sharedMesh);
        if (whole.Count == 0 && (info.strict || !containers.Any(t => t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(Orphan)))) return rows;
        var records = info.record?.skins ?? new List<SkinRecord>();
        var copies = retire;
        foreach (var container in containers)
        {
            var pairs = PortalBuilder.CopyPairs(container, wearers, root);
            foreach (var p in pairs) if (whole.Contains(p.Key)) copies.Add((container, p.Key, p.Value));
            // A rename loses the path. Only a unique spare copy can tell us the old name.
            var free = container.GetComponentsInChildren<SkinnedMeshRenderer>(true).Except(pairs.Values).ToList();
            var missing = whole.Where(w => !pairs.ContainsKey(w)).ToLookup(w => w.sharedMesh);
            foreach (var g in free.GroupBy(c => c.sharedMesh))
            {
                var owner = g.Count() == 1 && missing[g.Key].Count() == 1 ? missing[g.Key].First() : null;
                foreach (var c in g.Where(c => info.strict ? owner != null : Orphan(c) || whole.Any(w => w.sharedMesh == c.sharedMesh)))
                    copies.Add((container, owner, c));
            }
        }
        foreach (var s in whole)
        {
            var path = AnimationUtility.CalculateTransformPath(s.transform, root);
            rows[s] = null;
            try
            {
                rows[s] = records.SingleOrDefault(r => r.path == path)
                    ?? records.SingleOrDefault(r => copies.Any(n => n.wearer == s && CopyName(r.path, n.copy.name)));
            }
            catch (Exception) { } // ambiguous or damaged record
        }
        return rows;
    }

    internal static Dictionary<SkinnedMeshRenderer, (Transform pivot, Material[] mats)> PreviewWhole(Transform rig)
    {
        var root = rig.parent;
        var preview = new Dictionary<SkinnedMeshRenderer, (Transform, Material[])>();
        foreach (var pair in WholeRecords(root.gameObject, rig, out var copies))
        {
            var s = pair.Key;
            var row = pair.Value;
            preview[s] = default;
            if (row == null) continue;
            try
            {
                var bone = Anchors(root, s, row).bone;
                if (bone ? bone.IsChildOf(rig) || !PortalRigid.Unique(bone, root) : !string.IsNullOrEmpty(row.rootBone)) continue;
                preview[s] = (bone ? bone : s.transform, BuildMaterials(root, s, row, copies));
            }
            catch (Exception) { }
        }
        return preview;
    }

    // Copies whose part the build itself stripped (EditorOnly, Delete During Upload).
    internal static void RetireCopies(Transform rig, HashSet<SkinnedMeshRenderer> hide)
    {
        foreach (var container in PortalExits.Copies(rig))
            Retire(container, hide.Where(c => c && c.transform.IsChildOf(container)).ToList());
    }

    static void Retire(Transform container, List<SkinnedMeshRenderer> hide)
    {
        if (hide.Count == 0) return;
        foreach (var c in hide)
        {
            c.gameObject.SetActive(false); c.forceRenderingOff = true;
            c.sharedMesh = null; c.rootBone = null; c.sharedMaterials = Array.Empty<Material>();
        }
        try { PortalGuides.Unlink(container, hide, false); }
        catch (Exception e) { Debug.LogWarning("[Portal] Could not clear old face links: " + e.Message); }
    }

    internal const string OutfitHelp = "Open " + PortalPlanner.MenuPath + " to check the outfits. Note your changes, then Remove and Install again.";

    internal static List<SkinnedMeshRenderer> NewParts(GameObject avatar, Transform rig, bool planning = true) =>
        PortalBuilder.BodySkins(avatar, planning).Where(s => !s.transform.IsChildOf(rig) &&
            (!s.rootBone || !s.rootBone.IsChildOf(rig)) && !PortalBuilder.EchoPuppet(s.transform, avatar.transform) &&
            s.sharedMaterials.Any(PortalBuilder.SupportedBody)).ToList();

    // Only the guard sees the original hierarchy. A later merge says nothing
    // about whether the wearer still has the geometry.
    static void RetireMissing(GameObject avatar)
    {
        var root = avatar.transform;
        var rig = root.Find(PortalBuilder.RigName);
        var wearers = PortalBuilder.Wearers(root, rig);
        var kept = new HashSet<string>();
        var removed = new HashSet<string>();
        List<SkinnedMeshRenderer> skins = null;
        Dictionary<SkinnedMeshRenderer, string> live = null;
        HashSet<string> qualified = null;
        List<SkinRecord> rows = null;
        bool reverted = false;
        foreach (var container in PortalExits.Copies(rig))
        {
            var pairs = PortalBuilder.CopyPairs(container, wearers, root);
            foreach (var p in pairs)
                if (p.Key.sharedMesh != p.Value.sharedMesh) kept.Add(p.Value.name);
            var copies = container.Cast<Transform>().Select(PortalBuilder.CopySkin).Where(c => c && c.sharedMesh).ToList();
            var spare = copies.Except(pairs.Values).Where(c => c.rootBone && c.rootBone.IsChildOf(rig) && c.transform.parent == container).ToList();
            if (spare.Count == 0) continue;
            // Only a spare copy needs the checks for replacements or reverted outfits.
            if (rows == null)
            {
                rows = SkinRecords(avatar);
                // Echo Easy clones can still wear an outfit that is gone from you.
                skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => !s.transform.IsChildOf(rig) && !PortalBuilder.EchoPuppet(s.transform, root)).ToList();
                var paths = new HashSet<string>(rows.Select(r => r.path));
                live = skins.ToDictionary(s => s, s => AnimationUtility.CalculateTransformPath(s.transform, root));
                qualified = new HashSet<string>(skins.Select(s => PortalBuilder.QualifiedName(s.transform, root)));
                reverted = skins.Where(s => !wearers.Contains(s))
                    .Any(s => !paths.Contains(live[s]) || s.sharedMaterials.Any(GeneratedMaterial));
            }
            var unmatched = reverted || wearers.Any(w => !PortalBuilder.EchoPuppet(w.transform, root) && !pairs.ContainsKey(w));
            var gone = new List<SkinnedMeshRenderer>();
            foreach (var c in spare)
            {
                var candidates = rows.Where(r => CopyName(r.path, c.name)).ToList();
                // Clones that were there at install have rows of the same name, but no copies.
                if (candidates.RemoveAll(r => PuppetRow.IsMatch(r.path)) > 0 && candidates.Count == 0) continue; // handled separately by RetirePuppets
                if (unmatched || candidates.Count != 1 || copies.Count(x => x.name == c.name) != 1 ||
                    qualified.Contains(c.name) || skins.Any(s => s.sharedMesh == c.sharedMesh || s.name == c.name ||
                        c.name.StartsWith(s.name + " (", StringComparison.Ordinal) ||
                        s.name.StartsWith(c.name + " (", StringComparison.Ordinal) ||
                        live[s] == candidates[0].path))
                    kept.Add(c.name);
                else { gone.Add(c); removed.Add(c.name); }
            }
            Retire(container, gone);
        }
        if (kept.Count + removed.Count > 0)
            Debug.LogWarning("[Portal] " +
                (kept.Count > 0 ? "Kept copies that may no longer match: " + string.Join(", ", kept) + ". " : "") +
                (removed.Count > 0 ? "Hid copies of missing outfits: " + string.Join(", ", removed) + ". " : "") + OutfitHelp);
    }

    const string Anchor = @"(?:OCEchoRig{0})?(Echo(?:0[1-9]|10|Live))_Anchor{0}\1_PuppetAnchor";
    internal static readonly Regex PuppetRow = new Regex(@"\A" + string.Format(Anchor, "/") + @"/Puppet(?:/|\z)");
    static readonly Regex PuppetName = new Regex(@" \(" + string.Format(Anchor, " - ") + @" - Puppet(?: - .*)?\)\z");
    static readonly Regex PuppetRoot = new Regex(@"\APuppet \(" + string.Format(Anchor, " - ") + @"\)\z");

    // Pair first, exactly as on older rigs. Only look at names for leftover copies.
    internal static HashSet<SkinnedMeshRenderer> RetirePuppets(Transform rig, List<Transform> containers,
        Dictionary<SkinnedMeshRenderer, List<SkinnedMeshRenderer>> pairs)
    {
        var root = rig.parent;
        var retired = new HashSet<SkinnedMeshRenderer>();
        var paired = new HashSet<SkinnedMeshRenderer>(pairs.Values.SelectMany(cs => cs));
        var clones = pairs.Keys.Where(w => PortalBuilder.EchoPuppet(w.transform, root)).ToList();
        var wearers = pairs.Keys.Except(clones).ToList();
        foreach (var w in clones)
        {
            retired.UnionWith(pairs[w]);
            pairs[w].Clear();
        }
        var uncertain = new HashSet<string>();
        List<SkinRecord> rows = null;
        foreach (var container in containers)
        {
            var copies = container.Cast<Transform>().Select(PortalBuilder.CopySkin).Where(c => c).ToList();
            // A missing marker can let a puppet claim the wearer's only plain copy.
            // Fill a gap in this container only, leaving every existing wearer pair intact.
            foreach (var c in copies.Where(c => retired.Contains(c) && c.sharedMesh))
            {
                var wearer = wearers.FirstOrDefault(w => w.name == c.name && w.sharedMesh == c.sharedMesh &&
                    !pairs[w].Any(other => other.transform.IsChildOf(container)));
                if (!wearer) continue;
                pairs[wearer].Add(c);
                retired.Remove(c);
            }
            foreach (var c in copies.Where(c => !paired.Contains(c)))
            {
                rows ??= SkinRecords(root.gameObject);
                if (OrphanPuppet(c, copies, root, rig, rows, clones, uncertain)) retired.Add(c);
            }
            Retire(container, copies.Where(retired.Contains).ToList());
        }
        if (retired.Count > 0) Debug.Log($"[Portal] Ignored {retired.Count} old copies of Echo Easy puppets on this build.");
        foreach (var name in uncertain)
            Debug.LogWarning($"[Portal] Kept '{name}' because its original owner is unclear. Remove Echo Portals, then install it again.");
        return retired;
    }

    static bool OrphanPuppet(SkinnedMeshRenderer copy, List<SkinnedMeshRenderer> copies, Transform root, Transform rig,
        List<SkinRecord> rows, List<SkinnedMeshRenderer> clones, HashSet<string> uncertain)
    {
        var name = copy.name;
        bool qualified = PuppetName.IsMatch(name) || PuppetRoot.IsMatch(name);
        bool Clone(SkinRecord r) => PuppetRow.IsMatch(r.path);
        string Leaf(SkinRecord r) => r.path.Substring(r.path.LastIndexOf('/') + 1);
        var group = rows.Where(r => r?.path != null && r.mats?.Length != 0 && Leaf(r) == name).ToList();
        if (!qualified && !group.Any(Clone) && !(rows.Count == 0 && clones.Any(w => w.name == name))) return false;

        // Protect literal names and real paths that flatten to the same string.
        var real = root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(s => !s.transform.IsChildOf(rig) && !PortalBuilder.EchoPuppet(s.transform, root)).ToList();
        bool collision = real.Any(s => PortalBuilder.QualifiedName(s.transform, root) == name) ||
            rows.Any(r => r?.path != null && !Clone(r) && CopyName(r.path, name) && !group.Contains(r));
        if (qualified) return !collision && !real.Any(s => s.name == name) && !group.Any(r => !Clone(r));

        // The record includes skipped skins. A lone row cannot prove the copy
        // predates AddBodies. Require a later qualification and account for every
        // possible wearer of the plain name, without changing any recorded pair.
        string Qualified(SkinRecord r) => name + " (" + (r.path.Contains("/") ?
            r.path.Substring(0, r.path.LastIndexOf('/')).Replace("/", " - ") : "root") + ")";
        var names = copies.Select(c => c.name).ToList();
        if (group.Any(Clone) && group.Where(Clone).All(r => names.Contains(Qualified(r)))) return false;
        bool Proven()
        {
            if (collision || rows.Any(r => r?.path == null || r.mats == null) || group.Count < 2 ||
                !Clone(group[0]) || names.Contains(Qualified(group[0])) || names.Count(n => n == name) != 1 ||
                group.Select(Qualified).Distinct().Count() != group.Count) return false;
            var owners = real.Where(s => s.name == name).Select(s => PortalBuilder.QualifiedName(s.transform, root)).ToList();
            int index = names.IndexOf(name), first = index;
            foreach (var row in group.Skip(1))
            {
                var q = Qualified(row);
                int next = names.IndexOf(q);
                if (next < 0 && Clone(row)) continue;
                if (next <= index || names.Count(n => n == q) != 1 || rows.Any(r => Leaf(r) == q) || real.Any(s => s.name == q)) return false;
                if (!Clone(row)) owners.Remove(q);
                index = next;
            }
            return index > first && owners.Count == 0;
        }
        if (Proven()) return true;
        uncertain.Add(name);
        return false;
    }

    internal static void RestoreWhole(GameObject avatar, Transform rig)
    {
        PortalSwapBuild.Begin();
        var root = avatar.transform;
        var rows = WholeRecords(avatar, rig, out var retire);
        var whole = new List<SkinnedMeshRenderer>();
        var candidates = rows.Keys.ToList();
        if (rows.Count > 0 && rows.Count == WholeCandidates(root, rig).Count)
        {
            var selected = new HashSet<Renderer>(PortalRigid.Selected(rig));
            var keep = candidates.Where(s => !selected.Contains(s)).ToList();
            if (keep.Count > 0) Debug.LogWarning("[Portal] Kept the only available portal bodies (parts without bones): " +
                string.Join(", ", keep.Select(s => AnimationUtility.CalculateTransformPath(s.transform, root))));
            candidates.RemoveAll(s => !selected.Contains(s));
            if (candidates.Count == 0) return;
        }
        foreach (var s in candidates)
        {
            var path = AnimationUtility.CalculateTransformPath(s.transform, root);
            var mats = BuildMaterials(root, s, rows[s], retire).Select(m => PortalSwapBuild.UncutOrKeep(m, path)).ToArray();
            if (rows[s] != null) Restore(root, s, rows[s], mats);
            else
            {
                s.rootBone = null;
                s.sharedMaterials = mats;
                Debug.LogWarning($"[Portal] Echo has no install record for '{path}'. If it's in the wrong place, set its Root Bone again (Skinned Mesh Renderer), then build again.");
            }
            whole.Add(s);
        }
        var kept = rows.Keys.Except(whole).ToList();
        foreach (var entry in retire.GroupBy(x => x.container))
        {
            var hide = entry.Where(p => p.wearer ? !kept.Contains(p.wearer) :
                !kept.Any(s => s.sharedMesh == p.copy.sharedMesh)).Select(p => p.copy).ToList();
            Retire(entry.Key, hide);
        }
        if (whole.Count > 0) Debug.LogWarning("[Portal] " + PortalRigid.Help + " Left whole by default: " +
            string.Join(", ", whole.Select(s => AnimationUtility.CalculateTransformPath(s.transform, root))));
    }

    internal static string OutfitChanges(GameObject root, Transform rig)
    {
        var first = rig.Find("PortalB/Copy");
        var blue = rig.Find("PortalA");
        if (!first || !blue || !PortalBuilder.Frame(blue) || !PortalBuilder.Frame(first.parent) || root.transform.Cast<Transform>().Count(t => t.name == PortalBuilder.RigName) != 1)
            return "Can't compare outfits. Check for missing portal parts or a second Portal on the avatar.";
        var installed = PortalBuilder.Wearers(root.transform, rig).Where(s => !PortalBuilder.EchoPuppet(s.transform, root.transform)).ToList();
        string Path(Component c) => AnimationUtility.CalculateTransformPath(c.transform, root.transform);
        var added = NewParts(root, rig);
        var pairs = PortalBuilder.CopyPairs(first, installed, root.transform);
        var gone = first.Cast<Transform>().Select(PortalBuilder.CopySkin).Where(c => c).Except(pairs.Values).ToList();
        // v0.2.9 and older also made copies for Echo Easy's clones. The build hides those.
        var recorded = SkinRecords(root).Where(r => r?.path != null).ToLookup(r => PuppetRow.IsMatch(r.path), r => r.path);
        gone.RemoveAll(c => PuppetName.IsMatch(c.name) || recorded[true].Any(r => CopyName(r, c.name)) && !recorded[false].Any(r => CopyName(r, c.name)));
        var changed = pairs.Where(p => p.Key.sharedMesh != p.Value.sharedMesh).Select(p => Path(p.Key)).ToList();
        // Replacing a garment can reset its frame and materials as well as the mesh.
        var rows = SkinRecords(root).Where(r => r?.path != null).ToLookup(r => r.path);
        foreach (var s in added.ToArray())
        {
            var path = Path(s);
            var old = gone.Where(c => CopyName(path, c.name)).ToList();
            if (rows[path].Count() != 1 || old.Count != 1 || old[0].sharedMesh == s.sharedMesh) continue;
            added.Remove(s);
            gone.Remove(old[0]);
            changed.Add(path);
        }
        var lines = new List<string>();
        void ListParts(string label, IEnumerable<string> names)
        {
            var text = string.Join(", ", names);
            if (text.Length > 0) lines.Add(label + ": " + text);
        }
        ListParts("Added", added.Select(Path));
        ListParts("Gone or no longer on the portal", gone.Select(c => c.name));
        ListParts("Mesh changed", changed);
        ListParts("Copy missing", installed.Except(pairs.Keys).Select(Path));
        if (lines.Count == 0) return "No outfit changes found.";
        lines.Add("Note your changes first. In Tools > Echo Portals, Remove and Install again. Add your exits, clone and full portaling again and tick your rigid parts.");
        return string.Join("\n", lines);
    }

    public static string Remove(GameObject root)
    {
        if (!root) return "Select the avatar first. Nothing changed.";
        var rig = root.transform.Find(PortalBuilder.RigName);
        // An inherited rig can go too: Unity keeps that as an override on this instance.
        if (rig && EditorUtility.IsPersistent(rig)) return EditProblem(rig) + " Nothing changed.";

        var info = Read(root, removing: true);
        var record = info.problem == null ? info.record : null;
        if (!rig && record == null) return info.problem + " Nothing changed.";
        if (info.fromMaterials && Application.isBatchMode)
            return "Only the materials identify this install. Run Remove in the editor to confirm the slots. Nothing changed.";
        if (!rig && info.untraced && Application.isBatchMode)
            return "Echo Portals isn't on this avatar any more. Run Remove in the editor to restore its old record. Nothing changed.";
        int skins = 0, ctrls = 0, fallback = 0;
        var missing = new List<string>();
        var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => !rig || !s.transform.IsChildOf(rig)).ToList();
        var replaced = new HashSet<SkinnedMeshRenderer>();
        var planned = new Dictionary<SkinnedMeshRenderer, Material[]>();
        var controllers = new List<(Component comp, int index, int slot, RuntimeAnimatorController ctrl)>();
        string LeftBehind()
        {
            var names = new HashSet<string>(root.GetComponentsInChildren<Renderer>(true).Where(r => !rig || !r.transform.IsChildOf(rig))
                .SelectMany(r => r is SkinnedMeshRenderer s && planned.TryGetValue(s, out var mats) ? mats : r.sharedMaterials)
                .Where(GeneratedMaterial).Select(m => m.name));
            // A renamed Full Controller can still assign generated materials from its swap clips.
            try
            {
                foreach (var x in FullControllers(root).Where(x => !rig || !x.comp.transform.IsChildOf(rig)))
                {
                    var restore = controllers.LastOrDefault(c => c.comp == x.comp && c.slot == x.slot);
                    var ctrl = restore.comp ? restore.ctrl : x.ctrl;
                    if (!ctrl || GeneratedFolder(AssetDatabase.GetAssetPath(ctrl)) == null) continue;
                    foreach (var clip in ctrl.animationClips.Where(c => c).Distinct())
                    foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                        if (key.value is Material m && GeneratedMaterial(m)) names.Add(m.name);
                }
            }
            catch (Exception) { missing.Add("Check the material swaps in your Full Controllers."); }
            return names.Count == 0 ? "" : "\n\nThese generated materials will stay on your avatar: " + string.Join(", ", names) + ".";
        }
        if (record == null)
        {
            if (info.renamed) return info.problem + " Nothing changed.";
            if (!(rig.Find("PortalA/InA") && rig.Find("PortalA/Ring") ||
                  rig.Find("PortalB/Flip") && rig.Find("PortalB/Copy") && rig.Find("PortalB/Ring")))
                return "Can't identify Echo's parts under Portal. Nothing changed.";
            var warning = info.problem + " Restore the rig and install-record.json from a backup.";
            if (Application.isBatchMode) return warning + " Nothing changed.";
            warning += "\n\nRemove only the rig? This deletes everything under Portal and cannot be undone. Meshes using it will use the avatar as their Root Bone. " +
                "You'll need to fix materials, controllers, anchors and bounds by hand." + LeftBehind();
            if (!Ask(warning, "Remove rig only"))
                return "Nothing changed.";
        }
        else
        {
            bool legacy = !info.strict;
            // Earlier records have no mesh ID. Only a unique surviving exit copy can stand in for it.
            var first = rig ? rig.Find("PortalB/Copy") : null;
            var exits = first ? first.Cast<Transform>().Select(PortalBuilder.CopySkin).Where(c => c && c.sharedMesh).ToLookup(c => c.name) : null;
            var missingPaths = new Dictionary<(Component, int), string>();
            var list = FullControllers(root, missingPaths).Where(x => !rig || !x.comp.transform.IsChildOf(rig)).ToList();
            var slotsByPath = list.ToLookup(x => (AnimationUtility.CalculateTransformPath(x.comp.transform, root.transform), x.index, x.slot));
            // Resolve every target first. A JSON string doesn't pull its asset into a prefab export.
            var parts = new List<(SkinnedMeshRenderer skin, SkinRecord row, Material[] mats)>();
            foreach (var r in record.skins)
            {
                var t = root.transform.Find(r.path);
                var s = t ? t.GetComponent<SkinnedMeshRenderer>() : null;
                if (!s) continue;
                var mats = s.sharedMaterials;
                if (!mats.Any(m => PortalShaders.Cut(m) != null))
                {
                    bool changed = !string.IsNullOrEmpty(r.mesh) && Ref(s.sharedMesh) != r.mesh;
                    if (string.IsNullOrEmpty(r.mesh) && exits != null)
                    {
                        var qualified = exits[PortalBuilder.QualifiedName(t, root.transform)];
                        var matches = qualified.Any() ? qualified : exits[s.name];
                        changed = matches.Count() == 1 && matches.First().sharedMesh != s.sharedMesh;
                    }
                    if (changed)
                    {
                        replaced.Add(s);
                        Debug.LogWarning($"[Echo Portals] Left '{r.path}' alone. Its mesh has changed.", s);
                        continue;
                    }
                }
                var before = planned.TryGetValue(s, out var prior) ? prior : mats;
                parts.Add((s, r, planned[s] = Materials(before, r, missing, info.strict)));
                if (!string.IsNullOrEmpty(r.rootBone) && !root.transform.Find(r.rootBone)) missing.Add($"{r.path} root bone ({r.rootBone})");
                if (!string.IsNullOrEmpty(r.probe) && !root.transform.Find(r.probe)) missing.Add($"{r.path} probe anchor ({r.probe})");
            }
            foreach (var c in record.controllers)
            {
                var hit = slotsByPath[(c.path, c.component, c.slot)].FirstOrDefault();
                // A deleted swap can leave just its VRCFury path, or an empty slot.
                // Only a live replacement takes precedence over the recorded original.
                missingPaths.TryGetValue((hit.comp, c.slot), out var savedPath);
                var path = hit.ctrl ? AssetDatabase.GetAssetPath(hit.ctrl) : savedPath;
                bool swap = path?.StartsWith(info.work + "/Swaps/", StringComparison.Ordinal) == true;
                if (!swap && hit.ctrl && (string.IsNullOrEmpty(c.controller) || Ref(hit.ctrl) != c.controller))
                {
                    Debug.LogWarning($"[Echo Portals] Left Full Controller {c.slot + 1} on '{(c.path == "" ? root.name : c.path)}' alone ({hit.ctrl.name}). Check the outfit before reinstalling.", hit.comp);
                    continue;
                }
                if ((!legacy || !hit.ctrl) && string.IsNullOrEmpty(c.controller)) continue;
                var ctrl = Load<RuntimeAnimatorController>(c.controller);
                if (!string.IsNullOrEmpty(c.controller) && (!hit.comp || !ctrl))
                {
                    var hint = ctrl ? ctrl.name : hit.ctrl ? hit.ctrl.name : swap ? savedPath : "empty";
                    missing.Add($"{(c.path == "" ? root.name : c.path)} controller {c.slot + 1} ({hint} {c.controller})");
                }
                if (!hit.comp || !ctrl && (!legacy || !hit.ctrl)) continue;
                controllers.Add((hit.comp, hit.index, c.slot, ctrl));
            }
            foreach (var x in list.Where(x => x.ctrl && GeneratedFolder(AssetDatabase.GetAssetPath(x.ctrl)) != null))
                if (!controllers.Any(c => c.comp == x.comp && c.slot == x.slot))
                    missing.Add($"{x.comp.name} controller {x.slot + 1} ({x.ctrl.name})");

            var warning = LeftBehind();
            if (missing.Count > 0) warning = "Echo couldn't find these originals or slots. Restore them from a backup first:\n" + string.Join("\n", missing) + warning;
            bool match = !info.fromMaterials && (rig || !info.untraced);
            if (rig && legacy && !Application.isBatchMode)
            {
                var originals = record.skins.SelectMany(r => r.mats).Distinct().Select(Load<Material>).Where(m => m).ToArray();
                var live = renderers.Concat(PortalExits.Copies(rig).SelectMany(c => c.GetComponentsInChildren<SkinnedMeshRenderer>(true)));
                match = live.SelectMany(s => s.sharedMaterials).Where(GeneratedMaterial)
                    .Select(m => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(m))).Distinct()
                    .Any(name => originals.Any(o => PortalLegacy.Fits(o, name)));
            }
            if (Application.isBatchMode)
            {
                if (!legacy && warning.Length > 0) return warning + " Nothing changed.";
                if (warning.Length > 0) Debug.LogWarning("[Echo Portals] " + warning, root);
            }
            else if (rig || !match || warning.Length > 0)
            {
                var confirmation = new List<string> { rig
                    ? "Remove Echo Portals? This deletes everything under Portal and restores recorded settings. You can't undo this. Generated files stay in the project."
                    : "Portal is missing. Restore the recorded settings? You can't undo this." };
                if (warning.Length > 0) confirmation.Add(warning.Trim());
                if (!match)
                {
                    confirmation.Insert(0, info.fromMaterials
                        ? $"Only the materials or controllers point to '{info.work}'. This record may belong to another avatar. Check the slots before restoring."
                        : !rig ? "This avatar uses none of Echo's files any more, so Echo Portals is probably removed already. The record can be out of date and would overwrite newer changes."
                        : "No generated material matches the record. It may belong to another avatar with the same name.");
                    string Path(Component c) => c.transform == root.transform ? root.name : AnimationUtility.CalculateTransformPath(c.transform, root.transform);
                    var slots = parts.SelectMany(p => p.mats.Select((m, i) => $"{Path(p.skin)} material {i + 1} to {(m ? m.name : "empty")}")
                            .Prepend($"{Path(p.skin)} mesh settings (anchors, bounds and offscreen updates)"))
                        .Concat(controllers.Select(c => $"{Path(c.comp)} VRCFury {c.index + 1}, controller {c.slot + 1} to {(c.ctrl ? c.ctrl.name : "empty")}"));
                    confirmation.Add("Echo will write these slots:\n" + string.Join("\n", slots.DefaultIfEmpty("No matching slots.")));
                }
                if (!Ask(string.Join("\n\n", confirmation), rig ? "Remove" : "Restore")) return "Nothing changed.";
            }
            foreach (var (s, r, mats) in parts)
            {
                Restore(root.transform, s, r, mats);
                EditorUtility.SetDirty(s);
                if (PrefabUtility.IsPartOfPrefabInstance(s)) PrefabUtility.RecordPrefabInstancePropertyModifications(s);
                skins++;
            }
            foreach (var (comp, _, slot, ctrl) in controllers)
            {
                AssignController(comp, slot, ctrl);
                ctrls++;
            }
        }
        // Public Remove leaves unmatched renderers alone. Rig-only recovery
        // and ID installs redirect dangling frame references to the avatar.
        foreach (var s in renderers.Where(s => rig && (record == null || info.strict && !replaced.Contains(s))))
        {
            bool frame = s.rootBone && s.rootBone.IsChildOf(rig);
            bool anchor = s.probeAnchor && s.probeAnchor.IsChildOf(rig);
            if (!frame && !anchor && (s.rootBone || !s.sharedMaterials.Any(m => m && GeneratedFolder(AssetDatabase.GetAssetPath(m)) != null))) continue;
            if (frame || !s.rootBone) s.rootBone = root.transform;
            if (anchor) s.probeAnchor = null;
            EditorUtility.SetDirty(s);
            if (PrefabUtility.IsPartOfPrefabInstance(s)) PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            fallback++;
        }
        if (rig) UnityEngine.Object.DestroyImmediate(rig.gameObject);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        return $"Removed Echo Portals from {root.name}. Restored {skins} meshes and {ctrls} controllers." +
            (record == null ? " Put back the original materials, controllers and mesh settings by hand." : "") +
            (fallback > 0 ? $" Check Root Bone and Probe Anchor on {fallback} meshes." : "") +
            (missing.Count > 0 ? " Still missing: " + string.Join(", ", missing) + "." : "") +
            " Keep the generated files. Other avatars may use them.";
    }

    internal static void AssignController(Component comp, int slot, RuntimeAnimatorController ctrl)
    {
        using var so = new SerializedObject(comp);
        var wrap = so.FindProperty("content").FindPropertyRelative("controllers").GetArrayElementAtIndex(slot).FindPropertyRelative("controller");
        wrap.FindPropertyRelative("objRef").objectReferenceValue = ctrl;
        var path = ctrl ? AssetDatabase.GetAssetPath(ctrl) : "";
        wrap.FindPropertyRelative("id").stringValue = string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path) + "|" + path;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static IEnumerable<(Component comp, int index, int slot, RuntimeAnimatorController ctrl)> FullControllers(GameObject root,
        Dictionary<(Component, int), string> missingPaths = null)
    {
        var vfType = Type.GetType("VF.Model.VRCFury, VRCFury");
        if (vfType == null) yield break;
        // Keep each slot's index among all VRCFury components on its host.
        foreach (var group in root.GetComponentsInChildren(vfType, true).GroupBy(c => c.transform))
        {
            var comps = group.ToArray();
            for (int i = 0; i < comps.Length; i++)
            {
                using var so = new SerializedObject(comps[i]);
                var content = so.FindProperty("content");
                if (content == null || !content.managedReferenceFullTypename.EndsWith("FullController")) continue;
                var list = content.FindPropertyRelative("controllers");
                if (list == null) continue;
                for (int k = 0; k < list.arraySize; k++)
                {
                    var wrap = list.GetArrayElementAtIndex(k).FindPropertyRelative("controller");
                    var obj = wrap?.FindPropertyRelative("objRef");
                    var key = wrap?.FindPropertyRelative("id");
                    if (obj == null || key == null) continue;
                    var ctrl = PortalMenu.ResolveAsset(obj.objectReferenceValue as RuntimeAnimatorController, key.stringValue);
                    if (!ctrl && missingPaths != null && !string.IsNullOrEmpty(key.stringValue))
                    {
                        // VRCFury saves guid[:fileId]|path[|object name]. The GUID may be gone.
                        var id = key.stringValue.Split('|');
                        var path = AssetDatabase.GUIDToAssetPath(id[0].Split(':')[0]);
                        missingPaths[(comps[i], k)] = string.IsNullOrEmpty(path) ? id.ElementAtOrDefault(1) : path;
                    }
                    yield return (comps[i], i, k, ctrl);
                }
            }
        }
    }

    // "guid:localId" so sub-asset materials (e.g. inside an FBX) come back too
    static string Ref(UnityEngine.Object o)
    {
        if (!o) return "";
        return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long id) ? guid + ":" + id : "";
    }

    static T Load<T>(string r) where T : UnityEngine.Object
    {
        if (string.IsNullOrEmpty(r)) return null;
        var parts = r.Split(':');
        var path = AssetDatabase.GUIDToAssetPath(parts[0]);
        if (string.IsNullOrEmpty(path) || parts.Length < 2) return null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is T t && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string _, out long id) && id.ToString() == parts[1]) return t;
        // a reimported FBX can renumber its materials: only a single one is sure to be the right one
        if (typeof(T) == typeof(Material) && AssetDatabase.LoadAllAssetsAtPath(path).Count(o => o is Material) != 1) return null;
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }

    static void Save(string work, InstallRecord record)
    {
        PortalPaths.Ensure(work);
        using (var stream = new System.IO.FileStream(work + "/install-record.json", System.IO.FileMode.CreateNew))
        using (var writer = new System.IO.StreamWriter(stream)) writer.Write(JsonUtility.ToJson(record, true));
        AssetDatabase.ImportAsset(work + "/install-record.json");
    }

    static string Safe(string s) => string.Concat(s.Select(ch => System.IO.Path.GetInvalidFileNameChars().Contains(ch) || ch == '[' || ch == ']' ? '_' : ch));
}
