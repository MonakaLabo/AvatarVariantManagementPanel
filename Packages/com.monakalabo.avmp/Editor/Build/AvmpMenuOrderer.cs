using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace MonakaLabo.AVMP.Editor.Build
{
    /// <summary>
    /// ビルドの最後(NDMF の Optimizing。MA と VRCFury の後)に、出来上がったメニューを Family の並び順どおりに並べ替える。
    /// 別のメニューから項目を移す(SPS をルートから Gimicks へ、など)のもここ。8 個を超えるときはページに分け直す。
    /// 並べ替える前のメニューの項目名を scene に記録する(画面に VRCFury などの項目を出すため)。
    /// </summary>
    public class AvmpMenuOrderer
    {
        readonly Func<Object, bool> _isTemporary;
        readonly Action<Object> _save;
        readonly List<string> _messages;

        /// <param name="isTemporary">ビルド用に作られた(書き換えてよい)アセットか</param>
        /// <param name="save">新しく作ったメニューを保存する</param>
        public AvmpMenuOrderer(Func<Object, bool> isTemporary, Action<Object> save, List<string> messages = null)
        {
            _isTemporary = isTemporary;
            _save = save;
            _messages = messages ?? new List<string>();
        }

        public void Apply(VRCAvatarDescriptor desc, AvatarFamily family, AvmpVariant variant)
        {
            if (desc == null || desc.expressionsMenu == null || family == null || variant == null) return;
            Record(desc.expressionsMenu, variant, family);
            MigratePagePaths(desc.expressionsMenu, family);

            var orders = family.menuOrders.Where(o => o.items.Count > 0).ToList();
            if (orders.Count == 0)
            {
                ApplyIcons(desc, family);
                return;
            }

            // 新しい Sub Menu を先に作る(浅い階層から。中へ項目を移す並びより前に)
            var createdSubs = new List<(string path, VRCExpressionsMenu menu)>();
            foreach (var order in orders.OrderBy(o => (o.path ?? "").Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Length))
            {
                var adds = order.items.Where(i => i.newSubMenu && !string.IsNullOrEmpty(i.itemName) && !i.itemName.Contains("/")).ToList();
                if (adds.Count == 0) continue;
                var target = OwnPath(desc, order.path);
                if (target == null)
                {
                    _messages.Add($"Menu '{order.path}' が見つからない為、Sub Menu を作成できません");
                    continue;
                }
                var list = AvmpMenuContent.Controls(target);
                var changed = false;
                foreach (var item in adds)
                {
                    if (list.Any(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.name == item.itemName && c.subMenu != null)) continue;
                    var sub = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                    sub.name = item.itemName;
                    sub.controls = new List<VRCExpressionsMenu.Control>();
                    _save(sub);
                    createdSubs.Add((order.path ?? "", sub));
                    list.Add(SubMenuControl(item.itemName, null, sub));
                    changed = true;
                }
                if (changed) SetControls(target, list);
            }

            // 並べる Menu と移す元の Menu を、移す前に見つけておく(Sub Menu ごと移すと、中の階層が変わるので)
            var targets = new List<(AvmpMenuOrder order, VRCExpressionsMenu menu)>();
            var pageOrders = new HashSet<AvmpMenuOrder>();
            var sources = new Dictionary<string, VRCExpressionsMenu>();
            foreach (var order in orders)
            {
                var target = OwnPath(desc, order.path, out var throughPage);
                // ページ送り(More など)の中の並びは、ページをほどいた親の階層の並びに任せる
                if (throughPage) pageOrders.Add(order);
                if (target == null)
                {
                    if (!string.IsNullOrEmpty(order.path)) _messages.Add($"Menu '{order.path}' が見つからない為、Menu を並べ替えられません");
                    continue;
                }
                targets.Add((order, target));
                foreach (var item in order.items.Where(i => i.moveFrom && !string.IsNullOrEmpty(i.itemName)))
                {
                    var from = item.fromPath ?? "";
                    if (!sources.ContainsKey(from)) sources[from] = OwnPath(desc, from);
                }
            }

            // 別のメニューから移す(全部移してから並べる)
            foreach (var (order, target) in targets)
            {
                var list = AvmpMenuContent.Controls(target);
                var moved = false;
                foreach (var item in order.items.Where(i => i.moveFrom && !string.IsNullOrEmpty(i.itemName)))
                {
                    if ((item.fromPath ?? "") == (order.path ?? "")) continue;
                    var source = sources[item.fromPath ?? ""];
                    if (source == null || source == target) continue;
                    var sourceList = AvmpMenuContent.Controls(source);
                    var c = sourceList.FirstOrDefault(x => x.name == item.itemName);
                    if (c == null) continue;
                    sourceList.Remove(c);
                    SetControls(source, sourceList);
                    list.Add(c);
                    moved = true;
                }
                if (moved) SetControls(target, list);
            }

            // 衣装メニューウィザードで作った Sub Menu が、項目を移して空になったら消す(深い階層から)
            var generated = family.ResolveModules(variant).SelectMany(m => m.toggles).Select(t => t.menuPath ?? "").Where(p => p.Length > 0)
                .SelectMany(p => { var seg = p.Split('/'); return Enumerable.Range(1, seg.Length).Select(i => string.Join("/", seg.Take(i))); })
                .Distinct().OrderByDescending(p => p.Split('/').Length).ToList();
            foreach (var path in generated)
            {
                var menu = OwnPath(desc, path);
                if (menu == null || AvmpMenuContent.Controls(menu).Count > 0) continue;
                var cut = path.LastIndexOf('/');
                var parent = OwnPath(desc, cut < 0 ? "" : path.Substring(0, cut));
                if (parent == null) continue;
                var name = cut < 0 ? path : path.Substring(cut + 1);
                var plist = AvmpMenuContent.Controls(parent);
                if (plist.RemoveAll(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.name == name && c.subMenu == menu) > 0) SetControls(parent, plist);
            }

            // 並びで作った Sub Menu も、この scene に移す項目が無くて空なら消す(深い階層から)
            foreach (var (path, sub) in createdSubs.OrderByDescending(x => x.path.Split('/').Length))
            {
                if (AvmpMenuContent.Controls(sub).Count > 0) continue;
                var parent = OwnPath(desc, path);
                if (parent == null) continue;
                var plist = AvmpMenuContent.Controls(parent);
                if (plist.RemoveAll(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu == sub) > 0) SetControls(parent, plist);
            }

            foreach (var (order, target) in targets)
            {
                if (pageOrders.Contains(order)) continue;
                var list = AvmpMenuContent.Controls(target);

                // 並べる(並びにない物は後ろに、もとの順で)
                var result = new List<VRCExpressionsMenu.Control>();
                var taken = new HashSet<VRCExpressionsMenu.Control>();
                foreach (var item in order.items)
                {
                    if (item.module != null && string.IsNullOrEmpty(item.itemName))
                    {
                        // 入っていない Module でも、名前が同じ項目はこの位置に置く(scene ごとに別の Module になっている同じギミックなど)
                        if (!AvmpMenuContent.Of(family, item.module).TryGetValue(order.path ?? "", out var names)) continue;
                        foreach (var c in list.Where(c => !taken.Contains(c) && names.Contains(c.name)).ToList())
                        {
                            result.Add(c);
                            taken.Add(c);
                        }
                    }
                    else
                    {
                        var c = list.FirstOrDefault(x => !taken.Contains(x) && x.name == item.itemName);
                        if (c == null) continue;
                        result.Add(c);
                        taken.Add(c);
                    }
                }
                result.AddRange(list.Where(c => !taken.Contains(c)));
                SetControls(target, result);
            }
            ApplyIcons(desc, family);
        }

        /// <summary>Menu の並びで設定したアイコンを、項目に付ける(並べて移した後の階層で探す)。</summary>
        void ApplyIcons(VRCAvatarDescriptor desc, AvatarFamily family)
        {
            foreach (var g in family.menuIcons.Where(i => i.icon != null && !string.IsNullOrEmpty(i.itemName)).GroupBy(i => i.path ?? ""))
            {
                var target = OwnPath(desc, g.Key);
                if (target == null) continue;
                var list = AvmpMenuContent.Controls(target);
                var changed = false;
                foreach (var icon in g)
                {
                    var index = list.FindIndex(c => c.name == icon.itemName);
                    if (index < 0) continue;
                    // 項目はもとのアセットの物のこともあるので、複製してから変える
                    var copy = Copy(list[index]);
                    copy.icon = icon.icon;
                    list[index] = copy;
                    changed = true;
                }
                if (changed) SetControls(target, list);
            }
        }

        static VRCExpressionsMenu.Control Copy(VRCExpressionsMenu.Control c) => new VRCExpressionsMenu.Control
        {
            name = c.name,
            icon = c.icon,
            type = c.type,
            parameter = c.parameter,
            value = c.value,
            style = c.style,
            subMenu = c.subMenu,
            subParameters = c.subParameters,
            labels = c.labels,
        };

        /// <summary>並べ替える前のメニュー(ルートから AvmpMenuContent.MaxDepth 階層下まで)の項目名を記録する。</summary>
        static void Record(VRCExpressionsMenu root, AvmpVariant v, AvatarFamily family)
        {
            v.lastBuildMenus = AvmpMenuContent.Snapshot(root);
            EditorUtility.SetDirty(family);
        }

        // ======================= 書き換えてよいメニューにする =======================

        /// <summary>ビルド用のアセットでなければ(ユーザーのアセットなら)、複製して保存する。</summary>
        VRCExpressionsMenu Own(VRCExpressionsMenu menu)
        {
            if (menu == null) return null;
            if (!EditorUtility.IsPersistent(menu) || _isTemporary(menu)) return menu;
            var clone = Object.Instantiate(menu);
            clone.name = menu.name;
            _save(clone);
            return clone;
        }

        VRCExpressionsMenu OwnPath(VRCAvatarDescriptor desc, string path) => OwnPath(desc, path, out _);

        /// <summary>
        /// 階層を辿り、途中のメニュー(ページを含む)も書き換えてよいものにして返す。見つからなければ null。
        /// 見つからない名前が More などなら、ページ送りとして親の階層のまま進む(throughPage は、階層が More などで終わるときだけ true)。前は MA の More を普通のメニューと見ていたので、保存した並びに「More」の階層が残っている。
        /// </summary>
        VRCExpressionsMenu OwnPath(VRCAvatarDescriptor desc, string path, out bool throughPage)
        {
            throughPage = false;
            var root = Own(desc.expressionsMenu);
            if (root != desc.expressionsMenu) desc.expressionsMenu = root;
            var menu = root;
            foreach (var name in (path ?? "").Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var next = FindSubMenu(menu, name, new HashSet<VRCExpressionsMenu>());
                if (next == null && AvmpMenuContent.IsPageLinkName(name))
                {
                    throughPage = true;
                    continue;
                }
                if (next == null) return null;
                menu = next;
                // ページの先の本物の Sub Menu(More/◯◯ の ◯◯)なら、その中の並びは使う
                throughPage = false;
            }
            return menu;
        }

        /// <summary>この階層(ページと、途中に入ったページ送りの中を含む)で、名前の Sub Menu を探す。辿ったページも書き換えてよいものにする。</summary>
        VRCExpressionsMenu FindSubMenu(VRCExpressionsMenu page, string name, HashSet<VRCExpressionsMenu> seen, bool own = true)
        {
            if (page == null || !seen.Add(page)) return null;
            var linked = AvmpMenuContent.IsPageLink(page);
            for (var i = 0; i < page.controls.Count; i++)
            {
                var c = page.controls[i];
                if ((linked && i == AvmpMenuContent.MaxControls - 1) || AvmpMenuContent.IsPageLinkControl(c, page))
                {
                    if (own) c.subMenu = Own(c.subMenu);
                    var found = FindSubMenu(c.subMenu, name, seen, own);
                    if (found != null) return found;
                    continue;
                }
                if (c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.name == name && c.subMenu != null)
                    return own ? c.subMenu = Own(c.subMenu) : c.subMenu;
            }
            return null;
        }

        // ======================= 前のビルドで保存した「More」の階層 =======================

        /// <summary>この階層(ページを含む)に、この名前のページ送りがあるか。</summary>
        static bool HasPageLink(VRCExpressionsMenu page, string name, HashSet<VRCExpressionsMenu> seen)
        {
            if (page == null || !seen.Add(page)) return false;
            var linked = AvmpMenuContent.IsPageLink(page);
            for (var i = 0; i < page.controls.Count; i++)
            {
                var c = page.controls[i];
                if (!((linked && i == AvmpMenuContent.MaxControls - 1) || AvmpMenuContent.IsPageLinkControl(c, page))) continue;
                if (c.name == name || HasPageLink(c.subMenu, name, seen)) return true;
            }
            return false;
        }

        /// <summary>
        /// 前は MA の More を普通のメニューと見ていたので、保存した並び・アイコンの階層に「More」が入っていることがある。
        /// この scene のメニューで More がページ送りなら、その階層を親の階層に書き換える(画面とビルドが同じ階層を見るように)。
        /// More の中の並びは、親の階層の並びに任せる(移す項目と作る Sub Menu だけ、親の並びに足す)。
        /// </summary>
        void MigratePagePaths(VRCExpressionsMenu root, AvatarFamily family)
        {
            var changed = false;
            (string path, bool endsInPage) Norm(string path)
            {
                path = path ?? "";
                var menu = root;
                var kept = new List<string>();
                var segments = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                var skippedLast = false;
                for (var i = 0; i < segments.Length; i++)
                {
                    var next = menu != null ? FindSubMenu(menu, segments[i], new HashSet<VRCExpressionsMenu>(), false) : null;
                    // その階層に、この名前のページ送りが本当にあるときだけ(More が無い scene では、ほかの scene の並びかもしれないので変えない)
                    if (next == null && menu != null && AvmpMenuContent.IsPageLinkName(segments[i]) && HasPageLink(menu, segments[i], new HashSet<VRCExpressionsMenu>()))
                    {
                        skippedLast = i == segments.Length - 1;
                        continue;
                    }
                    // 見つからない階層(まだ作っていない Sub Menu など)から先は、そのまま
                    kept.Add(segments[i]);
                    menu = next;
                    skippedLast = false;
                }
                return (string.Join("/", kept), skippedLast);
            }

            foreach (var icon in family.menuIcons)
            {
                var n = Norm(icon.path).path;
                if (n == (icon.path ?? "")) continue;
                icon.path = n;
                changed = true;
            }
            foreach (var order in family.menuOrders.ToList())
            {
                foreach (var item in order.items.Where(i => i.moveFrom))
                {
                    var n = Norm(item.fromPath).path;
                    if (n == (item.fromPath ?? "")) continue;
                    item.fromPath = n;
                    changed = true;
                }
                var (path, endsInPage) = Norm(order.path);
                if (path == (order.path ?? "")) continue;
                changed = true;
                var parent = family.menuOrders.FirstOrDefault(o => o != order && (o.path ?? "") == path);
                if (endsInPage || parent != null)
                {
                    var keep = order.items.Where(i => i.moveFrom || i.newSubMenu).ToList();
                    family.menuOrders.Remove(order);
                    if (keep.Count == 0) continue;
                    if (parent == null) family.menuOrders.Add(parent = new AvmpMenuOrder { path = path });
                    parent.items.AddRange(keep.Where(k => !parent.items.Any(i => i.itemName == k.itemName && i.moveFrom == k.moveFrom && i.newSubMenu == k.newSubMenu)));
                }
                else order.path = path;
            }
            // 同じ階層から「移す」ことになった項目は、普通の項目に戻す(その位置のまま)
            foreach (var order in family.menuOrders)
            {
                foreach (var item in order.items.Where(i => i.moveFrom && (i.fromPath ?? "") == (order.path ?? "")).ToList())
                {
                    changed = true;
                    if (order.items.Any(i => i != item && !i.moveFrom && !i.newSubMenu && i.module == null && i.itemName == item.itemName)) order.items.Remove(item);
                    else
                    {
                        item.moveFrom = false;
                        item.fromPath = "";
                    }
                }
            }
            if (changed)
            {
                _messages.Add("前のビルドで保存した Menu の並びの「More」の階層を、ページ送りとして親の階層に直しました");
                EditorUtility.SetDirty(family);
            }
        }

        /// <summary>メニューの項目を置き換える。8 個を超えるなら「次へ」でページに分ける(もとのページと「次へ」の見た目を使い回す)。</summary>
        void SetControls(VRCExpressionsMenu menu, List<VRCExpressionsMenu.Control> controls)
        {
            // 今のページと「次へ」を集める
            var pages = new List<VRCExpressionsMenu>();
            VRCExpressionsMenu.Control template = null;
            var seen = new HashSet<VRCExpressionsMenu> { menu };
            for (var page = menu; AvmpMenuContent.IsPageLink(page);)
            {
                var link = page.controls[AvmpMenuContent.MaxControls - 1];
                template = template ?? link;
                page = link.subMenu;
                if (!seen.Add(page)) break;
                pages.Add(page);
            }

            var current = menu;
            var rest = controls.ToList();
            var pageIndex = 0;
            while (true)
            {
                if (rest.Count <= AvmpMenuContent.MaxControls)
                {
                    current.controls = rest;
                    break;
                }
                var next = pageIndex < pages.Count ? Own(pages[pageIndex]) : NewPage(menu, pageIndex + 2);
                pageIndex++;
                current.controls = rest.Take(AvmpMenuContent.MaxControls - 1).ToList();
                current.controls.Add(SubMenuControl(template != null ? template.name : "More", template?.icon, next));
                rest = rest.Skip(AvmpMenuContent.MaxControls - 1).ToList();
                current = next;
            }
            EditorUtility.SetDirty(menu);
        }

        static VRCExpressionsMenu.Control SubMenuControl(string name, Texture2D icon, VRCExpressionsMenu subMenu) => new VRCExpressionsMenu.Control
        {
            name = name,
            icon = icon,
            type = VRCExpressionsMenu.Control.ControlType.SubMenu,
            subMenu = subMenu,
            parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
            subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
            labels = Array.Empty<VRCExpressionsMenu.Control.Label>(),
        };

        VRCExpressionsMenu NewPage(VRCExpressionsMenu menu, int number)
        {
            var page = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            page.name = $"{menu.name} (Page {number})";
            page.controls = new List<VRCExpressionsMenu.Control>();
            _save(page);
            return page;
        }
    }
}
