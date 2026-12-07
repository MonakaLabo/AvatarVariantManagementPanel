using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDKBase;

namespace MonakaLabo.AVMP.Editor.Upload
{
    /// <summary>
    /// 全 scene の一括アップロードのウィザード(対象の確認 → 同意 → アップロード)。
    /// 全てのアバターについて VRChat の同意文を確認したことにチェックしないと、始められない。
    /// </summary>
    public class AvmpUploadWindow : EditorWindow
    {
        public enum Step { Targets, Agreement, Upload }

        public AvatarFamily family;
        public Step step;
        public bool confirmed;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly string[] StepTitles = { "対象の確認", "同意", "アップロード" };

        List<AvmpUploadTarget> _targets = new List<AvmpUploadTarget>();
        CancellationTokenSource _cancel;
        bool _running;
        string _message;
        Vector2 _scroll;

        public static AvmpUploadWindow Open(AvatarFamily family)
        {
            var w = GetWindow<AvmpUploadWindow>();
            w.titleContent = new GUIContent("AVMP 一括アップロード");
            w.minSize = new Vector2(560, 400);
            w.family = family;
            w.step = Step.Targets;
            w.confirmed = false;
            w._message = null;
            w._targets = AvmpBatchUpload.Targets(family);
            return w;
        }

        void OnGUI()
        {
            if (family == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウの「全ての scene をアップロード…」を押すと、このウィンドウで一括アップロードできます。");
                CompletedGuiCount++;
                return;
            }
            DrawStepBar();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            switch (step)
            {
                case Step.Targets: DrawTargets(); break;
                case Step.Agreement: DrawAgreement(); break;
                default: DrawUpload(); break;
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

        // ======================= 1. 対象の確認 =======================

        void DrawTargets()
        {
            Heading("ステップ 1 / 3  対象の確認",
                $"アップロードする scene にチェックを入れてください。編集用 scene を順に開き、今のプラットフォーム({EditorUserBuildSettings.activeBuildTarget})向けにビルドしてアップロードします。");
            foreach (var t in _targets)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUI.DisabledScope(!string.IsNullOrEmpty(t.problem)))
                    {
                        t.selected = EditorGUILayout.ToggleLeft(t.Label, t.selected && string.IsNullOrEmpty(t.problem), EditorStyles.boldLabel);
                    }
                    if (!string.IsNullOrEmpty(t.problem)) EditorGUILayout.LabelField(t.problem, EditorStyles.wordWrappedMiniLabel);
                    else EditorGUILayout.LabelField($"{t.scenePath}  /  {t.blueprintId}", EditorStyles.miniLabel);
                }
            }
            EditorGUILayout.Space(4);
            if (GUILayout.Button("Blueprint ID を確認し直す", GUILayout.Width(180)))
            {
                _message = AvmpBlueprint.Refresh(family);
                _targets = AvmpBatchUpload.Targets(family);
            }
            var sdk = AvmpBatchUpload.SdkProblem(out _);
            if (sdk != null)
            {
                EditorGUILayout.Space(4);
                AvmpGui.Callout(AvmpCalloutKind.Caution, sdk);
                if (GUILayout.Button("VRChat SDK のコントロールパネルを開く", GUILayout.Width(260))) EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
            }
            if (!string.IsNullOrEmpty(_message))
            {
                EditorGUILayout.Space(4);
                AvmpGui.Callout(AvmpCalloutKind.Note, _message);
            }
        }

        // ======================= 2. 同意 =======================

