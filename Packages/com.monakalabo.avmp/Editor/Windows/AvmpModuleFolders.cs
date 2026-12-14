using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// Module のファイルの置き場所。子 Module は Modules/{親の名前}/ に入れる(Modules の直下が散らからないように)。
    /// 移すときは AssetDatabase.MoveAsset を使うので GUID は変わらず、scene・Family からの参照は切れない。
    /// </summary>
    public static class AvmpModuleFolders
    {
        /// <summary>Family と同じフォルダの Modules/。</summary>
        public static string ModulesFolder(AvatarFamily family)
        {
            var dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(family))?.Replace('\\', '/');
            return $"{(string.IsNullOrEmpty(dir) ? "Assets" : dir)}/Modules";
        }

        /// <summary>いちばん上の親の Module(子 Module でなければ自分)。</summary>
        public static AvatarModule Top(AvatarModule m)
        {
            var seen = new HashSet<AvatarModule>();
            while (m != null && m.parent != null && seen.Add(m)) m = m.parent;
            return m;
        }

        static string DirOf(Object o)
        {
            var path = o != null ? AssetDatabase.GetAssetPath(o) : null;
            return string.IsNullOrEmpty(path) ? null : Path.GetDirectoryName(path)?.Replace('\\', '/');
        }

        /// <summary>
        /// Module の入るフォルダ(Modules/{いちばん上の親の名前})。いちばん上の親が、もう自分の名前のフォルダに入っていればそこ。
        /// Modules の直下にもフォルダにも入っていなければ null(利用者が自分で置いた場所なので動かさない)。
        /// </summary>
        public static string FolderOf(AvatarModule m)
        {
            var top = Top(m);
            var dir = DirOf(top);
            if (dir == null) return null;
            var name = Safe(top.name);
            if (Path.GetFileName(dir) == name) return dir;
            if (Path.GetFileName(dir) == "Modules") return $"{dir}/{name}";
            return null;
        }

        /// <summary>子 Module を入れるフォルダ(親の Module のフォルダ)。無ければ作る。</summary>
        public static string ChildFolder(string modulesFolder, AvatarModule parent)
        {
            var folder = FolderOf(parent) ?? $"{modulesFolder}/{Safe(Top(parent) != null ? Top(parent).name : "Children")}";
            EnsureFolder(folder);
            return folder;
        }

        /// <summary>新しい Module のフォルダ(modulesFolder/{名前}。同じ名前のフォルダがあれば番号を付ける)。作って返す。</summary>
        public static string NewModuleFolder(string modulesFolder, string name)
        {
            EnsureFolder(modulesFolder);
            var folder = AssetDatabase.GenerateUniqueAssetPath($"{modulesFolder}/{Safe(name)}");
            EnsureFolder(folder);
            return folder;
        }

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        public static string Safe(string name) => Regex.Replace(string.IsNullOrWhiteSpace(name) ? "Module" : name, @"[\\/:*?""<>|]", "_").Trim();

        /// <summary>移す物 1 つ。</summary>
        public class Move
        {
            public Object asset;
            public string from;
            public string to;
            /// <summary>どの Family でも使われていない Module(と、その Module だけが使うアセット)。Modules/unused/ へ移す。</summary>
            public bool unused;
        }

        /// <summary>
        /// 整理で移す物: Module を Modules/{いちばん上の親の名前}/ へ。一緒に、その Module だけが使う Prefab・FX・Menu のアセットで、
        /// Module と同じフォルダにある物も移す。ファイル名は変えない(Module の名前が画面に出るので)。
        /// </summary>
        public static List<Move> Plan(AvatarFamily family)
        {
            var all = family.AllModules().ToList();
            var list = new List<Move>();
            var moving = new HashSet<Object>();
            foreach (var m in all)
            {
                if (!AssetDatabase.IsMainAsset(m)) continue;
                var target = FolderOf(m);
                var path = AssetDatabase.GetAssetPath(m);
                var dir = DirOf(m);
                var modules = target != null ? Path.GetDirectoryName(target)?.Replace('\\', '/') : null;
                // Modules の中(直下か、前の版の子 Module のフォルダ)にある物だけ
                if (target == null || dir == target || modules == null || !(dir == modules || dir.StartsWith(modules + "/"))) continue;
                list.Add(new Move { asset = m, from = path, to = $"{target}/{Path.GetFileName(path)}" });
                foreach (var o in Related(m))
                {
                    if (o == null || moving.Contains(o) || DirOf(o) != dir) continue;
                    if (all.Count(x => x != m && Related(x).Contains(o)) > 0) continue;
                    moving.Add(o);
                    var op = AssetDatabase.GetAssetPath(o);
                    list.Add(new Move { asset = o, from = op, to = $"{target}/{Path.GetFileName(op)}" });
                }
            }
            list.AddRange(PlanUnused(family));
            return list;
        }

        /// <summary>
        /// Modules の中にあって、どの Family でも使われていない Module(Family から外した後に残ったもの)を Modules/unused/ へ。
        /// その Module だけが使う Prefab などで、同じフォルダにある物も一緒に移す。消さないので、戻したければ戻せる。
        /// </summary>
        static List<Move> PlanUnused(AvatarFamily family)
        {
            var list = new List<Move>();
            var modulesFolder = ModulesFolder(family);
            if (!AssetDatabase.IsValidFolder(modulesFolder)) return list;
            var unusedFolder = $"{modulesFolder}/unused";
            var used = new HashSet<AvatarModule>(AssetDatabase.FindAssets("t:AvatarFamily")
                .Select(g => AssetDatabase.LoadAssetAtPath<AvatarFamily>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(f => f != null).SelectMany(f => f.AllModules()));
            var usedRelated = new HashSet<Object>(used.SelectMany(Related));
            var moving = new HashSet<Object>();
            foreach (var guid in AssetDatabase.FindAssets("t:AvatarModule", new[] { modulesFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(unusedFolder + "/")) continue;
                var m = AssetDatabase.LoadAssetAtPath<AvatarModule>(path);
                if (m == null || used.Contains(m)) continue;
                list.Add(new Move { asset = m, from = path, to = $"{unusedFolder}/{Path.GetFileName(path)}", unused = true });
                var dir = DirOf(m);
                foreach (var o in Related(m))
                {
                    if (o == null || moving.Contains(o) || usedRelated.Contains(o) || DirOf(o) != dir) continue;
                    moving.Add(o);
                    var op = AssetDatabase.GetAssetPath(o);
                    list.Add(new Move { asset = o, from = op, to = $"{unusedFolder}/{Path.GetFileName(op)}", unused = true });
                }
            }
            return list;
        }

        /// <summary>Module が使うアセット(Prefab・アニメーターコントローラー・Menu)。</summary>
        static IEnumerable<Object> Related(AvatarModule m)
        {
            if (m.prefab != null) yield return m.prefab;
            foreach (var l in m.layers) if (l?.controller != null) yield return l.controller;
            foreach (var e in m.menuEntries) if (e?.menu != null) yield return e.menu;
        }

        /// <summary>移す。移せなかった物のメッセージを返す。</summary>
        public static List<string> Apply(AvatarFamily family, List<Move> plan)
        {
            var errors = new List<string>();
            foreach (var mv in plan)
            {
                if (mv.asset == null || AssetDatabase.GetAssetPath(mv.asset) != mv.from) continue;
                var folder = Path.GetDirectoryName(mv.to)?.Replace('\\', '/');
                EnsureFolder(folder);
                var to = AssetDatabase.GenerateUniqueAssetPath(mv.to);
                var error = AssetDatabase.MoveAsset(mv.from, to);
                if (!string.IsNullOrEmpty(error)) errors.Add($"{mv.from}: {error}");
                else mv.to = to;
            }
            AssetDatabase.SaveAssets();
            return errors;
        }

        /// <summary>
        /// Module の名前を変えたあと、自分の名前のフォルダに入っているいちばん上の Module なら、フォルダの名前も合わせる。
        /// </summary>
        public static void RenameFolder(AvatarModule m, string oldName)
        {
            if (m == null || m.parent != null) return;
            var dir = DirOf(m);
            if (dir == null || Path.GetFileName(dir) != Safe(oldName)) return;
            var newName = Safe(m.name);
            var parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
            if (newName == Safe(oldName) || AssetDatabase.IsValidFolder($"{parent}/{newName}")) return;
            AssetDatabase.RenameAsset(dir, newName);
        }

        /// <summary>path がフォルダの直下にあるか。</summary>
        static bool InFolder(string path, string folder) =>
            !string.IsNullOrEmpty(path) && Path.GetDirectoryName(path)?.Replace('\\', '/') == folder;
    }
}
