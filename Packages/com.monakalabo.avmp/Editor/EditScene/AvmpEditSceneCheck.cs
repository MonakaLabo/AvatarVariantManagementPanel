using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 編集用 scene の検証。設定と編集用 scene の食い違い(再生成が必要)、
    /// 開いている編集用 scene に残った・重複した・足りないインスタンスを知らせる。
    /// アップロードは設定どおりになる(ビルドで揃える)ので、警告にとどめる。
    /// </summary>
    [InitializeOnLoad]
    public static class AvmpEditSceneCheck
    {
        /// <summary>scene のパス → その scene にある Module のインスタンス(階層が変わったら作り直す)</summary>
        static readonly Dictionary<string, List<AvmpModuleInstance>> Cache = new Dictionary<string, List<AvmpModuleInstance>>();

        static AvmpEditSceneCheck()
        {
            EditorApplication.hierarchyChanged += Cache.Clear;
        }

        public static void Check(AvatarFamily family, List<AvmpIssue> issues)
        {
            foreach (var v in family.variants.Where(v => v.HasEditScene)) CheckVariant(family, v, issues);
        }

        static string Label(AvmpVariant v) => string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;

        static void CheckVariant(AvatarFamily family, AvmpVariant v, List<AvmpIssue> issues)
        {
            var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            if (string.IsNullOrEmpty(path))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Error,
                    $"{Label(v)}: 編集用 scene が見つかりません(消去・移動された可能性があります)。scene の詳細で scene を設定し直してください。", family));
                return;
            }

            var scene = SceneManager.GetSceneByPath(path);
            if (scene.isLoaded)
            {
                CheckLoaded(family, v, scene, issues);
                return;
            }
            // 開いていなければ、前回の記録と今の設定を比べる
            if (AvmpEditSceneGenerator.NeedsRegenerate(family, v))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Warning,
                    $"{Label(v)}: Module の適・不適用が編集用 scene に反映されていません。「再生成…」で反映できます(アップロード時に自動で Module の指定を反映します)。", family));
            }
        }

        /// <summary>開いている編集用 scene の中を見る(記録ではなく、今ある物で判断する)。</summary>
        static void CheckLoaded(AvatarFamily family, AvmpVariant v, Scene scene, List<AvmpIssue> issues)
        {
            var instances = Instances(scene);
            var wanted = family.ResolveModules(v).Where(m => m != null).Distinct().ToList();

            var extra = instances.Where(i => i.module == null || !wanted.Contains(i.module)).ToList();
            if (extra.Count > 0)
            {
                var names = string.Join(", ", extra.Select(i => i.module != null ? i.module.name : $"(削除済み){i.name}"));
                issues.Add(new AvmpIssue(AvmpSeverity.Warning,
                    $"{Label(v)}: 未適用の Module のインスタンスが編集用 scene に入っています: {names}。アップロード時に除外されます。「再生成…」で除外できます(変更は記録します)。",
                    extra[0].gameObject));
            }

            foreach (var g in instances.Where(i => i.module != null && wanted.Contains(i.module)).GroupBy(i => i.module).Where(g => g.Count() > 1))
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Warning,
                    $"{Label(v)}: {g.Key.name} のインスタンスが {g.Count()} 個あります。アップロード時は最初の 1 個だけを適用し、他は除外します。不要な方を削除してください。",
                    g.Skip(1).First().gameObject));
            }

            var present = new HashSet<AvatarModule>(instances.Select(i => i.module).Where(m => m != null));
            var missing = wanted.Where(m => m.prefab != null && !present.Contains(m)).ToList();
            if (missing.Count > 0)
            {
                issues.Add(new AvmpIssue(AvmpSeverity.Warning,
                    $"{Label(v)}: 入っている Module が編集用 scene にありません: {string.Join(", ", missing.Select(m => m.name))}。アップロードでは Prefab を参照します。「再生成…」で配置できます。",
                    missing[0]));
            }
        }

        static List<AvmpModuleInstance> Instances(Scene scene)
        {
            if (Cache.TryGetValue(scene.path, out var list) && list.All(i => i != null)) return list;
            list = scene.GetRootGameObjects().SelectMany(AvmpSceneSync.Instances).ToList();
            Cache[scene.path] = list;
            return list;
        }

        /// <summary>テスト用: キャッシュを捨てる。</summary>
        public static void ClearCache() => Cache.Clear();
    }
}
