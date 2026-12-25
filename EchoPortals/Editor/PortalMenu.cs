using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;

// Menu for the portal rig: three VRCFury toggles cloned from an existing toggle on the avatar (cloning keeps VRCFury's
// SerializeReference content intact). Rest state = portal off, both portals frozen in the world.
// Portal off, the blue frame (root bone of all your portal bodies) rides your head instead of its portal (Follow): VRChat
// culls you for remote players by those bodies' bounds, which live in the frame's space, so a frame parked at its portal
// (or 100 m out, as up to 0.2.3) made you vanish for everyone else. Its cut plane is then D in front of your face.
public static class PortalMenu
{
    const float Off = 100f;   // frames this far IN FRONT of their portal: no body point ever reaches the cut

    public static string Add(GameObject root, string clipFolder, string menu = "Portal")
    {
        var rig = root.transform.Find(PortalBuilder.RigName) ?? throw new InvalidOperationException("build the portal rig first");
        var pA = rig.Find("PortalA"); var pB = rig.Find("PortalB");
        var frameA = PortalBuilder.Frame(pA); var frameB = PortalBuilder.Frame(pB);
        var flip = pB.Find("Flip"); var copy = pB.Find("Copy");
        var rings = new[] { pA.Find("Ring"), pB.Find("Ring") };
        var template = Template(root);

        // rest state in the scene
        frameA.localPosition = new Vector3(0, 0, Off); frameB.localPosition = new Vector3(0, 0, Off);
        flip.gameObject.SetActive(false); copy.gameObject.SetActive(false);
        foreach (var r in rings) r.gameObject.SetActive(false);
        foreach (var p in new[] { pA, pB }) p.GetComponent<VRCParentConstraint>().FreezeToWorld = true;
        Follow(root.transform, frameA);

        PortalPaths.Ensure(clipFolder);
        string P(Transform t) => AnimationUtility.CalculateTransformPath(t, root.transform);
        var on = Clip(clipFolder, "PortalOn", c =>
        {
            foreach (var t in new[] { flip, copy }.Concat(rings)) Set(c, P(t), typeof(GameObject), "m_IsActive", 1);
            Set(c, P(frameA), typeof(Transform), "m_LocalPosition.z", -PortalBuilder.D);
            Set(c, P(frameB), typeof(Transform), "m_LocalPosition.z", -PortalBuilder.D);
        });
        var placeA = Clip(clipFolder, "PlaceA", c => Set(c, P(pA), typeof(VRCParentConstraint), "FreezeToWorld", 0));
        var placeB = Clip(clipFolder, "PlaceB", c => Set(c, P(pB), typeof(VRCParentConstraint), "FreezeToWorld", 0));

        Toggle(template, rig.gameObject, $"{menu}/Portal On", on);
        Toggle(template, pA.gameObject, $"{menu}/Place A (right hand)", placeA);
        Toggle(template, pB.gameObject, $"{menu}/Place B (left hand)", placeB);
        return $"menu {menu}: Portal On, Place A, Place B (" + (template ? $"cloned from {template.gameObject.name})" : "made with VRCFury's API)");
    }

    // Portal off: the blue frame follows the head, turned as the avatar root is at install (PortalBuilder.AlignSdf turns SDF
    // face directions into that space), so the bodies' bounds hold you. Portal on switches the constraint off and puts the
    // frame back at its portal (clip curves added at build, PortalBuildBounds.Follow; IsActive alone would leave the head's
    // pose on the frame). Rest values = the on pose.
    // Keep the cylinder above the body's reach whichever way the head turns. PortalBuildBounds.Follow puts the lift
    // on a point under the head so it scales in game along with the cut. keepTurn preserves the install's SDF turn.
    public static VRCParentConstraint Follow(Transform root, Transform frame, bool keepTurn = false)
    {
        var anim = root.GetComponent<Animator>();
        var head = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
        if (!head) throw new InvalidOperationException("the avatar's humanoid rig has no head bone");
        if (!frame.TryGetComponent<VRCParentConstraint>(out var c)) c = frame.gameObject.AddComponent<VRCParentConstraint>();
        var turn = keepTurn && c.Sources.Count == 1 && c.Sources[0].SourceTransform == head ? c.Sources[0].ParentRotationOffset
            : (Quaternion.Inverse(head.rotation) * root.rotation).eulerAngles;
        var lift = head.InverseTransformVector(root.up * Lift(anim, head));
        c.Sources.Clear();
        c.Sources.Add(new VRCConstraintSource(head, 1f, lift, turn));
        c.enabled = true; c.GlobalWeight = 1; c.SolveInLocalSpace = false; c.Locked = true; c.FreezeToWorld = false; c.RebakeOffsetsWhenUnfrozen = false; c.IsActive = true;
        c.PositionAtRest = new Vector3(0, 0, -PortalBuilder.D); c.RotationAtRest = Vector3.zero;
        EditorUtility.SetDirty(c);
        return c;
    }

