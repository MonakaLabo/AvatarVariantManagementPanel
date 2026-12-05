using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    /// <summary>スキャン結果をテキストにする(不具合の報告・診断用)。</summary>
    public static class AvmpScanReport
    {
        public static string Build(IntegrationResult result)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# AVMP 統合スキャン レポート");
            foreach (var n in result.notes) sb.AppendLine("* " + n);
            sb.AppendLine();

            sb.AppendLine("## scene");
            foreach (var s in result.scenes)
            {
                sb.AppendLine($"- {s.variantLabel} ({s.variantId}) {s.scenePath}");
                if (s.error != null)
                {
                    sb.AppendLine("  error: " + s.error);
                    continue;
                }
                sb.AppendLine($"  avatar: {s.avatarName} / FX: {Asset(s.sceneFx)} / 元 Prefab の FX: {Asset(s.originalFx)} / 元 Prefab の Parameter: {Asset(s.originalParams)}");
                foreach (var n in s.warnings) sb.AppendLine("  warning: " + n);
                foreach (var n in s.notes) sb.AppendLine("  note: " + n);
            }
            sb.AppendLine();

            sb.AppendLine("## 候補");
            foreach (var c in result.candidates)
            {
                sb.AppendLine($"- [{c.verdict}] {c.name} ({c.kind}) cluster={c.cluster}{(c.conflict ? " CONFLICT" : "")} scenes={string.Join(",", c.members.Keys)}");
                var g = c.Representative;
                sb.AppendLine($"  fingerprint: {g.fingerprint} base={g.isBase}");
                if (!AvmpIntegrationApplier.IsSelectable(result, c, out var reason)) sb.AppendLine("  移行不可: " + reason);
                if (g.prefabAsset != null || !string.IsNullOrEmpty(g.prefabInstancePath))
                {
                    sb.AppendLine($"  object: {Asset(g.prefabAsset)} {string.Join(", ", c.members.Values.Select(m => m.prefabInstancePath))}");
                }
                foreach (var p in g.parameters)
                {
                    var values = string.Join(", ", c.members.Select(kv =>
                    {
                        var x = kv.Value.parameters.FirstOrDefault(y => y.name == p.name);
                        return x == null ? $"{kv.Key}=?" : $"{kv.Key}={x.defaultValue.ToString("0.##", CultureInfo.InvariantCulture)}{(x.saved ? "S" : "")}{(x.synced ? "" : "L")}";
                    }));
                    sb.AppendLine($"  param: {p.name} {p.type}{(p.animatorOnly ? " animatorOnly" : "")} [{values}]");
                }
                foreach (var l in g.layers) sb.AppendLine($"  layer: {l.name} #{l.index} {l.hash} ({Asset(l.controller)}) paths={l.animatedPaths.Count}");
                foreach (var m in g.menuItems) sb.AppendLine($"  menu: {m.path} {m.hash}");
                if (c.conflict)
                {
                    foreach (var other in result.candidates.Where(o => o != c && o.cluster == c.cluster))
                    {
                        sb.AppendLine($"  vs [{string.Join(",", other.members.Keys)}]:");
                        foreach (var d in AvmpIntegrationScanner.DescribeDifferences(c, other, id => result.scenes.FirstOrDefault(s => s.variantId == id)?.variantLabel ?? id)) sb.AppendLine("    " + d);
                    }
                }
            }
            return sb.ToString();
        }

        static string Asset(UnityEngine.Object o) => o == null ? "(無し)" : $"{o.name} <{AssetDatabase.GetAssetPath(o)}>";
    }
}
