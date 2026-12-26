using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using Params = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters;

// Echo Portals planner: pick how many orange exits, the clone and full portaling, see what each costs against VRChat's limits
// before anything is built, then Apply. Every extra "body" (an orange exit, the clone's two, the way back) is a full copy of
// your portal meshes driven by one constraint per moving bone, so the constraint limit (2,000) is what runs out first.
public class PortalPlanner : EditorWindow
{
    public const int ConstraintCap = 2000, ContactCap = 256;
    // VRChat PC performance ranks: the most allowed for "Poor"; past it is "Very Poor" (still uploads; people who hide
    // Very Poor avatars see your fallback instead)
    const int PoorSkins = 16, PoorSlots = 32, PoorTris = 70000, PoorConstraints = 350, PoorContacts = 32;

    GameObject avatar;
    int exits = 1; bool clone, full;
    Now loaded;
    PortalRigid rigid;
    bool refreshRigid;
    Now measured;
    string outfits;
    GameObject measuredRoot;
    void OnHierarchyChange() { measured = null; refreshRigid = true; Repaint(); }
    void OnProjectChange() => OnHierarchyChange();
    bool showCamera;
    void OnEnable()
    {
        ObjectChangeEvents.changesPublished += OnEdits;
        SceneView.duringSceneGui += DrawCameraGuide;
    }
    void OnDisable()
    {
        ObjectChangeEvents.changesPublished -= OnEdits;
        SceneView.duringSceneGui -= DrawCameraGuide;
        if (showCamera) SceneView.RepaintAll();
    }
    void OnEdits(ref ObjectChangeEventStream edits)
    {
        for (int i = 0; i < edits.length; i++)
            if (edits.GetEventType(i) is ObjectChangeKind.ChangeGameObjectOrComponentProperties or ObjectChangeKind.ChangeAssetObjectProperties)
            { OnHierarchyChange(); return; }
    }
    void OnFocus() { refreshRigid = true; }
    Vector2 scroll;

    const string MenuTitle = "Planner (what fits, what it costs)";
    internal const string MenuPath = "Tools > Echo Portals > " + MenuTitle;
    [MenuItem("Tools/Echo Portals/" + MenuTitle)]
    static void Open() { if (Application.isBatchMode) { Debug.Log("Open Planner in the Unity Editor."); return; } var w = GetWindow<PortalPlanner>("Echo Portals planner"); w.minSize = new Vector2(420, 520); }

    void OnSelectionChange() { Repaint(); }

    // ---- what the avatar has now ------------------------------------------------------------------------------------
    public sealed class Now
    {
        public Transform rig;
        public int exits; public bool clone, full;
        public int bodyCopies;
        public int constraints, contacts, skins, slots, tris;
        public int portalSkins, portalSlots, portalTris, perCopyConstraints;
        public int optional, skipped, plugReceivers;
        public int beforeBits, sliderBits, toggleBits;
        public bool incompleteBits, bitsAvailable;
        internal readonly List<(string menu, string parameter, int bits)> shared = new();
        internal readonly HashSet<string> existing = new();
        public bool sps;
        public int fullContacts;   // the way back on THIS avatar: the orange sensor + a probe on each probed bone it has
        // the last test or upload build of this avatar (EditorPrefs, written by PortalBuildBounds)
        public bool built; public int builtConstraints, builtContacts, builtCopies; public bool builtFull; public int builtFullContacts; public string builtAt;
    }

    // A scene duplicate can share every generated asset, even the blueprint ID.
    // Record against the scene object. Resolve SDK clones before build tools
    // consume their references, and never guess between identical candidates.
    static string Blueprint(GameObject avatar)
    {
        var pm = avatar.GetComponent<VRC.Core.PipelineManager>();
        return pm ? pm.blueprintId ?? "" : "";
    }

    internal static string SourceKey(GameObject avatar)
    {
        if (!avatar.name.EndsWith("(Clone)", StringComparison.Ordinal)) return InstanceKey(avatar);
        var name = avatar.name.Substring(0, avatar.name.Length - "(Clone)".Length).TrimEnd();
        var blueprint = Blueprint(avatar);
        var work = PortalInstaller.WorkFolder(avatar);
        if (work == null) return null;
        var sources = Resources.FindObjectsOfTypeAll<VRCAvatarDescriptor>().Where(d => d && d.gameObject != avatar &&
            d.gameObject.scene.IsValid() && d.name == name && Blueprint(d.gameObject) == blueprint &&
            PortalInstaller.WorkFolder(d.gameObject) == work).Take(2).ToArray();
        return sources.Length == 1 ? InstanceKey(sources[0].gameObject, work) : null;
    }

    static string InstanceKey(GameObject avatar, string work = null)
    {
        var global = GlobalObjectId.GetGlobalObjectIdSlow(avatar);
        var id = global.targetObjectId == 0 || string.IsNullOrEmpty(avatar.scene.path)
            ? $"session-{SessionId}-{avatar.GetInstanceID()}" : global.ToString();
        return $"EchoPortals.LastBuild.{Application.dataPath.GetHashCode():x8}.{id}.{Blueprint(avatar)}.{work ?? PortalInstaller.WorkFolder(avatar)}";
    }

    static readonly string SessionId = Guid.NewGuid().ToString("N");
    public static string BuildKey(GameObject avatar) => InstanceKey(avatar);

