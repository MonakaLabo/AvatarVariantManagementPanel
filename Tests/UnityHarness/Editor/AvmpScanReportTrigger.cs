using System;
using System.IO;
using System.Linq;
using MonakaLabo.AVMP;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;

/// <summary>
/// Temp/avmp_scan(中身は Family アセットのパス)を作ると、統合スキャンを実行して
/// Temp/avmp_scan_report.txt にレポートを書き出す。実データの診断用(読み取りのみ)。
/// </summary>
[InitializeOnLoad]
static class AvmpScanReportTrigger
{
    const string Trigger = "Temp/avmp_scan";
    const string ReportPath = "Temp/avmp_scan_report.txt";
    static double _next;

    static AvmpScanReportTrigger()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < _next || EditorApplication.isCompiling) return;
            _next = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(Trigger)) return;
            // 中身: "Family のパス" または "Family のパス|試しに使う Base FX のパス"(アセットは書き換えない)
            var parts = File.ReadAllText(Trigger).Trim().Split('|');
            var path = parts[0];
            File.Delete(Trigger);
            try
            {
                var family = AssetDatabase.LoadAssetAtPath<AvatarFamily>(path);
                if (family != null && parts.Length > 1 && parts[1] == "findfx")
                {
                    var found = AvmpBaseFxFinder.Find(family);
                    File.WriteAllText(ReportPath, $"folders: {string.Join(", ", found.searchedFolders)}\nmessage: {found.message}\n" +
                        string.Join("\n", found.candidates.ConvertAll(c => $"{(c.recommended ? "[おすすめ] " : "")}{c.controller.name} <{AssetDatabase.GetAssetPath(c.controller)}>: {c.Description}")));
                    return;
                }
                if (family != null && parts.Length > 1 && parts[1] == "menulayer")
                {
                    File.WriteAllText(ReportPath, MenuLayerReport(family));
                    return;
                }
                if (family != null && parts.Length > 1)
                {
                    family = UnityEngine.Object.Instantiate(family);
                    family.baseFx = AssetDatabase.LoadAssetAtPath<UnityEngine.RuntimeAnimatorController>(parts[1]);
                }
                File.WriteAllText(ReportPath, family == null
                    ? $"Family が見つかりません: {path}"
                    : AvmpScanReport.Build(new AvmpIntegrationScanner().Scan(family)));
            }
            catch (Exception e)
            {
                File.WriteAllText(ReportPath, "EXCEPTION\n" + e);
            }
        };
    }

    /// <summary>scene ごとのメニュー構成と、animation のパス確認の結果(閉じている scene は一時的に開く)。</summary>
    static string MenuLayerReport(AvatarFamily family)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var v in family.variants)
        {
            var scenePath = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            if (string.IsNullOrEmpty(scenePath)) continue;
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
            var opened = !scene.isLoaded;
            if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var avatar = MonakaLabo.AVMP.Editor.Windows.AvmpBlueprint.FindLoadedAvatar(family, v);
                sb.AppendLine($"== {v.displayName} (avatar: {(avatar != null ? avatar.name : "none")})");
                var sw = System.Diagnostics.Stopwatch.StartNew();
                foreach (var d in MonakaLabo.AVMP.Editor.Windows.AvmpMenuLayer.Plan(family, v, MonakaLabo.AVMP.Editor.Windows.AvmpMenuLayer.RootMenu(family, avatar)))
                {
                    sb.AppendLine($"  menu {d.label}: base {d.baseCount} + {d.AddedCount}{(d.Over ? " OVER" : "")}");
                }
                if (avatar == null) continue;
                var modules = new System.Collections.Generic.List<AvatarModule>(family.ResolveModules(v));
                foreach (var m in modules)
                {
                    foreach (var l in m.layers)
                    {
                        if (l.controller == null) continue;
                        foreach (var kv in MonakaLabo.AVMP.Editor.Windows.AvmpMenuLayer.MissingPaths(l.controller, avatar.transform, modules))
                        {
                            sb.AppendLine($"  missing {m.name}/{kv.Key.name}: {string.Join(", ", kv.Value)}");
                        }
                    }
                }
                var ctrls = modules.SelectMany(m => m.layers).Where(l => l.controller != null).Select(l => l.controller).Distinct().ToList();
                sb.AppendLine($"  modules {modules.Count}, menu entries {modules.Sum(m => m.menuEntries.Count)} (path {modules.Sum(m => m.menuEntries.Count(e => string.IsNullOrEmpty(e.slotId)))}), controllers {ctrls.Count}, clips {ctrls.SelectMany(c => c.animationClips).Distinct().Count()}, root menu {(MonakaLabo.AVMP.Editor.Windows.AvmpMenuLayer.RootMenu(family, avatar)?.name ?? "null")}");
                foreach (var e in modules.SelectMany(m => m.menuEntries.Select(e => (m, e)))) sb.AppendLine($"    entry {e.m.name}: slot='{e.e.slotId}' path='{e.e.targetPath}' menu={(e.e.menu != null ? e.e.menu.name + "(" + e.e.menu.controls.Count + ")" : "null")}");
                sb.AppendLine($"  ({sw.ElapsedMilliseconds} ms)");
            }
            finally
            {
                if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
        }
        return sb.ToString();
    }
}
