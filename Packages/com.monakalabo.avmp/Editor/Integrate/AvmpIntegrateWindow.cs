using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    /// <summary>
    /// 統合(既存の改変から AVMP への移行)の画面。
    /// 準備 → 結果の確認 → 移すものを選ぶ → 適用 → 完了 の順に進める。
    /// </summary>
    public class AvmpIntegrateWindow : EditorWindow
    {
        public enum Step
        {
            Prepare,
            Review,
            Select,
            Apply,
            Done,
        }

        public AvatarFamily family;
        public IntegrationResult result;
        public Step step;
        /// <summary>適用で移す候補</summary>
        public HashSet<IntegrationCandidate> selected = new HashSet<IntegrationCandidate>();

        IntegrationResult _selectionFor;
        AvmpIntegrationApplier.Report _lastApply;
        Vector2 _scroll;
        readonly HashSet<IntegrationCandidate> _open = new HashSet<IntegrationCandidate>();
        readonly HashSet<string> _openSections = new HashSet<string>();

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly string[] StepTitles = { "準備", "結果の確認", "移行するものを選択", "適用" };

        static readonly Dictionary<AvmpVerdict, (string title, string desc)> VerdictText = new Dictionary<AvmpVerdict, (string, string)>
        {
            { AvmpVerdict.Base, ("Base(アバター標準)", "アバターに最初から入っているもの。移行せず、アバターの Descriptor に残します。") },
            { AvmpVerdict.Common, ("共通", "全 scene に同じ中身があるもの。全 scene 共通の Module にします。") },
            { AvmpVerdict.Shared, ("一部共通", "複数の scene に同じ中身があるもの。scene 間で共有する Module にします。") },
            { AvmpVerdict.Individual, ("個別", "1 つの scene にだけあるもの。その scene 専用の Module にします。") },
        };

        public static AvmpIntegrateWindow Open(AvatarFamily family)
        {
            var w = GetWindow<AvmpIntegrateWindow>();
            w.titleContent = new GUIContent("AVMP 統合");
            w.minSize = new Vector2(640, 420);
            if (w.family != family)
            {
                w.result = null;
                w._lastApply = null;
                w.step = Step.Prepare;
            }
            w.family = family;
            return w;
        }

        public void RunScan()
        {
            if (family == null) return;
            try
            {
                EditorUtility.DisplayProgressBar("AVMP", "scene を確認しています…", 0.5f);
                result = new AvmpIntegrationScanner().Scan(family);
                _lastApply = null;
                step = Step.Review;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ======================= 全体 =======================

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField("Family", GUILayout.Width(44));
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(family, typeof(AvatarFamily), false, GUILayout.Width(220));
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(result == null))
                {
                    if (GUILayout.Button(new GUIContent("レポートをコピー", "スキャン結果をテキストでコピーします(不具合報告用)"), EditorStyles.toolbarButton, GUILayout.Width(100)))
                    {
                        EditorGUIUtility.systemCopyBuffer = AvmpScanReport.Build(result);
                        ShowNotification(new GUIContent("クリップボードにコピーしました"));
                    }
                }
            }

            if (family == null)
            {
                EditorGUILayout.HelpBox("AVMP ウィンドウの「統合…」を押すと、統合の手順がこのウィンドウに表示されます。", MessageType.Info);
                CompletedGuiCount++;
                return;
            }
            if (result == null && step != Step.Prepare && step != Step.Done) step = Step.Prepare;
            if (result != null && _selectionFor != result)
            {
                selected = AvmpIntegrationApplier.DefaultSelection(result);
                _selectionFor = result;
            }

            DrawStepBar();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            switch (step)
            {
                case Step.Prepare: DrawPrepare(); break;
                case Step.Review: DrawReview(); break;
                case Step.Select: DrawSelect(); break;
                case Step.Apply: DrawApply(); break;
                case Step.Done: DrawDone(); break;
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

        /// <param name="anchor">「?」で開くマニュアルの節(docs/manual/Integrate.md の &lt;a id&gt;)</param>
        void Heading(string title, string instruction, string anchor = null)
        {
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(title, new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 }, GUILayout.Height(20));
                MonakaLabo.AVMP.Editor.Windows.AvmpManual.Button(MonakaLabo.AVMP.Editor.Windows.AvmpManual.Integrate, anchor);
            }
            EditorGUILayout.LabelField(instruction, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(6);
        }

        void DrawNavigation()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var back = step == Step.Review || step == Step.Select || step == Step.Apply;
                using (new EditorGUI.DisabledScope(!back))
                {
                    if (GUILayout.Button("戻る", GUILayout.Width(100), GUILayout.Height(26))) step--;
                }
                GUILayout.FlexibleSpace();
                switch (step)
                {
                    case Step.Prepare:
                        GUILayout.Label("スキャンでは何も変更しません。", EditorStyles.label);
                        using (new EditorGUI.DisabledScope(family.variants.Count < 2))
                        {
                            if (GUILayout.Button("スキャンして次へ", GUILayout.Width(160), GUILayout.Height(26)))
                            {
                                RunScan();
                                GUIUtility.ExitGUI();
                            }
                        }
                        break;
                    case Step.Review:
                        if (GUILayout.Button("次へ: 移行するものを選択", GUILayout.Width(180), GUILayout.Height(26))) step = Step.Select;
                        break;
                    case Step.Select:
                        using (new EditorGUI.DisabledScope(selected.Count == 0))
                        {
                            if (GUILayout.Button("次へ: 内容の確認", GUILayout.Width(180), GUILayout.Height(26))) step = Step.Apply;
                        }
                        break;
                    case Step.Apply:
                        using (new EditorGUI.DisabledScope(selected.Count == 0))
                        {
                            if (GUILayout.Button("適用する", GUILayout.Width(160), GUILayout.Height(26))) DoApply();
                        }
                        break;
                    case Step.Done:
                        if (GUILayout.Button("閉じる", GUILayout.Width(100), GUILayout.Height(26))) Close();
                        break;
                }
            }
        }

        // ======================= 1. 準備 =======================

        void DrawPrepare()
        {
            // 説明は普通の大きさの文字で、その場に置く。枠は候補と「重要」の囲みだけにする
            Heading("ステップ 1 / 4  準備",
                "scene 毎に改変したアバターを、AVMP の管理に移行します。各 scene のアバターを確認し、全 scene で同じギミックや装飾物は共通 Module に、" +
                "一部の scene にだけあるギミックや装飾物は scene 毎の Module に纏めます。\nまず、対象の scene と、比較の基準になるアバター標準の FX を選択してください。", "step1");

            SubHeading("対象の scene");
            using (new EditorGUI.DisabledScope(true))
            {
                foreach (var v in family.variants)
                {
                    EditorGUILayout.ObjectField(string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName, v.sceneHint, typeof(SceneAsset), false);
                }
            }
            if (family.variants.Count < 2)
            {
                EditorGUILayout.HelpBox("scene を 2 つ以上追加してください(AVMP ウィンドウ左下の「+ scene」)。", MessageType.Warning);
            }

            SubHeading("アバター標準の FX(Base FX)");
            Paragraph("どこまでを「アバター標準」としてアバターに残すかの基準です。この FX に入っている Layer(表情・AFK(・けものみみ)など)は、全 scene でアバターにそのまま残します。" +
                      "入っていないもの(衣装の切替や追加したギミック)は、Module に切り出して scene 毎に管理します。");
            Paragraph("アバターのパッケージに、衣装の切替を含まない「改変ベース用」の FX(FX_Kisekae など)があれば、それを選択してください。");
            Callout("重要", "衣装の切替を含む FX を選ぶと、切替もアバター標準扱いになり、scene 毎の衣装の違いを Module システムで管理しにくくなります。" +
                            "改変済みの FX は選ばないでください。");

            var fx = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Base FX", family.baseFx, typeof(RuntimeAnimatorController), false);
            if (fx != family.baseFx) SetBaseFx(fx);
            if (family.baseFx == null)
            {
                Paragraph("空欄のままでも進めますが、その場合は元のアバターの Prefab の FX を基準にします。それが改変済み・衣装の切替まで入った FX の場合、正しく判定できない可能性があります。");
            }
            DrawBaseFxCandidates();
        }

        static GUIStyle _paragraph;

        /// <summary>説明の文(普通の大きさ・折り返しあり)</summary>
        static void Paragraph(string text)
        {
            if (_paragraph == null) _paragraph = new GUIStyle(EditorStyles.wordWrappedLabel) { margin = new RectOffset(4, 4, 2, 6) };
            EditorGUILayout.LabelField(text, _paragraph);
        }

        static void SubHeading(string text)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        static readonly Color CalloutColor = new Color(0.62f, 0.45f, 0.95f);
        static GUIStyle _calloutTitle;

        /// <summary>左に色の線が付いた囲み(GitHub の「&gt; [!IMPORTANT]」のようなもの)。ここぞという所だけに使う。</summary>
        static void Callout(string title, string text)
        {
            if (_calloutTitle == null) _calloutTitle = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = CalloutColor } };
            EditorGUILayout.Space(2);
            var rect = EditorGUILayout.BeginVertical(new GUIStyle { padding = new RectOffset(12, 6, 4, 6), margin = new RectOffset(4, 4, 2, 8) });
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, new Color(CalloutColor.r, CalloutColor.g, CalloutColor.b, 0.08f));
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), CalloutColor);
            }
            EditorGUILayout.LabelField("❗ " + title, _calloutTitle);
            EditorGUILayout.LabelField(text, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndVertical();
        }

        AvmpBaseFxFinder.Result _fxSearch;
        bool _fxAutoSearched;

        void SetBaseFx(RuntimeAnimatorController fx)
        {
            Undo.RecordObject(family, "AVMP: Base FX を設定");
            family.baseFx = fx;
            EditorUtility.SetDirty(family);
        }

        public void SearchBaseFx()
        {
            if (family == null) return;
            try
            {
                EditorUtility.DisplayProgressBar("AVMP", "アバター標準の FX を探索しています…", 0.5f);
                _fxSearch = AvmpBaseFxFinder.Find(family);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            Repaint();
        }

        void DrawBaseFxCandidates()
        {
            // Base Fx が空なら、最初に一度だけ自動で探す(読み取りのみ)
            if (_fxSearch == null && !_fxAutoSearched && family.baseFx == null && family.variants.Count >= 2)
            {
                _fxAutoSearched = true;
                EditorApplication.delayCall += SearchBaseFx;
            }

            EditorGUILayout.Space(10);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("候補", EditorStyles.boldLabel, GUILayout.Width(60));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent(_fxSearch == null ? "候補を探索" : "再探索",
                        "各 scene のアバターの元になった Prefab があるフォルダ(アバターのパッケージ)から、FX を検索します"), GUILayout.Width(100)))
                {
                    EditorApplication.delayCall += SearchBaseFx;
                }
            }
            if (_fxSearch == null) return;

            if (!string.IsNullOrEmpty(_fxSearch.message)) Paragraph(_fxSearch.message);
            if (_fxSearch.candidates.Count > 0) Paragraph("下の候補の「選択」で選択できます。");
            foreach (var c in _fxSearch.candidates.Take(5))
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (c.recommended) GUILayout.Label("おすすめ", EditorStyles.boldLabel, GUILayout.Width(56));
                        using (new EditorGUI.DisabledScope(true))
                        {
                            EditorGUILayout.ObjectField(c.controller, typeof(AnimatorController), false);
                        }
                        var current = family.baseFx == c.controller;
                        using (new EditorGUI.DisabledScope(current))
                        {
                            if (GUILayout.Button(current ? "設定中" : "選択", GUILayout.Width(80))) SetBaseFx(c.controller);
                        }
                    }
                    EditorGUILayout.LabelField(string.Join("\n", c.Lines), EditorStyles.wordWrappedLabel);
                }
            }
            if (_fxSearch.candidates.Count > 5)
            {
                EditorGUILayout.LabelField($"ほか {_fxSearch.candidates.Count - 5} 個", EditorStyles.miniLabel);
            }
        }

        // ======================= 2. 結果の確認 =======================

        void DrawReview()
        {
            Heading("ステップ 2 / 4  結果の確認",
                "各 scene から見つけたギミックを、移行先毎にまとめました。" +
                "「確認が必要なもの」があれば目を通してから、「次へ」を押してください。", "step2");

            foreach (var n in result.notes) EditorGUILayout.HelpBox(n, MessageType.Info);
            if (result.unverifiedBaseFx != null &&
                GUILayout.Button($"「{result.unverifiedBaseFx.name}」は未改変なので、Base FX に設定して再スキャン"))
            {
                SetBaseFx(result.unverifiedBaseFx);
                RunScan();
                GUIUtility.ExitGUI();
            }
            foreach (var s in result.scenes.Where(s => s.error != null))
            {
                EditorGUILayout.HelpBox($"{s.variantLabel}: {s.error}(この scene は対象外になります)", MessageType.Warning);
            }

            var common = result.candidates.Count(c => IsSelectable(c) && IsCommonLike(c));
            var perScene = result.candidates.Count(c => IsSelectable(c) && !IsCommonLike(c));
            var keep = result.candidates.Count(c => c.verdict == AvmpVerdict.Base && !IsPartialBase(c));
            var blocked = result.candidates.Count(c => !IsSelectable(c) && !(c.verdict == AvmpVerdict.Base && !IsPartialBase(c)));
            EditorGUILayout.LabelField("まとめ", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                $"● 共通 Module にするもの: {common} 個 — 全 scene で使用します\n" +
                $"● scene 毎の Module にするもの: {perScene} 個 — 特定の scene にのみ適用します\n" +
                $"● そのまま残すもの(Base): {keep} 個 — アバターに最初から入っている為、残します\n" +
                $"● 移行不可のもの: {blocked} 個 — 今のまま scene に残ります\n" +
                "● AVMP 対象外(衣装 Prefab、VRCFury など): 今のまま scene に残します",
                MessageType.None);

            var attention = result.candidates.Where(NeedsAttention).ToList();
            if (attention.Count > 0)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField($"確認が必要なもの({attention.Count})", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("▶ を押すと中身と詳しい理由が表示されます。", EditorStyles.miniLabel);
                DrawColumnsHeader(false);
                foreach (var c in attention)
                {
                    DrawCandidate(c, false);
                    EditorGUILayout.LabelField("    " + AttentionText(c), EditorStyles.wordWrappedMiniLabel);
                }
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("全ての候補", EditorStyles.boldLabel);
            foreach (var verdict in (AvmpVerdict[])Enum.GetValues(typeof(AvmpVerdict)))
            {
                var list = result.candidates.Where(c => c.verdict == verdict).ToList();
                if (list.Count == 0) continue;
                if (!Section($"v:{verdict}", $"{VerdictText[verdict].title}({list.Count})")) continue;
                using (new EditorGUI.IndentLevelScope())
                {
                    EditorGUILayout.LabelField(VerdictText[verdict].desc, EditorStyles.wordWrappedMiniLabel);
                }
                DrawColumnsHeader(false);
                foreach (var c in list) DrawCandidate(c, false);
            }
            DrawSceneNotes();
            if (Section("legend", "表の見方"))
            {
                EditorGUILayout.HelpBox(
                    "右の列: scene 毎の有無(✔ = その scene にある、— = 無い)\n" +
                    "[Prefab]: MA 対応の Prefab / [シーン内 MA]: Prefab になっていない MA のギミック / 印無し: アバターの FX・Menu・Parameter にあったもの\n" +
                    "⚠ 同名で中身違いあり: 同じ名前で中身が違うものが別にあります。別々の Module になります\n" +
                    "⚠ 一部の scene で削除済み: アバターに最初からあるが、一部の scene で削除されているもの。共通 Module にして、削除してある scene では不適用にします\n" +
                    "✖ 移行不可: そのままでは Module にできないもの。scene に残ります",
                    MessageType.None);
            }
        }

        bool Section(string key, string title)
        {
            var open = _openSections.Contains(key);
            var next = EditorGUILayout.Foldout(open, title, true);
            if (next != open)
            {
                if (next) _openSections.Add(key); else _openSections.Remove(key);
            }
            return next;
        }

        bool NeedsAttention(IntegrationCandidate c) =>
            c.conflict || IsPartialBase(c) || (!IsSelectable(c) && c.verdict != AvmpVerdict.Base);

        string AttentionText(IntegrationCandidate c)
        {
            if (!IsSelectable(c, out var reason) && c.verdict != AvmpVerdict.Base) return "移行不可: " + reason;
            if (IsPartialBase(c))
            {
                return $"アバターに最初からありますが、{string.Join(", ", Missing(c).Select(s => s.variantLabel))} では削除されています。共通 Module にして、その scene では不適用にします。";
            }
            var others = result.candidates.Where(o => o != c && o.cluster == c.cluster).ToList();
            return $"同じ名前で中身が違うものがあります({string.Join(" / ", others.Select(o => string.Join(",", o.members.Keys.Select(Label))))})。別々の Module になります。";
        }

        void DrawSceneNotes()
        {
            var withNotes = result.scenes.Where(s => s.notes.Count > 0).ToList();
            if (withNotes.Count == 0) return;
            if (!Section("notes", "AVMP 対象外として検出したもの(scene に残します)")) return;
            foreach (var s in withNotes)
            {
                EditorGUILayout.LabelField($"{s.variantLabel}({s.avatarName})", EditorStyles.miniBoldLabel);
                using (new EditorGUI.IndentLevelScope())
                {
                    foreach (var n in s.notes) EditorGUILayout.LabelField(n, EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        // ======================= 3. 移すものを選ぶ =======================

        void DrawSelect()
        {
            Heading("ステップ 3 / 4  移行するものを選択",
                "チェックを付けたものを Module に移行します。最初は移行できるもの全てにチェックが付いているので、特別な事情がなければそのままで構いません。" +
                "チェックを外したものは、今のまま scene に残ります。(Base はアバターに残る為、ここには表示されていません)", "step3");

            var movable = result.candidates.Where(IsSelectable).ToList();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"{selected.Count} / {movable.Count} 個を選択中", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("全て選択", GUILayout.Width(90))) selected = new HashSet<IntegrationCandidate>(movable);
                if (GUILayout.Button("全て解除", GUILayout.Width(90))) selected.Clear();
            }

            var common = movable.Where(IsCommonLike).ToList();
            if (common.Count > 0)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField($"共通 Module にするもの({common.Count})— 全 scene で使用します", EditorStyles.boldLabel);
                DrawColumnsHeader(true);
                foreach (var c in common) DrawCandidate(c, true);
            }
            var perScene = movable.Where(c => !IsCommonLike(c)).ToList();
            if (perScene.Count > 0)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField($"scene 毎の Module にするもの({perScene.Count})— ✔ の scene にだけ適用します", EditorStyles.boldLabel);
                DrawColumnsHeader(true);
                foreach (var c in perScene) DrawCandidate(c, true);
            }
            var blocked = result.candidates.Where(c => !IsSelectable(c) && c.verdict != AvmpVerdict.Base).ToList();
            if (blocked.Count > 0)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField($"移行不可のもの({blocked.Count})— 今のまま scene に残ります", EditorStyles.boldLabel);
                DrawColumnsHeader(true);
                foreach (var c in blocked)
                {
                    DrawCandidate(c, true);
                    IsSelectable(c, out var reason);
                    EditorGUILayout.LabelField("    " + reason, EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        // ======================= 4. 適用 =======================

        void DrawApply()
        {
            Heading("ステップ 4 / 4  適用",
                "次の内容で適用します。問題が無ければ「適用する」を押してください。", "step4");

            if (_lastApply != null && !_lastApply.applied)
            {
                foreach (var e in _lastApply.errors) EditorGUILayout.HelpBox(e, MessageType.Error);
                if (GUILayout.Button("再スキャン", GUILayout.Width(140))) RunScan();
            }

            var chosen = result.candidates.Where(c => selected.Contains(c) && IsSelectable(c)).ToList();
            var familyDir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(family))?.Replace('\\', '/');
            EditorGUILayout.HelpBox(
                $"Module を {chosen.Count} 個作成します(共通 {chosen.Count(IsCommonLike)} 個、scene 毎 {chosen.Count(c => !IsCommonLike(c))} 個)。\n" +
                $"作成先: {familyDir}/Integrated_<日時>/",
                MessageType.None);

            EditorGUILayout.LabelField("scene 毎の変更", EditorStyles.boldLabel);
            foreach (var s in Scanned)
            {
                var uses = chosen.Where(c => UsedIn(c, s)).ToList();
                var own = chosen.Where(c => c.members.ContainsKey(s.variantId)).Select(c => c.members[s.variantId]).ToList();
                var desc = own.Where(g => g.kind == AvmpGimmickKind.Descriptor).ToList();
                var removed = new List<string>();
                var layers = desc.Sum(g => g.layers.Count);
                var prms = desc.Sum(g => g.parameters.Count(p => !p.animatorOnly));
                var menus = desc.Sum(g => g.menuItems.Count);
                var objects = own.Count(g => g.kind != AvmpGimmickKind.Descriptor);
                if (layers > 0) removed.Add($"FX の Layer {layers} 個");
                if (prms > 0) removed.Add($"Parameter {prms} 個");
                if (menus > 0) removed.Add($"Menu の項目 {menus} 個");
                if (objects > 0) removed.Add($"GameObject {objects} 個");
                EditorGUILayout.HelpBox(
                    $"{s.variantLabel}\n" +
                    $"・適用する Module: {uses.Count} 個(共通 {uses.Count(IsCommonLike)} 個、この scene 用 {uses.Count(c => !IsCommonLike(c))} 個)\n" +
                    $"・アバターから除去するもの: {(removed.Count > 0 ? string.Join("、", removed) : "なし")}\n" +
                    "・AVMP Variant(管理用 Component)を付けます",
                    MessageType.None);
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(
                "・元の FX・Menu・Parameter は書き換えません。除去したコピーを作成して差し替えます。\n" +
                "・scene は保存しません。適用後に確認してから保存してください。\n" +
                "・Ctrl+Z により元に戻せます。作成したアセットはフォルダに残るので、不要なら削除してください。",
                MessageType.Info);
        }

        void DoApply()
        {
            try
            {
                EditorUtility.DisplayProgressBar("AVMP", "適用しています…", 0.5f);
                _lastApply = AvmpIntegrationApplier.Apply(family, result, selected);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            if (_lastApply.applied)
            {
                result = null; // 適用後のスキャン結果は古い
                step = Step.Done;
            }
            GUIUtility.ExitGUI();
        }

        // ======================= 完了 =======================

        void DrawDone()
        {
            Heading("完了", "適用が完了しました。次項を確認してください。", "done");
            if (_lastApply != null)
            {
                EditorGUILayout.HelpBox(string.Join("\n", _lastApply.lines), MessageType.Info);
            }
            EditorGUILayout.LabelField("ここからの推奨手順", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "1. 各 scene を開いて確認し、保存する(まだ保存されていません)\n" +
                "2. AVMP ウィンドウで、作成された Module と scene への割り当てを確認する\n" +
                "3. Play モードや Build & Test で、各ギミックが元通り動くか確認する",
                MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_lastApply != null && GUILayout.Button("作成したフォルダを表示", GUILayout.Width(160)))
                {
                    EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(_lastApply.folder));
                }
                if (GUILayout.Button("AVMP ウィンドウで確認", GUILayout.Width(160)))
                {
                    global::MonakaLabo.AVMP.Editor.Windows.AvmpWindow.Open(family);
                }
            }
        }

        // ======================= 候補の行 =======================

        IEnumerable<SceneScan> Scanned => result.scenes.Where(s => s.error == null);

        bool IsSelectable(IntegrationCandidate c) => AvmpIntegrationApplier.IsSelectable(result, c, out _);
        bool IsSelectable(IntegrationCandidate c, out string reason) => AvmpIntegrationApplier.IsSelectable(result, c, out reason);
        bool IsPartialBase(IntegrationCandidate c) => AvmpIntegrationApplier.IsPartialBase(result, c);
        bool IsCommonLike(IntegrationCandidate c) => c.verdict == AvmpVerdict.Common || IsPartialBase(c);
        IEnumerable<SceneScan> Missing(IntegrationCandidate c) => Scanned.Where(s => !c.members.ContainsKey(s.variantId));
        bool UsedIn(IntegrationCandidate c, SceneScan s) => c.members.ContainsKey(s.variantId);

        const float SceneColW = 64;
        const float CheckW = 20;

        void DrawColumnsHeader(bool checkbox)
        {
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            var x = row.xMax - SceneColW * Scanned.Count();
            foreach (var s in Scanned)
            {
                GUI.Label(new Rect(x, row.y, SceneColW, row.height), s.variantLabel, EditorStyles.centeredGreyMiniLabel);
                x += SceneColW;
            }
            if (checkbox) GUI.Label(new Rect(row.x, row.y, 60, row.height), "移行", EditorStyles.miniLabel);
        }

        void DrawCandidate(IntegrationCandidate c, bool checkbox)
        {
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight + 2, GUILayout.ExpandWidth(true));
            var scenes = Scanned.ToList();
            var labelW = row.width - SceneColW * scenes.Count;
            var kind = c.kind == AvmpGimmickKind.Prefab ? "[Prefab] " : c.kind == AvmpGimmickKind.SceneObject ? "[シーン内 MA] " : "";
            var selectable = IsSelectable(c, out var reason);
            var badge = c.conflict ? "  ⚠ 同名で中身違いあり" : IsPartialBase(c) ? "  ⚠ 一部の scene で削除済み" : "";
            if (!selectable && c.verdict != AvmpVerdict.Base) badge += "  ✖ 移行不可";

            var left = row.x + 4;
            if (checkbox)
            {
                using (new EditorGUI.DisabledScope(!selectable))
                {
                    var on = EditorGUI.Toggle(new Rect(row.x + 2, row.y, 16, row.height),
                        new GUIContent("", selectable ? "Module に移行" : reason), selectable && selected.Contains(c));
                    if (selectable && on != selected.Contains(c))
                    {
                        if (on) selected.Add(c); else selected.Remove(c);
                    }
                }
                left += CheckW + 12;
            }
            var open = EditorGUI.Foldout(new Rect(left, row.y, labelW - (left - row.x), row.height), _open.Contains(c), kind + c.name + badge, true);
            if (open) _open.Add(c); else _open.Remove(c);

            var x = row.x + labelW;
            foreach (var s in scenes)
            {
                GUI.Label(new Rect(x, row.y, SceneColW, row.height), c.members.ContainsKey(s.variantId) ? "✔" : "—", EditorStyles.centeredGreyMiniLabel);
                x += SceneColW;
            }
            if (open) DrawDetails(c, selectable, reason);
        }

        void DrawDetails(IntegrationCandidate c, bool selectable, string reason)
        {
            using (new EditorGUI.IndentLevelScope(2))
            {
                var rep = c.Representative;
                if (!selectable && c.verdict != AvmpVerdict.Base) EditorGUILayout.HelpBox("移行不可: " + reason, MessageType.Warning);
                if (rep.kind == AvmpGimmickKind.SceneObject)
                {
                    EditorGUILayout.LabelField($"アバター直下の GameObject: {rep.prefabInstancePath}", EditorStyles.miniLabel);
                }
                if (rep.kind == AvmpGimmickKind.Prefab)
                {
                    EditorGUILayout.ObjectField("Prefab", rep.prefabAsset, typeof(GameObject), false);
                    foreach (var m in c.members.Values)
                    {
                        EditorGUILayout.LabelField($"{Label(m.variantId)}: {m.prefabInstancePath}" + (m.prefabHasOverrides ? "(Overrides あり)" : ""), EditorStyles.miniLabel);
                    }
                }
                foreach (var p in rep.parameters)
                {
                    EditorGUILayout.LabelField($"Parameter: {p.name}({p.type.ToString().ToLower()}{(p.animatorOnly ? "・Controller 内のみ" : p.synced ? "" : "・非同期")})"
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
                if (IsPartialBase(c))
                {
                    EditorGUILayout.HelpBox($"{string.Join(", ", Missing(c).Select(s => s.variantLabel))} では FX から削除されています。" +
                                            "Base は scene 毎に不適用にできない為、共通 Module にして、これらの scene では不適用にします。", MessageType.None);
                }
                if (c.conflict)
                {
                    foreach (var other in result.candidates.Where(o => o != c && o.cluster == c.cluster))
                    {
                        var diffs = AvmpIntegrationScanner.DescribeDifferences(c, other, Label);
                        EditorGUILayout.HelpBox($"{string.Join(", ", other.members.Keys.Select(Label))} の「{other.name}」との差分:\n・" + string.Join("\n・", diffs), MessageType.None);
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
            return "  ← scene によって" + (defaults > 1 ? " Default" : "") + (saved > 1 ? " Saved" : "") + " が違う(scene 毎に値を上書きします): "
                + string.Join(", ", values.Select(x => $"{Label(x.Key)}={x.p.defaultValue.ToString("0.##", CultureInfo.InvariantCulture)}{(x.p.saved ? "" : "(非 Saved)")}"));
        }

        string Label(string variantId) => result.scenes.FirstOrDefault(s => s.variantId == variantId)?.variantLabel ?? variantId;
    }
}
