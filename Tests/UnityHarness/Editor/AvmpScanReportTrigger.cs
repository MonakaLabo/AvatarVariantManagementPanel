using System;
using System.IO;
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
}
