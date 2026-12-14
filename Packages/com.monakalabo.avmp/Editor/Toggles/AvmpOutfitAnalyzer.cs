using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Toggles
{
    /// <summary>部分の出し入れが、どこで実装されているか。</summary>
    public enum AvmpPartControl
    {
        /// <summary>出し入れできない(足りない)。</summary>
        None,
        /// <summary>この部分そのものを出し入れしている。</summary>
        Direct,
        /// <summary>親(衣装ごとなど)を出し入れしているだけで、この部分だけは出し入れできない。</summary>
        Ancestor,
        /// <summary>衣装メニューウィザードで作ったトグルがある。</summary>
        Generated,
    }

    /// <summary>衣装の 1 部分の分析結果。</summary>
    public class AvmpPartReport
    {
        public GameObject gameObject;
        /// <summary>インスタンスのルートからのパス(空ならインスタンス全体)。</summary>
        public string partPath;
        public AvmpPartControl control;
        /// <summary>出し入れしている物の説明(FX のレイヤー・MA Object Toggle の項目など)。</summary>
        public readonly List<string> controlledBy = new List<string>();
        /// <summary>この部分(か中)の MA Shape Changer が書き込む BlendShape(部分を出し入れすれば一緒に戻る)。</summary>
        public readonly List<AvmpToggleShape> linkedShapes = new List<AvmpToggleShape>();
        /// <summary>Shrink の候補(衣装のほかの場所の MA Shape Changer が書き込む BlendShape)。</summary>
        public readonly List<AvmpToggleShape> shapeCandidates = new List<AvmpToggleShape>();
        /// <summary>ウィザードで作ったトグル(無ければ null)。</summary>
        public AvmpGeneratedToggle toggle;

        public bool Missing => control == AvmpPartControl.None || control == AvmpPartControl.Ancestor;
        /// <summary>衣装がもともと持っている排他の組(この部分が入っていれば)。</summary>
        public AvmpExclusiveReport exclusive;
    }

    /// <summary>衣装の Menu・FX と、部分ごとの出し入れの分析。</summary>
    public class AvmpOutfitReport
    {
        public AvatarModule module;
        public GameObject instance;
        /// <summary>衣装が入れる Menu の項目(説明と、クリックで示す物)。</summary>
        public readonly List<(string label, Object target)> menuItems = new List<(string, Object)>();
        /// <summary>衣装が足す FX のレイヤー(説明と、クリックで示す物)。</summary>
        public readonly List<(string label, Object target)> fxLayers = new List<(string, Object)>();
        public readonly List<AvmpPartReport> parts = new List<AvmpPartReport>();
        /// <summary>アバターの(衣装の外の)SkinnedMeshRenderer で、今 0 より大きい BlendShape(手で入れた Shrink の候補)。</summary>
        public readonly List<AvmpToggleShape> activeShapes = new List<AvmpToggleShape>();

        public IEnumerable<AvmpPartReport> MissingParts => parts.Where(p => p.Missing);
        /// <summary>衣装がもともと持っている排他の組(どれか 1 つだけ表示する部分の組)。</summary>
        public readonly List<AvmpExclusiveReport> exclusiveGroups = new List<AvmpExclusiveReport>();
    }

    /// <summary>
    /// 衣装(Module のインスタンス)の部分ごとに、出し入れがどこで実装されているかを調べる(何も変えない)。
    /// 見るのは FX のアニメーション(m_IsActive)、MA Object Toggle、VRCFury の参照。
    /// Shrink は衣装の中の MA Shape Changer から探す。
    /// </summary>
    /// <summary>衣装がもともと持っている排他の組: どれか 1 つだけ表示する部分と、それを決めている物。</summary>
    public class AvmpExclusiveReport
    {
        /// <summary>組を作っている物(FX のレイヤー、MA の Menu Item のパラメータ、VRCFury の Exclusive Tag)。</summary>
        public string source;
        public readonly List<AvmpPartReport> parts = new List<AvmpPartReport>();
    }

    public static class AvmpOutfitAnalyzer
    {
        /// <summary>
        /// avatarRoot: アバターのルート。instance: 衣装のインスタンス(アバター本体の部分なら avatarRoot)。
        /// otherControllers: アバターのルート基準のパスで動く、ほかの Animator(Module の Layer など)。
        /// </summary>
        public static AvmpOutfitReport Analyze(GameObject avatarRoot, GameObject instance, AvatarModule module,
            IEnumerable<RuntimeAnimatorController> otherControllers = null)
        {
            var report = new AvmpOutfitReport { module = module, instance = instance };
            if (avatarRoot == null || instance == null) return report;

            // m_IsActive を動かしているパス(アバタールート基準) → 説明
            var animated = new Dictionary<string, List<string>>();
            // 排他の候補: 説明 → 状態ごとの「表示する パス」
            var exclusiveCandidates = new List<(string source, List<HashSet<string>> states)>();
            void AddController(RuntimeAnimatorController c, string basePath, bool inOutfit)
            {
                if (c == null) return;
                var ac = c as AnimatorController ?? (c is AnimatorOverrideController o ? o.runtimeAnimatorController as AnimatorController : null);
                if (ac == null) return;
                foreach (var layer in ac.layers)
                {
                    if (inOutfit) report.fxLayers.Add(($"{c.name} / {layer.name}", c));
                    // 状態ごとに、表示する(m_IsActive を 1 にする)パス
                    var states = new List<HashSet<string>>();
                    foreach (var state in States(layer.stateMachine))
                    {
                        var on = new HashSet<string>();
                        foreach (var clip in Motions(state.motion))
                        {
                            foreach (var b in AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(GameObject) && b.propertyName == "m_IsActive"))
                            {
                                var curve = AnimationUtility.GetEditorCurve(clip, b);
                                if (curve == null || curve.length == 0 || curve.keys[0].value < 0.5f) continue;
                                on.Add(string.IsNullOrEmpty(basePath) ? b.path : string.IsNullOrEmpty(b.path) ? basePath : $"{basePath}/{b.path}");
                            }
                        }
                        states.Add(on);
                    }
                    exclusiveCandidates.Add(($"FX: {c.name} / {layer.name}", states));
                    foreach (var clip in Clips(layer.stateMachine))
                    {
                        foreach (var b in AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(GameObject) && b.propertyName == "m_IsActive"))
                        {
                            var path = string.IsNullOrEmpty(basePath) ? b.path : string.IsNullOrEmpty(b.path) ? basePath : $"{basePath}/{b.path}";
                            if (!animated.TryGetValue(path, out var list)) animated[path] = list = new List<string>();
                            var what = $"FX: {c.name} / {layer.name}";
                            if (!list.Contains(what)) list.Add(what);
                        }
                    }
                }
            }

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null && descriptor.customizeAnimationLayers)
            {
                foreach (var l in descriptor.baseAnimationLayers.Where(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX && !l.isDefault))
                    AddController(l.animatorController, "", false);
            }
            foreach (var c in otherControllers ?? Enumerable.Empty<RuntimeAnimatorController>()) AddController(c, "", false);
            if (module != null)
            {
                foreach (var l in module.layers.Where(l => l.controller != null && l.layerType == VRCAvatarDescriptor.AnimLayerType.FX))
                    AddController(l.controller, "", true);
            }
            foreach (var merge in avatarRoot.GetComponentsInChildren<ModularAvatarMergeAnimator>(true).Where(m => m.layerType == VRCAvatarDescriptor.AnimLayerType.FX))
            {
                var basePath = "";
                if (merge.pathMode == MergeAnimatorPathMode.Relative)
                {
                    var rel = merge.relativePathRoot?.Get(merge);
                    basePath = PathFrom(avatarRoot, rel != null ? rel : merge.gameObject);
                }
                AddController(merge.animator, basePath, merge.transform.IsChildOf(instance.transform) && instance != avatarRoot);
            }

            // MA Object Toggle の対象 → 説明(Menu Item の名前)
            var toggled = new Dictionary<GameObject, List<string>>();
            foreach (var ot in avatarRoot.GetComponentsInChildren<ModularAvatarObjectToggle>(true))
            {
                var item = ot.GetComponentInParent<ModularAvatarMenuItem>(true);
                var what = $"MA Object Toggle: {(item != null ? ItemLabel(item) : ot.gameObject.name)}";
                foreach (var o in ot.Objects)
                {
                    var target = o.Object?.Get(ot);
                    if (target == null) continue;
                    if (!toggled.TryGetValue(target, out var list)) toggled[target] = list = new List<string>();
                    if (!list.Contains(what)) list.Add(what);
                }
            }
            // VRCFury: GameObject を参照しているもの(トグルの対象など)
            var furyRefs = new Dictionary<GameObject, List<string>>();
            foreach (var c in avatarRoot.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetType().Name == "VRCFury"))
            {
                var it = new SerializedObject(c).GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || !(it.objectReferenceValue is GameObject g) || g == c.gameObject) continue;
                    if (!furyRefs.TryGetValue(g, out var list)) furyRefs[g] = list = new List<string>();
                    var what = $"VRCFury: {c.gameObject.name}";
                    if (!list.Contains(what)) list.Add(what);
                }
            }

            // MA: 同じパラメータで値が違う Menu Item(ラジオボタン)が、それぞれ部分を表示する
            foreach (var g in avatarRoot.GetComponentsInChildren<ModularAvatarMenuItem>(true)
                         .Where(i => i.Control != null && i.Control.type == VRCExpressionsMenu.Control.ControlType.Toggle && !string.IsNullOrEmpty(i.Control.parameter?.name))
                         .GroupBy(i => i.Control.parameter.name))
            {
                var states = new List<HashSet<string>>();
                foreach (var item in g.GroupBy(i => i.Control.value))
                {
                    var on = new HashSet<string>();
                    foreach (var ot in item.SelectMany(i => i.GetComponentsInChildren<ModularAvatarObjectToggle>(true)))
                        foreach (var o in ot.Objects.Where(o => o.Active))
                        {
                            var target = o.Object?.Get(ot);
                            if (target != null) on.Add(PathFrom(avatarRoot, target));
                        }
                    states.Add(on);
                }
                if (states.Count >= 2) exclusiveCandidates.Add(($"MA Menu Item: {g.Key}", states));
            }
            // VRCFury: 同じ Exclusive Tag のトグルは、どれか 1 つだけオンになる
            var furyTags = new Dictionary<string, List<HashSet<string>>>();
            foreach (var c in avatarRoot.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetType().Name == "VRCFury"))
            {
                var so = new SerializedObject(c);
                var enable = FindProperty(so, "enableExclusiveTag");
                var tag = FindProperty(so, "exclusiveTag");
                if (enable == null || !enable.boolValue || tag == null || string.IsNullOrWhiteSpace(tag.stringValue)) continue;
                var on = new HashSet<string>();
                var it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is GameObject g && g != c.gameObject)
                        on.Add(PathFrom(avatarRoot, g));
                }
                foreach (var t in tag.stringValue.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0))
                {
                    if (!furyTags.TryGetValue(t, out var list)) furyTags[t] = list = new List<HashSet<string>>();
                    list.Add(on);
                }
            }
            foreach (var kv in furyTags.Where(kv => kv.Value.Count >= 2)) exclusiveCandidates.Add(($"VRCFury Exclusive Tag: {kv.Key}", kv.Value));

            // 衣装の Menu
            if (instance != avatarRoot)
            {
                foreach (var item in instance.GetComponentsInChildren<ModularAvatarMenuItem>(true))
                    report.menuItems.Add(($"{MenuItemPath(instance, item)}", item.gameObject));
            }
            if (module != null)
            {
                foreach (var e in module.menuEntries.Where(e => e.menu != null))
                    foreach (var c in e.menu.controls)
                        report.menuItems.Add(($"{(string.IsNullOrEmpty(e.targetPath) ? "" : e.targetPath + "/")}{c.name}", e.menu));
            }

            // アバター本体: 部分を出し入れしている MA Menu Item(ほかの Module の中にあってもよい)
            if (instance == avatarRoot)
            {
                var partSet = new HashSet<GameObject>(Parts(instance, module, avatarRoot));
                foreach (var ot in avatarRoot.GetComponentsInChildren<ModularAvatarObjectToggle>(true))
                {
                    var item = ot.GetComponentInParent<ModularAvatarMenuItem>(true);
                    if (item == null || !ot.Objects.Any(o => { var g = o.Object?.Get(ot); return g != null && partSet.Any(p => g == p || g.transform.IsChildOf(p.transform)); })) continue;
                    if (report.menuItems.Any(m => m.target == item.gameObject)) continue;
                    report.menuItems.Add((ItemLabel(item), item.gameObject));
                }
            }

            // MA Shape Changer(衣装の中)
            var shapeChangers = instance.GetComponentsInChildren<ModularAvatarShapeChanger>(true)
                .Where(sc => instance != avatarRoot || sc.GetComponentInParent<AvmpModuleInstance>(true) == null).ToList();

            var parts = Parts(instance, module, avatarRoot);
            // Shape Changer がどの部分の中にあるか(部分の外なら null。衣装のルートなど)
            GameObject OwnerPart(Component c) => parts.FirstOrDefault(p => p != instance && (c.transform == p.transform || c.transform.IsChildOf(p.transform)));
            foreach (var part in parts)
            {
                var r = new AvmpPartReport { gameObject = part, partPath = part == instance ? "" : AnimationUtility.CalculateTransformPath(part.transform, instance.transform) };
                // この部分そのもの
                var direct = Sources(part, animated, toggled, furyRefs, avatarRoot);
                if (direct.Count > 0)
                {
                    r.control = AvmpPartControl.Direct;
                    r.controlledBy.AddRange(direct);
                }
                else
                {
                    // 親(インスタンスのルートまで)
                    for (var t = part.transform.parent; t != null && (t == instance.transform || t.IsChildOf(instance.transform)) && t != avatarRoot.transform; t = t.parent)
                    {
                        var up = Sources(t.gameObject, animated, toggled, furyRefs, avatarRoot);
                        if (up.Count == 0) continue;
                        r.control = AvmpPartControl.Ancestor;
                        r.controlledBy.AddRange(up.Select(s => $"{s}({t.name} ごと)"));
                        break;
                    }
                }
                r.toggle = module?.toggles.FirstOrDefault(x => x.AllParts().Contains(r.partPath));
                if (r.toggle != null && r.control != AvmpPartControl.Direct) r.control = AvmpPartControl.Generated;

                foreach (var sc in shapeChangers)
                {
                    var owner = OwnerPart(sc);
                    var own = part == instance || owner == part;
                    // ほかの部分の Shape Changer は、その部分と連動しているので候補にしない
                    if (!own && owner != null) continue;
                    foreach (var s in sc.Shapes.Where(s => s.ChangeType == ShapeChangeType.Set))
                    {
                        var renderer = s.Object?.Get(sc);
                        if (renderer == null) continue;
                        var shape = new AvmpToggleShape { rendererPath = PathFrom(avatarRoot, renderer), shapeName = s.ShapeName, value = s.Value };
                        var list = own ? r.linkedShapes : r.shapeCandidates;
                        if (!list.Any(x => x.rendererPath == shape.rendererPath && x.shapeName == shape.shapeName)) list.Add(shape);
                    }
                }
                // 自分で連動しているものは候補から外す
                r.shapeCandidates.RemoveAll(c => r.linkedShapes.Any(l => l.rendererPath == c.rendererPath && l.shapeName == c.shapeName));
                report.parts.Add(r);
            }
            // 排他の組: どの状態でも、組の部分は 1 つまでしか表示しない(2 つ以上の部分が、それぞれどこかの状態で表示される)
            foreach (var (source, states) in exclusiveCandidates)
            {
                var byPath = report.parts.Where(p => p.gameObject != avatarRoot).ToDictionary(p => PathFrom(avatarRoot, p.gameObject), p => p);
                var shown = states.Select(s => s.Where(byPath.ContainsKey).ToList()).ToList();
                var members = shown.SelectMany(s => s).Distinct().ToList();
                if (members.Count < 2 || shown.Any(s => s.Count > 1)) continue;
                var group = new AvmpExclusiveReport { source = source };
                foreach (var path in members)
                {
                    var part = byPath[path];
                    if (part.exclusive != null) continue;
                    part.exclusive = group;
                    group.parts.Add(part);
                }
                if (group.parts.Count >= 2) report.exclusiveGroups.Add(group);
                else foreach (var part in group.parts) part.exclusive = null;
            }

            foreach (var smr in avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null || smr.transform.IsChildOf(instance.transform) && instance != avatarRoot) continue;
                if (smr.GetComponentInParent<AvmpModuleInstance>(true) != null) continue;
                for (var i = 0; i < smr.sharedMesh.blendShapeCount; i++)
                {
                    var w = smr.GetBlendShapeWeight(i);
                    if (w <= 0) continue;
                    var shape = new AvmpToggleShape { rendererPath = PathFrom(avatarRoot, smr.gameObject), shapeName = smr.sharedMesh.GetBlendShapeName(i), value = w };
                    if (report.parts.Any(p => p.shapeCandidates.Concat(p.linkedShapes).Any(x => x.rendererPath == shape.rendererPath && x.shapeName == shape.shapeName))) continue;
                    report.activeShapes.Add(shape);
                }
            }
            return report;
        }

        /// <summary>
        /// 出し入れの単位になる部分。子 Module があればその部分、なければインスタンス直下の、Renderer を含む GameObject(Armature などの骨は除く)。
        /// Renderer がインスタンス自身にしか無ければ、インスタンス全体。
        /// </summary>
        public static List<GameObject> Parts(GameObject instance, AvatarModule module, GameObject avatarRoot)
        {
            var result = new List<GameObject>();
            if (instance == null) return result;
            // アバター本体: 素体(口の形の BlendShape を持つメッシュ・MA Shape Changer が書き込むメッシュ)は除く
            var bodies = new HashSet<GameObject>();
            if (instance == avatarRoot)
            {
                var d = avatarRoot.GetComponent<VRCAvatarDescriptor>();
                if (d != null && d.VisemeSkinnedMesh != null) bodies.Add(d.VisemeSkinnedMesh.gameObject);
                foreach (var sc in avatarRoot.GetComponentsInChildren<ModularAvatarShapeChanger>(true))
                    foreach (var sh in sc.Shapes)
                    {
                        var g = sh.Object?.Get(sc);
                        if (g != null) bodies.Add(g);
                    }
            }
            foreach (Transform c in instance.transform)
            {
                if (c.GetComponent<AvmpModuleInstance>() != null || bodies.Contains(c.gameObject)) continue;
                if (!c.GetComponentsInChildren<Renderer>(true).Any(r => r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                if (IsBoneRoot(c)) continue;
                result.Add(c.gameObject);
            }
            if (result.Count == 0 && instance != avatarRoot && instance.GetComponent<Renderer>() != null) result.Add(instance);
            return result;
        }

        /// <summary>骨の階層(Armature など)か。SkinnedMeshRenderer の bones に入っている Transform が根元にあれば骨とみなす。</summary>
        static bool IsBoneRoot(Transform t)
        {
            if (t.GetComponent<Renderer>() != null) return false;
            var root = t.root;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.rootBone != null && (smr.rootBone == t || smr.rootBone.IsChildOf(t))) return true;
                if (smr.bones != null && smr.bones.Any(b => b == t)) return true;
            }
            return false;
        }

        static List<string> Sources(GameObject go, Dictionary<string, List<string>> animated, Dictionary<GameObject, List<string>> toggled,
            Dictionary<GameObject, List<string>> furyRefs, GameObject avatarRoot)
        {
            var result = new List<string>();
            if (animated.TryGetValue(PathFrom(avatarRoot, go), out var a)) result.AddRange(a);
            if (toggled.TryGetValue(go, out var t)) result.AddRange(t);
            if (furyRefs.TryGetValue(go, out var f)) result.AddRange(f);
            return result;
        }

        internal static string PathFrom(GameObject root, GameObject go) =>
            go == null || go == root ? "" : AnimationUtility.CalculateTransformPath(go.transform, root.transform);

        static string ItemLabel(ModularAvatarMenuItem i) => string.IsNullOrEmpty(i.label) ? i.gameObject.name : i.label;

        static string MenuItemPath(GameObject instance, ModularAvatarMenuItem item)
        {
            var names = new List<string>();
            for (var t = item.transform; t != null && t != instance.transform.parent; t = t.parent)
            {
                var mi = t.GetComponent<ModularAvatarMenuItem>();
                if (mi != null) names.Insert(0, ItemLabel(mi));
            }
            return string.Join("/", names);
        }

        static IEnumerable<AnimatorState> States(AnimatorStateMachine sm)
        {
            if (sm == null) yield break;
            foreach (var s in sm.states) yield return s.state;
            foreach (var sub in sm.stateMachines)
                foreach (var s in States(sub.stateMachine)) yield return s;
        }

        /// <summary>名前が name のプロパティ(どの深さでも、最初に見つかったもの)。</summary>
        static SerializedProperty FindProperty(SerializedObject so, string name)
        {
            var it = so.GetIterator();
            while (it.Next(true))
                if (it.name == name) return it.Copy();
            return null;
        }

        static IEnumerable<AnimationClip> Clips(AnimatorStateMachine sm)
        {
            if (sm == null) yield break;
            foreach (var s in sm.states)
                foreach (var c in Motions(s.state.motion)) yield return c;
            foreach (var sub in sm.stateMachines)
                foreach (var c in Clips(sub.stateMachine)) yield return c;
        }

        static IEnumerable<AnimationClip> Motions(Motion m)
        {
            if (m is AnimationClip clip) yield return clip;
            else if (m is BlendTree tree)
                foreach (var child in tree.children)
                    foreach (var c in Motions(child.motion)) yield return c;
        }
    }
}
