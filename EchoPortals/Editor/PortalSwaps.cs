using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Menu animations that SWAP materials on a portal body (e.g. hair colour presets) put the
// avatar's original, uncut materials back: in VRChat the wearer's hair then stays visible past ring A.
// Fix: give each such VRCFury Full Controller a portal copy of its controller + clips where every swapped-in material is a
// portal (dissolve) version, and the same swaps also drive the copy body with copy-variant materials.
// Swaps anywhere else (VRCFury Toggles, the avatar's own FX, other tools) are converted at build time by PortalSwapBuild.
public static class PortalSwaps
{
    // The wearer paths are stable across a layout edit. Copy controllers and
    // their external motions now. Bind the new exits only once they exist.
    internal static Dictionary<AnimatorController, AnimatorController> Prepare(GameObject root, Transform rig, string swaps)
    {
        var wearer = PortalBuilder.ByPath(root.transform, PortalBuilder.Wearers(root.transform, rig));
        var result = new Dictionary<AnimatorController, AnimatorController>();
        foreach (var ctrl in PortalInstaller.FullControllers(root).Select(x => x.ctrl).OfType<AnimatorController>().Distinct())
            if (ctrl && ctrl.animationClips.Any(c => c && SwapBindings(c, wearer).Any()))
            {
                if (result.Count == 0) PortalThry.ValidateIfPresent();
                result[ctrl] = CloneController(ctrl, $"{swaps}/{Safe(ctrl.name)}.controller", wearer);
            }
        return result;
    }

    public static string Apply(GameObject root, string matFolder, string swapFolder,
        Dictionary<AnimatorController, AnimatorController> prepared = null)
    {
        if (swapFolder == null) return ""; // Planner applies once after all layout edits
        var wearerMats = new Dictionary<Material, Material>();
        var variants = new Dictionary<Material, Material>();
        var log = new System.Text.StringBuilder();
        var unsupported = new HashSet<string>();
        var rig = root.transform.Find(PortalBuilder.RigName);
        var copyRoots = PortalExits.Copies(rig);
        // bodies that wear YOUR materials (cut like you): the twin and each clone body; every other copy wears copy variants
        var wearerBodies = rig.Cast<Transform>().Where(t => t.name == "Twin" || System.Text.RegularExpressions.Regex.IsMatch(t.name, @"^Clone\d+$")).ToList();
        // wearer portal bodies by avatar path
        var bodies = PortalBuilder.Wearers(root.transform, rig);
        var wearer = PortalBuilder.ByPath(root.transform, bodies);
        var pairsIn = copyRoots.Distinct().Select(c => PortalBuilder.CopyPairs(c, bodies, root.transform)).ToList();

        // Never reuse a controller from a different Apply. The other avatar
        // can be in a closed scene and the source motions may have changed.
        prepared ??= Prepare(root, rig, swapFolder);
        var paths = pairsIn.SelectMany(p => p.Values).Distinct()
            .ToDictionary(c => c, c => AnimationUtility.CalculateTransformPath(c.transform, root.transform));
        foreach (var conversion in prepared)
        {
            var ctrl = conversion.Key;
            var clone = conversion.Value;
            bool isClone = AssetDatabase.GetAssetPath(ctrl).StartsWith(swapFolder + "/", StringComparison.Ordinal);
            var path = AssetDatabase.GetAssetPath(clone);
            int keys = 0, copyCurves = 0;
            foreach (var clip in clone.animationClips.Distinct())
            {
                if (!clip || AssetDatabase.GetAssetPath(clip) != path) continue;
                // Drop copy keys for removed exits, clones and Full before rebuilding the active pairs.
                if (isClone)
                    foreach (var old in AnimationUtility.GetObjectReferenceCurveBindings(clip).Where(b =>
                        b.propertyName.StartsWith("m_Materials", StringComparison.Ordinal) &&
                        b.path.StartsWith(PortalBuilder.RigName + "/", StringComparison.Ordinal) && !root.transform.Find(b.path)).ToArray())
                        AnimationUtility.SetObjectReferenceCurve(clip, old, null);
                foreach (var b in SwapBindings(clip, wearer).ToArray())
                {
                    var skin = wearer[b.path];
                    var frames = AnimationUtility.GetObjectReferenceCurve(clip, b);
                    foreach (var k in frames)
                        if (k.value is Material m && PortalShaders.LilToon.Unsupported(m) && unsupported.Add(m.shader.name))
                            log.AppendLine($"WARNING {skin.name}: lilToon variant {m.shader.name} in a swap can't be cut yet");
                    var wear = frames.Select(k => new ObjectReferenceKeyframe { time = k.time, value = Wearer(k.value as Material, matFolder, wearerMats) ?? k.value }).ToArray();
                    AnimationUtility.SetObjectReferenceCurve(clip, b, wear);
                    keys += wear.Length;
                    var cf = wear.Select(k => new ObjectReferenceKeyframe { time = k.time, value = CopyOf(k.value as Material, variants) }).ToArray();
                    var wl = wear.Select(k => new ObjectReferenceKeyframe { time = k.time, value = k.value is Material wm && PortalShaders.Named(wm) == null ? PortalBuilder.Nothing() : k.value }).ToArray();
                    foreach (var pairs in pairsIn)
                    {
                        if (!pairs.TryGetValue(skin, out var copy)) continue;
                        var cb = EditorCurveBinding.PPtrCurve(paths[copy], typeof(SkinnedMeshRenderer), b.propertyName);
                        AnimationUtility.SetObjectReferenceCurve(clip, cb, wearerBodies.Any(copy.transform.IsChildOf) ? wl : cf);
                        copyCurves++;
                    }
                }
            }
            log.AppendLine($"{ctrl.name} -> {path} ({clone.animationClips.Length} clips, {keys} swap keys to portal materials, {copyCurves} copy curves)");
        }
        foreach (var (comp, _, slot, source) in PortalInstaller.FullControllers(root))
            if (source is AnimatorController ctrl && prepared.TryGetValue(ctrl, out var clone))
                PortalInstaller.AssignController(comp, slot, clone);
        AssetDatabase.SaveAssets();
        return log.Length == 0 ? "no material swaps on portal bodies" : log.ToString();
    }