        void DrawAgreement()
        {
            Heading("ステップ 2 / 3  同意",
                "アップロードするアバターは次のとおりです。VRChat SDK がアップロードの前に求める、次の内容を確認してください。");
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                foreach (var t in _targets.Where(t => t.selected)) EditorGUILayout.LabelField("・" + t.Label, EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.Space(6);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Copyright ownership agreement", EditorStyles.boldLabel);
                EditorGUILayout.SelectableLabel(VRCCopyrightAgreement.AgreementText, EditorStyles.wordWrappedLabel, GUILayout.Height(48));
            }
            EditorGUILayout.Space(6);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                confirmed = AvmpGui.WrappedToggle(confirmed, "全ての scene のアバターについて、上記の内容を確認しました");
            }
            EditorGUILayout.Space(4);
            AvmpGui.Callout(AvmpCalloutKind.Note,
                "開始すると、まだ同意していないアバターの数だけ、VRChat SDK の同意のダイアログが続けて表示されます(Unity を起動してから 1 回ずつ)。全て OK すると、アップロードが順に進みます。");
        }

        // ======================= 3. アップロード =======================

        void DrawUpload()
        {
            Heading("ステップ 3 / 3  アップロード", _running ? "アップロードしています。終わるまで Unity を操作しないでください。" : "終わりました。");
            foreach (var t in _targets.Where(t => t.selected))
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    var mark = t.state switch
                    {
                        AvmpUploadState.Done => "✔",
                        AvmpUploadState.Failed => "✖",
                        AvmpUploadState.Uploading => "…",
                        AvmpUploadState.Skipped => "—",
                        _ => " ",
                    };
                    GUILayout.Label(mark, GUILayout.Width(16));
                    GUILayout.Label(t.Label, EditorStyles.boldLabel, GUILayout.Width(160));
                    EditorGUILayout.LabelField(t.message ?? "待機中", EditorStyles.wordWrappedLabel);
                }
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
                if (step == Step.Agreement && GUILayout.Button("戻る", GUILayout.Width(100), GUILayout.Height(26)))
                {
                    step = Step.Targets;
                    confirmed = false;
                }
                GUILayout.FlexibleSpace();
                if (_running)
                {
                    if (GUILayout.Button("中止", GUILayout.Width(100), GUILayout.Height(26))) _cancel?.Cancel();
                    return;
                }
                if (GUILayout.Button("閉じる", GUILayout.Width(100), GUILayout.Height(26))) Close();
                switch (step)
                {
                    case Step.Targets:
                        using (new EditorGUI.DisabledScope(!_targets.Any(t => t.selected) || AvmpBatchUpload.SdkProblem(out _) != null))
                        {
                            if (GUILayout.Button("次へ", GUILayout.Width(120), GUILayout.Height(26))) step = Step.Agreement;
                        }
                        break;
                    case Step.Agreement:
                        using (new EditorGUI.DisabledScope(!confirmed))
                        {
                            if (GUILayout.Button("アップロード開始", GUILayout.Width(140), GUILayout.Height(26)))
                            {
                                Start();
                                GUIUtility.ExitGUI();
                            }
                        }
                        break;
                }
            }
        }

        async void Start()
        {
            var problem = AvmpBatchUpload.SdkProblem(out var builder);
            if (problem != null)
            {
                EditorUtility.DisplayDialog("AVMP", problem, "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var t in _targets)
            {
                t.state = AvmpUploadState.Waiting;
                t.message = null;
            }
            step = Step.Upload;
            _running = true;
            _message = null;
            _cancel = new CancellationTokenSource();
            try
            {
                if (!await AvmpBatchUpload.AgreeAll(_targets, Repaint))
                {
                    _message = "同意されなかったアバターがあるため、アップロードを始めませんでした。";
                    return;
                }
                await AvmpBatchUpload.UploadAll(family, _targets, builder, _cancel.Token, Repaint);
                var done = _targets.Count(t => t.state == AvmpUploadState.Done);
                var failed = _targets.Count(t => t.state == AvmpUploadState.Failed);
                _message = failed == 0 ? $"{done} 体のアバターをアップロードしました。" : $"{done} 体をアップロードし、{failed} 体は失敗しました。";
            }
            finally
            {
                _running = false;
                _cancel.Dispose();
                _cancel = null;
                Repaint();
            }
        }
    }
}