    internal static int Tris(Mesh m) { if (!m) return 0; int n = 0; for (int i = 0; i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3; return n; }

    public static Now Measure(GameObject root)
    {
        var n = new Now { rig = root.transform.Find(PortalBuilder.RigName) };
        var renderers = root.GetComponentsInChildren<Renderer>(true).Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToList();
        n.skins = renderers.Count(r => r is SkinnedMeshRenderer);
        n.slots = renderers.Sum(r => r.sharedMaterials.Length);
        n.tris = renderers.Sum(r => Tris(r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null));
        n.constraints = root.GetComponentsInChildren<VRC.Dynamics.VRCConstraintBase>(true).Length + root.GetComponentsInChildren<UnityEngine.Animations.IConstraint>(true).Length;
        n.contacts = root.GetComponentsInChildren<ContactBase>(true).Length;
        n.fullContacts = PortalFull.ContactsFor(root);
        n.sps = root.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m && (m.GetType().Name == "VRCFuryHapticSocket" || m.GetType().Name == "VRCFuryHapticPlug"));
        MeasureBits(root, n);
        if (!n.rig) return n;
        n.exits = PortalExits.All(n.rig).Count;
        n.clone = n.rig.Find("Clone1");
        n.full = PortalFull.Installed(n.rig);
        n.bodyCopies = PortalExits.BodyCopies(n.rig);
        var wearer = PortalBuilder.Wearers(root.transform, n.rig);
        wearer.RemoveAll(w => PortalBuilder.EchoPuppet(w.transform, root.transform));
        n.portalSkins = wearer.Count; n.portalSlots = wearer.Sum(s => s.sharedMaterials.Length); n.portalTris = wearer.Sum(s => Tris(s.sharedMesh));
        var flip = n.rig.Find("PortalB/Flip");
        n.perCopyConstraints = flip ? flip.GetComponentsInChildren<VRC.Dynamics.VRCConstraintBase>(true).Length : 0;
        // Remove the last build's rigid constraints before adding the current selection's estimate.
        var rec = EditorPrefs.GetString(BuildKey(root), "").Split('|');
        if (rec.Length >= 6 && int.TryParse(rec[0], out var bc) && int.TryParse(rec[1], out var bk) && int.TryParse(rec[2], out var be) && int.TryParse(rec[3], out var bx))
        { n.built = true; n.builtConstraints = bc - bx; n.builtContacts = bk; n.builtCopies = be; int.TryParse(rec[4], out n.builtFullContacts); n.builtFull = n.builtFullContacts > 0; n.builtAt = rec[5]; }
        if (n.built && rec.Length > 6 && int.TryParse(rec[6], out n.optional)) n.builtConstraints -= n.optional;
        if (n.built && rec.Length > 7) int.TryParse(rec[7], out n.skipped);
        if (n.built && rec.Length > 8) int.TryParse(rec[8], out n.plugReceivers);
        return n;
    }

    // The SDK introduced per-parameter widths after fixed eight-bit numbers.
    // VRCFury sets its own default on sliders. Keep older SDKs and optional VF references working.
    static readonly System.Reflection.MethodInfo width = typeof(Params.Parameter).GetMethod("GetBitWidthByType", Type.EmptyTypes);
    static readonly System.Reflection.MethodInfo fixedWidth = typeof(Params).GetMethod("TypeCost", new[] { typeof(Params.ValueType) });
    static int Bits(Params.Parameter p) => Convert.ToInt32(width != null ? width.Invoke(p, null) :
        fixedWidth.Invoke(null, new object[] { p.valueType }));
    static object Field(object model, string field) => model?.GetType().GetField(field)?.GetValue(model);
    static IEnumerable<object> Entries(object model, string field) =>
        (Field(model, field) as System.Collections.IEnumerable)?.Cast<object>() ?? Enumerable.Empty<object>();

