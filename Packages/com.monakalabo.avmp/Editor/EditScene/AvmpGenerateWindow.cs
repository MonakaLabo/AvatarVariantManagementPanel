using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MonakaLabo.AVMP.Editor.Windows;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 編集用 scene の生成・再生成のウィザード(内容の確認 → 結果)。
    /// 確認の画面では scene を開かず、前回の記録と今の設定の違いを出す。実行すると scene を開いて差分を反映し、保存する。
    /// </summary>
    public class AvmpGenerateWindow : EditorWindow
    {
        public enum Step { Confirm, Done }

        public AvatarFamily family;
        public Step step;
        /// <summary>生成・再生成する scene(variant id)</summary>
        public List<string> selectedIds = new List<string>();

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly string[] StepTitles = { "内容の確認", "結果" };
        static readonly Color AddColor = new Color(0.45f, 0.75f, 1f);
        static readonly Color RemoveColor = new Color(1f, 0.55f, 0.35f);

        List<AvmpGeneratePreview> _previews = new List<AvmpGeneratePreview>();
        readonly HashSet<string> _openWithoutPrefab = new HashSet<string>();
        AvmpGenerateReport _report;
        Vector2 _scroll;

        public static AvmpGenerateWindow Open(AvatarFamily family)
        {
            var w = GetWindow<AvmpGenerateWindow>();
            w.titleContent = new GUIContent("AVMP 編集用 scene");
            w.minSize = new Vector2(520, 360);
            w.family = family;
            w.step = Step.Confirm;
            w._report = null;
            w.Refresh(true);
            return w;
        }

        /// <summary>確認の内容を作り直す。selectDefaults なら、変更のある scene を選んだ状態にする。</summary>
        public void Refresh(bool selectDefaults)
        {
            _previews = family != null ? AvmpEditSceneGenerator.Preview(family) : new List<AvmpGeneratePreview>();
            if (selectDefaults)
            {
                selectedIds = _previews.Where(p => p.HasChanges && string.IsNullOrEmpty(p.problem)).Select(p => p.variant.id).ToList();
            }
        }

        void OnGUI()
        {
            if (family == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウの「編集用 scene を生成…」を押すと、生成・再生成する内容の確認がこのウィンドウに表示されます。");
                CompletedGuiCount++;
                return;
            }
            if (Event.current.type == EventType.Layout && step == Step.Confirm) Refresh(false);

            DrawStepBar();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (step == Step.Confirm) DrawConfirm();
            else DrawDone();
            EditorGUILayout.EndScrollView();
            DrawNavigation();
            CompletedGuiCount++;
        }

        void DrawStepBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                for (var i = 0; i < StepTitles.Length; i++)
                {
                    var current = (int)step == i;
                    var done = (int)step > i;
                    var style = new GUIStyle(current ? EditorStyles.boldLabel : EditorStyles.label) { alignment = TextAnchor.MiddleCenter };
                    if (!current && !done) style.normal.textColor = Color.gray;
                    GUILayout.Label($"{(done ? "✔" : (i + 1).ToString())} {StepTitles[i]}", style);
                    if (i < StepTitles.Length - 1) GUILayout.Label("›", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(12));
                }
            }
        }

        static void Heading(string title, string instruction)
        {
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(title, new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 }, GUILayout.Height(20));
                MonakaLabo.AVMP.Editor.Windows.AvmpManual.Button(MonakaLabo.AVMP.Editor.Windows.AvmpManual.EditScene);
            }
            EditorGUILayout.LabelField(instruction, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(6);
        }

        // ======================= 1. 内容の確認 =======================

        void DrawConfirm()
        {
            var first = _previews.Any(p => p.firstTime);
            Heading(first ? "ステップ 1 / 2  編集用 scene を生成" : "ステップ 1 / 2  再生成",
                first
                    ? $"scene をコピーして {AvmpEditSceneGenerator.Folder}/ に編集用 scene を作り、入っている Module の Prefab を配置します。これからは編集用 scene を開いて作業することになります(元の scene はそのまま残りますが、使用しません)。"
                    : "Module の有効化設定を、編集用 scene に反映します。新しく有効化された Module は配置し、無効化された Module は除去します(位置などの変更は記録して、再有効化時に適用します)。");

            foreach (var p in _previews) DrawPreview(p);

            EditorGUILayout.Space(4);
            AvmpGui.Callout(AvmpCalloutKind.Note, "実行すると、対象の scene を開いて反映し保存します。記録は履歴に残り、あとから確認・ロールバックできます。");
        }

        void DrawPreview(AvmpGeneratePreview p)
        {
            var v = p.variant;
            var label = string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var can = string.IsNullOrEmpty(p.problem) && p.HasChanges;
                    using (new EditorGUI.DisabledScope(!can))
                    {
                        var on = selectedIds.Contains(v.id);
                        var now = EditorGUILayout.ToggleLeft(label, on && can, EditorStyles.boldLabel);
                        if (now != on)
                        {
                            if (now) selectedIds.Add(v.id);
                            else selectedIds.Remove(v.id);
                        }
                    }
                }
                if (!string.IsNullOrEmpty(p.problem))
                {
                    AvmpGui.Error(p.problem);
                    return;
                }
                var what = p.firstTime ? $"新規生成: {p.sourcePath} → {p.destPath}" : $"再生成: {p.destPath}";
                if (!p.firstTime && !p.HasChanges) what += "(変更無し)";
                EditorGUILayout.LabelField(what, EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrEmpty(v.generatedAt)) EditorGUILayout.LabelField($"前回: {v.generatedAt}", EditorStyles.miniLabel);
                ModuleLine("+ 配置", p.add, AddColor);
                ModuleLine("- 除去", p.remove, RemoveColor);
                if (p.withoutPrefab.Count > 0)
                {
                    AvmpGui.Paragraph("Prefab のない Module の切替は、scene に配置するものが無い為、再生成は不要です。アップロード時に反映されます。");
                    var open = _openWithoutPrefab.Contains(v.id);
                    var now = EditorGUILayout.Foldout(open, $"対象の Module({p.withoutPrefab.Count})", true);
                    if (now != open)
                    {
                        if (now) _openWithoutPrefab.Add(v.id);
                        else _openWithoutPrefab.Remove(v.id);
                    }
                    if (now)
                    {
                        EditorGUI.indentLevel++;
                        foreach (var m in p.withoutPrefab) EditorGUILayout.LabelField(m.name, EditorStyles.wordWrappedMiniLabel);
                        EditorGUI.indentLevel--;
                    }
                }
            }
        }

        static void ModuleLine(string title, List<AvatarModule> modules, Color color)
        {
            if (modules.Count == 0) return;
            var style = new GUIStyle(EditorStyles.wordWrappedLabel) { normal = { textColor = color } };
            EditorGUILayout.LabelField($"{title}({modules.Count}): {string.Join(", ", modules.Select(m => m.name))}", style);
        }

        // ======================= 2. 結果 =======================

        void DrawDone()
        {
            Heading("ステップ 2 / 2  生成結果", _report != null && _report.errors.Count > 0
                ? "反映できなかった scene があります。下のエラーを確認してください。反映できた scene は保存しました。"
                : "編集用 scene に反映して保存しました。AVMP ウィンドウの scene のカードの右クリックメニューから開けます。");
            if (_report == null) return;
            foreach (var e in _report.errors) AvmpGui.Error(e);
            foreach (var (scene, lines) in _report.scenes)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(scene, EditorStyles.boldLabel);
                    foreach (var l in lines) EditorGUILayout.LabelField(l, EditorStyles.wordWrappedLabel);
                }
            }
            if (_report.entry != null) EditorGUILayout.LabelField($"履歴に記録しました: {_report.entry.at}  {_report.entry.summary}", EditorStyles.wordWrappedLabel);
        }

        // ======================= ナビゲーション =======================

        void DrawNavigation()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.FlexibleSpace();
                if (step == Step.Confirm)
                {
                    if (GUILayout.Button("キャンセル", GUILayout.Width(100), GUILayout.Height(26))) Close();
                    var targets = _previews.Where(p => selectedIds.Contains(p.variant.id) && string.IsNullOrEmpty(p.problem) && p.HasChanges).Select(p => p.variant).ToList();
                    using (new EditorGUI.DisabledScope(targets.Count == 0))
                    {
                        if (GUILayout.Button($"実行({targets.Count} scene)", GUILayout.Width(160), GUILayout.Height(26)))
                        {
                            Execute(targets);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
                else if (GUILayout.Button("閉じる", GUILayout.Width(100), GUILayout.Height(26))) Close();
            }
        }

        /// <summary>取り除く Module に記録では戻せない変更があるとき、再生成の前にバックアップするか聞く。</summary>
        AvmpBackupChoice AskBackup(AvmpVariant v, List<string> lost)
        {
            EditorUtility.ClearProgressBar();
            const int max = 8;
            var list = string.Join("\n", lost.Take(max).Select(l => "・" + l)) + (lost.Count > max ? $"\n…ほか {lost.Count - max} 件" : "");
            var choice = EditorUtility.DisplayDialogComplex("AVMP: 再生成の前にバックアップ",
                $"「{AvmpRollback.Label(v)}」で無効化した Module に、記録では戻せない変更があります。\n\n{list}\n\n" +
                "再生成するとこれらは消え、あとで有効化やロールバックをしても戻りません(名前はヒントとして残ります)。\n\n" +
                $"再生成の前に、今の scene をバックアップしますか？zip 圧縮で保存します。({AvmpRollback.BackupFolder(family)}/)",
                "バックアップして実行", "キャンセル", "バックアップせず実行");
            EditorUtility.DisplayProgressBar("AVMP", "編集用 scene に反映しています…", 0.5f);
            return choice == 0 ? AvmpBackupChoice.Backup : choice == 2 ? AvmpBackupChoice.NoBackup : AvmpBackupChoice.Cancel;
        }

        /// <summary>Module の印は付いているが Prefab のインスタンスではない物を、置き換えるか聞く。</summary>
        AvmpReplaceChoice AskReplace(AvmpVariant v, List<AvmpModuleInstance> list)
        {
            EditorUtility.ClearProgressBar();
            const int max = 8;
            var names = string.Join("\n", list.Take(max).Select(i => $"・{i.name}(Module「{i.module.name}」)" + (AvmpSceneSync.ReplaceProblem(i) is string why ? $" ※ 置き換えられません: {why}" : "")))
                        + (list.Count > max ? $"\n…ほか {list.Count - max} 件" : "");
            var choice = EditorUtility.DisplayDialogComplex("AVMP: Prefab のインスタンスではない Module",
                $"「{AvmpRollback.Label(v)}」の次の物は、Module の印は付いていますが、Prefab のインスタンスではありません。\n\n{names}\n\n" +
                "このままでも再生成できますが、scene での変更は記録されません。無効化してから有効に戻すと、Prefab の状態で置き直します。\n\n" +
                "Module の Prefab のインスタンスに置き換えますか？値と参照(アバター側への参照も)は、オーバーライドとして引き継ぎます。",
                "置き換える", "キャンセル", "置き換えない");
            EditorUtility.DisplayProgressBar("AVMP", "編集用 scene に反映しています…", 0.5f);
            return choice == 0 ? AvmpReplaceChoice.Replace : choice == 2 ? AvmpReplaceChoice.Keep : AvmpReplaceChoice.Cancel;
        }

        void Execute(List<AvmpVariant> targets)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                EditorUtility.DisplayProgressBar("AVMP", "編集用 scene に反映しています…", 0.5f);
                _report = AvmpEditSceneGenerator.Run(family, targets, AskBackup, AskReplace);
                step = Step.Done;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
