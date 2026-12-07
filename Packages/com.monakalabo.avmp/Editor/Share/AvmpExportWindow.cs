using System.Collections.Generic;
using System.IO;
using System.Linq;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Share
{
    /// <summary>
    /// Module の書き出しのウィザード(Module を選ぶ → 含めるファイル → 確認して書き出す)。
    /// 書き出す物を再配布してよいか、利用者が確認しないと書き出せない。
    /// </summary>
    public class AvmpExportWindow : EditorWindow
    {
        public enum Step { Modules, Files, Confirm }

        public AvatarFamily family;
        public Step step;
        public List<AvatarModule> selected = new List<AvatarModule>();
        /// <summary>再配布してよい物だと確認したか(書き出すたびに確認し直す)</summary>
        public bool confirmed;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly string[] StepTitles = { "Module を選ぶ", "含めるファイル", "確認して書き出す" };

        List<AvmpExportItem> _items = new List<AvmpExportItem>();
        readonly HashSet<string> _openGroups = new HashSet<string>();
        string _message;
        Vector2 _scroll;

        public static AvmpExportWindow Open(AvatarFamily family, AvatarModule module = null)
        {
            var w = GetWindow<AvmpExportWindow>();
            w.titleContent = new GUIContent("AVMP Module の書き出し");
            w.minSize = new Vector2(560, 400);
            w.family = family;
            w.step = Step.Modules;
            w.selected = module != null ? new List<AvatarModule> { module } : new List<AvatarModule>();
            w.confirmed = false;
            w._message = null;
            return w;
        }

        void OnGUI()
        {
            if (family == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウで Module のカードを右クリックし、「書き出し…」を押すと、このウィンドウで書き出せます。");
                CompletedGuiCount++;
                return;
            }
            DrawStepBar();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            switch (step)
            {
                case Step.Modules: DrawModules(); break;
                case Step.Files: DrawFiles(); break;
                default: DrawConfirm(); break;
            }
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
            EditorGUILayout.LabelField(title, new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 }, GUILayout.Height(20));
            // 英単語の後のスペースで改行されて行が途切れないよう、改行しないスペースにする(日本語の文字の間で折り返す)
            EditorGUILayout.LabelField(instruction.Replace(' ', ' '), EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(6);
        }

        // ======================= 1. Module を選ぶ =======================

        void DrawModules()
        {
            Heading("ステップ 1 / 3  Module を選ぶ", "書き出す Module にチェックを入れてください。子 Module と親 Module は一緒に書き出します。");
            foreach (var m in family.modules.Where(m => m != null))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (m.IsChild) GUILayout.Space(18);
                    var on = selected.Contains(m);
                    var now = EditorGUILayout.ToggleLeft(m.IsChild ? $"└ {m.name}" : m.name, on);
                    if (now != on)
                    {
                        if (now) selected.Add(m);
                        else selected.Remove(m);
                    }
                }
            }
            var closure = AvmpModuleExport.Closure(family, selected);
            var extra = closure.Where(m => !selected.Contains(m)).ToList();
            if (extra.Count > 0)
            {
                EditorGUILayout.Space(4);
                AvmpGui.Callout(AvmpCalloutKind.Note, $"一緒に書き出す Module: {string.Join(", ", extra.Select(m => m.name))}");
            }
        }

        // ======================= 2. 含めるファイル =======================

        void DrawFiles()
        {
            Heading("ステップ 2 / 3  含めるファイル",
                "Module が使っているファイルの一覧です。チェックを入れたファイルを書き出します。購入したアバター・衣装・ギミックのファイルも含まれるので、再配布できない物はチェックを外してください。");
            AvmpGui.Callout(AvmpCalloutKind.Note,
                "スクリプトとシェーダーは、初めはチェックを外しています(受け取る人に導入してもらう物です)。Packages/ の中の物は unitypackage に入れられないので、受け取る人が同じパッケージを入れておく必要があります。");
            EditorGUILayout.Space(4);

            foreach (var g in _items.GroupBy(i => i.group))
            {
                var list = g.ToList();
                var isPackage = list.All(i => i.kind == AvmpExportKind.Package);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var open = _openGroups.Contains(g.Key);
                        // 空の見出しの Foldout は幅いっぱいに広がるので、三角の分だけにする
                        var nowOpen = EditorGUI.Foldout(GUILayoutUtility.GetRect(14, 18, GUILayout.Width(14)), open, "", true);
                        if (nowOpen != open)
                        {
                            if (nowOpen) _openGroups.Add(g.Key);
                            else _openGroups.Remove(g.Key);
                        }
                        var togglable = list.Where(i => i.kind == AvmpExportKind.Asset || i.kind == AvmpExportKind.Code).ToList();
                        var count = list.Count(i => i.include);
                        var groupStyle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
                        if (isPackage)
                        {
                            GUILayout.Label($"{g.Key}({list.Count} 個・入れられません)", groupStyle);
                        }
                        else
                        {
                            var all = togglable.Count > 0 && togglable.All(i => i.include);
                            var some = togglable.Any(i => i.include) && !all;
                            using (new EditorGUI.DisabledScope(togglable.Count == 0))
                            {
                                EditorGUI.showMixedValue = some;
                                var now = EditorGUILayout.ToggleLeft($"{g.Key}({count} / {list.Count} 個)", all, groupStyle, GUILayout.ExpandWidth(true));
                                EditorGUI.showMixedValue = false;
                                if (now != all) foreach (var i in togglable) i.include = now;
                            }
                        }
                    }
                    if (!_openGroups.Contains(g.Key)) continue;
                    foreach (var i in list)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Space(30);
                            var label = i.path.Substring(Mathf.Min(g.Key.Length + 1, i.path.Length));
                            switch (i.kind)
                            {
                                case AvmpExportKind.Module:
                                    using (new EditorGUI.DisabledScope(true)) EditorGUILayout.ToggleLeft($"{label}(Module・必ず入れます)", true);
                                    break;
                                case AvmpExportKind.Package:
                                    EditorGUILayout.LabelField(label, EditorStyles.miniLabel);
                                    break;
                                default:
                                    i.include = EditorGUILayout.ToggleLeft(i.kind == AvmpExportKind.Code ? $"{label}(スクリプト・シェーダー)" : label, i.include);
                                    break;
                            }
                        }
                    }
                }
            }
        }

        // ======================= 3. 確認して書き出す =======================

        void DrawConfirm()
        {
            Heading("ステップ 3 / 3  確認して書き出す", "書き出す内容を確認してください。");
            var included = _items.Where(i => i.include && i.kind != AvmpExportKind.Package).ToList();
            var excluded = _items.Where(i => !i.include && i.kind != AvmpExportKind.Package).ToList();
            var packages = _items.Where(i => i.kind == AvmpExportKind.Package).Select(i => i.group).Distinct().ToList();
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"Module: {string.Join(", ", AvmpModuleExport.Closure(family, selected).Select(m => m.name))}", EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField($"入れるファイル: {included.Count} 個(フォルダ: {string.Join(", ", included.Select(i => i.group).Distinct())})", EditorStyles.wordWrappedLabel);
                if (excluded.Count > 0) EditorGUILayout.LabelField($"入れないファイル: {excluded.Count} 個(受け取る人が持っている必要があります)", EditorStyles.wordWrappedLabel);
                if (packages.Count > 0) EditorGUILayout.LabelField($"必要なパッケージ: {string.Join(", ", packages)}", EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.Space(8);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                confirmed = AvmpGui.WrappedToggle(confirmed,
                    "書き出すファイルは全て、自身が所有するアセット、若しくは利用規約等で再配布が認められているものであることを確認しました");
            }
            if (!string.IsNullOrEmpty(_message))
            {
                EditorGUILayout.Space(4);
                AvmpGui.Callout(AvmpCalloutKind.Note, _message);
            }
        }

        // ======================= ナビゲーション =======================

        void DrawNavigation()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                if (step != Step.Modules && GUILayout.Button("戻る", GUILayout.Width(100), GUILayout.Height(26)))
                {
                    step--;
                    confirmed = false;
                    _message = null;
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("閉じる", GUILayout.Width(100), GUILayout.Height(26))) Close();
                switch (step)
                {
                    case Step.Modules:
                        using (new EditorGUI.DisabledScope(selected.Count == 0))
                        {
                            if (GUILayout.Button("次へ", GUILayout.Width(120), GUILayout.Height(26))) ShowStep(Step.Files);
                        }
                        break;
                    case Step.Files:
                        if (GUILayout.Button("次へ", GUILayout.Width(120), GUILayout.Height(26))) step = Step.Confirm;
                        break;
                    default:
                        using (new EditorGUI.DisabledScope(!confirmed))
                        {
                            if (GUILayout.Button("書き出し…", GUILayout.Width(120), GUILayout.Height(26)))
                            {
                                Export();
                                GUIUtility.ExitGUI();
                            }
                        }
                        break;
                }
            }
        }

        /// <summary>そのステップを表示する(ファイルの一覧は、Module の画面から進むときに作り直す)。</summary>
        public void ShowStep(Step s)
        {
            if (step == Step.Modules && s != Step.Modules) _items = AvmpModuleExport.Collect(AvmpModuleExport.Closure(family, selected));
            step = s;
        }

        void Export()
        {
            var name = selected.Count == 1 ? selected[0].name : family.name + "_Modules";
            var file = EditorUtility.SaveFilePanel("Module を書き出す", "", name + ".unitypackage", "unitypackage");
            if (string.IsNullOrEmpty(file)) return;
            var count = AvmpModuleExport.Export(_items, file);
            _message = count > 0 ? $"{count} 個のファイルを書き出しました: {file}" : "書き出すファイルがありません。";
            confirmed = false;
            if (count > 0) EditorUtility.RevealInFinder(file);
        }
    }
}