    static void MeasureBits(GameObject root, Now n)
    {
        // DisableSyncForAapsService runs after merging. A curve in a later
        // controller can make an earlier global parameter local-only.
        var costs = new Dictionary<(object scope, string name), int>();
        void Add(object scope, string name, int bits)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (scope == null) n.existing.Add(name);
            if (bits == 0 || !costs.ContainsKey((scope, name))) costs[(scope, name)] = bits;
        }
        var muscles = new HashSet<string>(HumanTrait.MuscleName);
        IEnumerable<string> Animated(RuntimeAnimatorController fx) => fx.animationClips.Where(c => c).Distinct()
            .SelectMany(AnimationUtility.GetCurveBindings).Where(b => b.type == typeof(Animator) && b.path == "" &&
                !muscles.Contains(b.propertyName)).Select(b => b.propertyName).Distinct();
        try
        {
            n.toggleBits = Bits(new Params.Parameter { valueType = Params.ValueType.Bool });
            var number = Bits(new Params.Parameter { valueType = Params.ValueType.Float });
            n.sliderBits = 2 * number;
            var d = root.GetComponent<VRCAvatarDescriptor>();
            const string assembly = ", VRCFury-Editor-Avatars";
            var vf = Type.GetType("VF.Feature.ToggleBuilder" + assembly);
            var standard = vf?.GetField("DefaultSliderBitWidth", System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(null);
            var builtins = Type.GetType("VF.Feature.FullControllerBuilder" + assembly)?.GetField("VRChatGlobalParams")
                ?.GetValue(null) as ISet<string>;
            if (vf == null || builtins == null || Type.GetType("VF.Model.VRCFury, VRCFury") == null) return;
            if (d && d.customExpressions && d.expressionParameters)
                foreach (var p in d.expressionParameters.parameters ?? Array.Empty<Params.Parameter>())
                    if (p != null && !builtins.Contains(p.name)) Add(null, p.name, p.networkSynced ? Bits(p) : 0);
            if (!d || !d.customExpressions || !d.expressionParameters) n.incompleteBits = true;   // VRCFury adds VRChat's default parameters
            if (d && d.customizeAnimationLayers)
                foreach (var layer in d.baseAnimationLayers)
                    if (layer.type == VRCAvatarDescriptor.AnimLayerType.FX && !layer.isDefault && layer.animatorController)
                        foreach (var name in Animated(layer.animatorController)) Add(null, name, 0);
            int Slider(object model)
            {
                if (!(standard is int value)) return number;
                if (Field(model, "sliderBitWidthOverride") is int bits && bits != 0)
                    return Mathf.Clamp(bits, Convert.ToInt32(typeof(Params.Parameter).GetField("MinBitWidth").GetValue(null)),
                        Convert.ToInt32(typeof(Params.Parameter).GetField("MaxBitWidth").GetValue(null)));
                return value;
            }
            // Without VRCFury's public API, Echo clones the first toggle with a clip, including any slider width override.
            var template = Field(PortalMenu.Template(root), "content");
            int reach = Slider(template), size = reach;
            foreach (var c in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!c) continue;
                var type = c.GetType();
                if (type.FullName != "VF.Model.VRCFury")
                {
                    if (type.Name is "ModularAvatarParameters" or "ModularAvatarMenuItem" or "VRCFuryHapticSocket" or "VRCFuryHapticPlug")
                        n.incompleteBits = true;
                    continue;
                }
                if (c.GetComponentsInParent<Transform>(true).Any(t => t.CompareTag("EditorOnly"))) continue;
                var feature = Field(c, "content");
                if (n.rig && c.transform.IsChildOf(n.rig))
                {
                    var menu = Field(feature, "name") as string;
                    if (menu == "Portal/Reach") reach = Slider(feature);
                    if (menu == "Portal/Size") size = Slider(feature);
                    // Echo creates private toggles, but a user may have made one global.
                    if (menu != null && menu.StartsWith("Portal/", StringComparison.Ordinal) &&
                        Field(feature, "useGlobalParam") is true && Field(feature, "globalParam") is string key &&
                        !string.IsNullOrWhiteSpace(key))
                    {
                        if (builtins?.Contains(key) == true) n.existing.Add(key);
                        n.shared.Add((menu, key, Field(feature, "slider") is true ? Slider(feature) : n.toggleBits));
                    }
                    continue; // plan the complete Echo menu once, even on an installed avatar
                }
                if (feature != null) Count(feature);
                else n.incompleteBits = true;
                foreach (var old in Entries(Field(c, "config"), "features")) Count(old);
            }
            n.sliderBits = reach + size;
            n.beforeBits += costs.Values.Sum();
            n.bitsAvailable = true;

            void Count(object model)
            {
                if (model?.GetType().Name == "Toggle")
                {
                    var global = Field(model, "useGlobalParam") is true ? Field(model, "globalParam") as string : null;
                    if (global != null && builtins?.Contains(global) == true) return;
                    bool slider = Field(model, "slider") is true;
                    if (slider && new[] { "state", "localState" }.Any(s => Entries(Field(model, s), "actions")
                        .Any(a => a?.GetType().Name == "FlipBookBuilderAction"))) { n.incompleteBits = true; return; }
                    int cost = slider ? Slider(model) : n.toggleBits;
                    if (string.IsNullOrWhiteSpace(global)) n.beforeBits += cost; // VF reserves a unique name per toggle
                    else Add(null, global, cost);
                    return;
                }
                if (model?.GetType().Name != "FullController") { n.incompleteBits = true; return; }

                // FullControllerBuilder rewrites a private name once per feature. Global
                // names share the descriptor's namespace. FX-only floats cost nothing.
                var parameters = new List<Params.Parameter>();
                void ReadAsset(object wrapper)
                {
                    var asset = PortalMenu.ResolveAsset(Field(wrapper, "objRef") as Params, Field(wrapper, "id") as string);
                    if (asset && asset.parameters != null) parameters.AddRange(asset.parameters.Where(p => p != null));
                    else n.incompleteBits = true;
                }
                foreach (var entry in Entries(model, "prms")) ReadAsset(Field(entry, "parameters"));
                if (Field(model, "parameters") is object legacy && (Field(legacy, "objRef") is Params ||
                    !string.IsNullOrEmpty(Field(legacy, "id") as string))) ReadAsset(legacy);
                if (Field(model, "prms") == null) n.incompleteBits = true;
                bool go = parameters.Any(p => p.name == "Go/Locomotion") && Entries(model, "controllers")
                    .Any(e => Field(e, "type") is VRCAvatarDescriptor.AnimLayerType.Base);
                void ControllerParam(string name, int bits)
                {
                    if (string.IsNullOrWhiteSpace(name)) return;
                    if (builtins.Contains(name)) return;
                    if (name == "_VRCF_InhibitHandControls") { Add(model, name, bits); return; }
                    if (go) { Add(null, name.StartsWith("Go/", StringComparison.Ordinal) ? name : "Go/" + name, bits); return; }
                    bool global = Field(model, "allNonsyncedAreGlobal") is true;
                    foreach (var rule in Entries(model, "globalParams").OfType<string>())
                    {
                        var pattern = rule.TrimStart('!');
                        if (!(pattern.EndsWith("*", StringComparison.Ordinal) ?
                            name.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.Ordinal) : name == pattern)) continue;
                        global = !rule.StartsWith("!", StringComparison.Ordinal);
                        if (!global) break;
                    }
                    Add(global ? null : model, name, bits);
                }
                foreach (var p in parameters) ControllerParam(p.name, p.networkSynced ? Bits(p) : 0);
                ControllerParam(Field(model, "toggleParam") as string, n.toggleBits);
                foreach (var entry in Entries(model, "controllers").Where(e => Field(e, "type") is VRCAvatarDescriptor.AnimLayerType.FX))
                {
                    var wrapper = Field(entry, "controller");
                    var fx = PortalMenu.ResolveAsset(Field(wrapper, "objRef") as RuntimeAnimatorController, Field(wrapper, "id") as string);
                    if (!fx) { n.incompleteBits = true; continue; }
                    foreach (var name in Animated(fx)) ControllerParam(name, 0);
                }
            }
        }
        catch (Exception) { n.incompleteBits = true; } // an unfamiliar feature mustn't block Planner
    }

    // ---- what a plan costs -------------------------------------------------------------------------------------------
    public sealed class Cost { public int copies, constraints, contacts, skins, slots, tris, echoBits, totalBits; public bool fromBuild, straight; }

    public static Cost Plan(Now n, int exits, bool clone, bool full)
    {
        int copies = exits + (clone ? 2 : 0) + (full ? 1 : 0);
        int dCopies = copies - n.bodyCopies;
        int dTwin = (full ? 1 : 0) - (n.full ? 1 : 0);   // the twin is your meshes again on your own bones: meshes, no constraints
        // outside the body copies: the clone's anchor, HipsRel, two spots, two rings and its InA (7); full portaling's InB (1)
        int dExtra = ((clone ? 7 : 0) - (n.clone ? 7 : 0)) + ((full ? 1 : 0) - (n.full ? 1 : 0));
        // a build that matches the scene (same body copies) is the real, trimmed count to start from; added copies are
        // counted untrimmed (the build trims ~5-10% of them), so the estimate errs high
        bool fromBuild = n.built && n.builtCopies == n.bodyCopies;
        // Full portaling can fit by dropping the optional receivers counted in the last build.
        int contacts = n.built
            ? n.builtContacts + ((full ? n.fullContacts : 0) - (n.builtFull ? n.builtFullContacts : 0))
            : n.contacts + (full ? n.fullContacts : 0) - (n.full ? 1 : 0);   // only the sensor exists in the scene
        bool straight = contacts > ContactCap && contacts - n.plugReceivers <= ContactCap;
        int echoBits = n.sliderBits + n.toggleBits * (8 + 2 * (exits - 1) + (clone ? 4 : 0) + (full ? 1 : 0));
        if (n.shared.Count > 0)
        {
            var used = new HashSet<string>(n.existing);
            foreach (var (menu, parameter, bits) in n.shared)
            {
                if (!clone && menu.StartsWith("Portal/Clone 1/", StringComparison.Ordinal) || !full && menu == "Portal/Full portaling") continue;
                bool removed = false;
                for (int i = exits + 1; i <= n.exits; i++)
                    if (menu == $"Portal/Exit {i}" || menu == $"Portal/Place B{i} (left hand)") removed = true;
                if (!removed && !used.Add(parameter)) echoBits -= bits;
            }
        }
        return new Cost
        {
            copies = copies, echoBits = echoBits, totalBits = n.beforeBits + echoBits,
            fromBuild = fromBuild,
            constraints = (fromBuild ? n.builtConstraints : n.constraints) + dCopies * n.perCopyConstraints + dExtra,
            contacts = straight ? contacts - n.plugReceivers : contacts, straight = straight,
            skins = n.skins + (dCopies + dTwin) * n.portalSkins,
            slots = n.slots + (dCopies + dTwin) * n.portalSlots,
            tris = n.tris + (dCopies + dTwin) * n.portalTris,
        };
    }

    // portal assets live next to the portal materials: <base>/Mats/..., <base>/Clips, <base>/Swaps
    public static (string clips, string mats, string swaps) Folders(GameObject root, Transform rig)
    {
        // the avatar's own "Portal On" clip says where its portal files are (a renamed avatar keeps them)
        var b = PortalInstaller.WorkFolder(root) ?? throw new InvalidOperationException("Can't find the portal files. Restore the Generated folder from a backup.");
        var on = PortalMenu.ToggleClip(rig.gameObject, "Portal/Portal On");
        string clips = on ? System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(on)).Replace('\\', '/') : b + "/Clips";
        // the portal materials sit in <base>/Mats or one folder below it (copy and swap variants in Copy/ and Swap/)
        var mat = root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(s => !s.transform.IsChildOf(rig) && s.rootBone && s.rootBone.name == "FrameA")
            .SelectMany(s => s.sharedMaterials).Select(AssetDatabase.GetAssetPath).FirstOrDefault(p => p.StartsWith(b + "/Mats/", StringComparison.Ordinal));
        var matFolder = b + "/Mats";
        if (mat != null)
        {
            var rest = mat.Substring(matFolder.Length + 1);
            if (rest.Contains("/") && !rest.StartsWith("Copy/") && !rest.StartsWith("Swap/")) matFolder += "/" + rest.Substring(0, rest.IndexOf('/'));
        }
        return (clips, matFolder, b + "/Swaps");
    }

    // ---- window ------------------------------------------------------------------------------------------------------
    void CameraSettings(Transform rig)
    {
        EditorGUI.BeginChangeCheck();
        showCamera = EditorGUILayout.Foldout(showCamera, "Clone view camera (snoot clearance)", true);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        if (!showCamera) return;
        var follow = PortalCloneView.CameraFollow(rig);
        if (!follow)
        {
            EditorGUILayout.HelpBox("This rig has no standard Clone view camera. Check CloneCam and EyeInA. Installs from 0.1 need Remove and Install to add Clone view.", MessageType.Info);
            return;
        }
        EditorGUILayout.LabelField("Look at your avatar from the side in Scene view. Move the orange dot just clear of the muzzle. Distances scale with the avatar. Changes apply immediately and support Undo.", EditorStyles.wordWrappedMiniLabel);
        var cm = follow.Sources[0].ParentPositionOffset * 100f;
        EditorGUI.BeginChangeCheck();
        float up = EditorGUILayout.Slider("Up (cm)", cm.y, 0, 30);
        float forward = EditorGUILayout.Slider("Forward (cm)", cm.z, 0, 50);
        if (EditorGUI.EndChangeCheck()) PortalCloneView.SetClearance(follow, up, forward);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Try 5 cm up, 10 cm forward")) PortalCloneView.SetClearance(follow, 5, 10);
            if (GUILayout.Button("Reset to eyes")) PortalCloneView.SetClearance(follow, 0, 0);
        }
    }

    // Show the equivalent camera position on the original avatar at rest, before the portal flip.
    void DrawCameraGuide(SceneView view)
    {
        if (!showCamera || !avatar || EditorApplication.isPlayingOrWillChangePlaymode || Event.current.type != EventType.Repaint) return;
        var rig = avatar.transform.Find(PortalBuilder.RigName);
        var descriptor = avatar.GetComponent<VRCAvatarDescriptor>();
        var follow = rig ? PortalCloneView.CameraFollow(rig) : null;
        if (!follow || !descriptor) return;
        var eye = avatar.transform.TransformPoint(descriptor.ViewPosition);
        var camera = avatar.transform.TransformPoint(descriptor.ViewPosition + follow.Sources[0].ParentPositionOffset);
        using (new Handles.DrawingScope(new Color(1f, 0.55f, 0.08f)))
        {
            Handles.DrawDottedLine(eye, camera, 4f);
            Handles.SphereHandleCap(0, camera, Quaternion.identity, HandleUtility.GetHandleSize(camera) * 0.08f, EventType.Repaint);
            Handles.Label(camera, "  Clone view");
        }
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var sel = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<VRCAvatarDescriptor>(true) : null;
        if (!avatar && sel) { avatar = sel.gameObject; loaded = null; }
        var picked = (GameObject)EditorGUILayout.ObjectField("Avatar", avatar, typeof(GameObject), true);
        if (picked != avatar) { avatar = picked; loaded = null; }
        if (!avatar || EditorUtility.IsPersistent(avatar) || !avatar.GetComponent<VRCAvatarDescriptor>())
        {
            EditorGUILayout.HelpBox("Drag your avatar (the object with the VRC Avatar Descriptor) from the scene into the box above.", MessageType.Info);
            EditorGUILayout.EndScrollView(); return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("Leave play mode to plan or change the portals.", MessageType.Info);
            EditorGUILayout.EndScrollView(); return;
        }
        if (measured == null || measuredRoot != avatar)
        {
            outfits = null;
            measured = Measure(avatar);
            measuredRoot = avatar;
        }
        var now = measured;
        if (!now.rig)
        {
            EditorGUILayout.HelpBox("Echo Portals is not on this avatar yet. Install puts one blue and one orange portal on it; then come back here to add more.", MessageType.Info);
            ShowBits(now, Plan(now, 1, false, false));
            EditorGUILayout.LabelField("Use Remove to uninstall. Undo does not remove the generated files.", EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Install Echo Portals", GUILayout.Height(28)))
                Run(() => PortalInstaller.InstallOrSay(avatar));
            EditorGUILayout.EndScrollView(); return;
        }
        PortalRefresh.Planner(avatar);
        var problem = PortalInstaller.EditProblem(now.rig);
        if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Info);
        if (loaded?.rig != now.rig) { loaded = null; rigid = null; }
        if (loaded == null || exits == Mathf.Max(1, loaded.exits)) exits = Mathf.Max(1, now.exits);
        if (loaded == null || clone == loaded.clone) clone = now.clone;
        if (loaded == null || full == loaded.full) full = now.full;
        loaded = now;

        if (GUILayout.Button("Check outfit changes")) outfits = PortalInstaller.OutfitChanges(avatar, now.rig);
        if (outfits != null) EditorGUILayout.HelpBox(outfits, MessageType.Info);
        using (new EditorGUI.DisabledScope(problem != null)) CameraSettings(now.rig);
        EditorGUILayout.LabelField("What you want", EditorStyles.boldLabel);
        EditorGUILayout.LabelField($"Every extra body is a full copy of your portal meshes ({now.portalSkins} meshes, {now.portalSlots} material slots, {now.portalTris:N0} triangles) " +
            $"moved by about {now.perCopyConstraints} constraints. They share your meshes and textures, so the download barely grows; " +
            $"the limits are VRChat's 2,000 constraints and the performance rank.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space(4);
        exits = EditorGUILayout.IntSlider(new GUIContent("Orange exits", "Where what goes into blue comes out. Each one is one body copy."), exits, 1, PortalExits.Max);
        EditorGUILayout.LabelField("Each orange exit: 1 body copy. Your hand into blue shows at every orange exit you have switched on.", EditorStyles.wordWrappedMiniLabel);
        clone = EditorGUILayout.ToggleLeft(new GUIContent("Clone with its own portals", "A live copy of you standing where you put it, cut by its own blue ring."), clone);
        EditorGUILayout.LabelField("The clone: 2 body copies (the clone itself + what comes out of its orange ring).", EditorStyles.wordWrappedMiniLabel);
        full = EditorGUILayout.ToggleLeft(new GUIContent("Full portaling (the way back)", "Push into ORANGE and come out of BLUE too."), full);
        EditorGUILayout.LabelField($"The way back: 1 body copy (what comes out of blue) + your meshes once more (cut at orange, no constraints) + {now.fullContacts} contacts. " +
            "One ring at a time: while something of yours is in orange, blue doesn't cut you. It works for you, not for the clone (that would be 2 more body copies).", EditorStyles.wordWrappedMiniLabel);

        var c = Plan(now, exits, clone, full);
        EditorGUILayout.LabelField(PortalRigid.Description, EditorStyles.wordWrappedMiniLabel);
        if (rigid != null || PortalRigid.HasSelection(now.rig) || GUILayout.Button("Show rigid parts"))
        {
            if (rigid == null || refreshRigid) rigid = PortalRigid.Preview(now.rig, rigid);
            refreshRigid = false;
            rigid.Draw(c, exits, clone, full);
        }
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("What it costs", EditorStyles.boldLabel);
        ShowBits(now, c);
        Bar($"Body copies: {c.copies} of {PortalExits.MaxCopies}", c.copies / (float)PortalExits.MaxCopies);
        Bar($"Constraints: about {c.constraints:N0} of {ConstraintCap:N0}" + (c.fromBuild ? $" (from your build {now.builtAt})" : " (the build trims some)"), c.constraints / (float)ConstraintCap);
        if (now.optional > 0) EditorGUILayout.LabelField($"Your last build used {now.optional} extra constraints so accessories such as helmets and weapons follow you on the copy. They are added only if they fit.", EditorStyles.wordWrappedMiniLabel);
        if (now.skipped > 0) EditorGUILayout.LabelField($"In your last build the {now.skipped} extra constraints for accessories such as helmets and weapons didn't fit. Their copies stayed at the ring.", EditorStyles.wordWrappedMiniLabel);
        Bar(now.built ? $"Contacts: about {c.contacts} of {ContactCap} (from your build {now.builtAt})" : $"Contacts: {c.contacts} of {ContactCap}{(now.sps ? " + SPS copies at build" : "")}", c.contacts / (float)ContactCap);
        Rank("Skinned meshes", c.skins, PoorSkins);
        Rank("Material slots", c.slots, PoorSlots);
        Rank("Triangles", c.tris, PoorTris);
        Rank("Constraints (rank)", c.constraints, PoorConstraints);
        Rank("Contacts (rank)", c.contacts, PoorContacts);
        EditorGUILayout.LabelField("Very Poor still uploads. People who hide Very Poor avatars see your fallback.", EditorStyles.wordWrappedMiniLabel);
        if (now.sps && !now.built) EditorGUILayout.HelpBox("The first build counts the SPS contacts added at orange exit 1. If they exceed 256, Echo leaves out the receivers that bend the SPS 3 plug on the copy. The build stops if you're still over 256.", MessageType.Info);
        if (c.straight) EditorGUILayout.HelpBox($"To fit 256 contacts, the plug at orange exit 1 would stay straight ({now.plugReceivers} receivers left out).", MessageType.Warning);

        var errors = new List<string>();
        if (c.copies > PortalExits.MaxCopies) errors.Add($"{c.copies} body copies is more than {PortalExits.MaxCopies}. Use fewer orange exits, or drop the clone or the way back.");
        if (c.constraints > ConstraintCap) errors.Add($"About {c.constraints:N0} constraints: VRChat won't take more than {ConstraintCap:N0}. Use fewer bodies.");
        if (c.contacts > ContactCap) errors.Add($"{c.contacts} contacts: VRChat won't take more than {ContactCap}.");
        foreach (var e in errors) EditorGUILayout.HelpBox(e, MessageType.Error);

        EditorGUILayout.Space(8);
        bool layout = exits != Mathf.Max(1, now.exits) || clone != now.clone || full != now.full;
        bool changed = layout || rigid?.Changed == true;
        if (layout) EditorGUILayout.LabelField("You can't undo layout changes. Save the scene first: to go back, reopen it without saving.", EditorStyles.wordWrappedMiniLabel);
        using (new EditorGUI.DisabledScope(layout && problem != null || !changed || errors.Count > 0))
            if (GUILayout.Button(changed ? "Apply" : "Nothing to change", GUILayout.Height(28)))
            {
                if (layout) Apply(now);
                else Run(() => { rigid.Save(); return "Rigid parts saved for the next build."; });
            }
        EditorGUILayout.EndScrollView();
    }

    void CheckLayout(Now now)
    {
        var rig = now.rig;
        Transform Need(string path)
        {
            var t = rig.Find(path);
            if (!t) throw new InvalidOperationException($"Restore Portal/{path} before applying.");
            return t;
        }
        void Frame(string path, string name)
        {
            var frame = PortalBuilder.Frame(Need(path));
            if (!frame || frame.name != name) throw new InvalidOperationException($"Restore {name} under {path} before applying.");
        }
        if (avatar.transform.Cast<Transform>().Count(t => t.name == PortalBuilder.RigName) != 1)
            throw new InvalidOperationException("Keep just one Portal on the avatar before applying.");
        Frame("PortalA", "FrameA");
        Frame("PortalB", "FrameB");
        Need("PortalB/Copy");
        for (int i = 2; i <= now.exits; i++)
        {
            Need("PortalB" + i);
            if (i > exits) continue;
            Need($"PortalB{i}/Copy");
            Frame("PortalB" + i, "FrameB");
            if (exits > now.exits) Need("SpotB" + i);
        }
        if (now.clone && clone) { Need("Clone1/Copy"); Need("CloneB1/Copy"); }
        if (now.full && full) { Need("Twin/Copy"); Need("PortalA/Rev/Copy"); }
        bool addClone = clone && !now.clone;
        if (exits <= now.exits && !addClone && !(full && !now.full)) return;
        var anim = avatar.GetComponent<Animator>();
        var hips = anim && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (!hips) throw new InvalidOperationException("Check the avatar's humanoid Animator and Hips bone before applying.");
        Need("PortalB/Flip/" + hips.name);
        Need("PortalB/Ring");
        Need("PortalA/Ring");
        if (exits > now.exits || addClone)
        {
            Need("SpotB");
            if (!Need("PortalB").GetComponent<VRC.SDK3.Dynamics.Constraint.Components.VRCParentConstraint>())
                throw new InvalidOperationException("Restore the Parent Constraint on PortalB before applying.");
        }
        if (addClone) { Need("SpotA"); Need("PortalA/InA"); }
    }

    void Apply(Now now)
    {
        var gone = new List<string>();
        if (now.full && !full) gone.Add("full portaling (the twin, the way-back body, the orange sensor)");
        if (now.clone && !clone) gone.Add("the clone and its two portals");
        if (exits < now.exits) gone.Add($"orange exit{(now.exits - exits > 1 ? "s" : "")} {string.Join(", ", Enumerable.Range(exits + 1, now.exits - exits))} and where you placed them");
        if (gone.Count > 0 && !PortalInstaller.Ask("This deletes:\n- " + string.Join("\n- ", gone) + "\n\nYou can't undo this. Adding them later starts from scratch.", "Delete and apply")) return;
        Run(() =>
        {
            CheckLayout(now);
            if (rigid?.Changed == true) rigid.CheckSave();
            var (clips, mats, swaps) = Folders(avatar, now.rig);
            var prepared = PortalSwaps.Prepare(avatar, now.rig, swaps);
            var needed = new List<string>();
            if (exits != now.exits) needed.Add("PortalOn");
            if (exits != now.exits || clone != now.clone) needed.AddRange(new[] { "Reach", "Upright", "Arrows", "Size" });
            if (full != now.full) needed.Add("PlaceB");
            if (full && !now.full && !needed.Contains("Size")) needed.Add("Size");
            using var edit = new PortalMenu.LayoutEdit(now.rig);
            edit.prepare = folder =>
            {
                void Create(string name) => PortalMenu.Clip(folder, name, _ => { });
                for (int i = now.exits + 1; i <= exits; i++) { Create("Exit" + i); Create("PlaceB" + i); }
                if (clone && !now.clone) { Create("Clone1"); Create("PlaceClone1"); Create("PlaceCA1"); Create("PlaceCB1"); }
                if (full && !now.full)
                {
                    Create("FullArm"); Create("FullModeA"); Create("FullModeB");
                    if (Type.GetType("com.vrcfury.api.FuryComponents, com.vrcfury.api") == null ||
                        !UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(folder + "/FullPortal.controller"))
                        throw new InvalidOperationException("Couldn't create the full portaling controller. Check VRCFury and the Generated folder.");
                }
            };
            clips = PortalMenu.EditClips(now.rig, "Portal", needed.ToArray());
            try
            {
                var log = new List<string>();
                // Remove first to free the shared budget.
                if (now.full && !full) log.Add(PortalFull.Remove(avatar, clips, mats, null));
                if (now.clone && !clone) log.Add(PortalClone.Remove(avatar, 1, clips, mats, null));
                if (exits < now.exits) log.Add(PortalExits.RemoveExtra(avatar, exits, clips));
                if (exits > now.exits) log.Add(PortalExits.Add(avatar, exits, clips, mats, null));
                if (!now.clone && clone) log.Add(PortalClone.Add(avatar, 1, clips, mats, null));
                if (!now.full && full) log.Add(PortalFull.Add(avatar, clips, mats, null));
                log.Add(PortalSwaps.Apply(avatar, mats, swaps, prepared).Trim());
                if (rigid?.Changed == true) rigid.Save();
                AssetDatabase.SaveAssets();
                return string.Join("\n", log);
            }
            catch (Exception e)
            {
                // No Undo here: VRCFury parts added along the way can crash Unity when they are undone.
                throw new InvalidOperationException("Apply stopped halfway. To go back, reopen the scene without saving. " + e.Message, e);
            }
        });
    }

    void Run(Func<string> act)
    {
        try { Debug.Log("[Echo Portals] " + act()); }
        catch (Exception e) { Debug.LogError("[Echo Portals] " + e); PortalInstaller.Message(e.Message); }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(avatar.scene);
        loaded = null;
        OnHierarchyChange();
    }

    static void ShowBits(Now n, Cost c)
    {
        if (!n.bitsAvailable)
        {
            EditorGUILayout.LabelField("Synced bits unavailable. Check that VRCFury is installed and up to date.", EditorStyles.wordWrappedLabel);
            return;
        }
        int cap = Params.MAX_PARAMETER_COST;
        var minimum = n.incompleteBits ? "at least " : "";
        EditorGUILayout.LabelField($"Estimated synced bits   Avatar {minimum}{n.beforeBits}  +  Echo {c.echoBits}  =  {minimum}{c.totalBits} of {cap}",
            EditorStyles.wordWrappedLabel);
        EditorGUILayout.HelpBox((n.incompleteBits ? "Some features could not be counted. " : "") +
            $"Above {cap} bits, VRCFury may compress settings with a small sync delay. If compression is off or can't fit them, upload stops. Use fewer toggles or sliders.",
            c.totalBits > cap ? MessageType.Warning : MessageType.Info);
    }

    static void Bar(string label, float fill)
    {
        var rect = EditorGUILayout.GetControlRect(false, 20);
        EditorGUI.ProgressBar(rect, Mathf.Clamp01(fill), label + (fill > 1 ? "  (TOO MANY)" : ""));
    }

    static void Rank(string what, int count, int poor) =>
        EditorGUILayout.LabelField(what, $"{count:N0}{(count > poor ? "  Very Poor" : "")}", count > poor ? EditorStyles.boldLabel : EditorStyles.label);
}

