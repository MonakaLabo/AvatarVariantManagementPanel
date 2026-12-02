using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    /// <summary>統合の提案画面(第1段階: 読み取りのみ)。</summary>
    public class AvmpIntegrateWindow : EditorWindow
    {
        public AvatarFamily family;
        public IntegrationResult result;
        DateTime _scannedAt;
        Vector2 _scroll;
        readonly HashSet<IntegrationCandidate> _open = new HashSet<IntegrationCandidate>();

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly Dictionary<AvmpVerdict, (string title, string desc)> VerdictText = new Dictionary<AvmpVerdict, (string, string)>
        {
            { AvmpVerdict.Base, ("Base(素体標準)", "基準の FX(素体標準)に最初から入っているもの。Base として扱います。") },
            { AvmpVerdict.Common, ("共通", "全 scene に同じ中身があるもの。共通 Module にします。") },
            { AvmpVerdict.Shared, ("一部共通", "2つ以上の scene に同じ中身があるもの。複数 scene で共有する個別 Module にします。") },
            { AvmpVerdict.Individual, ("個別", "1つの scene にだけあるもの。その scene の個別 Module にします。") },
        };

        public static AvmpIntegrateWindow Open(AvatarFamily family)
        {
            var w = GetWindow<AvmpIntegrateWindow>();
            w.titleContent = new GUIContent("AVMP 統合");
            w.minSize = new Vector2(640, 360);
            if (w.family != family) w.result = null;
            w.family = family;
            return w;
        }

        public void RunScan()
        {
            if (family == null) return;
            try
            {
                EditorUtility.DisplayProgressBar("AVMP", "scene を調べています…", 0.5f);
                result = new AvmpIntegrationScanner().Scan(family);
                _scannedAt = DateTime.Now;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField("Family", GUILayout.Width(44));
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(family, typeof(AvatarFamily), false, GUILayout.Width(220));
                }
                if (GUILayout.Button("スキャン", EditorStyles.toolbarButton, GUILayout.Width(70))) RunScan();
                if (result != null) GUILayout.Label($"{_scannedAt:HH:mm:ss} にスキャン", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(result == null))
                {
                    if (GUILayout.Button("レポートをコピー", EditorStyles.toolbarButton, GUILayout.Width(100)))
                    {
                        EditorGUIUtility.systemCopyBuffer = AvmpScanReport.Build(result);
                        ShowNotification(new GUIContent("クリップボードにコピーしました"));
                    }
                }
            }

            if (family == null)
            {
                EditorGUILayout.HelpBox("AVMP ウィンドウの「統合開始」から開いてください。", MessageType.Info);
                CompletedGuiCount++;
                return;
            }
            if (result == null)
            {
                EditorGUILayout.HelpBox(
                    "「スキャン」を押すと、各 scene のアバターを調べ、同じ中身のギミックを scene 間で照合します。\n" +
                    "閉じている scene は一時的に開いて調べ、すぐ閉じます。シーンやアセットは変更しません。",
                    MessageType.Info);
                CompletedGuiCount++;
                return;
            }

            DrawSummary();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var verdict in (AvmpVerdict[])Enum.GetValues(typeof(AvmpVerdict)))
            {
                var list = result.candidates.Where(c => c.verdict == verdict).ToList();
                if (list.Count == 0) continue;
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField($"{VerdictText[verdict].title}({list.Count})", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(VerdictText[verdict].desc, EditorStyles.miniLabel);
                DrawColumnsHeader();
                foreach (var c in list) DrawCandidate(c);
            }
            DrawSceneNotes();
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(true))
                {
                    GUILayout.Button("適用(v0.5 で実装予定)", GUILayout.Width(180), GUILayout.Height(26));
                }
            }
            CompletedGuiCount++;
        }

        IEnumerable<SceneScan> Scanned => result.scenes.Where(s => s.error == null);

        void DrawSummary()
        {
            var counts = string.Join(" / ", ((AvmpVerdict[])Enum.GetValues(typeof(AvmpVerdict)))
                .Select(v => $"{VerdictText[v].title} {result.candidates.Count(c => c.verdict == v)}"));
            var conflicts = result.candidates.Where(c => c.conflict).Select(c => c.name).Distinct().ToArray();
            EditorGUILayout.HelpBox($"scene {Scanned.Count()} 個を調べました: {counts}" +
                (conflicts.Length > 0 ? $"\n同名で中身が違うもの: {string.Join(", ", conflicts)}(中身ごとに別の Module にします)" : ""),
                MessageType.None);
            foreach (var n in result.notes) EditorGUILayout.HelpBox(n, MessageType.Info);
            foreach (var s in result.scenes.Where(s => s.error != null))
            {
                EditorGUILayout.HelpBox($"{s.variantLabel}: {s.error}", MessageType.Warning);
            }
        }

        const float SceneColW = 64;

        void DrawColumnsHeader()
        {
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            var x = row.xMax - SceneColW * Scanned.Count();
            foreach (var s in Scanned)
            {
                GUI.Label(new Rect(x, row.y, SceneColW, row.height), s.variantLabel, EditorStyles.centeredGreyMiniLabel);
                x += SceneColW;
            }
        }

        void DrawCandidate(IntegrationCandidate c)
        {
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight + 2, GUILayout.ExpandWidth(true));
            var scenes = Scanned.ToList();
            var labelW = row.width - SceneColW * scenes.Count;
            var kind = c.kind == AvmpGimmickKind.Prefab ? "[Prefab] " : c.kind == AvmpGimmickKind.SceneObject ? "[シーン内MA] " : "";
            var badge = c.conflict ? "  ⚠ 同名で中身違いあり"
                : c.verdict == AvmpVerdict.Base && Scanned.Any(s => !c.members.ContainsKey(s.variantId)) ? "  ⚠ 一部の scene で削除済み" : "";
            var open = EditorGUI.Foldout(new Rect(row.x + 4, row.y, labelW - 4, row.height), _open.Contains(c), kind + c.name + badge, true);
            if (open) _open.Add(c); else _open.Remove(c);

            var x = row.x + labelW;
            foreach (var s in scenes)
            {
                var mark = c.members.ContainsKey(s.variantId) ? "✔" : "—";
                GUI.Label(new Rect(x, row.y, SceneColW, row.height), mark, EditorStyles.centeredGreyMiniLabel);
                x += SceneColW;
            }
            if (!open) return;

            using (new EditorGUI.IndentLevelScope(2))
            {
                var rep = c.Representative;
                if (rep.kind == AvmpGimmickKind.SceneObject)
                {
                    EditorGUILayout.LabelField($"アバター直下のオブジェクト: {rep.prefabInstancePath}", EditorStyles.miniLabel);
                }
                if (rep.kind == AvmpGimmickKind.Prefab)
                {
                    EditorGUILayout.ObjectField("Prefab", rep.prefabAsset, typeof(GameObject), false);
                    foreach (var m in c.members.Values)
                    {
                        EditorGUILayout.LabelField($"{Label(m.variantId)}: {m.prefabInstancePath}" + (m.prefabHasOverrides ? "(オーバーライドあり)" : ""), EditorStyles.miniLabel);
                    }
                }
                foreach (var p in rep.parameters)
                {
                    EditorGUILayout.LabelField($"Parameter: {p.name}({p.type.ToString().ToLower()}{(p.animatorOnly ? "・アニメーター内のみ" : p.synced ? "" : "・非同期")})"
                        + DefaultDiff(c, p.name), EditorStyles.miniLabel);
                }
                foreach (var l in rep.layers)
                {
                    EditorGUILayout.LabelField($"FX Layer: {l.name}({(l.controller != null ? l.controller.name : "")} #{l.index})", EditorStyles.miniLabel);
                }
                foreach (var m in rep.menuItems)
                {
                    EditorGUILayout.LabelField($"Menu: {m.path}", EditorStyles.miniLabel);
                }
                if (c.verdict == AvmpVerdict.Base && Scanned.Any(s => !c.members.ContainsKey(s.variantId)))
                {
                    var missing = Scanned.Where(s => !c.members.ContainsKey(s.variantId)).Select(s => s.variantLabel);
                    EditorGUILayout.HelpBox($"{string.Join(", ", missing)} では FX から削除されています。Base は scene ごとに外せないため、適用時は共通 Module にして、これらの scene では除外します。", MessageType.None);
                }
                if (c.conflict)
                {
                    foreach (var other in result.candidates.Where(o => o != c && o.cluster == c.cluster))
                    {
                        var diffs = AvmpIntegrationScanner.DescribeDifferences(c, other);
                        EditorGUILayout.HelpBox($"{string.Join(", ", other.members.Keys.Select(Label))} の「{other.name}」との違い:\n・" + string.Join("\n・", diffs), MessageType.None);
                    }
                }
            }
        }

        /// <summary>scene によって既定値・Saved が違う場合の注記(適用時は scene ごとの上書きになる)。</summary>
        string DefaultDiff(IntegrationCandidate c, string name)
        {
            if (c.members.Count < 2) return "";
            var values = c.members.Select(kv => (kv.Key, p: kv.Value.parameters.FirstOrDefault(x => x.name == name)))
                .Where(x => x.p != null).ToList();
            var defaults = values.Select(x => x.p.defaultValue.ToString("0.##", CultureInfo.InvariantCulture)).Distinct().Count();
            var saved = values.Select(x => x.p.saved).Distinct().Count();
            if (defaults <= 1 && saved <= 1) return "";
            return "  ← scene によって" + (defaults > 1 ? " 既定値" : "") + (saved > 1 ? " Saved" : "") + " が違う(scene ごとの上書きにします): "
                + string.Join(", ", values.Select(x => $"{Label(x.Key)}={x.p.defaultValue.ToString("0.##", CultureInfo.InvariantCulture)}{(x.p.saved ? "" : "(非Saved)")}"));
        }

        void DrawSceneNotes()
        {
            var withNotes = result.scenes.Where(s => s.notes.Count > 0).ToList();
            if (withNotes.Count == 0) return;
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("対象外として検出したもの", EditorStyles.boldLabel);
            foreach (var s in withNotes)
            {
                EditorGUILayout.LabelField($"{s.variantLabel}({s.avatarName})", EditorStyles.miniBoldLabel);
                using (new EditorGUI.IndentLevelScope())
                {
                    foreach (var n in s.notes) EditorGUILayout.LabelField(n, EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        string Label(string variantId) => result.scenes.FirstOrDefault(s => s.variantId == variantId)?.variantLabel ?? variantId;
    }
}