    // how far above the head the portal-off frame sits (world units at install): the body's reach from the head (farthest
    // humanoid bone, +10% for mesh past the bones) plus the widest cut and a margin, both at the avatar's scale
    public static float Lift(Animator anim, Transform head)
    {
        float reach = 0;
        foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
            if (b != HumanBodyBones.LastBone && anim.GetBoneTransform(b) is Transform t) reach = Mathf.Max(reach, Vector3.Distance(t.position, head.position));
        return reach * 1.1f + (PortalBuilder.RingRadius * PortalSize.Max + 0.3f) * PortalSize.RootScale(anim.transform);
    }

    // test hook: true = ignore toggles on the avatar and always use VRCFury's public API
    public static bool ForceApi;

    static readonly Type Api = Type.GetType("com.vrcfury.api.FuryComponents, com.vrcfury.api");

    // New toggles are made with VRCFury's public API (com.vrcfury.api.FuryComponents.CreateToggle). Only a VRCFury without it
    // gets a clone of an existing toggle with an animation clip: pasting puts the toggle in Unity's Undo list, and Ctrl+Z
    // after Install then took the menu away and left the rest of the portal on the avatar.
    internal static MonoBehaviour Template(GameObject root) => ForceApi || Api?.GetMethod("CreateToggle") != null ? null :
        root.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c && c.GetType().FullName == "VF.Model.VRCFury"
            && c.GetType().GetField("content")?.GetValue(c)?.GetType().Name == "Toggle"
            && ((State(c)?.GetType().GetField("actions")?.GetValue(State(c)) as System.Collections.IList)?.Cast<object>().Any(a => a.GetType().Name == "AnimationClipAction") ?? false));

    static void NewToggle(GameObject host, AnimationClip clip)
    {
        var api = Api ?? throw new InvalidOperationException("VRCFury's public API (com.vrcfury.api) wasn't found: update VRCFury");
        try
        {
            var toggle = api.GetMethod("CreateToggle").Invoke(null, new object[] { host });
            var actions = toggle.GetType().GetMethod("GetActions").Invoke(toggle, null);
            actions.GetType().GetMethod("AddAnimationClip").Invoke(actions, new object[] { clip });
        }
        catch (System.Reflection.TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
    }

    public static void AddToggle(GameObject host, string name, AnimationClip clip, bool defaultOn = false, bool saved = false, bool localOnly = false, bool slider = false, float defaultSlider = 0f)
    {
        var root = host.GetComponentInParent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(true).gameObject;
        Toggle(Template(root), host, name, clip, defaultOn, saved, localOnly, slider, defaultSlider);
    }

    static object State(MonoBehaviour c) { var content = c.GetType().GetField("content")?.GetValue(c); return content?.GetType().GetField("state")?.GetValue(content); }

    static void Toggle(MonoBehaviour template, GameObject host, string name, AnimationClip clip, bool defaultOn = false, bool saved = false, bool localOnly = false, bool slider = false, float defaultSlider = 0f)
    {
        if (template)
        {
            // PasteComponentAsNew records the added component in Unity's current Undo group.
            if (!UnityEditorInternal.ComponentUtility.CopyComponent(template) || !UnityEditorInternal.ComponentUtility.PasteComponentAsNew(host))
                throw new InvalidOperationException($"Couldn't add the toggle on '{host.name}'. Check VRCFury.");
        }
        else NewToggle(host, clip);
        var c = host.GetComponents<MonoBehaviour>().Last(x => x && x.GetType().FullName == "VF.Model.VRCFury");
        var content = c.GetType().GetField("content").GetValue(c);
        void F(string f, object v) => content.GetType().GetField(f).SetValue(content, v);
        F("name", name); F("slider", slider); F("saved", saved); F("defaultOn", defaultOn); F("useGlobalParam", false); F("globalParam", "");
        F("enableIcon", false); F("defaultSliderValue", defaultSlider); F("includeInRest", false); F("exclusiveOffState", false); F("enableExclusiveTag", false);
        void Opt(string f, object v) => content.GetType().GetField(f)?.SetValue(content, v);   // fields a cloned user toggle may carry
        Opt("securityEnabled", false); Opt("enableDriveGlobalParam", false); Opt("hasExitTime", false); Opt("sliderInactiveAtZero", false);
        // Every value here is in the current format. An old version number would make VRCFury convert them again.
        if (content.GetType().GetMethod("GetLatestVersion")?.Invoke(content, null) is int latest)
            content.GetType().GetProperty("Version")?.SetValue(content, latest);
        F("separateLocal", false); F("hasTransition", false); F("holdButton", false); F("invertRestLogic", false); F("resetPhysbones", new System.Collections.Generic.List<GameObject>());
        var actions = (System.Collections.IList)State(c).GetType().GetField("actions").GetValue(State(c));
        var action = actions.Cast<object>().First(a => a.GetType().Name == "AnimationClipAction");
        actions.Clear(); actions.Add(action);
        action.GetType().GetField("localOnly")?.SetValue(action, localOnly);
        action.GetType().GetField("remoteOnly")?.SetValue(action, false);
        AnyPlatform(action);
        SetClip(c, action.GetType().GetField("clip").GetValue(action), clip);
    }

    // Two states and one float: off below 0.5, on above. Written as whole lists, because Unity's AddParameter, AddState and
    // AddTransition land in the Undo list, and Ctrl+Z after Install then emptied the file.
    internal static void OnOff(AnimatorController ctrl, string param, (string name, AnimationClip clip) off, (string name, AnimationClip clip) on)
    {
        ctrl.parameters = new[] { new AnimatorControllerParameter { name = param, type = AnimatorControllerParameterType.Float } };
        AnimatorState State((string name, AnimationClip clip) x)
        {
            var s = new AnimatorState { name = x.name, motion = x.clip, writeDefaultValues = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(s, ctrl);
            return s;
        }
        var a = State(off); var b = State(on);
        void Go(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
        {
            var t = new AnimatorStateTransition { destinationState = to, hasExitTime = false, hasFixedDuration = true, duration = 0, hideFlags = HideFlags.HideInHierarchy };
            t.conditions = new[] { new AnimatorCondition { mode = mode, threshold = 0.5f, parameter = param } };
            AssetDatabase.AddObjectToAsset(t, ctrl);
            from.transitions = new[] { t };
        }
        Go(a, b, AnimatorConditionMode.Greater); Go(b, a, AnimatorConditionMode.Less);
        var sm = ctrl.layers[0].stateMachine;
        sm.states = new[] { new ChildAnimatorState { state = a, position = new Vector3(200, 0) }, new ChildAnimatorState { state = b, position = new Vector3(235, 65) } };
        sm.defaultState = a;
        foreach (var o in new UnityEngine.Object[] { a, b, sm, ctrl }) EditorUtility.SetDirty(o);
    }

    // both off = plays on every platform
    static bool AnyPlatform(object action)
    {
        bool changed = false;
        foreach (var name in new[] { "desktopActive", "androidActive" })
        {
            var f = action.GetType().GetField(name);
            if (!(f?.GetValue(action) is true)) continue;
            f.SetValue(action, false);
            changed = true;
        }
        return changed;
    }

    // Up to v0.2.12 Echo's toggles could inherit "Quest only" or "PC only" from the avatar's first clip toggle.
    // Only for the build copy.
    internal static int ClearPlatforms(Transform rig)
    {
        int cleared = 0;
        foreach (var m in rig.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!m || m.GetType().FullName != "VF.Model.VRCFury" ||
                !(State(m)?.GetType().GetField("actions")?.GetValue(State(m)) is System.Collections.IList actions)) continue;
            foreach (var a in actions)
            {
                if (a?.GetType().Name != "AnimationClipAction") continue;
                var g = a.GetType().GetField("clip")?.GetValue(a);
                var clip = g == null ? null : ResolveAsset(g.GetType().GetField("objRef")?.GetValue(g) as AnimationClip,
                    g.GetType().GetField("id")?.GetValue(g) as string);
                if (clip && AssetDatabase.GetAssetPath(clip).StartsWith(PortalPaths.Generated + "/", StringComparison.Ordinal) && AnyPlatform(a)) cleared++;
            }
        }
        return cleared;
    }

    internal static void SetClip(MonoBehaviour host, object wrapper, AnimationClip clip)
    {
        var path = AssetDatabase.GetAssetPath(clip);
        wrapper.GetType().GetField("objRef").SetValue(wrapper, clip);
        wrapper.GetType().GetField("id").SetValue(wrapper, string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path) + "|" + path);
        if (string.IsNullOrEmpty(path)) return; // in-memory build motion
        EditorUtility.SetDirty(host);
        if (PrefabUtility.IsPartOfPrefabInstance(host)) PrefabUtility.RecordPrefabInstancePropertyModifications(host);
    }

    // VRCFury can restore a missing object reference from the saved GUID.
    internal static T ResolveAsset<T>(T asset, string id) where T : UnityEngine.Object =>
        asset || string.IsNullOrEmpty(id) ? asset : AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id.Split('|', ':')[0]));

    internal static IEnumerable<(MonoBehaviour host, object wrapper, AnimationClip clip)> Clips(GameObject root)
    {
        var vf = Type.GetType("VF.Model.VRCFury, VRCFury");
        if (vf == null) yield break;
        foreach (var m in root.GetComponentsInChildren(vf, true).OfType<MonoBehaviour>())
        {
            if (!m || m.GetType() != vf) continue;
            var state = State(m);
            if (!(state?.GetType().GetField("actions")?.GetValue(state) is System.Collections.IList actions)) continue;
            foreach (var a in actions)
            {
                if (a?.GetType().Name != "AnimationClipAction") continue;
                var g = a.GetType().GetField("clip")?.GetValue(a);
                if (g == null) continue;
                yield return (m, g, ResolveAsset(g.GetType().GetField("objRef")?.GetValue(g) as AnimationClip,
                    g.GetType().GetField("id")?.GetValue(g) as string));
            }
        }
    }

    internal static bool SingleClipToggle(MonoBehaviour host) =>
        host.GetType().GetField("content")?.GetValue(host)?.GetType().Name == "Toggle" &&
        State(host)?.GetType().GetField("actions")?.GetValue(State(host)) is System.Collections.IList actions && actions.Count == 1;

    public static AnimationClip ToggleClip(GameObject root, string name) =>
        Clips(root).FirstOrDefault(x => x.clip && FuryName(x.host) == name).clip;

    public static string FuryName(MonoBehaviour m) =>
        m.GetType().GetField("content")?.GetValue(m) is object c ? c.GetType().GetField("name")?.GetValue(c) as string : null;

    // removes the host's VRCFury components that match (toggles by name, full controllers by the controller GUID in their JSON)
    public static int RemoveFury(GameObject host, Func<MonoBehaviour, bool> match)
    {
        var gone = host.GetComponents<MonoBehaviour>().Where(m => m && m.GetType().FullName == "VF.Model.VRCFury" && match(m)).ToArray();
        foreach (var m in gone) UnityEngine.Object.DestroyImmediate(m);
        return gone.Length;
    }

    // A single synchronous Apply can touch Size, Reach, etc. several times.
    // Keep just one writable generation for this rig until that Apply ends.
    internal sealed class LayoutEdit : IDisposable
    {
        internal readonly Transform rig;
        internal string folder;
        internal Action<string> prepare;
        readonly LayoutEdit previous;
        internal LayoutEdit(Transform rig)
        {
            this.rig = rig;
            previous = editing;
            editing = this;
        }
        public void Dispose() => editing = previous;
    }
    static LayoutEdit editing;

    // The other scene may be closed. Give just the toggles we will edit fresh
    // files, starting from their live references (possibly from different edits).
    internal static string EditClips(Transform rig, string menu, params string[] names)
    {
        if (PortalInstaller.EditProblem(rig) is string problem) throw new InvalidOperationException(problem);
        var work = PortalInstaller.WorkFolder(rig.parent.gameObject);
        if (work == null) throw new InvalidOperationException("Can't find the portal files. Restore the Generated folder from a backup.");
        var batch = editing?.rig == rig ? editing : null;
        if (batch?.folder != null) return batch.folder;
        var folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(work, "Clips"));
        if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("Can't create a clip folder. Check that the Generated folder is writable.");
        // The saved VRCFury path still identifies a missing asset after a menu rename.
        var actions = Clips(rig.parent.gameObject).Select(x => (x.host, x.wrapper, x.clip,
            path: x.clip ? AssetDatabase.GetAssetPath(x.clip) :
                (x.wrapper.GetType().GetField("id")?.GetValue(x.wrapper) as string)?.Split('|').Last() ?? "")).ToList();
        var assign = new List<Action>();
        foreach (var name in names)
        {
            var label = menu + "/" + (name switch { "PortalOn" => "Portal On", "PlaceB" => "Place B (left hand)", _ => name });
            // Prefer the rig's own actions. A moved toggle can still be identified by its generated clip.
            var generated = actions.Where(x => x.path.StartsWith(work + "/", StringComparison.Ordinal)
                && x.path.EndsWith("/" + name + ".anim", StringComparison.Ordinal)).ToList();
            var matches = generated.Where(x => x.host.transform.IsChildOf(rig)).ToList();
            if (matches.Count == 0) matches = generated;
            if (matches.Count == 0) matches = actions.Where(x => x.host.transform.IsChildOf(rig) && FuryName(x.host) == label)
                .OrderByDescending(x => x.clip != null).Take(1).ToList();
            if (matches.Count == 0 && (name == "Arrows" || name == "Size") && !HasToggle(rig.gameObject, label)) continue;
            // A toggle the user deleted still has its clip in the folder. New exits copy their values from it.
            var source = matches.Count > 0 ? matches[0].clip : AssetDatabase.FindAssets(name + " t:AnimationClip", new[] { work })
                .Select(AssetDatabase.GUIDToAssetPath).Where(f => f.EndsWith("/" + name + ".anim", StringComparison.Ordinal) && !f.StartsWith(folder + "/", StringComparison.Ordinal))
                .OrderByDescending(System.IO.File.GetLastWriteTimeUtc).Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).FirstOrDefault(c => c);
            if (!source || matches.Any(x => x.clip != source))
                throw new InvalidOperationException($"Check the animation clip for {label}. Echo needs one working clip.");
            var copy = UnityEngine.Object.Instantiate(source);
            copy.name = source.name;
            AssetDatabase.CreateAsset(copy, $"{folder}/{name}.anim");
            if (!EditorUtility.IsPersistent(copy)) throw new InvalidOperationException($"Couldn't save {name}. Check that the Generated folder is writable.");
            foreach (var x in matches) assign.Add(() => SetClip(x.host, x.wrapper, copy));
        }
        batch?.prepare(folder);
        foreach (var set in assign) set();
        if (batch != null) batch.folder = folder;
        return folder;
    }

    // drops curves on removed objects (exact path, or anything under a path ending in "/") from the rig clips in a folder
    public static int DropCurves(string clipFolder, IEnumerable<string> paths)
    {
        var list = paths.ToList(); int n = 0;
        bool Gone(string p) => list.Any(x => x.EndsWith("/") ? p.StartsWith(x, StringComparison.Ordinal) : p == x);
        foreach (var name in new[] { "PortalOn", "Reach", "Upright", "Arrows", "Size", "PlaceB" })
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{clipFolder}/{name}.anim");
            if (!clip) continue;
            foreach (var b in AnimationUtility.GetCurveBindings(clip).Where(b => Gone(b.path)).ToArray()) { AnimationUtility.SetEditorCurve(clip, b, null); n++; }
            EditorUtility.SetDirty(clip);
        }
        return n;
    }

    public static bool HasToggle(GameObject host, string name) =>
        host.GetComponents<MonoBehaviour>().Any(m => m && m.GetType().FullName == "VF.Model.VRCFury"
            && m.GetType().GetField("content")?.GetValue(m) is object c && c.GetType().GetField("name")?.GetValue(c) as string == name);

    public static AnimationClip Clip(string folder, string name, Action<AnimationClip> fill)
    {
        // reinstall: refill the existing clip (same GUID) instead of piling up "PlaceA 1", "PlaceA 2", ...
        var path = $"{folder}/{name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip) { clip.ClearCurves(); fill(clip); EditorUtility.SetDirty(clip); return clip; }
        clip = new AnimationClip { name = name };
        fill(clip);
        AssetDatabase.CreateAsset(clip, path);
        if (!EditorUtility.IsPersistent(clip)) throw new InvalidOperationException($"Couldn't save {path}.");
        return clip;
    }

    static void Set(AnimationClip c, string path, Type type, string prop, float v) =>
        AnimationUtility.SetEditorCurve(c, EditorCurveBinding.FloatCurve(path, type, prop), AnimationCurve.Constant(0, 1f / 60f, v));
}
