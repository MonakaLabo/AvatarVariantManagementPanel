using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Build;
using nadena.dev.modular_avatar.core;
using UnityEngine;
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
                if (string.IsNullOrEmpty(t.parameter)) continue;
                var part = string.IsNullOrEmpty(t.partPath) ? instance.transform : instance.transform.Find(t.partPath);
                // 無効にした子 Module の部分は、ビルドで取り除いてあるので飛ばす
                if (part == null) continue;

                var label = string.IsNullOrEmpty(t.label) ? part.name : t.label;
                var go = new GameObject(label);
                var mi = go.AddComponent<ModularAvatarMenuItem>();
                mi.Control = new VRCExpressionsMenu.Control
                {
                    name = label,
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = t.parameter },
                    value = 1,
                };
                mi.label = label;
                mi.isSynced = t.synced;
                mi.isSaved = t.saved;
                mi.isDefault = t.defaultOn;

                var ot = go.AddComponent<ModularAvatarObjectToggle>();
                ot.Objects = new List<ToggledObject> { new ToggledObject { Object = Ref(part.gameObject), Active = true } };
                part.gameObject.SetActive(false);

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
                    if (instance != _avatarRoot) TakeOver(instance, part, r.gameObject, s.shapeName);
                }
                if (shapes.Count > 0)
                {
                    var sc = go.AddComponent<ModularAvatarShapeChanger>();
                    sc.Shapes = shapes;
                }
                _items.Add((t.menuPath ?? "", go));
            }
        }

        /// <summary>部分の外にある Shape Changer から、同じ BlendShape の Set を外す。</summary>
        static void TakeOver(GameObject instance, Transform part, GameObject renderer, string shapeName)
        {
            foreach (var sc in instance.GetComponentsInChildren<ModularAvatarShapeChanger>(true))
            {
                if (sc.transform == part || sc.transform.IsChildOf(part)) continue;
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
