using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// Menu / Layer タブの表示用の計算(UI から切り離してテストできるようにしている)。
    /// </summary>
    public static class AvmpMenuLayer
    {
        // ===================== Menu =====================

        /// <summary>メニューの差し込み先 1 つ分(Slot、またはメニュー階層)。</summary>
        public class MenuDestination
        {
            public string label;
            /// <summary>差し込み先のメニュー(分からなければ null)</summary>
            public VRCExpressionsMenu menu;
            /// <summary>もともとある項目の数(分からなければ -1)</summary>
            public int baseCount;
            public readonly List<(AvatarModule module, VRCExpressionsMenu menu)> added = new List<(AvatarModule, VRCExpressionsMenu)>();
            public int depth;

            public int AddedCount => added.Sum(a => a.menu != null ? a.menu.controls.Count : 0);
            public int Total => Mathf.Max(0, baseCount) + AddedCount;
            public bool Over => Total > AvmpValidator.MaxMenuControls;
        }

        /// <summary>差し込み先の説明(「Slot: 衣装」「メニュー: ルート」など)。</summary>
        public static string Describe(AvatarFamily family, AvmpMenuEntry e)
        {
            if (!string.IsNullOrEmpty(e.slotId))
            {
                var slot = family.FindSlot(e.slotId);
                return slot == null ? $"Slot: {e.slotId}(見つかりません)" : $"Slot: {SlotLabel(slot)}";
            }
            return string.IsNullOrEmpty(e.targetPath) ? "メニュー: ルート" : $"メニュー: {e.targetPath}";
        }

        public static string SlotLabel(AvmpMenuSlot s) => string.IsNullOrEmpty(s.displayName) ? s.id : $"{s.displayName}({s.id})";

        /// <summary>
        /// scene(バリアント)のメニューの構成。Slot は親子の順に並べ、メニュー階層指定の差し込み先を後ろに付ける。
        /// rootMenu はアバターのメニュー(scene のアバター、なければ Family の Base Menu)。
        /// </summary>
        public static List<MenuDestination> Plan(AvatarFamily family, AvmpVariant variant, VRCExpressionsMenu rootMenu)
        {
            var result = new List<MenuDestination>();
            var modules = family.ResolveModules(variant).ToList();
            var bySlot = new Dictionary<string, MenuDestination>();

            void AddSlot(AvmpMenuSlot s, int depth, HashSet<string> seen)
            {
                if (!seen.Add(s.id)) return;
                var d = new MenuDestination { label = $"Slot: {SlotLabel(s)}", menu = s.menu, baseCount = s.menu != null ? s.menu.controls.Count : -1, depth = depth };
                bySlot[s.id] = d;
                result.Add(d);
                foreach (var c in family.menuSlots.Where(c => c.parentSlotId == s.id)) AddSlot(c, depth + 1, seen);
            }
            var visited = new HashSet<string>();
            var ids = new HashSet<string>(family.menuSlots.Select(s => s.id));
            foreach (var s in family.menuSlots.Where(s => string.IsNullOrEmpty(s.parentSlotId) || !ids.Contains(s.parentSlotId))) AddSlot(s, 0, visited);
            foreach (var s in family.menuSlots) AddSlot(s, 0, visited); // 親子が循環しているもの

            var byPath = new Dictionary<string, MenuDestination>();
            foreach (var m in modules)
            {
                foreach (var e in m.menuEntries.Where(e => e.menu != null))
                {
                    if (!string.IsNullOrEmpty(e.slotId))
                    {
                        if (bySlot.TryGetValue(e.slotId, out var sd)) sd.added.Add((m, e.menu));
                        continue;
                    }
                    var path = (e.targetPath ?? "").Trim('/');
                    if (!byPath.TryGetValue(path, out var d))
                    {
                        var target = path == "" ? rootMenu : ResolvePath(rootMenu, path);
                        // Slot と同じメニューなら、そちらにまとめる
                        d = result.FirstOrDefault(x => x.menu != null && x.menu == target);
                        if (d == null)
                        {
                            d = new MenuDestination
                            {
                                label = path == "" ? "メニュー: ルート" : target == null && rootMenu != null ? $"メニュー: {path}(見つからないのでルートに入る)" : $"メニュー: {path}",
                                menu = target,
                                baseCount = target != null ? target.controls.Count : -1,
                            };
                            result.Add(d);
                        }
                        byPath[path] = d;
                    }
                    d.added.Add((m, e.menu));
                }
            }
            return result;
        }

        public static VRCExpressionsMenu ResolvePath(VRCExpressionsMenu root, string path)
        {
            var menu = root;
            foreach (var name in path.Split('/').Where(n => n.Length > 0))
            {
                if (menu == null) return null;
                menu = menu.controls.FirstOrDefault(x => x.type == VRCExpressionsMenu.Control.ControlType.SubMenu && x.name == name)?.subMenu;
            }
            return menu;
        }

        /// <summary>メニュー階層の候補(アバターのメニューのサブメニュー名のパス)。</summary>
        public static List<string> SubMenuPaths(VRCExpressionsMenu root, int maxDepth = 4)
        {
            var list = new List<string>();
            var seen = new HashSet<VRCExpressionsMenu>();
            void Walk(VRCExpressionsMenu m, string prefix, int depth)
            {
                if (m == null || depth >= maxDepth || !seen.Add(m)) return;
                foreach (var c in m.controls.Where(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu != null && !string.IsNullOrEmpty(c.name)))
                {
                    if (c.name.Contains("/")) continue; // パスで表せない
                    var p = prefix == "" ? c.name : $"{prefix}/{c.name}";
                    list.Add(p);
                    Walk(c.subMenu, p, depth + 1);
                }
            }
            Walk(root, "", 0);
            return list;
        }

        // ===================== Layer =====================

        /// <summary>レイヤーと、その中で使っている AnimationClip。</summary>
        public static List<(string layer, List<AnimationClip> clips)> Layers(RuntimeAnimatorController controller)
        {
            var result = new List<(string, List<AnimationClip>)>();
            if (!(controller is AnimatorController ac)) return result;
            foreach (var l in ac.layers)
            {
                var clips = new List<AnimationClip>();
                if (l.stateMachine != null) CollectClips(l.stateMachine, clips, new HashSet<AnimatorStateMachine>());
                result.Add((l.name, clips.Distinct().ToList()));
            }
            return result;
        }

        static void CollectClips(AnimatorStateMachine sm, List<AnimationClip> clips, HashSet<AnimatorStateMachine> seen)
        {
            if (!seen.Add(sm)) return;
            foreach (var s in sm.states) CollectMotion(s.state?.motion, clips);
            foreach (var c in sm.stateMachines) if (c.stateMachine != null) CollectClips(c.stateMachine, clips, seen);
        }

        static void CollectMotion(Motion motion, List<AnimationClip> clips)
        {
            if (motion is AnimationClip clip) clips.Add(clip);
            else if (motion is BlendTree tree) foreach (var c in tree.children) CollectMotion(c.motion, clips);
        }

        /// <summary>
        /// clip が動かすオブジェクトのうち、scene のアバターに無いもののパス。
        /// ビルド時に Module の Prefab として生成されるオブジェクトは、Prefab の中を探す。
        /// </summary>
        public static List<string> MissingPaths(AnimationClip clip, Transform avatarRoot, IEnumerable<AvatarModule> modules)
        {
            var missing = new List<string>();
            if (clip == null || avatarRoot == null) return missing;
            var generated = modules.Where(m => m != null && m.prefab != null)
                .Select(m =>
                {
                    var name = string.IsNullOrEmpty(m.prefabObjectName) ? m.prefab.name : m.prefabObjectName;
                    var at = string.IsNullOrEmpty(m.prefabParentPath) ? name : $"{m.prefabParentPath.Trim('/')}/{name}";
                    return (at, m.prefab.transform);
                }).ToList();

            var paths = AnimationUtility.GetCurveBindings(clip).Select(b => b.path)
                .Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip).Select(b => b.path))
                .Distinct();
            foreach (var path in paths)
            {
                if (string.IsNullOrEmpty(path) || avatarRoot.Find(path) != null) continue;
                var found = generated.Any(g =>
                    path == g.at || (path.StartsWith(g.at + "/") && g.transform.Find(path.Substring(g.at.Length + 1)) != null));
                if (!found) missing.Add(path);
            }
            return missing;
        }

        /// <summary>controller の全 clip について、見つからないパスの数(clip ごと)。</summary>
        public static Dictionary<AnimationClip, List<string>> MissingPaths(RuntimeAnimatorController controller, Transform avatarRoot, IEnumerable<AvatarModule> modules)
        {
            var result = new Dictionary<AnimationClip, List<string>>();
            if (controller == null || avatarRoot == null) return result;
            var list = modules.ToList();
            foreach (var clip in controller.animationClips.Where(c => c != null).Distinct())
            {
                var m = MissingPaths(clip, avatarRoot, list);
                if (m.Count > 0) result[clip] = m;
            }
            return result;
        }

        /// <summary>scene のアバターのメニュー(開いていればアバターから、なければ Family の Base Menu)。</summary>
        public static VRCExpressionsMenu RootMenu(AvatarFamily family, VRCAvatarDescriptor avatar)
        {
            if (family.baseMode == AvmpBaseMode.OverrideDescriptor && family.baseMenu != null) return family.baseMenu;
            if (avatar != null && avatar.expressionsMenu != null) return avatar.expressionsMenu;
            return family.baseMenu;
        }
    }
}
