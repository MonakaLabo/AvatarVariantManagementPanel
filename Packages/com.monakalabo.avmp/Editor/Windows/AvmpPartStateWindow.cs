using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.EditScene;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// 1 つの編集用 scene のアバターで弄った BlendShape・マテリアルを、全 scene に反映する。
    /// アバターの Prefab と違う値を一覧にして選ばせ、GameObject ごとの状態の Module に入れて再生成する。
    /// </summary>
    public class AvmpPartStateWindow : EditorWindow
    {
        public AvatarFamily family;
        /// <summary>アバター本体の部分をまとめる親(アバターの Prefab を参照する Module)</summary>
        public AvatarModule parent;
        public AvmpVariant source;
        public List<AvmpStateDiff> diffs = new List<AvmpStateDiff>();
        public readonly HashSet<AvmpStateDiff> selected = new HashSet<AvmpStateDiff>();
        string _problem;
        Vector2 _scroll;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        public static AvmpPartStateWindow Open(AvatarFamily family, AvatarModule parent, AvmpVariant source)
        {
            var w = GetWindow<AvmpPartStateWindow>();
            w.titleContent = new GUIContent("AVMP 全 scene に反映");
            w.minSize = new Vector2(480, 360);
            w.family = family;
            w.parent = parent;
            w.source = source;
            w.Reload();
            return w;
        }

        /// <summary>source の編集用 scene のアバター(開いていなければ null。理由は problem)。</summary>
        public static GameObject SourceAvatar(AvatarFamily family, AvmpVariant source, out string problem)
        {
            problem = null;
            if (source == null || !source.HasEditScene)
            {
                problem = "左で、編集用 scene を作った scene を選んでください。";
                return null;
            }
            var path = AssetDatabase.GetAssetPath(source.sceneHint);
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.isLoaded)
            {
                problem = $"「{source.displayName}」の編集用 scene({path})を開いてから実行してください。";
                return null;
            }
            var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, source, new SceneScan());
            if (avatar == null) problem = $"「{source.displayName}」の編集用 scene に、アバターが見つかりません。";
            return avatar != null ? avatar.gameObject : null;
        }

        /// <summary>scene のアバターを読み直して、Prefab と違う値を一覧にする(チェックは全部外す。意図しない値まで共通にしないように)。</summary>
        public void Reload()
        {
            diffs.Clear();
            selected.Clear();
            _problem = null;
            if (parent == null || parent.avatarPrefab == null)
            {
                _problem = "アバターの Prefab が設定されていません。カードの詳細で設定してください。";
                return;
            }
            var avatar = SourceAvatar(family, source, out _problem);
            if (avatar == null) return;
            diffs.AddRange(AvmpPartStates.Diff(family, parent, avatar));
        }

        /// <summary>選んだ値を状態の Module に入れ、全ての編集用 scene を再生成する(テストからも呼ぶ)。</summary>
        public List<AvatarModule> Apply(out AvmpGenerateReport report)
        {
            var modules = AvmpPartStates.Store(family, parent, diffs.Where(selected.Contains));
            report = AvmpEditSceneGenerator.Run(family);
            return modules;
        }

        void OnGUI()
        {
            if (family == null || parent == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウで、アバター本体の Module のカードを右クリックして開いてください。");
                CompletedGuiCount++;
                return;
            }
            var sceneName = source != null ? source.displayName : "?";
            AvmpGui.JapaneseParagraph($"「{sceneName}」のアバターで、アバターの Prefab と違う BlendShape・マテリアルです。チェックした値は、GameObject ごとの Module(「{parent.name}_Body」など)に入り、その Module が有効な全ての scene に書き込まれます。Module を無効にした scene では、Prefab の値に戻ります。");
            EditorGUILayout.Space(4);

            if (_problem != null)
            {
                AvmpGui.Callout(AvmpCalloutKind.Note, _problem);
            }
            else if (diffs.Count == 0)
            {
                AvmpGui.Paragraph("Prefab と違う値はありません(既に反映した値は出ません)。");
            }
            if (diffs.Count > 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("全て選択する", GUILayout.Width(110))) selected.UnionWith(diffs);
                    if (GUILayout.Button("全て解除する", GUILayout.Width(110))) selected.Clear();
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.LabelField($"{selected.Count} / {diffs.Count} 個を選択", GUILayout.Width(120));
                }
            }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var g in diffs.GroupBy(d => d.path))
            {
                var exists = family.Children(parent).Any(c => c.IsState && c.partPath == g.Key);
                AvmpGui.SubHeading(exists ? $"{g.Key}(既にある Module に追加)" : g.Key);
                foreach (var d in g)
                {
                    var on = selected.Contains(d);
                    var now = EditorGUILayout.ToggleLeft(d.Label, on);
                    if (now && !on) selected.Add(d);
                    else if (!now && on) selected.Remove(d);
                }
            }
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("読み直す", GUILayout.Width(100))) Reload();
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(selected.Count == 0))
                {
                    if (GUILayout.Button("反映", GUILayout.Width(100)))
                    {
                        var modules = Apply(out var report);
                        if (report.errors.Count > 0) EditorUtility.DisplayDialog("AVMP", string.Join("\n", report.errors), "OK");
                        foreach (var aw in Resources.FindObjectsOfTypeAll<AvmpWindow>())
                        {
                            aw.partsOpen.Add(parent);
                            aw.RefreshCardLayout();
                            aw.Repaint();
                        }
                        EditorUtility.DisplayDialog("AVMP", $"{string.Join("、", modules.Select(m => $"「{m.name}」"))}に入れて、全ての scene を再生成しました。", "OK");
                        Reload();
                    }
                }
            }
            CompletedGuiCount++;
        }
    }
}
