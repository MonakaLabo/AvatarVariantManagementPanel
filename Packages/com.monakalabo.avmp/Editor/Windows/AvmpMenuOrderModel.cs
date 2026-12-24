using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MonakaLabo.AVMP.Editor.Build;
using UnityEditor;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>並びの画面の 1 行。</summary>
    public class AvmpMenuOrderRow
    {
        public AvatarModule module;
        public string itemName;
        public bool moveFrom;
        public string fromPath;
        /// <summary>ビルド時に作る空の Sub Menu か。</summary>
        public bool newSubMenu;
        /// <summary>この行がメニューに入れる項目の名前。</summary>
        public List<string> names = new List<string>();
        public bool isCommon;

        public string Label => module != null ? itemName ?? module.name
            : moveFrom ? $"{itemName}({AvmpMenuOrderModel.PathLabel(fromPath)} から移動)"
            : newSubMenu ? $"{itemName}(新しい Sub Menu)" : itemName;

        /// <summary>
        /// 並びの項目がこの行か。Module の項目は 1 つずつ(module と itemName)。
        /// itemName が空の古い項目(Module まるごと)は、どの行とも一致しない(位置は IndexIn が名前で探す)。
        /// </summary>
        public bool Matches(AvmpMenuOrderItem i) =>
            module != null ? i.module == module && i.itemName == itemName : i.module == null && i.itemName == itemName && i.moveFrom == moveFrom && i.newSubMenu == newSubMenu;

        public AvmpMenuOrderItem ToItem() => new AvmpMenuOrderItem { module = module, itemName = itemName, moveFrom = moveFrom, fromPath = fromPath, newSubMenu = newSubMenu };
    }

    /// <summary>メニューのツリーの 1 つ(ルートか、Menu の行)。</summary>
    public class AvmpMenuNode
    {
        /// <summary>この行が入っている Menu の階層(ルートの節なら null)。</summary>
        public string path;
        /// <summary>行(ルートの節なら null)。</summary>
        public AvmpMenuOrderRow row;
        /// <summary>Sub Menu(とルート)なら、中の Menu の階層。項目なら null。</summary>
        public string menuPath;
        /// <summary>中の項目の数(Sub Menu とルート)。</summary>
        public int itemCount;
        /// <summary>ここから「次へ」のページに入る。</summary>
        public bool pageBreak;
        public List<AvmpMenuNode> children = new List<AvmpMenuNode>();
    }

    /// <summary>
    /// メニューの並びの画面のための計算と編集。並びは Family で 1 つで、scene ではそこに入っているものだけを出す。
    /// 動かすと Family の並びの中で動く。
    /// </summary>
    public static class AvmpMenuOrderModel
    {
        public static string PathLabel(string path) => string.IsNullOrEmpty(path) ? "ルート" : Plain(path);

        static readonly Regex RichTextTag = new Regex(@"</?(b|i|u|s|color|size|material|quad|sup|sub|mark|font|align|alpha|cspace|indent|line-height|lowercase|uppercase|smallcaps|nobr|noparse|rotate|voffset|width)(=[^>]*)?>", RegexOptions.IgnoreCase);

        static readonly Regex LineBreaks = new Regex(@"\s*[\r\n]+\s*");

        /// <summary>メニューの名前の色・太字などのタグ(&lt;color=red&gt; など)を外し、改行を空白 1 つにする。</summary>
        public static string Plain(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            var plain = name.IndexOf('<') < 0 ? name : RichTextTag.Replace(name, "");
            if (string.IsNullOrWhiteSpace(plain)) plain = name;
            return LineBreaks.Replace(plain, " ").Trim();
        }

        static IEnumerable<AvatarModule> Modules(AvatarFamily family, AvmpVariant v) =>
            v != null ? family.ResolveModules(v).Distinct() : family.AllModules().Distinct();

        /// <summary>
        /// Module ではない項目の出どころ: 開いている scene のメニュー(ビルドしなくても分かる分)と、前回のビルドで見えたメニュー(VRCFury の項目など)。
        /// </summary>
        static IEnumerable<AvmpMenuSnapshot> Snapshots(AvatarFamily family, AvmpVariant v) =>
            (v != null ? new[] { v } : family.variants.AsEnumerable())
            .SelectMany(x =>
            {
                var scene = SceneMenusOrNull(family, x);
                return (scene ?? new List<AvmpMenuSnapshot>()).Concat(FromLastBuild(x.lastBuildMenus, x.lastBuildSceneMenus, scene));
            });

        /// <summary>
        /// 前回のビルドで見えたメニューのうち、今も出す物。scene が開いていれば、前回のビルドの時に scene のメニューにあって、
        /// 今の scene のメニューに無い項目(scene から消した物)は出さない。ビルドで増えた項目(VRCFury など)はそのまま出す。
        /// </summary>
        public static List<AvmpMenuSnapshot> FromLastBuild(List<AvmpMenuSnapshot> lastBuild, List<AvmpMenuSnapshot> lastBuildScene, List<AvmpMenuSnapshot> sceneNow)
        {
            if (lastBuild == null) return new List<AvmpMenuSnapshot>();
            if (sceneNow == null || lastBuildScene == null || lastBuildScene.Count == 0) return lastBuild;
            bool In(List<AvmpMenuSnapshot> menus, string path, string name) => menus.Any(s => (s.path ?? "") == (path ?? "") && s.names.Contains(name));
            return lastBuild.Select(s => new AvmpMenuSnapshot
            {
                path = s.path,
                names = s.names.Where(n => !In(lastBuildScene, s.path, n) || In(sceneNow, s.path, n)).ToList(),
            }).ToList();
        }

        /// <summary>開いている scene のメニュー(1 秒だけ覚えておく。画面が何度も呼ぶので)。開いていなければ null。</summary>
        static readonly Dictionary<AvmpVariant, (double at, List<AvmpMenuSnapshot> menus)> _sceneMenus = new Dictionary<AvmpVariant, (double, List<AvmpMenuSnapshot>)>();

        static List<AvmpMenuSnapshot> SceneMenusOrNull(AvatarFamily family, AvmpVariant v)
        {
            var now = EditorApplication.timeSinceStartup;
            if (_sceneMenus.TryGetValue(v, out var c) && now - c.at < 1.0) return c.menus;
            var desc = AvmpBlueprint.FindLoadedAvatar(family, v);
            var menus = desc != null ? AvmpMenuContent.OfScene(desc) : null;
            _sceneMenus[v] = (now, menus);
            return menus;
        }

        /// <summary>覚えている scene のメニューを捨てる(テスト用)。</summary>
        public static void ForgetSceneMenus() => _sceneMenus.Clear();

        /// <summary>
        /// 前回のビルドで見えたメニューから、項目を忘れる(衣装メニューウィザードで消した・まとめたトグルが、
        /// 次にビルドするまで「Module ではない項目」として残らないように)。今もある項目は scene のメニューから出るので、消しても困らない。
        /// </summary>
        public static void ForgetBuiltItems(AvatarFamily family, IEnumerable<(string path, string name)> items)
        {
            var list = items.Where(i => !string.IsNullOrEmpty(i.name)).ToList();
            if (list.Count == 0) return;
            foreach (var v in family.variants)
            {
                foreach (var s in v.lastBuildMenus ?? new List<AvmpMenuSnapshot>())
                    s.names.RemoveAll(n => list.Any(i => (i.path ?? "") == (s.path ?? "") && i.name == n));
            }
            ForgetSceneMenus();
        }

        /// <summary>並びを出すメニュー(項目を入れる物が 2 つ以上あるか、並びを決めてあるもの)。</summary>
        public static List<string> Targets(AvatarFamily family, AvmpVariant v)
        {
            var paths = new List<string>();
            foreach (var m in Modules(family, v)) paths.AddRange(AvmpMenuContent.Of(family, m, v).Keys);
            paths.AddRange(family.menuOrders.Where(o => o.items.Count > 0).Select(o => o.path ?? ""));
            paths.AddRange(Snapshots(family, v).Select(s => s.path ?? ""));
            // 作る Sub Menu は、空でも出す(ここへ項目を移すため)
            var created = new HashSet<string>(NewSubMenuPaths(family).Where(p => !HiddenSubMenu(family, v, p)));
            paths.AddRange(created);
            // この scene では出さない作る Sub Menu(と、その中)は出さない
            var hidden = NewSubMenuPaths(family).Where(p => !created.Contains(p)).ToList();
            return paths.Distinct()
                .Where(p => !hidden.Any(h => p == h || p.StartsWith(h + "/")))
                .Where(p => created.Contains(p) || family.menuOrders.Any(o => (o.path ?? "") == p && o.items.Count > 0) || Rows(family, v, p).Count >= 2)
                .OrderBy(p => p.Length == 0 ? 0 : 1).ThenBy(p => p)
                .ToList();
        }

        /// <summary>ビルド時に作る Sub Menu の階層(親の階層/名前)。</summary>
        public static HashSet<string> NewSubMenuPaths(AvatarFamily family) =>
            new HashSet<string>(family.menuOrders.SelectMany(o => o.items.Where(i => i.newSubMenu && !string.IsNullOrEmpty(i.itemName))
                .Select(i => AvmpMenuContent.Join(o.path ?? "", i.itemName))));

        /// <summary>
        /// 移す項目が、この scene の元の階層にあるか。分からないとき(全部の scene を見ている、一度もビルドしていない、
        /// 元の階層を知らない、元が作る Sub Menu)は、あると見なす。
        /// </summary>
        static bool Present(AvatarFamily family, AvmpVariant v, string fromPath, string name)
        {
            if (v == null || v.lastBuildMenus == null || v.lastBuildMenus.Count == 0) return true;
            fromPath = fromPath ?? "";
            if (NewSubMenuPaths(family).Contains(fromPath)) return true;
            var snaps = Snapshots(family, v).Where(s => (s.path ?? "") == fromPath).ToList();
            var fromModules = Modules(family, v).Select(m => AvmpMenuContent.Of(family, m, v).TryGetValue(fromPath, out var n) ? n : null).Where(n => n != null).ToList();
            if (snaps.Count == 0 && fromModules.Count == 0) return true;
            return snaps.Any(s => s.names.Contains(name)) || fromModules.Any(n => n.Contains(name));
        }

        /// <summary>
        /// 作る Sub Menu を、この scene では出さないか(移す項目が決めてあるのに、どれもこの scene に無いとき。ビルドでも作らない)。
        /// まだ何も移していない作りたての Sub Menu は出す(項目を入れるため)。
        /// </summary>
        public static bool HiddenSubMenu(AvatarFamily family, AvmpVariant v, string subPath, int depth = 0)
        {
            if (v == null || depth > 8) return false;
            var order = Find(family, subPath);
            if (order == null || !order.items.Any(i => i.moveFrom || i.newSubMenu)) return false;
            return Rows(family, v, subPath, depth + 1).Count == 0;
        }

        /// <summary>このメニューから別のメニューへ移した項目の名前。</summary>
        static HashSet<string> MovedAway(AvatarFamily family, string path) =>
            new HashSet<string>(family.menuOrders.Where(o => (o.path ?? "") != path)
                .SelectMany(o => o.items).Where(i => i.moveFrom && (i.fromPath ?? "") == path).Select(i => i.itemName));

        /// <summary>メニューの行(並びの順。並びにない物は後ろに)。</summary>
        public static List<AvmpMenuOrderRow> Rows(AvatarFamily family, AvmpVariant v, string path) => Rows(family, v, path, 0);

        static List<AvmpMenuOrderRow> Rows(AvatarFamily family, AvmpVariant v, string path, int depth)
        {
            path = path ?? "";
            var rows = new List<AvmpMenuOrderRow>();
            var owned = new HashSet<string>();
            foreach (var m in family.AllModules().Distinct())
            {
                if (AvmpMenuContent.Of(family, m).TryGetValue(path, out var names)) owned.UnionWith(names);
            }
            // ほかのメニューへ移した項目は、元のメニューには出さない
            var movedAway = MovedAway(family, path);
            foreach (var m in Modules(family, v))
            {
                if (!AvmpMenuContent.Of(family, m, v).TryGetValue(path, out var all)) continue;
                // Module の項目も 1 つずつ並べ替えられるように、項目ごとに 1 行
                foreach (var name in all.Where(n => !movedAway.Contains(n)))
                    rows.Add(new AvmpMenuOrderRow { module = m, itemName = name, names = { name }, isCommon = family.commonModules.Contains(m) });
            }
            // Module ではない項目(前回のビルドで見えた物)
            var order = Find(family, path);
            var moved = order?.items.Where(i => i.moveFrom || i.newSubMenu).Select(i => i.itemName).ToList() ?? new List<string>();
            moved.AddRange(movedAway);
            foreach (var name in Snapshots(family, v).Where(s => (s.path ?? "") == path).SelectMany(s => s.names).Distinct())
            {
                if (string.IsNullOrEmpty(name) || owned.Contains(name) || moved.Contains(name)) continue;
                rows.Add(new AvmpMenuOrderRow { itemName = name, names = { name } });
            }
            // 別のメニューから移してくる項目
            if (order != null)
            {
                foreach (var i in order.items.Where(i => i.moveFrom && !string.IsNullOrEmpty(i.itemName)))
                {
                    // この scene に無い項目は出さない(並びのデータは、ほかの scene のために残す)
                    if (!Present(family, v, i.fromPath, i.itemName)) continue;
                    rows.Add(new AvmpMenuOrderRow { itemName = i.itemName, moveFrom = true, fromPath = i.fromPath ?? "", names = { i.itemName } });
                }
                // 作る Sub Menu
                foreach (var i in order.items.Where(i => i.newSubMenu && !string.IsNullOrEmpty(i.itemName)))
                {
                    if (HiddenSubMenu(family, v, AvmpMenuContent.Join(path, i.itemName), depth)) continue;
                    rows.Add(new AvmpMenuOrderRow { itemName = i.itemName, newSubMenu = true, names = { i.itemName } });
                }
            }
            if (order == null)
            {
                // 並びがなければ、メニューに入っている順(scene・前回のビルドで見えた順。見えていない物は後ろ)
                var seenNames = Snapshots(family, v).Where(s => (s.path ?? "") == path).SelectMany(s => s.names).Distinct().ToList();
                int At(AvmpMenuOrderRow r)
                {
                    var i = r.names.Select(n => seenNames.IndexOf(n)).Where(x => x >= 0).DefaultIfEmpty(int.MaxValue).Min();
                    return i;
                }
                return rows.Select((r, i) => (r, i)).OrderBy(x => At(x.r)).ThenBy(x => x.i).Select(x => x.r).ToList();
            }
            int Key(AvmpMenuOrderRow r)
            {
                var index = IndexIn(family, order, r);
                return index < 0 ? int.MaxValue : index;
            }
            return rows.Select((r, i) => (r, i)).OrderBy(x => Key(x.r)).ThenBy(x => x.i).Select(x => x.r).ToList();
        }

        /// <summary>
        /// 行が並びの何番目か。並びにないときは、メニュー上の名前が同じ項目の位置(scene ごとに別の Module になっている同じギミックなど)。なければ -1。
        /// </summary>
        static int IndexIn(AvatarFamily family, AvmpMenuOrder order, AvmpMenuOrderRow r)
        {
            var index = order.items.FindIndex(r.Matches);
            if (index >= 0 || r.moveFrom || r.newSubMenu) return index;
            return order.items.FindIndex(i => !i.moveFrom && ItemNames(family, order.path, i).Overlaps(r.names));
        }

        /// <summary>並びの項目がメニューに入れる名前。</summary>
        public static HashSet<string> ItemNames(AvatarFamily family, string path, AvmpMenuOrderItem i)
        {
            if (i.module == null || !string.IsNullOrEmpty(i.itemName)) return new HashSet<string> { i.itemName ?? "" };
            return AvmpMenuContent.Of(family, i.module).TryGetValue(path ?? "", out var names) ? new HashSet<string>(names) : new HashSet<string>();
        }

        public static AvmpMenuOrder Find(AvatarFamily family, string path) =>
            family.menuOrders.FirstOrDefault(o => (o.path ?? "") == (path ?? ""));

        /// <summary>見えている行の index 番目を、delta(-1 = 上、+1 = 下)だけ動かす。</summary>
        public static void Move(AvatarFamily family, AvmpVariant v, string path, int index, int delta)
        {
            var rows = Rows(family, v, path);
            var other = index + delta;
            if (index < 0 || index >= rows.Count || other < 0 || other >= rows.Count) return;
            Undo.RecordObject(family, "AVMP: Menu の並びを変更");
            var order = Materialize(family, v, path, rows);
            var a = order.items.FindIndex(rows[index].Matches);
            var b = order.items.FindIndex(rows[other].Matches);
            (order.items[a], order.items[b]) = (order.items[b], order.items[a]);
            EditorUtility.SetDirty(family);
        }

        /// <summary>
        /// 見えている行の from 番目を、to 番目の位置へ動かす(ドラッグ)。
        /// scene では見えていない行もあるので、Family の並びの中で「to の行の前(上へ動かすとき)/後ろ(下へ)」に入れる。
        /// </summary>
        public static void MoveTo(AvatarFamily family, AvmpVariant v, string path, int from, int to)
        {
            var rows = Rows(family, v, path);
            if (from == to || from < 0 || from >= rows.Count || to < 0 || to >= rows.Count) return;
            Undo.RecordObject(family, "AVMP: Menu の並びを変更");
            var order = Materialize(family, v, path, rows);
            var moving = order.items[order.items.FindIndex(rows[from].Matches)];
            order.items.Remove(moving);
            var at = order.items.FindIndex(rows[to].Matches);
            order.items.Insert(to > from ? at + 1 : at, moving);
            EditorUtility.SetDirty(family);
        }

        /// <summary>別のメニューの項目を、このメニューに移す(最後に足す)。</summary>
        public static void AddMove(AvatarFamily family, AvmpVariant v, string path, string fromPath, string itemName)
        {
            Undo.RecordObject(family, "AVMP: Menu の項目を移動");
            // ほかのメニューへ移してあったら、そちらはやめる(移すのは 1 か所だけ)
            foreach (var o in family.menuOrders) o.items.RemoveAll(i => i.moveFrom && i.itemName == itemName);
            var order = Materialize(family, v, path, Rows(family, v, path));
            order.items.Add(new AvmpMenuOrderItem { itemName = itemName, moveFrom = true, fromPath = fromPath ?? "" });
            EditorUtility.SetDirty(family);
        }

        /// <summary>移すのをやめる。</summary>
        public static void RemoveMove(AvatarFamily family, string path, string itemName)
        {
            var order = Find(family, path);
            if (order == null) return;
            Undo.RecordObject(family, "AVMP: Menu の項目の移動を取り消す");
            order.items.RemoveAll(i => i.moveFrom && i.itemName == itemName);
            EditorUtility.SetDirty(family);
        }

        /// <summary>Sub Menu の名前として使えないときの理由(使えるなら null)。</summary>
        public static string SubMenuNameError(AvatarFamily family, AvmpVariant v, string path, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "名前を入力してください";
            if (name.Contains("/")) return "名前に / は使えません";
            if (Rows(family, v, path).Any(r => r.names.Contains(name)) || (Find(family, path)?.items.Any(i => i.itemName == name) ?? false))
                return "同じ名前の項目がこの Menu にあります";
            return null;
        }

        /// <summary>空の Sub Menu を「Sub Menu」「Sub Menu 2」…の空いている名前で作る(最後に足す)。作った名前を返す。</summary>
        public static string AddSubMenu(AvatarFamily family, AvmpVariant v, string path)
        {
            for (var n = 1; n < 1000; n++)
            {
                var name = n == 1 ? "Sub Menu" : $"Sub Menu {n}";
                if (AddSubMenu(family, v, path, name)) return name;
            }
            return null;
        }

        /// <summary>作る Sub Menu の名前を変える。中の並びと、そこへ移した項目も付いていく。変えられなければ false。</summary>
        public static bool RenameSubMenu(AvatarFamily family, AvmpVariant v, string path, string oldName, string newName)
        {
            newName = newName?.Trim();
            var item = Find(family, path)?.items.FirstOrDefault(i => i.newSubMenu && i.itemName == oldName);
            if (item == null || newName == oldName || SubMenuNameError(family, v, path, newName) != null) return false;
            Undo.RecordObject(family, "AVMP: Sub Menu の名前を変更");
            item.itemName = newName;
            Repath(family, AvmpMenuContent.Join(path ?? "", oldName), AvmpMenuContent.Join(path ?? "", newName));
            MoveIcon(family, path, oldName, path, newName);
            EditorUtility.SetDirty(family);
            return true;
        }

        /// <summary>作る Sub Menu の中の並びの階層を、from から to に付け替える。</summary>
        static void Repath(AvatarFamily family, string from, string to)
        {
            string Re(string p) => p == from ? to : p.StartsWith(from + "/") ? to + p.Substring(from.Length) : p;
            foreach (var o in family.menuOrders)
            {
                o.path = Re(o.path ?? "");
                foreach (var i in o.items.Where(i => i.moveFrom)) i.fromPath = Re(i.fromPath ?? "");
            }
            RepathIcons(family, from, to);
        }

        static void RepathIcons(AvatarFamily family, string from, string to)
        {
            string Re(string p) => p == from ? to : p.StartsWith(from + "/") ? to + p.Substring(from.Length) : p;
            foreach (var icon in family.menuIcons) icon.path = Re(icon.path ?? "");
        }

        // ===================== アイコン =====================

        /// <summary>アイコンを付けられる行なら、その項目の名前(Menu に入る名前が 1 つの行)。付けられなければ null。</summary>
        public static string IconName(AvmpMenuOrderRow r) =>
            r == null ? null : r.newSubMenu ? r.itemName : r.names.Count == 1 ? r.names[0] : null;

        /// <summary>項目にもとから付いているアイコン(Module・衣装メニューウィザード・開いている scene のメニューから)。</summary>
        public static Dictionary<string, UnityEngine.Texture2D> OriginalIcons(AvatarFamily family, AvmpVariant v) =>
            AvmpMenuContent.Icons(family, Modules(family, v), v != null ? AvmpBlueprint.FindLoadedAvatar(family, v) : null, v);

        /// <summary>行の項目にもとから付いているアイコン(移した項目は、移す前の階層で探す)。</summary>
        public static UnityEngine.Texture2D OriginalIcon(Dictionary<string, UnityEngine.Texture2D> icons, string path, AvmpMenuOrderRow r)
        {
            var name = IconName(r);
            if (icons == null || name == null || r.newSubMenu) return null;
            return icons.TryGetValue(AvmpMenuContent.IconKey(r.moveFrom ? r.fromPath : path, name), out var icon) ? icon : null;
        }

        public static UnityEngine.Texture2D Icon(AvatarFamily family, string path, string name) =>
            family.menuIcons.FirstOrDefault(i => (i.path ?? "") == (path ?? "") && i.itemName == name)?.icon;

        /// <summary>項目のアイコンを設定する(null なら外す)。</summary>
        public static void SetIcon(AvatarFamily family, string path, string name, UnityEngine.Texture2D icon)
        {
            if (string.IsNullOrEmpty(name)) return;
            Undo.RecordObject(family, icon != null ? "AVMP: Menu のアイコンを設定" : "AVMP: Menu のアイコンを外す");
            family.menuIcons.RemoveAll(i => (i.path ?? "") == (path ?? "") && i.itemName == name);
            if (icon != null) family.menuIcons.Add(new AvmpMenuIcon { path = path ?? "", itemName = name, icon = icon });
            EditorUtility.SetDirty(family);
        }

        /// <summary>項目が移ったら、アイコンも付いていく。</summary>
        static void MoveIcon(AvatarFamily family, string fromPath, string fromName, string toPath, string toName)
        {
            foreach (var i in family.menuIcons.Where(i => (i.path ?? "") == (fromPath ?? "") && i.itemName == fromName))
            {
                i.path = toPath ?? "";
                i.itemName = toName;
            }
        }

        /// <summary>作る Sub Menu を別の Menu へ移す(中の並びも付いていく)。移せなければ false。</summary>
        public static bool RelocateSubMenu(AvatarFamily family, AvmpVariant v, string fromPath, string name, string toPath)
        {
            fromPath = fromPath ?? "";
            toPath = toPath ?? "";
            var source = Find(family, fromPath);
            var item = source?.items.FirstOrDefault(i => i.newSubMenu && i.itemName == name);
            if (item == null || fromPath == toPath || SubMenuNameError(family, v, toPath, name) != null) return false;
            var inside = AvmpMenuContent.Join(fromPath, name);
            if (toPath == inside || toPath.StartsWith(inside + "/")) return false;
            Undo.RecordObject(family, "AVMP: Sub Menu を移動");
            source.items.Remove(item);
            Materialize(family, v, toPath, Rows(family, v, toPath)).items.Add(item);
            Repath(family, inside, AvmpMenuContent.Join(toPath, name));
            MoveIcon(family, fromPath, name, toPath, name);
            EditorUtility.SetDirty(family);
            return true;
        }

        // ===================== ツリー =====================

        /// <summary>中身が分かっている Menu の階層(Module が入れる先・scene やビルドで見えた階層・作る Sub Menu と、その親)。</summary>
        public static HashSet<string> KnownMenuPaths(AvatarFamily family, AvmpVariant v)
        {
            var paths = new HashSet<string>();
            void Add(string p)
            {
                p = p ?? "";
                while (p.Length > 0 && paths.Add(p))
                {
                    var cut = p.LastIndexOf('/');
                    p = cut < 0 ? "" : p.Substring(0, cut);
                }
            }
            foreach (var m in family.AllModules().Distinct()) foreach (var p in AvmpMenuContent.Of(family, m).Keys) Add(p);
            foreach (var s in Snapshots(family, v)) Add(s.path);
            foreach (var p in NewSubMenuPaths(family)) Add(p);
            foreach (var o in family.menuOrders) Add(o.path);
            return paths;
        }

        /// <summary>
        /// メニュー全体のツリー。ルートの下に、各 Menu の行(並びの順)。Sub Menu の行の下には、その中の行。
        /// 別の Menu から移した Sub Menu も、中身は元の階層の並びのまま(中の並びは元の階層で覚えている)。
        /// </summary>
        public static AvmpMenuNode Tree(AvatarFamily family, AvmpVariant v)
        {
            var known = KnownMenuPaths(family, v);
            var root = new AvmpMenuNode { path = null, menuPath = "" };
            var seen = new HashSet<string>();
            void Fill(AvmpMenuNode node, int depth)
            {
                if (depth > 8 || !seen.Add(node.menuPath)) return;
                var rows = Rows(family, v, node.menuPath);
                var total = rows.Sum(r => r.names.Count);
                var count = 0;
                var marked = false;
                foreach (var r in rows)
                {
                    var inside = SubMenuPathOf(r, node.menuPath, known);
                    // 同じ名前の Sub Menu が 2 つある(2 つの Module が同じ名前で入れる)ときは、中身は最初の方にだけ出す
                    if (inside != null && seen.Contains(inside)) inside = null;
                    var child = new AvmpMenuNode { path = node.menuPath, row = r, menuPath = inside };
                    // 8 個を超える Menu は、7 個目までと「次へ」になる。8 個目が入る行に印を付ける
                    if (total > AvmpMenuContent.MaxControls && !marked && count + r.names.Count > AvmpMenuContent.MaxControls - 1)
                    {
                        child.pageBreak = true;
                        marked = true;
                    }
                    count += r.names.Count;
                    if (child.menuPath != null) Fill(child, depth + 1);
                    node.children.Add(child);
                }
                node.itemCount = total;
            }
            Fill(root, 0);
            return root;
        }

        /// <summary>行が Sub Menu なら、その中の Menu の階層(中の並びを覚えている階層)。Sub Menu でなければ null。</summary>
        static string SubMenuPathOf(AvmpMenuOrderRow r, string path, HashSet<string> known)
        {
            if (r.newSubMenu) return AvmpMenuContent.Join(path, r.itemName);
            if (r.names.Count != 1) return null;
            var inside = AvmpMenuContent.Join(r.moveFrom ? r.fromPath ?? "" : path, r.names[0]);
            return known.Contains(inside) ? inside : null;
        }

        /// <summary>行を toPath の Menu に落とせないときの理由(落とせるなら null)。</summary>
        public static string DropError(AvatarFamily family, AvmpVariant v, AvmpMenuNode node, string toPath)
        {
            toPath = toPath ?? "";
            if (node?.row == null) return "ルートは動かせません";
            if (node.menuPath != null && (toPath == node.menuPath || toPath.StartsWith(node.menuPath + "/"))) return "Sub Menu を自分の中には入れられません";
            if (toPath != node.path && node.row.newSubMenu) return SubMenuNameError(family, v, toPath, node.row.itemName);
            return null;
        }

        /// <summary>
        /// ツリーで行を落とす。toPath の Menu の insertAt 番目(行の番号。-1 なら最後)に置く。
        /// 同じ Menu なら並べ替え、別の Menu なら移動(元の Menu へ戻すときは移動の取り消し)。
        /// </summary>
        public static bool Drop(AvatarFamily family, AvmpVariant v, AvmpMenuNode node, string toPath, int insertAt)
        {
            toPath = toPath ?? "";
            if (DropError(family, v, node, toPath) != null) return false;
            // 何回かに分けて書き換えるので、Ctrl+Z 1 回で全部戻るようにまとめる
            var group = Undo.GetCurrentGroup();
            try
            {
                return DropCore(family, v, node, toPath, insertAt);
            }
            finally
            {
                Undo.SetCurrentGroupName(node.path == toPath ? "AVMP: Menu の並びを変更" : "AVMP: Menu の項目を移動");
                Undo.CollapseUndoOperations(group);
            }
        }

        static bool DropCore(AvatarFamily family, AvmpVariant v, AvmpMenuNode node, string toPath, int insertAt)
        {
            var from = node.path ?? "";
            var r = node.row;
            bool Same(AvmpMenuOrderRow x) => r.newSubMenu ? x.newSubMenu && x.itemName == r.itemName
                : r.module != null ? x.module == r.module && x.itemName == r.itemName || x.names.Intersect(r.names).Any()
                : x.names.Intersect(r.names).Any();

            if (from != toPath)
            {
                if (r.newSubMenu)
                {
                    if (!RelocateSubMenu(family, v, from, r.itemName, toPath)) return false;
                }
                else
                {
                    var origin = r.moveFrom ? r.fromPath ?? "" : from;
                    foreach (var name in r.names.ToList())
                    {
                        if (origin == toPath) RemoveMove(family, from, name);
                        else AddMove(family, v, toPath, origin, name);
                        MoveIcon(family, from, name, toPath, name);
                        // Sub Menu ごと移すと、中のアイコンの階層も変わる(並びの階層は、ビルドで移す前の階層のまま)
                        RepathIcons(family, AvmpMenuContent.Join(from, name), AvmpMenuContent.Join(toPath, name));
                    }
                }
            }
            var rows = Rows(family, v, toPath);
            // 同じ Module の別の項目(作った Sub Menu など)より、名前が同じ行を先に探す
            var at = rows.FindIndex(x => !r.newSubMenu && x.names.Intersect(r.names).Any());
            if (at < 0) at = rows.FindIndex(Same);
            if (at < 0) return true;
            var to = insertAt < 0 || insertAt > rows.Count ? rows.Count - 1 : insertAt > at ? insertAt - 1 : insertAt;
            if (to != at) MoveTo(family, v, toPath, at, to);
            return true;
        }

        /// <summary>空の Sub Menu をこのメニューに作る(最後に足す)。作れなければ false。</summary>

        /// <summary>空の Sub Menu をこのメニューに作る(最後に足す)。作れなければ false。</summary>
        public static bool AddSubMenu(AvatarFamily family, AvmpVariant v, string path, string name)
        {
            name = name?.Trim();
            if (SubMenuNameError(family, v, path, name) != null) return false;
            Undo.RecordObject(family, "AVMP: Sub Menu を追加");
            var order = Materialize(family, v, path, Rows(family, v, path));
            order.items.Add(new AvmpMenuOrderItem { itemName = name, newSubMenu = true });
            EditorUtility.SetDirty(family);
            return true;
        }

        /// <summary>作る Sub Menu をやめる。中の並び(移した項目を含む)も消えるので、移した項目は元の Menu に戻る。</summary>
        public static void RemoveSubMenu(AvatarFamily family, string path, string name)
        {
            var order = Find(family, path);
            if (order == null) return;
            Undo.RecordObject(family, "AVMP: Sub Menu を削除");
            order.items.RemoveAll(i => i.newSubMenu && i.itemName == name);
            var full = AvmpMenuContent.Join(path ?? "", name);
            family.menuOrders.RemoveAll(o => (o.path ?? "") == full || (o.path ?? "").StartsWith(full + "/"));
            EditorUtility.SetDirty(family);
        }

        /// <summary>並びを消す(ヒエラルキーの順に戻る)。移す項目も消える。</summary>
        public static void Clear(AvatarFamily family, string path)
        {
            Undo.RecordObject(family, "AVMP: Menu の並びを削除");
            family.menuOrders.RemoveAll(o => (o.path ?? "") == (path ?? ""));
            EditorUtility.SetDirty(family);
        }

        /// <summary>今見えている行が全部入った並びにする(並びにない行は、見えている順で後ろに足す)。</summary>
        static AvmpMenuOrder Materialize(AvatarFamily family, AvmpVariant v, string path, List<AvmpMenuOrderRow> rows)
        {
            var order = Find(family, path);
            if (order == null)
            {
                order = new AvmpMenuOrder { path = path ?? "" };
                family.menuOrders.Add(order);
            }
            // 古い並び(Module まるごとの項目)は、その位置に項目 1 つずつの物を入れてから消す(ほかの scene の名前も残す)
            foreach (var legacy in order.items.Where(i => i.module != null && string.IsNullOrEmpty(i.itemName) && !i.moveFrom && !i.newSubMenu).ToList())
            {
                var at = order.items.IndexOf(legacy);
                var names = AvmpMenuContent.Of(family, legacy.module).TryGetValue(path ?? "", out var all) ? all : new List<string>();
                var add = names.Where(n => !order.items.Any(i => i.module == legacy.module && i.itemName == n))
                    .Select(n => new AvmpMenuOrderItem { module = legacy.module, itemName = n }).ToList();
                order.items.InsertRange(at + 1, add);
                order.items.Remove(legacy);
            }
            foreach (var r in rows.Where(r => !order.items.Any(r.Matches)))
            {
                // 名前が同じ項目があれば、そのすぐ後ろに入れる(見えている位置のまま)
                var at = IndexIn(family, order, r);
                if (at >= 0) order.items.Insert(at + 1, r.ToItem());
                else order.items.Add(r.ToItem());
            }
            return order;
        }
    }
}
