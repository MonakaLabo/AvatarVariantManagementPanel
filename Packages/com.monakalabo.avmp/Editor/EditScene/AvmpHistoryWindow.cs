using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 編集用 scene の履歴(生成・再生成・ロールバック)を時系列で見て、ある時点に戻すウィンドウ。
    /// バックアップ(zip)の一覧と、バックアップからの復元もここ。
    /// </summary>
    public class AvmpHistoryWindow : EditorWindow
    {
        public AvatarFamily family;
        /// <summary>中身を開いている履歴の件の番号(-1 なら閉じている)。</summary>
        public int selected = -1;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly Color AddColor = new Color(0.45f, 0.75f, 1f);
        static readonly Color RemoveColor = new Color(1f, 0.55f, 0.35f);

        AvmpGenerateReport _report;
        string _reportTitle;
        List<AvmpBackupInfo> _backups;
        Vector2 _scroll;

        public static AvmpHistoryWindow Open(AvatarFamily family)
        {
            var w = GetWindow<AvmpHistoryWindow>();
            w.titleContent = new GUIContent("AVMP 変更履歴");
            w.minSize = new Vector2(520, 360);
            w.family = family;
            w.selected = -1;
            w._report = null;
            w._backups = null;
            return w;
        }

        void OnFocus() => _backups = null;

        void OnGUI()
        {
            if (family == null)
            {
                MonakaLabo.AVMP.Editor.Windows.AvmpGui.Paragraph("AVMP ウィンドウの「履歴…」を押すと、Family の変更履歴がこのウィンドウに表示されます。");
                CompletedGuiCount++;
                return;
            }
            if (_backups == null) _backups = AvmpRollback.Backups(family);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{family.name} の履歴", new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 }, GUILayout.Height(20));
                MonakaLabo.AVMP.Editor.Windows.AvmpManual.Button(MonakaLabo.AVMP.Editor.Windows.AvmpManual.EditScene, "履歴");
            }
            EditorGUILayout.LabelField("生成・再生成・ロールバックの記録です。項目を開くと中身が見られ、その時点まで戻すことができます(適・不適用の設定と Module のインスタンス。Module の中身や、Module ではない物は戻せません)。", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(4);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawReport();
            var entries = family.history != null ? family.history.entries : new List<AvmpHistoryEntry>();
            if (entries.Count == 0) MonakaLabo.AVMP.Editor.Windows.AvmpGui.Paragraph("まだ履歴がありません。AVMP ウィンドウの「編集用 scene を生成…」で履歴が開始します。");
            for (var i = entries.Count - 1; i >= 0; i--) DrawEntry(entries, i);

            EditorGUILayout.Space(8);
            DrawBackups();
            EditorGUILayout.EndScrollView();
            CompletedGuiCount++;
        }

        static string KindLabel(AvmpHistoryKind k) => k switch
        {
            AvmpHistoryKind.Generate => "生成",
            AvmpHistoryKind.Regenerate => "再生成",
            _ => "ロールバック",
        };

        void DrawEntry(List<AvmpHistoryEntry> entries, int i)
        {
            var e = entries[i];
            var latest = i == entries.Count - 1;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var open = selected == i;
                var head = $"{e.at}  {KindLabel(e.kind)}{(latest ? "(現在の状態)" : "")}";
                var now = EditorGUILayout.Foldout(open, head, true, EditorStyles.foldoutHeader);
                if (now != open) selected = now ? i : -1;
                EditorGUILayout.LabelField(e.summary, EditorStyles.wordWrappedMiniLabel);
                if (!now) return;

                foreach (var ops in e.scenes) DrawOps(ops);
                if (latest) return;

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("この時点に戻すと", EditorStyles.boldLabel);
                var previews = AvmpRollback.Preview(family, i);
                foreach (var p in previews) DrawPreview(p);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(previews.All(p => !string.IsNullOrEmpty(p.problem))))
                    {
                        if (GUILayout.Button("この時点にロールバックする…", GUILayout.Width(140), GUILayout.Height(24)))
                        {
                            Rollback(i, e);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }

        void DrawOps(AvmpSceneOps ops)
        {
            var v = family.FindVariant(ops.variantId);
            var name = v == null ? ops.variantId : string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
            EditorGUILayout.LabelField($"{name}  ({ops.scenePath})", EditorStyles.miniBoldLabel);
            using (new EditorGUI.IndentLevelScope())
            {
                ModuleLine("+ 配置済み", ops.placed.Select(AvmpEditSceneGenerator.ModuleName), AddColor);
                ModuleLine("- 除去済み", ops.removed.Select(AvmpEditSceneGenerator.ModuleName), RemoveColor);
                ModuleLine("適用されていた Module", ops.instances.Select(AvmpEditSceneGenerator.ModuleName), GUI.skin.label.normal.textColor);
                foreach (var r in ops.removed.Where(r => r.hints.Count > 0))
                {
                    EditorGUILayout.LabelField($"{AvmpEditSceneGenerator.ModuleName(r)} のヒント: {string.Join(" / ", r.hints)}", EditorStyles.wordWrappedMiniLabel);
                }
                if (ops.nonModuleAdded.Count > 0) EditorGUILayout.LabelField("Module ではない物(手動追加): " + string.Join(", ", ops.nonModuleAdded), EditorStyles.wordWrappedMiniLabel);
                if (ops.nonModuleRemoved.Count > 0) EditorGUILayout.LabelField("Module ではない物(手動削除): " + string.Join(", ", ops.nonModuleRemoved), EditorStyles.wordWrappedMiniLabel);
            }
        }

        static void DrawPreview(AvmpRollbackPreview p)
        {
            var label = string.IsNullOrEmpty(p.variant.displayName) ? p.variant.id : p.variant.displayName;
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            using (new EditorGUI.IndentLevelScope())
            {
                if (!string.IsNullOrEmpty(p.problem))
                {
                    EditorGUILayout.LabelField(p.problem, EditorStyles.wordWrappedMiniLabel);
                    return;
                }
                ModuleLine("+ 再配置", p.add.Select(m => m.name), AddColor);
                ModuleLine("- 除去", p.remove.Select(m => m.name), RemoveColor);
                ModuleLine("位置などの変更を戻す", p.restore.Select(m => m.name), GUI.skin.label.normal.textColor);
            }
        }

        static void ModuleLine(string title, IEnumerable<string> names, Color color)
        {
            var list = names.ToList();
            if (list.Count == 0) return;
            var style = new GUIStyle(EditorStyles.wordWrappedLabel) { normal = { textColor = color } };
            EditorGUILayout.LabelField($"{title}({list.Count}): {string.Join(", ", list)}", style);
        }

        void Rollback(int index, AvmpHistoryEntry e)
        {
            var choice = EditorUtility.DisplayDialogComplex("AVMP: この時点にロールバックする",
                $"{e.at} の状態にロールバックします。\n\n" +
                "・適・不適用の設定と、編集用 scene の Module のインスタンス(配置・除去・位置などの変更)を戻します。\n" +
                "・Module の中身(Prefab 本体・FX・Menu)と、Module ではない物は戻せません。\n" +
                "・戻すと履歴に 1 件追加します(この操作自体も後から戻せます)。\n\n" +
                $"戻す前に、今の scene をバックアップしますか？zip 圧縮で保存します。({AvmpRollback.BackupFolder}/)",
                "バックアップして実行", "キャンセル", "バックアップせず実行");
            if (choice == 1) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                EditorUtility.DisplayProgressBar("AVMP", "ロールバックしています…", 0.5f);
                _report = AvmpRollback.Run(family, index, choice == 0);
                _reportTitle = $"{e.at} の状態にロールバックしました";
                selected = -1;
                _backups = null;
                _scroll = Vector2.zero;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        void DrawReport()
        {
            if (_report == null) return;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(_reportTitle, EditorStyles.boldLabel);
                    if (GUILayout.Button("×", GUILayout.Width(22))) _report = null;
                }
                if (_report == null) return;
                foreach (var err in _report.errors) MonakaLabo.AVMP.Editor.Windows.AvmpGui.Error(err);
                foreach (var (scene, lines) in _report.scenes)
                {
                    EditorGUILayout.LabelField(scene, EditorStyles.boldLabel);
                    foreach (var l in lines) EditorGUILayout.LabelField(l, EditorStyles.wordWrappedLabel);
                }
            }
            EditorGUILayout.Space(4);
        }

        void DrawBackups()
        {
            EditorGUILayout.LabelField("バックアップ", EditorStyles.boldLabel);
            if (_backups.Count == 0)
            {
                EditorGUILayout.LabelField("まだありません(ロールバック時に作成します)。", EditorStyles.miniLabel);
                return;
            }
            foreach (var b in _backups)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    var v = family.FindVariant(b.variantId);
                    var name = v == null ? b.variantId : string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
                    EditorGUILayout.LabelField($"{b.at}  {name}  {Path.GetFileName(b.zipPath)}", EditorStyles.wordWrappedMiniLabel);
                    using (new EditorGUI.DisabledScope(v == null))
                    {
                        if (GUILayout.Button("このバックアップに戻す…", GUILayout.Width(150)))
                        {
                            RestoreBackup(b, name);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }

        void RestoreBackup(AvmpBackupInfo b, string name)
        {
            var choice = EditorUtility.DisplayDialogComplex("AVMP: バックアップに戻す",
                    $"「{name}」の編集用 scene を、{Path.GetFileName(b.zipPath)}({b.at})の内容で上書きします。\n\n" +
                    "・この scene の適・不適用の設定も、バックアップしたときの設定に戻します(共通 Module は変更しません)。\n" +
                    "・今の scene の内容は消えてしまいます。\n\n" +
                    $"上書きする前に、今の scene をバックアップしますか？zip 圧縮で保存します。({AvmpRollback.BackupFolder}/)",
                    "バックアップして実行", "キャンセル", "バックアップせず実行");
            if (choice == 1) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            _report = AvmpRollback.RestoreBackup(family, b, choice == 0);
            _backups = null;
            _reportTitle = $"バックアップ {Path.GetFileName(b.zipPath)} に戻しました";
            selected = -1;
            _scroll = Vector2.zero;
        }
    }
}
