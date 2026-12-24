using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Build
{
    /// <summary>
    /// Module がどのメニュー(階層)に、どの名前の項目を入れるかを調べる。並べ替え(ビルド)と、並びの画面で使う。
    /// 階層は、サブメニューの名前を / で区切ったもの(空ならルート)。
    /// </summary>
    public static class AvmpMenuContent
    {
        public const int MaxControls = 8;
        /// <summary>ページ分け(8 個超)のときの「次へ」の名前(MA は More、VRCFury は Next)。</summary>
        static readonly string[] PageLinkNames = { "More", "Next", "次へ" };

        /// <summary>Module が入れる項目: 階層 → 項目の名前(入る順)。</summary>
        /// <summary>Module が入れる Menu の項目(階層ごと)。variant を渡すと、その scene で作らないトグルを除く。</summary>
        public static Dictionary<string, List<string>> Of(AvatarFamily family, AvatarModule m, AvmpVariant variant = null)
        {
            var result = new Dictionary<string, List<string>>();
            void Add(string path, IEnumerable<string> names)
            {
                path = path ?? "";
                if (!result.TryGetValue(path, out var list)) result[path] = list = new List<string>();
                list.AddRange(names.Where(n => !string.IsNullOrEmpty(n) && !list.Contains(n)));
            }
            if (m == null) return result;

            foreach (var e in m.menuEntries.Where(e => e.menu != null))
            {
                var slot = string.IsNullOrEmpty(e.slotId) ? null : family.FindSlot(e.slotId);
                Add(slot != null ? SlotPath(family, slot) : e.targetPath, e.menu.controls.Select(c => c.name));
            }
            if (m.prefab != null)
            {
                foreach (var inst in m.prefab.GetComponentsInChildren<ModularAvatarMenuInstaller>(true))
                {
                    var path = AnimationUtility.CalculateTransformPath(inst.transform, m.prefab.transform);
                    var index = System.Array.IndexOf(inst.GetComponents<ModularAvatarMenuInstaller>(), inst);
                    var r = m.menuRetargets?.FirstOrDefault(x => (x.installerPath ?? "") == path && x.installerIndex == index);
                    Add(r != null ? r.targetPath : PathOfAsset(family, inst.installTargetMenu), InstallerNames(inst));
                }
            }
            // 衣装メニューウィザードで作ったトグル(ビルド時に作る。作る Sub Menu も、親の階層の項目として出す)
            foreach (var t in Toggles.AvmpTogglePacking.ActiveToggles(family, m, variant).Where(t => !string.IsNullOrEmpty(t.parameter) || !string.IsNullOrEmpty(t.group)))
            {
                var path = t.menuPath ?? "";
                var segments = path.Length == 0 ? new string[0] : path.Split('/');
                for (var i = 0; i < segments.Length; i++) Add(string.Join("/", segments.Take(i)), new[] { segments[i] });
                Add(path, new[] { string.IsNullOrEmpty(t.label) ? System.IO.Path.GetFileName(t.partPath ?? "") : t.label });
            }
            return result;
        }

        /// <summary>Menu Installer が入れる項目の名前。</summary>
        public static List<string> InstallerNames(ModularAvatarMenuInstaller inst)
        {
            if (inst.menuToAppend != null) return inst.menuToAppend.controls.Select(c => c.name).ToList();
            // メニューのアセットがなければ、同じオブジェクトの MA Menu Item(1 項目)か MA Menu Group(子の項目)
            var item = inst.GetComponent<ModularAvatarMenuItem>();
            if (item != null) return new List<string> { ItemName(item) };
            var group = inst.GetComponent<ModularAvatarMenuGroup>();
            if (group != null)
            {
                var parent = group.targetObject != null ? group.targetObject.transform : group.transform;
                return parent.Cast<Transform>().Select(t => t.GetComponent<ModularAvatarMenuItem>()).Where(i => i != null).Select(ItemName).ToList();
            }
            return new List<string>();
        }

        // ======================= もとのアイコン =======================

        /// <summary>
        /// 項目にもとから付いているアイコン(並びの画面で出す): 「階層\n名前」→ アイコン。
        /// Module の Menu と Prefab の MA Menu Item、衣装メニューウィザードのトグル、scene のアバターのメニューから集める。
        /// </summary>
        public static Dictionary<string, Texture2D> Icons(AvatarFamily family, IEnumerable<AvatarModule> modules, VRCAvatarDescriptor sceneAvatar, AvmpVariant variant = null)
        {
            var result = new Dictionary<string, Texture2D>();
            void Add(string path, string name, Texture2D icon)
            {
                if (icon == null || string.IsNullOrEmpty(name)) return;
                var key = IconKey(path, name);
                if (!result.ContainsKey(key)) result[key] = icon;
            }
            var visiting = new HashSet<VRCExpressionsMenu>();
            void AddMenu(string path, VRCExpressionsMenu menu, int depth)
            {
                if (menu == null || !visiting.Add(menu)) return;
                foreach (var c in Controls(menu))
                {
                    Add(path, c.name, c.icon);
                    if (depth > 0 && c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu != null)
                        AddMenu(Join(path, c.name), c.subMenu, depth - 1);
                }
                visiting.Remove(menu);
            }
            void AddInstaller(string path, ModularAvatarMenuInstaller inst)
            {
                if (inst.menuToAppend != null)
                {
                    AddMenu(path, inst.menuToAppend, MaxDepth);
                    return;
                }
                var item = inst.GetComponent<ModularAvatarMenuItem>();
                if (item != null)
                {
                    AddItem(path, item);
                    return;
                }
                var group = inst.GetComponent<ModularAvatarMenuGroup>();
                if (group == null) return;
                var parent = group.targetObject != null ? group.targetObject.transform : group.transform;
                foreach (Transform t in parent)
                {
                    var i = t.GetComponent<ModularAvatarMenuItem>();
                    if (i != null) AddItem(path, i);
                }
            }
            void AddItem(string path, ModularAvatarMenuItem item)
            {
                var name = ItemName(item);
                Add(path, name, item.Control?.icon);
                // Sub Menu の中(子の MA Menu Item)
                if (item.Control?.type == VRCExpressionsMenu.Control.ControlType.SubMenu)
                {
                    if (item.MenuSource == SubmenuSource.MenuAsset) AddMenu(Join(path, name), item.Control.subMenu, MaxDepth);
                    else
                    {
                        var parent = item.menuSource_otherObjectChildren != null ? item.menuSource_otherObjectChildren.transform : item.transform;
                        foreach (Transform t in parent)
                        {
                            var i = t.GetComponent<ModularAvatarMenuItem>();
                            if (i != null) Add(Join(path, name), ItemName(i), i.Control?.icon);
                        }
                    }
                }
            }

            foreach (var m in modules.Where(m => m != null))
            {
                foreach (var e in m.menuEntries.Where(e => e.menu != null))
                {
                    var slot = string.IsNullOrEmpty(e.slotId) ? null : family.FindSlot(e.slotId);
                    AddMenu(slot != null ? SlotPath(family, slot) : e.targetPath ?? "", e.menu, MaxDepth);
                }
                if (m.prefab != null)
                {
                    foreach (var inst in m.prefab.GetComponentsInChildren<ModularAvatarMenuInstaller>(true))
                    {
                        var path = AnimationUtility.CalculateTransformPath(inst.transform, m.prefab.transform);
                        var index = System.Array.IndexOf(inst.GetComponents<ModularAvatarMenuInstaller>(), inst);
                        var r = m.menuRetargets?.FirstOrDefault(x => (x.installerPath ?? "") == path && x.installerIndex == index);
                        AddInstaller(r != null ? r.targetPath ?? "" : PathOfAsset(family, inst.installTargetMenu) ?? "", inst);
                    }
                }
                foreach (var t in Toggles.AvmpTogglePacking.ActiveToggles(family, m, variant))
                    Add(t.menuPath ?? "", string.IsNullOrEmpty(t.label) ? System.IO.Path.GetFileName(t.partPath ?? "") : t.label, t.Icon);
            }
            if (sceneAvatar != null)
            {
                AddMenu("", sceneAvatar.expressionsMenu, MaxDepth);
                var paths = new Dictionary<VRCExpressionsMenu, string>();
                Snapshot(sceneAvatar.expressionsMenu, MaxDepth, paths);
                foreach (var inst in sceneAvatar.GetComponentsInChildren<ModularAvatarMenuInstaller>(true))
                {
                    if (!inst.enabled || inst.GetComponentInParent<AvmpModuleInstance>(true) != null) continue;
                    string path;
                    if (inst.installTargetMenu == null) path = "";
                    else if (!paths.TryGetValue(inst.installTargetMenu, out path)) continue;
                    AddInstaller(path, inst);
                }
            }
            return result;
        }

        public static string IconKey(string path, string name) => (path ?? "") + "\n" + name;

        static string ItemName(ModularAvatarMenuItem i) => string.IsNullOrEmpty(i.label) ? i.gameObject.name : i.label;

        /// <summary>Slot の階層。親のない Slot はルート。</summary>
        public static string SlotPath(AvatarFamily family, AvmpMenuSlot slot, int depth = 0)
        {
            if (slot == null || string.IsNullOrEmpty(slot.parentSlotId) || depth > 8) return "";
            var parent = family.FindSlot(slot.parentSlotId);
            if (parent == null) return "";
            var name = parent.menu != null && slot.menu != null
                ? Controls(parent.menu).FirstOrDefault(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu == slot.menu)?.name
                : null;
            return Join(SlotPath(family, parent, depth + 1), name ?? (slot.menu != null ? slot.menu.name : slot.displayName));
        }

        /// <summary>メニューのアセットの階層(Slot か Base のメニューの中で探す。見つからなければアセットの名前)。null ならルート。</summary>
        static string PathOfAsset(AvatarFamily family, VRCExpressionsMenu asset)
        {
            if (asset == null) return "";
            var slot = family.menuSlots.FirstOrDefault(s => s.menu == asset);
            if (slot != null) return SlotPath(family, slot);
            if (family.baseMenu != null)
            {
                if (family.baseMenu == asset) return "";
                var found = FindPath(family.baseMenu, asset, "", new HashSet<VRCExpressionsMenu>());
                if (found != null) return found;
            }
            return asset.name;
        }

        static string FindPath(VRCExpressionsMenu menu, VRCExpressionsMenu asset, string path, HashSet<VRCExpressionsMenu> seen)
        {
            if (menu == null || !seen.Add(menu)) return null;
            foreach (var c in Controls(menu).Where(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu != null))
            {
                var p = Join(path, c.name);
                if (c.subMenu == asset) return p;
                var deeper = FindPath(c.subMenu, asset, p, seen);
                if (deeper != null) return deeper;
            }
            return null;
        }

        public static string Join(string a, string b) => string.IsNullOrEmpty(a) ? b ?? "" : string.IsNullOrEmpty(b) ? a : $"{a}/{b}";

        // ======================= メニューの中身(階層 → 項目の名前) =======================

        /// <summary>メニューのアセットの中身(ルートと、depth 階層目まで)。ページはつなぐ。</summary>
        /// <summary>メニューを調べる深さ(ルートから何階層下まで)。表情選択の中の Sub Menu のような深い所も出す。</summary>
        public const int MaxDepth = 6;

        public static List<AvmpMenuSnapshot> Snapshot(VRCExpressionsMenu root, int depth = MaxDepth) => Snapshot(root, depth, null);

        static List<AvmpMenuSnapshot> Snapshot(VRCExpressionsMenu root, int depth, Dictionary<VRCExpressionsMenu, string> paths)
        {
            var snapshots = new List<AvmpMenuSnapshot>();
            var visiting = new HashSet<VRCExpressionsMenu>();
            void Walk(VRCExpressionsMenu menu, string path, int level)
            {
                // 自分を含む Sub Menu(戻る用など)で回り続けない
                if (!visiting.Add(menu)) return;
                var controls = Controls(menu);
                snapshots.Add(new AvmpMenuSnapshot { path = path, names = controls.Select(c => c.name).ToList() });
                if (paths != null && !paths.ContainsKey(menu)) paths[menu] = path;
                if (level >= depth) return;
                foreach (var c in controls.Where(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu != null))
                {
                    var p = Join(path, c.name);
                    if (snapshots.Any(x => x.path == p)) continue;
                    Walk(c.subMenu, p, level + 1);
                }
                visiting.Remove(menu);
            }
            if (root != null) Walk(root, "", 0);
            return snapshots;
        }

        /// <summary>
        /// scene のアバターのメニュー(ビルドしなくても分かる分)。Descriptor のメニューに、scene に直接置いた MA Menu Installer が入れる項目を足す。
        /// Module のインスタンス(AVMP Module Instance)の中の物は数えない(Module の側で出す)。VRCFury が足す項目はビルドしないと分からない。
        /// </summary>
        public static List<AvmpMenuSnapshot> OfScene(VRCAvatarDescriptor desc, int depth = MaxDepth)
        {
            if (desc == null) return new List<AvmpMenuSnapshot>();
            var paths = new Dictionary<VRCExpressionsMenu, string>();
            var snapshots = Snapshot(desc.expressionsMenu, depth, paths);
            foreach (var inst in desc.GetComponentsInChildren<ModularAvatarMenuInstaller>(true))
            {
                if (!inst.enabled || inst.GetComponentInParent<AvmpModuleInstance>(true) != null) continue;
                string path;
                if (inst.installTargetMenu == null) path = "";
                else if (!paths.TryGetValue(inst.installTargetMenu, out path)) continue;
                var s = snapshots.FirstOrDefault(x => x.path == path);
                if (s == null) snapshots.Add(s = new AvmpMenuSnapshot { path = path, names = new List<string>() });
                s.names.AddRange(InstallerNames(inst).Where(n => !string.IsNullOrEmpty(n) && !s.names.Contains(n)));
            }
            return snapshots;
        }

        // ======================= ページ分け =======================

        /// <summary>この階層の最後の項目が「次へ」(ページ分けのリンク)か。</summary>
        public static bool IsPageLink(VRCExpressionsMenu menu)
        {
            if (menu == null || menu.controls.Count != MaxControls) return false;
            var last = menu.controls[MaxControls - 1];
            return last.type == VRCExpressionsMenu.Control.ControlType.SubMenu && last.subMenu != null && last.subMenu != menu
                   && (PageLinkNames.Contains(last.name) || last.subMenu.name.Contains("(Page "));
        }

        /// <summary>
        /// 最後でなくても、ツールが作ったページ送りの項目か。MA が分けた後に VRCFury がもう一度分けると、
        /// MA の More が次のページの途中に入る(例: [7 個 + Next] → [More, SPS])。
        /// 名前が More などで、行き先がツールの作ったページ(名前が無い、「(Page n)」、MA の More のアイコン)の物だけ。自分で作った「More」は含めない。
        /// </summary>
        public static bool IsPageLinkControl(VRCExpressionsMenu.Control c, VRCExpressionsMenu owner)
        {
            if (c == null || c.type != VRCExpressionsMenu.Control.ControlType.SubMenu || c.subMenu == null || c.subMenu == owner) return false;
            if (!PageLinkNames.Contains(c.name)) return false;
            return string.IsNullOrEmpty(c.subMenu.name) || c.subMenu.name.Contains("(Page ") || (c.icon != null && c.icon == MaMoreIcon);
        }

        static Texture2D _maMoreIcon;
        static Texture2D MaMoreIcon => _maMoreIcon != null ? _maMoreIcon
            : _maMoreIcon = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/nadena.dev.modular-avatar/Runtime/Icons/Icon_More_A.png");

        /// <summary>この階層のページ送りの名前か(保存した並びの階層が、ページの中を指しているときに、親の階層として読む)。</summary>
        public static bool IsPageLinkName(string name) => PageLinkNames.Contains(name);

        /// <summary>ページをつないだ項目(「次へ」は除く。途中に入ったページ送りも中身を並べる)。</summary>
        public static List<VRCExpressionsMenu.Control> Controls(VRCExpressionsMenu menu)
        {
            var list = new List<VRCExpressionsMenu.Control>();
            var seen = new HashSet<VRCExpressionsMenu>();
            void Add(VRCExpressionsMenu page)
            {
                if (page == null || !seen.Add(page)) return;
                var linked = IsPageLink(page);
                for (var i = 0; i < page.controls.Count; i++)
                {
                    var c = page.controls[i];
                    if ((linked && i == MaxControls - 1) || IsPageLinkControl(c, page)) Add(c.subMenu);
                    else list.Add(c);
                }
            }
            Add(menu);
            return list;
        }
    }
}