    static IEnumerable<EditorCurveBinding> SwapBindings(AnimationClip clip, Dictionary<string, SkinnedMeshRenderer> wearer) =>
        AnimationUtility.GetObjectReferenceCurveBindings(clip).Where(b => b.propertyName.StartsWith("m_Materials", StringComparison.Ordinal) && wearer.ContainsKey(b.path));

    static string Revision(Material source)
    {
        var path = AssetDatabase.GetAssetPath(source);
        if (string.IsNullOrEmpty(path)) return Guid.NewGuid().ToString("N").Substring(0, 16);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long local);
        return Hash128.Compute($"{guid}:{local}:{AssetDatabase.GetAssetDependencyHash(path)}").ToString().Substring(0, 16);
    }

    // portal (cut) version of a swapped-in material; null = can't be cut (stencil / custom shader): the wearer keeps it
    static Material Wearer(Material m, string matFolder, Dictionary<Material, Material> wearerMats)
    {
        if (!m || PortalShaders.LilToon.Unsupported(m)) return null;
        var src = AssetDatabase.GetAssetPath(m);
        if (wearerMats.TryGetValue(m, out var c)) return c;
        // An old cached key can still point into another install. Bring its
        // already-cut appearance along when making this avatar's next copy.
        bool cut = PortalShaders.Cut(m) != null;
        if (cut && (!src.StartsWith(PortalPaths.Generated + "/", StringComparison.Ordinal)
            || src.StartsWith(matFolder + "/", StringComparison.Ordinal))) return m;
        var swap = matFolder + "/Swap";
        // a material inside a model file (FBX) has no .mat of its own: named after the material, copied in memory
        bool own = src.EndsWith(".mat", StringComparison.OrdinalIgnoreCase);
        var guid = AssetDatabase.AssetPathToGUID(src);
        var name = own ? System.IO.Path.GetFileNameWithoutExtension(src) : Safe(m.name);
        var path = $"{swap}/{name} {(guid.Length >= 6 ? guid.Substring(0, 6) : "mem")}-{Revision(m)}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing && PortalShaders.Cut(existing) != null) c = existing;
        else
        {
            PortalPaths.Ensure(swap);
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            var backend = PortalShaders.ForInstall(m);
            if (PortalShaders.CopyForInstall(backend, m, own ? src : null, path))
            {
                c = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!cut && !PortalShaders.TryEnableCut(backend, c, new CutContext(CutStage.InstallSwap, m)))
                { AssetDatabase.DeleteAsset(path); c = null; }
            }
        }
        return wearerMats[m] = c;
    }

    // what the copy body shows for a swapped-in material: its copy variant, or nothing if it can't be cut
    static Material CopyOf(Material wearerMat, Dictionary<Material, Material> variants)
    {
        if (!wearerMat) return PortalBuilder.Nothing();
        if (variants.TryGetValue(wearerMat, out var copy)) return copy;
        var backend = PortalShaders.Cut(wearerMat);
        return variants[wearerMat] = backend == null ? PortalBuilder.Nothing() :
            backend.Inverted(wearerMat, checkProperty: false) ? wearerMat : PortalBuilder.CopyVariant(wearerMat);
    }

    // controller copy whose states / blend trees use copied clips (the originals stay untouched)
    static AnimatorController CloneController(AnimatorController src, string target,
        Dictionary<string, SkinnedMeshRenderer> wearer)
    {
        var srcPath = AssetDatabase.GetAssetPath(src);
        PortalPaths.Ensure(System.IO.Path.GetDirectoryName(target).Replace('\\', '/'));
        var path = AssetDatabase.GenerateUniqueAssetPath(target);
        if (!AssetDatabase.CopyAsset(srcPath, path))
            throw new InvalidOperationException($"Couldn't copy {src.name}. Check that the Generated folder is writable.");
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        var map = new Dictionary<AnimationClip, AnimationClip>();
        AnimationClip Clip(AnimationClip c)
        {
            // Embedded clips come along with CopyAsset. Store changed external motions
            // as sub-assets so a wardrobe controller doesn't create hundreds of files.
            if (!c || AssetDatabase.GetAssetPath(c) == path || !SwapBindings(c, wearer).Any()) return c;
            if (map.TryGetValue(c, out var n)) return n;
            n = UnityEngine.Object.Instantiate(c); n.name = c.name;
            AssetDatabase.AddObjectToAsset(n, ctrl);
            return map[c] = n;
        }
        var trees = new Dictionary<BlendTree, BlendTree>();
        Motion M(Motion m)
        {
            if (m is AnimationClip c) return Clip(c);
            if (m is BlendTree t)
            {
                if (trees.TryGetValue(t, out var done)) return done;
                // a blend tree saved as its own asset is the user's: clone it (sub-assets came along with the controller copy)
                var w = t;
                if (AssetDatabase.GetAssetPath(t) != path)
                {
                    w = UnityEngine.Object.Instantiate(t); w.name = t.name;
                    AssetDatabase.AddObjectToAsset(w, ctrl);
                }
                trees[t] = w;
                var ch = w.children;
                for (int i = 0; i < ch.Length; i++) ch[i].motion = M(ch[i].motion);
                w.children = ch; EditorUtility.SetDirty(w);
                return w;
            }
            return m;
        }
        PortalBuildClips.RewireController(ctrl, M);
        EditorUtility.SetDirty(ctrl);
        if (ctrl.animationClips.Any(c => c && SwapBindings(c, wearer).Any() && AssetDatabase.GetAssetPath(c) != path))
            throw new InvalidOperationException($"Couldn't copy all swap clips for {src.name}.");
        return ctrl;
    }

    static string Safe(string s) => string.Concat(s.Select(ch => System.IO.Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
}
