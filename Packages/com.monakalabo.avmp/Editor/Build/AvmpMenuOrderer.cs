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

            var orders = family.menuOrders.Where(o => o.items.Count > 0).ToList();
            if (orders.Count == 0) return;
            var included = new HashSet<AvatarModule>(family.ResolveModules(variant));

            foreach (var order in orders)
            {
                var target = OwnPath(desc, order.path);
                if (target == null)
                {
                    if (!string.IsNullOrEmpty(order.path)) _messages.Add($"メニュー '{order.path}' が見つからないので、並べ替えません");
                    continue;
                }
                var list = AvmpMenuContent.Controls(target);

                // 別のメニューから移す
                foreach (var item in order.items.Where(i => i.moveFrom && !string.IsNullOrEmpty(i.itemName)))
                {
                    if ((item.fromPath ?? "") == (order.path ?? "")) continue;
                    var source = OwnPath(desc, item.fromPath);
                    if (source == null) continue;
                    var sourceList = AvmpMenuContent.Controls(source);
                    var c = sourceList.FirstOrDefault(x => x.name == item.itemName);
                    if (c == null) continue;
                    sourceList.Remove(c);
                    SetControls(source, sourceList);
                    list.Add(c);
                }

                // 並べる(並びにない物は後ろに、もとの順で)
                var result = new List<VRCExpressionsMenu.Control>();
                var taken = new HashSet<VRCExpressionsMenu.Control>();
                foreach (var item in order.items)
                {
                    if (item.module != null)
                    {
                        if (!included.Contains(item.module)) continue;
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
        }

        /// <summary>並べ替える前のメニュー(ルートと、2 階層目まで)の項目名を記録する。</summary>
        static void Record(VRCExpressionsMenu root, AvmpVariant v, AvatarFamily family)
        {
            var snapshots = new List<AvmpMenuSnapshot>();
            void Walk(VRCExpressionsMenu menu, string path, int depth)
            {
                var controls = AvmpMenuContent.Controls(menu);
                snapshots.Add(new AvmpMenuSnapshot { path = path, names = controls.Select(c => c.name).ToList() });
                if (depth >= 2) return;
                foreach (var c in controls.Where(c => c.type == VRCExpressionsMenu.Control.ControlType.SubMenu && c.subMenu != null))
                {
                    if (snapshots.Any(s => s.path == AvmpMenuContent.Join(path, c.name))) continue;
                    Walk(c.subMenu, AvmpMenuContent.Join(path, c.name), depth + 1);
                }
            }
            Walk(root, "", 0);
            v.lastBuildMenus = snapshots;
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

        /// <summary>階層を辿り、途中のメニュー(ページを含む)も書き換えてよいものにして返す。見つからなければ null。</summary>
        VRCExpressionsMenu OwnPath(VRCAvatarDescriptor desc, string path)
        {
            var root = Own(desc.expressionsMenu);
            if (root != desc.expressionsMenu) desc.expressionsMenu = root;
            var menu = root;
            foreach (var name in (path ?? "").Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                VRCExpressionsMenu next = null;
                var seen = new HashSet<VRCExpressionsMenu>();
                for (var page = menu; page != null && next == null && seen.Add(page);)
                {
                    var c = page.controls.FirstOrDefault(x => x.type == VRCExpressionsMenu.Control.ControlType.SubMenu && x.name == name && x.subMenu != null);
                    if (c != null)
                    {
                        c.subMenu = next = Own(c.subMenu);
                        break;
                    }
                    if (!AvmpMenuContent.IsPageLink(page)) break;
                    var link = page.controls[AvmpMenuContent.MaxControls - 1];
                    link.subMenu = Own(link.subMenu);
                    page = link.subMenu;
                }
                if (next == null) return null;
                menu = next;
            }
            return menu;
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
                current.controls.Add(new VRCExpressionsMenu.Control
                {
                    name = template != null ? template.name : "More",
                    icon = template?.icon,
                    type = VRCExpressionsMenu.Control.ControlType.SubMenu,
                    subMenu = next,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                    subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
                    labels = Array.Empty<VRCExpressionsMenu.Control.Label>(),
                });
                rest = rest.Skip(AvmpMenuContent.MaxControls - 1).ToList();
                current = next;
            }
            EditorUtility.SetDirty(menu);
        }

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
