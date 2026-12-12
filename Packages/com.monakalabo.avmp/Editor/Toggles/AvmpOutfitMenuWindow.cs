using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.EditScene;
using MonakaLabo.AVMP.Editor.Validation;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Toggles
{
    /// <summary>
    /// 衣装メニューウィザード。衣装(Module)の Menu・FX と部分ごとの出し入れを確認し、足りない部分の出し入れを作る。
    /// 作った出し入れは Module に保存し、ビルド時に MA のトグルにする(scene と Prefab は書き換えない)。
    /// </summary>
    public class AvmpOutfitMenuWindow : EditorWindow
    {
        public enum Step { Current, Toggles, Shrink, Place, Done }

        public AvatarFamily family;
        public AvatarModule module;
        public string variantId;
        public Step step;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly string[] StepTitles = { "今あるメニュー", "作るトグル", "Shrink", "置き場所", "完了" };

        /// <summary>作るトグルの下書き(部分 1 つにつき 1 行)。</summary>
        class Row
        {
            public AvmpPartReport part;
            public bool include;
            public string label;
            public string parameter;
            public bool defaultOn;
            public bool saved;
            public bool synced;
            public readonly List<AvmpToggleShape> shapes = new List<AvmpToggleShape>();
        }

        AvmpOutfitReport _report;
        string _problem;
        readonly List<Row> _rows = new List<Row>();
        string _menuPath;
        Vector2 _scroll;
        bool _showActiveShapes;

        AvmpVariant Variant => family?.variants.FirstOrDefault(v => v.id == variantId);

        public static AvmpOutfitMenuWindow Open(AvatarFamily family, AvatarModule module, AvmpVariant variant)
        {
            var w = GetWindow<AvmpOutfitMenuWindow>();
            w.titleContent = new GUIContent("AVMP 衣装メニュー");
            w.minSize = new Vector2(560, 420);
            w.family = family;
            w.module = module;
            w.variantId = variant?.id;
            w.step = Step.Current;
            w.Analyze();
            return w;
        }

        /// <summary>開いている編集用 scene の衣装を分析して、下書きを作り直す。</summary>
        public void Analyze()
        {
            _rows.Clear();
            _report = null;
            _problem = null;
            if (family == null || module == null) return;
            var instance = FindInstance(family, Variant, module, out var avatar, out _problem);
            if (instance == null) return;
            var others = family.ResolveModules(Variant).Where(m => m != module).SelectMany(m => m.layers).Select(l => l.controller).Where(c => c != null);
            Load(AvmpOutfitAnalyzer.Analyze(avatar, instance, module, others));
        }

        /// <summary>分析の結果から下書きを作る。</summary>
        public void Load(AvmpOutfitReport report)
        {
            _rows.Clear();
            _report = report;
            _menuPath = module.toggles.Select(t => t.menuPath).FirstOrDefault(p => !string.IsNullOrEmpty(p)) ?? $"衣装/{module.name}";
            foreach (var p in _report.parts)
            {
                var row = new Row
                {
                    part = p,
                    // アバター本体の部分(髪など)は、出し入れしないことが多いので最初は選ばない
                    include = p.toggle != null || (p.Missing && report.instance != null && report.instance.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>() == null),
                    label = p.toggle?.label ?? p.gameObject.name,
                    parameter = p.toggle?.parameter ?? AvmpToggleBuilder.DefaultParameter(module, p.gameObject.name),
                    defaultOn = p.toggle?.defaultOn ?? p.gameObject.activeSelf,
                    saved = p.toggle?.saved ?? true,
                    synced = p.toggle?.synced ?? true,
                };
                if (p.toggle != null) row.shapes.AddRange(p.toggle.shapes.Select(Clone));
                else row.shapes.AddRange(p.shapeCandidates.Where(c => NameMatches(p.gameObject.name, c.shapeName)).Select(Clone));
                _rows.Add(row);
            }
        }

        static AvmpToggleShape Clone(AvmpToggleShape s) => new AvmpToggleShape { rendererPath = s.rendererPath, shapeName = s.shapeName, value = s.value };

        /// <summary>部分の名前が BlendShape の名前に入っているか(Jacket と Shrink_Jacket など)。</summary>
        static bool NameMatches(string part, string shape) =>
            part.Length >= 3 && shape.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>scene の編集用 scene(開いているもの)にある、Module のインスタンス。</summary>
        public static GameObject FindInstance(AvatarFamily family, AvmpVariant variant, AvatarModule module, out GameObject avatar, out string problem)
        {
            avatar = null;
            problem = null;
            if ((module.prefab == null && !module.IsAvatarParts) || module.IsChild)
            {
                problem = "Prefab のある Module(衣装など)か、アバター本体の部分の Module で使えます。";
                return null;
            }
            if (variant == null)
            {
                problem = "AVMP ウィンドウの左で、衣装が入っている scene を選んでください。";
                return null;
            }
            var desc = AvmpBlueprint.FindLoadedAvatar(family, variant);
            if (desc == null)
            {
                problem = $"「{Label(variant)}」の scene を開いてから使ってください。";
                return null;
            }
            avatar = desc.gameObject;
            if (module.IsAvatarParts) return avatar;
            var inst = AvmpSceneSync.Instances(avatar).FirstOrDefault(i => i.module == module);
            if (inst == null)
            {
                problem = $"「{Label(variant)}」の scene に「{module.name}」のインスタンスがありません。「再生成…」で配置してから使ってください。";
                return null;
            }
            return inst.gameObject;
        }

        static string Label(AvmpVariant v) => string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;

        void OnGUI()
        {
            if (family == null || module == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウで Module のカードを右クリックし、「衣装メニューウィザード…」を選ぶと、ここに表示されます。");
                CompletedGuiCount++;
                return;
            }
            DrawStepBar();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_report == null)
            {
                Heading("衣装メニュー", $"「{module.name}」");
                AvmpGui.Error(_problem ?? "分析できませんでした。");
                if (GUILayout.Button("もう一度調べる", GUILayout.Width(140))) Analyze();
            }
            else
            {
                switch (step)
                {
                    case Step.Current: DrawCurrent(); break;
                    case Step.Toggles: DrawToggles(); break;
                    case Step.Shrink: DrawShrink(); break;
                    case Step.Place: DrawPlace(); break;
                    default: DrawDone(); break;
                }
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
            EditorGUILayout.LabelField(instruction, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(6);
        }

        static void PingRow(string label, Object target)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, EditorStyles.wordWrappedLabel);
                if (target != null && GUILayout.Button("表示", EditorStyles.miniButton, GUILayout.Width(44))) EditorGUIUtility.PingObject(target);
            }
        }

        // ======================= 1. 今あるメニュー =======================

        void DrawCurrent()
        {
            Heading("ステップ 1 / 4  今あるメニュー",
                $"「{module.name}」に最初から入っている Menu と FX、部分ごとの出し入れを調べました。");

            AvmpGui.SubHeading("Menu");
            if (_report.menuItems.Count == 0) EditorGUILayout.LabelField("(ありません)", EditorStyles.miniLabel);
            foreach (var (label, target) in _report.menuItems) PingRow(label, target);

            AvmpGui.SubHeading("FX");
            if (_report.fxLayers.Count == 0) EditorGUILayout.LabelField("(ありません)", EditorStyles.miniLabel);
            foreach (var (label, target) in _report.fxLayers) PingRow(label, target);

            AvmpGui.SubHeading("部分ごとの出し入れ");
            if (_report.parts.Count == 0)
                AvmpGui.Callout(AvmpCalloutKind.Note, "出し入れできる部分(メッシュ)が見つかりません。Menu だけの Module のときは、服がある Module(アバター本体の部分の Module など)で開いてください。");
            foreach (var p in _report.parts)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    var mark = p.control switch
                    {
                        AvmpPartControl.Direct => "✔ 出し入れできます",
                        AvmpPartControl.Generated => "✔ ウィザードで作ったトグルがあります",
                        AvmpPartControl.Ancestor => "⚠ 衣装ごとの出し入れだけです",
                        _ => "⚠ 出し入れできません",
                    };
                    PingRow($"{p.gameObject.name}  —  {mark}", p.gameObject);
                    foreach (var c in p.controlledBy) EditorGUILayout.LabelField("    " + c, EditorStyles.miniLabel);
                    if (p.linkedShapes.Count > 0)
                        EditorGUILayout.LabelField("    Shrink 連動済み: " + string.Join(", ", p.linkedShapes.Select(s => s.shapeName)), EditorStyles.miniLabel);
                }
            }
            var missing = _report.MissingParts.Count();
            EditorGUILayout.Space(4);
            if (_report.parts.Count == 0) { }
            else if (missing == 0) AvmpGui.Callout(AvmpCalloutKind.Note, "足りない出し入れはありません。");
            else AvmpGui.Callout(AvmpCalloutKind.Tip, $"出し入れできない部分が {missing} 個あります。次のステップでトグルを作れます。");
        }

        // ======================= 2. 作るトグル =======================

        void DrawToggles()
        {
            Heading("ステップ 2 / 4  作るトグル", "トグルを作る部分を選びます。最初から出し入れできる部分は、そのままで使えます。");
            foreach (var r in _rows)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUI.DisabledScope(r.part.control == AvmpPartControl.Direct))
                    {
                        r.include = EditorGUILayout.ToggleLeft(r.part.control == AvmpPartControl.Direct ? $"{r.part.gameObject.name}(出し入れ済み)" : r.part.gameObject.name, r.include && r.part.control != AvmpPartControl.Direct, EditorStyles.boldLabel);
                    }
                    if (!r.include || r.part.control == AvmpPartControl.Direct) continue;
                    EditorGUI.indentLevel++;
                    r.label = EditorGUILayout.TextField("項目名", r.label);
                    r.parameter = EditorGUILayout.TextField("パラメータ", r.parameter);
                    r.defaultOn = EditorGUILayout.Toggle("最初は表示", r.defaultOn);
                    r.saved = EditorGUILayout.Toggle("Saved", r.saved);
                    r.synced = EditorGUILayout.Toggle("Synced", r.synced);
                    EditorGUI.indentLevel--;
                }
            }
            var v = Variant;
            if (v != null)
            {
                var add = Included().Count(r => r.synced && r.part.toggle == null);
                var bits = AvmpValidator.EstimateSyncedBits(family, v);
                EditorGUILayout.Space(4);
                AvmpGui.Callout(bits + add > AvmpValidator.MaxSyncedBits ? AvmpCalloutKind.Caution : AvmpCalloutKind.Note,
                    $"同期ビット数: {bits} + {add} = {bits + add} / {AvmpValidator.MaxSyncedBits}");
            }
        }

        IEnumerable<Row> Included() => _rows.Where(r => r.include && r.part.control != AvmpPartControl.Direct);

        // ======================= 3. Shrink =======================

        void DrawShrink()
        {
            Heading("ステップ 3 / 4  Shrink",
                "部分を表示している間に書き込む BlendShape(素体の Shrink など)を選びます。候補は、衣装の MA Shape Changer が書き込んでいるものです。");
            var rows = Included().ToList();
            if (rows.Count == 0) EditorGUILayout.LabelField("(トグルを作る部分がありません)", EditorStyles.miniLabel);
            foreach (var r in rows)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(r.label, EditorStyles.boldLabel);
                    if (r.part.linkedShapes.Count > 0)
                        EditorGUILayout.LabelField("連動済み(部分の Shape Changer): " + string.Join(", ", r.part.linkedShapes.Select(s => s.shapeName)), EditorStyles.miniLabel);
                    var options = r.part.shapeCandidates.Concat(r.shapes).Concat(_showActiveShapes ? _report.activeShapes : Enumerable.Empty<AvmpToggleShape>())
                        .GroupBy(s => (s.rendererPath, s.shapeName)).Select(g => g.First()).ToList();
                    if (options.Count == 0) EditorGUILayout.LabelField("(候補がありません)", EditorStyles.miniLabel);
                    foreach (var o in options)
                    {
                        var on = r.shapes.Any(s => s.rendererPath == o.rendererPath && s.shapeName == o.shapeName);
                        var next = EditorGUILayout.ToggleLeft($"{o.shapeName}  ({o.rendererPath} を {o.value:0})", on);
                        if (next == on) continue;
                        if (next) r.shapes.Add(Clone(o));
                        else r.shapes.RemoveAll(s => s.rendererPath == o.rendererPath && s.shapeName == o.shapeName);
                    }
                }
            }
            EditorGUILayout.Space(4);
            _showActiveShapes = EditorGUILayout.ToggleLeft("今の scene で値が入っている BlendShape も候補に出す", _showActiveShapes);
            AvmpGui.Callout(AvmpCalloutKind.Note, "衣装のルートなどの Shape Changer にある BlendShape を選ぶと、ビルド時はこのトグルが書き込むようにします(部分を消したときに元に戻ります)。");
        }

        // ======================= 4. 置き場所 =======================

        void DrawPlace()
        {
            Heading("ステップ 4 / 4  置き場所", "トグルを入れる Menu の階層を決めます。無い Sub Menu はビルド時に作ります。");
            _menuPath = EditorGUILayout.TextField("Menu の階層", _menuPath);
            EditorGUILayout.LabelField("Sub Menu の名前を / で区切ります。空欄ならルートに入れます。", EditorStyles.miniLabel);
            EditorGUILayout.Space(6);
            AvmpGui.SubHeading("作るトグル");
            var rows = Included().ToList();
            if (rows.Count == 0) EditorGUILayout.LabelField("(ありません。保存すると、ウィザードで作ったトグルを全て消します)", EditorStyles.miniLabel);
            foreach (var r in rows)
            {
                var shapes = r.shapes.Count > 0 ? $" / Shrink: {string.Join(", ", r.shapes.Select(s => s.shapeName))}" : "";
                EditorGUILayout.LabelField($"・{(string.IsNullOrEmpty(_menuPath) ? "" : _menuPath + "/")}{r.label}({(r.defaultOn ? "最初は表示" : "最初は非表示")}{shapes})", EditorStyles.wordWrappedLabel);
            }
            var problem = Problem();
            if (problem != null)
            {
                EditorGUILayout.Space(4);
                AvmpGui.Error(problem);
            }
        }

        /// <summary>保存できない理由(なければ null)。</summary>
        string Problem()
        {
            var rows = Included().ToList();
            if (rows.Any(r => string.IsNullOrEmpty(r.label))) return "項目名が空のトグルがあります。";
            if (rows.Any(r => string.IsNullOrEmpty(r.parameter))) return "パラメータが空のトグルがあります。";
            var dup = rows.GroupBy(r => r.parameter).FirstOrDefault(g => g.Count() > 1);
            if (dup != null) return $"パラメータ「{dup.Key}」が重複しています。";
            if (!string.IsNullOrEmpty(_menuPath) && _menuPath.Split('/').Any(string.IsNullOrEmpty)) return "Menu の階層に空の名前があります。";
            return null;
        }

        /// <summary>下書きを Module に保存する(Undo 対応)。</summary>
        public void Save()
        {
            Undo.RecordObject(module, "AVMP: 衣装メニュー");
            module.toggles = Included().Select(r => new AvmpGeneratedToggle
            {
                partPath = r.part.partPath,
                label = r.label,
                parameter = r.parameter,
                defaultOn = r.defaultOn,
                saved = r.saved,
                synced = r.synced,
                menuPath = _menuPath ?? "",
                shapes = r.shapes.Select(Clone).ToList(),
            }).ToList();
            EditorUtility.SetDirty(module);
            AssetDatabase.SaveAssets();
        }

        // ======================= 5. 完了 =======================

        void DrawDone()
        {
            Heading("完了", $"「{module.name}」にトグルを {module.toggles.Count} 個保存しました。");
            AvmpGui.Callout(AvmpCalloutKind.Note, "ビルド時に MA のトグルとして追加します。scene と Prefab は変更していません。Menu の並びは、AVMP ウィンドウの Menu で変更できます。");
        }

        void DrawNavigation()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                if (step != Step.Current && step != Step.Done && GUILayout.Button("戻る", GUILayout.Width(100), GUILayout.Height(26))) step--;
                GUILayout.FlexibleSpace();
                if (step == Step.Done || _report == null)
                {
                    if (GUILayout.Button("閉じる", GUILayout.Width(100), GUILayout.Height(26))) Close();
                    return;
                }
                if (GUILayout.Button("キャンセル", GUILayout.Width(100), GUILayout.Height(26))) Close();
                if (step == Step.Place)
                {
                    using (new EditorGUI.DisabledScope(Problem() != null))
                    {
                        if (GUILayout.Button("保存", GUILayout.Width(120), GUILayout.Height(26)))
                        {
                            Save();
                            step = Step.Done;
                        }
                    }
                }
                else if (GUILayout.Button("次へ", GUILayout.Width(120), GUILayout.Height(26))) step++;
            }
        }
    }
}