// Lives here and not in its own file: going back to an older .unitypackage leaves new files behind, and they would not compile there.
internal sealed class PortalRefresh : EditorWindow
{
    const string Title = "Refresh portal copies";
    sealed class Row
    {
        public Material copy; public bool selected; public string label;
        public int slot; public List<SkinnedMeshRenderer> exits;
    }
    readonly List<Row> rows = new();
    string folder;
    Vector2 scroll;

    [MenuItem("Tools/Echo Portals/" + Title)]
    static void Menu() => Open(Selection.activeGameObject?.GetComponentInParent<VRCAvatarDescriptor>(true)?.gameObject);

    internal static void Planner(GameObject avatar)
    {
        if (GUILayout.Button(Title)) Open(avatar);
    }

    static void Open(GameObject avatar)
    {
        if (Application.isBatchMode) { Debug.Log("[Echo Portals] Select the materials to refresh in the Unity Editor."); return; }
        var rig = avatar ? avatar.transform.Find(PortalBuilder.RigName) : null;
        if (!rig || EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(avatar) || !avatar.scene.IsValid())
        { EditorUtility.DisplayDialog(Title, "Select an installed avatar in the scene outside Play Mode.", "OK"); return; }
        var window = CreateInstance<PortalRefresh>();
        try
        {
            window.titleContent = new GUIContent(Title);
            window.LoadRows(avatar.transform, rig);
            if (window.rows.Count == 0) throw new InvalidOperationException("No portal materials found. Check your installation.");
            window.ShowModalUtility();
        }
        catch (Exception e) { DestroyImmediate(window); EditorUtility.DisplayDialog(Title, e.Message, "OK"); }
    }

