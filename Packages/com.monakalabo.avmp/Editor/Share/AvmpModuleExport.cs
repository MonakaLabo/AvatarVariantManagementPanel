using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace MonakaLabo.AVMP.Editor.Share
{
    public enum AvmpExportKind
    {
        /// <summary>Module のアセット(必ず入れる)</summary>
        Module,
        /// <summary>Prefab・FX・Menu・テクスチャなど(初めは入れる)</summary>
        Asset,
        /// <summary>スクリプト・シェーダー(初めは入れない。受け取る側で導入してもらう物)</summary>
        Code,
        /// <summary>Packages/ の中(unitypackage に入れられない)</summary>
        Package,
    }

    public class AvmpExportItem
    {
        public string path;
        public AvmpExportKind kind;
        public bool include;
        /// <summary>一覧でまとめる単位(Assets/ の次のフォルダ。Packages はパッケージ名)</summary>
        public string group;
    }

    /// <summary>
    /// Module を .unitypackage に書き出す。Module と、その依存ファイル(購入アセットを含む)を集め、利用者が選んだ物だけを入れる。
    /// 再配布してよいかの確認は画面(AvmpExportWindow)で取る。
    /// </summary>
    public static class AvmpModuleExport
    {
        static readonly HashSet<string> CodeExtensions = new HashSet<string>
        {
            ".cs", ".dll", ".asmdef", ".asmref", ".shader", ".cginc", ".hlsl", ".compute", ".shadergraph", ".shadersubgraph", ".lilblock", ".lilcontainer",
        };

        /// <summary>書き出す Module(選んだ物に、子 Module と親 Module を足す)。</summary>
        public static List<AvatarModule> Closure(AvatarFamily family, IEnumerable<AvatarModule> selected)
        {
            var result = new List<AvatarModule>();
            var queue = new Queue<AvatarModule>(selected.Where(m => m != null));
            while (queue.Count > 0)
            {
                var m = queue.Dequeue();
                if (result.Contains(m)) continue;
                result.Add(m);
                if (m.parent != null) queue.Enqueue(m.parent);
                if (family != null) foreach (var c in family.Children(m)) queue.Enqueue(c);
            }
            return result;
        }

        /// <summary>Module と依存ファイルの一覧(何も変えない)。</summary>
        public static List<AvmpExportItem> Collect(IEnumerable<AvatarModule> modules)
        {
            var modulePaths = modules.Select(AssetDatabase.GetAssetPath).Where(p => !string.IsNullOrEmpty(p)).Distinct().ToList();
            var items = modulePaths.Select(p => new AvmpExportItem { path = p, kind = AvmpExportKind.Module, include = true, group = Group(p) }).ToList();
            var seen = new HashSet<string>(modulePaths);
            foreach (var dep in AssetDatabase.GetDependencies(modulePaths.ToArray(), true).OrderBy(p => p))
            {
                if (!seen.Add(dep)) continue;
                var kind = KindOf(dep);
                items.Add(new AvmpExportItem { path = dep, kind = kind, include = kind == AvmpExportKind.Asset, group = Group(dep) });
            }
            return items;
        }

        public static AvmpExportKind KindOf(string path)
        {
            if (path.StartsWith("Packages/")) return AvmpExportKind.Package;
            return CodeExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()) ? AvmpExportKind.Code : AvmpExportKind.Asset;
        }

        /// <summary>Assets/X/… → Assets/X、Packages/x/… → Packages/x</summary>
        public static string Group(string path)
        {
            var parts = path.Split('/');
            return parts.Length > 2 ? $"{parts[0]}/{parts[1]}" : parts[0];
        }

        /// <summary>選んだ物を書き出す。Packages/ の物は入れない。書き出したパスの数を返す。</summary>
        public static int Export(IEnumerable<AvmpExportItem> items, string file)
        {
            var paths = items.Where(i => i.include && i.kind != AvmpExportKind.Package).Select(i => i.path).Distinct().ToArray();
            if (paths.Length == 0) return 0;
            AssetDatabase.ExportPackage(paths, file, ExportPackageOptions.Default);
            return paths.Length;
        }
    }
}
