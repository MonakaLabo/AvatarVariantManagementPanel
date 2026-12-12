using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Build;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Toggles
{
    /// <summary>
    /// 衣装メニューウィザードで作った出し入れを、ビルド時に MA のコンポーネントにする(MA より前に動かす)。
    /// 部分は最初は非表示にし、Menu Item の Object Toggle で表示する。Shrink は同じ Menu Item の Shape Changer で書き込む。
    /// </summary>
    public class AvmpToggleBuilder
    {
        readonly GameObject _avatarRoot;
        readonly VRCAvatarDescriptor _descriptor;
        readonly List<string> _messages;

        /// <summary>入れる Menu の階層 → その中の項目(作る順)。</summary>
        readonly List<(string menuPath, GameObject item)> _items = new List<(string, GameObject)>();

        public AvmpToggleBuilder(GameObject avatarRoot, List<string> messages)
        {
            _avatarRoot = avatarRoot;
            _descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            _messages = messages;
        }

        /// <summary>Module 1 つ分のトグルを作る。instance は Module のインスタンス(アバター本体の部分ならアバターのルート)。</summary>
        public void Add(AvatarModule module, GameObject instance)
        {
            if (module == null || instance == null || module.toggles == null) return;
            foreach (var t in module.toggles)
            {
                // 排他の組のトグルは、まとめて FX で作る
                if (!string.IsNullOrEmpty(t.group) || string.IsNullOrEmpty(t.parameter)) continue;
                // 無効にした子 Module の部分は、ビルドで取り除いてあるので飛ばす
                var parts = Resolve(instance, t);
                if (parts.Count == 0) continue;

                var label = string.IsNullOrEmpty(t.label) ? parts[0].name : t.label;
                var go = new GameObject(label);
                var mi = go.AddComponent<ModularAvatarMenuItem>();
                mi.Control = new VRCExpressionsMenu.Control
                {
                    name = label,
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = t.parameter },
                    value = 1,
                    icon = t.Icon,
                };
                mi.label = label;
                mi.isSynced = t.synced;
                mi.isSaved = t.saved;
                mi.isDefault = t.defaultOn;

                var ot = go.AddComponent<ModularAvatarObjectToggle>();
                ot.Objects = parts.Select(x => new ToggledObject { Object = Ref(x.gameObject), Active = true }).ToList();
                foreach (var x in parts) x.gameObject.SetActive(false);

                var shapes = new List<ChangedShape>();
                foreach (var s in t.shapes.Where(s => !string.IsNullOrEmpty(s.shapeName)))
                {
                    var r = string.IsNullOrEmpty(s.rendererPath) ? null : _avatarRoot.transform.Find(s.rendererPath);
                    if (r == null)
                    {
                        Warn($"Module '{module.name}' のトグル '{label}' の BlendShape の対象 '{s.rendererPath}' が見つかりません");
                        continue;
                    }
                    shapes.Add(new ChangedShape { Object = Ref(r.gameObject), ShapeName = s.shapeName, ChangeType = ShapeChangeType.Set, Value = s.value });
                    // 衣装のほかの場所の Shape Changer が同じ BlendShape を書き込んでいれば、このトグルに任せる(部分を消したときに戻るように)
                    if (instance != _avatarRoot) TakeOver(instance, parts, r.gameObject, s.shapeName);
                }
                if (shapes.Count > 0)
                {
                    var sc = go.AddComponent<ModularAvatarShapeChanger>();
                    sc.Shapes = shapes;
                }
                _items.Add((t.menuPath ?? "", go));
            }
            AddGroups(module, instance);
        }

        /// <summary>
        /// 排他の組を作る。Menu は組ごとの同期しない int(何番目を表示するか)を操作し、
        /// FX の変換レイヤー(本人の側だけ)がその int を、詰めた番号の同期 bool に書き換える。
        /// FX の表示レイヤー(全員の側)は同期 bool の番号から、どの部分を表示するかと BlendShape を決める。
        /// </summary>
        void AddGroups(AvatarModule module, GameObject instance)
        {
            // 無効にした子 Module の部分しかないトグルは、組に入れない(番号と bit を使わない)
            var groups = AvmpTogglePacking.Groups(module, module.toggles.Where(t => Resolve(instance, t).Count > 0));
            if (groups.Count == 0) return;
            var packs = AvmpTogglePacking.Pack(module, groups);

            var holder = new GameObject($"AVMP_Groups_{module.name}");
            holder.transform.SetParent(_avatarRoot.transform, false);

            // 部分(見つからない物は、無効にした子 Module の部分なので飛ばす)と、書き込む BlendShape
            var parts = new Dictionary<AvmpGeneratedToggle, List<Transform>>();
            var shapes = new Dictionary<AvmpGeneratedToggle, List<AvmpToggleShape>>();
            foreach (var t in groups.SelectMany(g => g.members))
            {
                var tParts = Resolve(instance, t);
                parts[t] = tParts;
                var list = new List<AvmpToggleShape>();
                if (tParts.Count > 0)
                {
                    foreach (var sh in t.shapes.Where(x => !string.IsNullOrEmpty(x.shapeName)))
                    {
                        var r = string.IsNullOrEmpty(sh.rendererPath) ? null : _avatarRoot.transform.Find(sh.rendererPath);
                        if (r == null)
                        {
                            Warn($"Module '{module.name}' のトグル '{t.label}' の BlendShape の対象 '{sh.rendererPath}' が見つかりません");
                            continue;
                        }
                        list.Add(sh);
                        if (instance != _avatarRoot) TakeOver(instance, tParts, r.gameObject, sh.shapeName);
                    }
                    // 部分の Shape Changer(部分と連動する Shrink)も、FX で書き込む(部分の表示を FX で動かすため)
                    foreach (var sc in tParts.SelectMany(x => x.GetComponentsInChildren<ModularAvatarShapeChanger>(true)))
                    {
                        foreach (var cs in sc.Shapes.Where(x => x.ChangeType == ShapeChangeType.Set))
                        {
                            var r = cs.Object?.Get(sc);
                            if (r == null) continue;
                            var rp = AvmpOutfitAnalyzer.PathFrom(_avatarRoot, r);
                            if (!list.Any(x => x.rendererPath == rp && x.shapeName == cs.ShapeName))
                                list.Add(new AvmpToggleShape { rendererPath = rp, shapeName = cs.ShapeName, value = cs.Value });
                        }
                        sc.Shapes = sc.Shapes.Where(x => x.ChangeType != ShapeChangeType.Set).ToList();
                    }
                }
                shapes[t] = list;
            }

            // パラメータ
            var maParams = holder.AddComponent<ModularAvatarParameters>();
            maParams.parameters = new List<ParameterConfig>();
            foreach (var g in groups)
            {
                maParams.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = g.localParameter, syncType = ParameterSyncType.Int, localOnly = true,
                    defaultValue = g.DefaultIndex, hasExplicitDefaultValue = true, saved = g.members.Any(m => m.saved),
                });
            }
            foreach (var p in packs)
            {
                if (p.UsesInt)
                {
                    maParams.parameters.Add(new ParameterConfig
                    {
                        nameOrPrefix = p.intParameter, syncType = ParameterSyncType.Int, localOnly = false,
                        defaultValue = p.DefaultCode, hasExplicitDefaultValue = true, saved = false,
                    });
                    continue;
                }
                for (var k = 0; k < p.bits.Count; k++)
                {
                    maParams.parameters.Add(new ParameterConfig
                    {
                        nameOrPrefix = p.bits[k], syncType = ParameterSyncType.Bool, localOnly = false,
                        defaultValue = (p.DefaultCode >> k) & 1, hasExplicitDefaultValue = true, saved = false,
                    });
                }
            }

            // FX
            var ac = new AnimatorController { name = $"AVMP_Groups_{module.name}" };
            ac.AddParameter("IsLocal", AnimatorControllerParameterType.Bool);
            foreach (var g in groups) ac.AddParameter(g.localParameter, AnimatorControllerParameterType.Int);
            foreach (var b in packs.SelectMany(p => p.bits)) ac.AddParameter(b, AnimatorControllerParameterType.Bool);
            foreach (var p in packs.Where(p => p.UsesInt)) ac.AddParameter(p.intParameter, AnimatorControllerParameterType.Int);
            for (var i = 0; i < packs.Count; i++)
            {
                AddEncoder(ac, packs[i], $"AVMP {module.name} #{i} Encode");
                AddDecoder(ac, packs[i], $"AVMP {module.name} #{i}", parts, shapes);
            }
            var merge = new GameObject("FX");
            merge.transform.SetParent(holder.transform, false);
            var ma = merge.AddComponent<ModularAvatarMergeAnimator>();
            ma.animator = ac;
            ma.layerType = VRCAvatarDescriptor.AnimLayerType.FX;
            ma.pathMode = MergeAnimatorPathMode.Absolute;
            ma.matchAvatarWriteDefaults = false;

            // 部分の最初の表示
            foreach (var g in groups)
                for (var j = 0; j < g.members.Count; j++)
                    foreach (var x in parts[g.members[j]]) x.gameObject.SetActive(g.DefaultIndex == j + 1);

            // Menu: 組の項目は、組の int に自分の番号を入れる
            foreach (var g in groups)
            {
                for (var j = 0; j < g.members.Count; j++)
                {
                    var t = g.members[j];
                    if (parts[t].Count == 0) continue;
                    var label = string.IsNullOrEmpty(t.label) ? parts[t][0].name : t.label;
                    var go = new GameObject(label);
                    var mi = go.AddComponent<ModularAvatarMenuItem>();
                    mi.Control = new VRCExpressionsMenu.Control
                    {
                        name = label,
                        type = VRCExpressionsMenu.Control.ControlType.Toggle,
                        parameter = new VRCExpressionsMenu.Control.Parameter { name = g.localParameter },
                        value = j + 1,
                        icon = t.Icon,
                    };
                    mi.label = label;
                    mi.isSynced = false;
                    mi.isSaved = t.saved;
                    _items.Add((t.menuPath ?? "", go));
                }
            }
        }

        static AnimatorStateMachine NewLayer(AnimatorController ac, string name)
        {
            var sm = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            ac.AddLayer(new AnimatorControllerLayer { name = name, stateMachine = sm, defaultWeight = 1 });
            return sm;
        }

        static AnimatorStateTransition Any(AnimatorStateMachine sm, AnimatorState to)
        {
            var tr = sm.AddAnyStateTransition(to);
            tr.hasExitTime = false;
            tr.duration = 0;
            tr.canTransitionToSelf = false;
            return tr;
        }

        /// <summary>本人の側だけ: 組の int の組み合わせ → 番号の同期 bool(か同期 int)。</summary>
        static void AddEncoder(AnimatorController ac, AvmpTogglePack pack, string name)
        {
            var sm = NewLayer(ac, name);
            var idle = sm.AddState("Idle");
            idle.writeDefaultValues = false;
            sm.defaultState = idle;
            for (var code = 0; code < pack.States; code++)
            {
                var st = sm.AddState($"Code {code}");
                st.writeDefaultValues = false;
                var driver = st.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
                driver.localOnly = true;
                driver.parameters = pack.UsesInt
                    ? new List<VRC_AvatarParameterDriver.Parameter> { new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Set, name = pack.intParameter, value = code } }
                    : pack.bits.Select((b, k) => new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set, name = b, value = (code >> k) & 1,
                    }).ToList();
                var tr = Any(sm, st);
                tr.AddCondition(AnimatorConditionMode.If, 0, "IsLocal");
                var digits = pack.Decode(code);
                for (var i = 0; i < pack.groups.Count; i++) tr.AddCondition(AnimatorConditionMode.Equals, digits[i], pack.groups[i].localParameter);
            }
        }

        /// <summary>全員の側: 番号の同期 bool(か同期 int) → 部分の表示と BlendShape。</summary>
        void AddDecoder(AnimatorController ac, AvmpTogglePack pack, string name,
            Dictionary<AvmpGeneratedToggle, List<Transform>> parts, Dictionary<AvmpGeneratedToggle, List<AvmpToggleShape>> shapes)
        {
            var sm = NewLayer(ac, name);
            // BlendShape の「表示していない時」の値は、今の値
            var offValues = new Dictionary<(string, string), float>();
            foreach (var sh in pack.groups.SelectMany(g => g.members).SelectMany(m => shapes[m]))
            {
                if (offValues.ContainsKey((sh.rendererPath, sh.shapeName))) continue;
                var smr = _avatarRoot.transform.Find(sh.rendererPath)?.GetComponent<SkinnedMeshRenderer>();
                var index = smr != null && smr.sharedMesh != null ? smr.sharedMesh.GetBlendShapeIndex(sh.shapeName) : -1;
                offValues[(sh.rendererPath, sh.shapeName)] = index >= 0 ? smr.GetBlendShapeWeight(index) : 0;
            }
            for (var code = 0; code < pack.States; code++)
            {
                var digits = pack.Decode(code);
                var clip = new AnimationClip { name = $"{name} {code}" };
                var values = new Dictionary<(string, string), float>(offValues);
                for (var i = 0; i < pack.groups.Count; i++)
                {
                    var g = pack.groups[i];
                    for (var j = 0; j < g.members.Count; j++)
                    {
                        var mParts = parts[g.members[j]];
                        if (mParts.Count == 0) continue;
                        var on = digits[i] == j + 1;
                        foreach (var x in mParts) Curve(clip, x.gameObject, typeof(GameObject), "m_IsActive", on ? 1 : 0);
                        if (!on) continue;
                        foreach (var sh in shapes[g.members[j]]) values[(sh.rendererPath, sh.shapeName)] = sh.value;
                    }
                }
                foreach (var kv in values)
                {
                    var r = _avatarRoot.transform.Find(kv.Key.Item1);
                    if (r != null) Curve(clip, r.gameObject, typeof(SkinnedMeshRenderer), "blendShape." + kv.Key.Item2, kv.Value);
                }
                var st = sm.AddState($"Code {code}");
                st.writeDefaultValues = false;
                st.motion = clip;
                if (code == pack.DefaultCode) sm.defaultState = st;
                var tr = Any(sm, st);
                if (pack.UsesInt) tr.AddCondition(AnimatorConditionMode.Equals, code, pack.intParameter);
                else for (var k = 0; k < pack.bits.Count; k++)
                    tr.AddCondition(((code >> k) & 1) == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, pack.bits[k]);
            }
        }

        void Curve(AnimationClip clip, GameObject target, System.Type type, string property, float value)
        {
            var path = AnimationUtility.CalculateTransformPath(target.transform, _avatarRoot.transform);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), AnimationCurve.Constant(0, 1f / 60, value));
        }

        /// <summary>部分の外にある Shape Changer から、同じ BlendShape の Set を外す。</summary>
        /// <summary>トグルの部分(見つからない物は飛ばす。同じ物は 1 つに)。</summary>
        static List<Transform> Resolve(GameObject instance, AvmpGeneratedToggle t) =>
            t.AllParts().Select(p => string.IsNullOrEmpty(p) ? instance.transform : instance.transform.Find(p))
                .Where(x => x != null).Distinct().ToList();

        static void TakeOver(GameObject instance, List<Transform> parts, GameObject renderer, string shapeName)
        {
            foreach (var sc in instance.GetComponentsInChildren<ModularAvatarShapeChanger>(true))
            {
                if (parts.Any(part => sc.transform == part || sc.transform.IsChildOf(part))) continue;
                sc.Shapes = sc.Shapes.Where(s => !(s.ChangeType == ShapeChangeType.Set && s.ShapeName == shapeName && s.Object?.Get(sc) == renderer)).ToList();
            }
        }

        void Warn(string message)
        {
            if (_messages != null) _messages.Add(message);
            else Debug.LogWarning("[AVMP] " + message);
        }

        AvatarObjectReference Ref(GameObject go)
        {
            var r = new AvatarObjectReference();
            r.Set(go);
            return r;
        }

        /// <summary>
        /// 作った項目を Menu に入れる。階層のうち、アバターの Menu にある所まではそこに入れ、無い Sub Menu は作る
        /// (同じ名前の Sub Menu は 1 つにまとめる)。
        /// </summary>
        public void Install()
        {
            if (_items.Count == 0) return;
            var root = new GameObject("AVMP_Toggles");
            root.transform.SetParent(_avatarRoot.transform, false);

            // 既にある階層 → 作る Sub Menu の木
            var installers = new Dictionary<string, Transform>();
            var created = new Dictionary<string, Transform>();
            foreach (var (menuPath, item) in _items)
            {
                var segments = string.IsNullOrEmpty(menuPath) ? new string[0] : menuPath.Split('/');
                var existing = 0;
                for (var i = segments.Length; i > 0; i--)
                {
                    if (AvmpPlugin.ResolveMenuPath(_descriptor, string.Join("/", segments.Take(i))) == null) continue;
                    existing = i;
                    break;
                }
                var prefix = string.Join("/", segments.Take(existing));
                if (!installers.TryGetValue(prefix, out var parent))
                {
                    var go = new GameObject(string.IsNullOrEmpty(prefix) ? "Menu_Root" : $"Menu_{prefix}");
                    go.transform.SetParent(root.transform, false);
                    var installer = go.AddComponent<ModularAvatarMenuInstaller>();
                    installer.installTargetMenu = AvmpPlugin.ResolveMenuPath(_descriptor, prefix);
                    go.AddComponent<ModularAvatarMenuGroup>();
                    installers[prefix] = parent = go.transform;
                }
                for (var i = existing; i < segments.Length; i++)
                {
                    var key = string.Join("/", segments.Take(i + 1));
                    if (!created.TryGetValue(key, out var sub))
                    {
                        var go = new GameObject(segments[i]);
                        go.transform.SetParent(parent, false);
                        var mi = go.AddComponent<ModularAvatarMenuItem>();
                        mi.Control = new VRCExpressionsMenu.Control { name = segments[i], type = VRCExpressionsMenu.Control.ControlType.SubMenu };
                        mi.MenuSource = SubmenuSource.Children;
                        mi.label = segments[i];
                        created[key] = sub = go.transform;
                    }
                    parent = sub;
                }
                item.transform.SetParent(parent, false);
            }
        }

        /// <summary>トグルのパラメータの名前の初期値(Module 名と部分の名前から)。</summary>
        public static string DefaultParameter(AvatarModule module, string partName) => $"AVMP/{module.name}/{partName}";
    }
}