    void OnDisable()
    {
        foreach (var r in rows) if (r.copy && !EditorUtility.IsPersistent(r.copy)) DestroyImmediate(r.copy);
    }

    void LoadRows(Transform root, Transform rig)
    {
        var work = PortalInstaller.RefreshFolder(root.gameObject) ?? throw new InvalidOperationException("Check the portal files and install record, or reinstall Echo Portals.");
        folder = work + "/Mats/Copy";
        // Clone bodies and twins wear the source directly. Their exits and Rev need the inverted cut.
        var containers = PortalExits.Copies(rig).Where(t => t.parent.name != "Twin" && !System.Text.RegularExpressions.Regex.IsMatch(t.parent.name, @"^Clone\d+$"));
        foreach (var pair in PortalBuilder.CopiesByWearer(containers, PortalBuilder.Wearers(root, rig), root))
        {
            var mats = pair.Key.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                var backend = PortalShaders.Cut(m);
                if (backend == null || backend.Inverted(m)) continue;
                var copies = pair.Value.Where(c => i < c.sharedMaterials.Length).ToList();
                if (copies.Count == 0) continue;
                var row = new Row { slot = i, exits = copies, label = $"{AnimationUtility.CalculateTransformPath(pair.Key.transform, root)} [{i}]  {m.name}" };
                rows.Add(row);
                try
                {
                    row.copy = PortalPoiyomi.DetachedCopy(m, m.name);
                    if (!row.copy || !row.copy.shader) continue;
                    if (PortalPoiyomi.Locked(m)) RestoreTransforms(m, row.copy);
                    backend.MakeCopyVariant(m, row.copy, atBuild: false);
                    row.selected = true;
                }
                catch (Exception) { if (row.copy) DestroyImmediate(row.copy); }
            }
        }
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Make new materials for the selected slots at every exit, including the clone's exit. Undo restores the assignments. New files stay in the project. Remove and Install again for menu swaps.", EditorStyles.wordWrappedLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var r in rows)
        {
            using var disabled = new EditorGUI.DisabledScope(!r.copy || !r.copy.shader);
            if (r.copy && r.copy.shader) r.selected = EditorGUILayout.ToggleLeft(r.label, r.selected);
            else EditorGUILayout.LabelField(r.label + " - restore the original shader and unlock first", EditorStyles.wordWrappedLabel);
        }
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("Cancel")) { Close(); return; }
        using var none = new EditorGUI.DisabledScope(!rows.Any(r => r.selected));
        if (!GUILayout.Button("Refresh")) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        try
        {
            PortalPaths.Ensure(folder);
            foreach (var r in rows.Where(r => r.selected))
            {
                // Matches pairs by material name. Give each new file a fresh directory instead of a suffix.
                var dir = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(folder, "Refresh"));
                if (string.IsNullOrEmpty(dir) || r.copy.name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
                    throw new InvalidOperationException("Check the material name and installation folder.");
                var path = $"{dir}/{r.copy.name}.mat";
                if (AssetDatabase.GenerateUniqueAssetPath(path) != path) throw new InvalidOperationException("Choose a new material name.");
                PortalShaders.SaveCopy(r.copy, path, null);
                if (!EditorUtility.IsPersistent(r.copy)) throw new InvalidOperationException("Could not save " + path);
                foreach (var c in r.exits)
                {
                    using var so = new SerializedObject(c);
                    so.FindProperty("m_Materials").GetArrayElementAtIndex(r.slot).objectReferenceValue = r.copy;
                    so.ApplyModifiedProperties();
                }
            }
            Undo.SetCurrentGroupName(Title);
            Undo.CollapseUndoOperations(group);
        }
        catch (Exception e) { Undo.RevertAllDownToGroup(group); EditorUtility.DisplayDialog(Title, e.Message, "OK"); }
        Close();
    }

    static void RestoreTransforms(Material m, Material tmp)
    {
        // Thry can strip the texture transform as well as the texture restored by PortalThry.
        foreach (var n in tmp.GetTexturePropertyNames())
        {
            if (m.GetTag("_stripped_tex_" + n, false) != "" && !tmp.GetTexture(n)) throw new FormatException();
            var tag = "_stripped_st_" + n;
            var st = m.GetTag(tag, false);
            if (string.IsNullOrEmpty(st)) continue;
            var v = st.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            tmp.SetTextureScale(n, new Vector2(v[0], v[1]));
            tmp.SetTextureOffset(n, new Vector2(v[2], v[3]));
            tmp.SetOverrideTag(tag, "");
        }
    }
}
