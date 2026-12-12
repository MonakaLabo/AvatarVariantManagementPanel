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
        public enum Step { Current, Toggles, Compress, Shrink, Place, Done }

        public AvatarFamily family;
        public AvatarModule module;
        public string variantId;
        public Step step;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly string[] StepTitles = { "今あるメニュー", "作るトグル", "詰め方", "Shrink", "置き場所", "完了" };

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
            /// <summary>排他の組の名前(空なら組にしない)。</summary>
            public string group = "";
            /// <summary>一緒に出し入れする先(この行は、その項目の部分として出し入れする)。</summary>
            public Row linkTo;
            public readonly List<AvmpToggleShape> shapes = new List<AvmpToggleShape>();
        }

        AvmpOutfitReport _report;
        string _problem;
        readonly List<Row> _rows = new List<Row>();
        string _menuPath;
        AvmpTogglePackMode _packMode;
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
            _packMode = module.togglePackMode;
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
                    group = p.toggle?.group ?? "",
                };
                var follower = p.toggle != null && (p.toggle.partPath ?? "") != p.partPath;
                if (p.toggle != null) { if (!follower) row.shapes.AddRange(p.toggle.shapes.Select(Clone)); }
                else row.shapes.AddRange(p.shapeCandidates.Where(c => NameMatches(p.gameObject.name, c.shapeName)).Select(Clone));
                _rows.Add(row);
            }
            // 一緒に出し入れする部分は、まとめ先の行につなぐ
            foreach (var row in _rows.Where(x => x.part.toggle != null && (x.part.toggle.partPath ?? "") != x.part.partPath))
                row.linkTo = _rows.FirstOrDefault(x => x.part.partPath == (row.part.toggle.partPath ?? ""));
        }

        /// <summary>部分を、ほかの部分と一緒に出し入れする(撮影・テスト用)。</summary>
        public void SetDraftLink(string partName, string leaderName)
        {
            var row = _rows.FirstOrDefault(x => x.part.gameObject.name == partName);
            var leader = _rows.FirstOrDefault(x => x.part.gameObject.name == leaderName);
            if (row == null || leader == null || row == leader || row.part.control == AvmpPartControl.Direct) return;
            row.include = leader.include = true;
            Link(row, leader);
        }

        /// <summary>行を、まとめ先の項目につなぐ(つながっていた行と BlendShape も、まとめ先へ移す)。</summary>
        void Link(Row row, Row leader)
        {
            if (leader != null)
            {
                foreach (var f in _rows.Where(x => x.linkTo == row)) f.linkTo = leader;
                foreach (var sh in row.shapes.Where(sh => !leader.shapes.Any(x => x.rendererPath == sh.rendererPath && x.shapeName == sh.shapeName)))
                    leader.shapes.Add(sh);
                row.shapes.Clear();
            }
            row.linkTo = leader;
        }

        /// <summary>行の、有効なまとめ先(まとめ先が選ばれていなければ null)。</summary>
        Row Leader(Row r) =>
            r.linkTo != null && r.linkTo != r && r.linkTo.include && r.linkTo.part.control != AvmpPartControl.Direct && r.linkTo.linkTo == null ? r.linkTo : null;

        /// <summary>この項目と一緒に出し入れする行。</summary>
        IEnumerable<Row> Followers(Row r) => _rows.Where(x => x.include && x.part.control != AvmpPartControl.Direct && Leader(x) == r);

        /// <summary>部分を排他の組に入れる(撮影・テスト用)。</summary>
        public void SetDraftGroup(string partName, string group)
        {
            var row = _rows.FirstOrDefault(r => r.part.gameObject.name == partName);
            if (row == null || row.part.control == AvmpPartControl.Direct) return;
            row.include = true;
            row.group = group;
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
                    case Step.Compress: DrawCompress(); break;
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
            Heading("ステップ 1 / 5  今あるメニュー",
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
            Heading("ステップ 2 / 5  作るトグル", "トグルを作る部分を選びます。最初から出し入れできる部分は、そのままで使えます。");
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
                    DrawLink(r);
                    if (Leader(r) != null)
                    {
                        EditorGUI.indentLevel--;
                        continue;
                    }
                    r.label = EditorGUILayout.TextField("項目名", r.label);
                    DrawGroup(r);
                    var grouped = !string.IsNullOrEmpty(r.group);
                    r.defaultOn = EditorGUILayout.Toggle(grouped ? "最初に表示する項目" : "最初は表示", r.defaultOn);
                    if (!grouped) r.parameter = EditorGUILayout.TextField("パラメータ", r.parameter);
                    r.saved = EditorGUILayout.Toggle("Saved", r.saved);
                    if (!grouped) r.synced = EditorGUILayout.Toggle("Synced", r.synced);
                    EditorGUI.indentLevel--;
                }
            }
            DrawBits();
        }

        /// <summary>「一緒に出し入れ」: ほかの項目を選ぶと、この部分はその項目と一緒に出し入れする。</summary>
        void DrawLink(Row r)
        {
            var followers = Followers(r).ToList();
            if (followers.Count > 0)
            {
                EditorGUILayout.LabelField("一緒に出し入れ", string.Join(", ", followers.Select(f => f.part.gameObject.name)));
                return;
            }
            var leaders = Included().Where(x => x != r).ToList();
            var names = new[] { "なし(単独の項目)" }.Concat(leaders.Select(x => x.label == x.part.gameObject.name ? x.label : $"{x.label}({x.part.gameObject.name})")).ToArray();
            var current = Leader(r) == null ? 0 : leaders.IndexOf(Leader(r)) + 1;
            var next = EditorGUILayout.Popup(new GUIContent("一緒に出し入れ", "ほかの項目を選ぶと、この部分はその項目と一緒に出し入れします(別の Object を 1 つのトグルで動かす)。"), current, names);
            if (next != current) Link(r, next == 0 ? null : leaders[next - 1]);
        }

        /// <summary>「排他の組」: なし / 今ある組 / 新しい組 から選ぶ。組を選んでいれば、組の名前を変えられる。</summary>
        void DrawGroup(Row r)
        {
            var existing = Included().Select(x => x.group).Where(g => !string.IsNullOrEmpty(g)).Distinct().ToList();
            var names = new List<string> { "なし(単独のトグル)" };
            names.AddRange(existing.Select(g => $"「{g}」({Included().Count(x => x.group == g)} 個)"));
            names.Add("新しい組を作る");
            var current = string.IsNullOrEmpty(r.group) ? 0 : existing.IndexOf(r.group) + 1;
            var next = EditorGUILayout.Popup(new GUIContent("排他の組", "同じ組の項目は、どれか 1 つだけを表示します(持ち方違いの同じバッグなど)。"), current, names.ToArray());
            if (next != current)
            {
                if (next == 0) r.group = "";
                else if (next <= existing.Count) r.group = existing[next - 1];
                else
                {
                    var n = 1;
                    while (existing.Contains($"組{n}")) n++;
                    r.group = $"組{n}";
                }
            }
            if (string.IsNullOrEmpty(r.group)) return;
            EditorGUI.indentLevel++;
            var renamed = EditorGUILayout.DelayedTextField("組の名前", r.group);
            if (!string.IsNullOrEmpty(renamed) && renamed != r.group && !existing.Contains(renamed))
            {
                var old = r.group;
                foreach (var x in _rows.Where(x => x.group == old)) x.group = renamed;
            }
            EditorGUI.indentLevel--;
        }

        /// <summary>下書きのトグル(保存する形)。</summary>
        List<AvmpGeneratedToggle> Draft() => Included().Select(r => new AvmpGeneratedToggle
        {
            partPath = r.part.partPath,
            extraParts = Followers(r).Select(f => f.part.partPath).ToList(),
            label = r.label,
            parameter = r.parameter,
            defaultOn = r.defaultOn,
            saved = r.saved,
            synced = string.IsNullOrEmpty(r.group) ? r.synced : true,
            group = r.group ?? "",
            menuPath = _menuPath ?? "",
            shapes = r.shapes.Select(Clone).ToList(),
        }).ToList();

        /// <summary>このトグルが使う同期ビット数と、排他の組の詰め方。</summary>
        void DrawBits()
        {
            var draft = Draft();
            var single = draft.Count(t => string.IsNullOrEmpty(t.group) && t.synced);
            var groups = AvmpTogglePacking.Groups(module, draft);
            var packs = AvmpTogglePacking.Pack(module, groups, _packMode);
            var packed = packs.Sum(p => p.SyncedBits);
            var lines = new List<string> { $"このトグルの同期ビット数: {single + packed} bit(単独のトグル {single} + 排他の組 {packed})" };
            if (groups.Count > 0)
            {
                foreach (var p in packs)
                    lines.Add($"・{string.Join(" と ", p.groups.Select(g => $"「{g.name}」({g.members.Count} 個)"))} → {p.States} 通りを {(p.UsesInt ? "int 1 つ(8 bit)" : $"{p.bits.Count} bit")}");
                lines.Add($"(項目ごとに bool なら {AvmpTogglePacking.NaiveBits(groups)} bit、組ごとに 2 進数なら {AvmpTogglePacking.SeparateBits(groups)} bit)");
                foreach (var g in groups.Where(g => g.members.Count(m => m.defaultOn) > 1))
                    lines.Add($"「{g.name}」は「最初に表示する項目」が複数あります。最初の 1 つだけを表示します。");
            }
            var v = Variant;
            if (v != null)
            {
                var old = module.toggles.Count(t => string.IsNullOrEmpty(t.group) && t.synced && !string.IsNullOrEmpty(t.parameter))
                          + AvmpTogglePacking.Pack(module, AvmpTogglePacking.Groups(module)).Sum(p => p.SyncedBits);
                var bits = AvmpValidator.EstimateSyncedBits(family, v) - old + single + packed;
                lines.Add($"scene の合計: {bits} / {AvmpValidator.MaxSyncedBits}");
                EditorGUILayout.Space(4);
                AvmpGui.Callout(bits > AvmpValidator.MaxSyncedBits ? AvmpCalloutKind.Caution : AvmpCalloutKind.Note, string.Join("\n", lines));
                return;
            }
            EditorGUILayout.Space(4);
            AvmpGui.Callout(AvmpCalloutKind.Note, string.Join("\n", lines));
        }

        /// <summary>トグルにする項目(ほかの項目と一緒に出し入れする行は除く)。</summary>
        IEnumerable<Row> Included() => _rows.Where(r => r.include && r.part.control != AvmpPartControl.Direct && Leader(r) == null);

        // ======================= 3. 詰め方 =======================

        void DrawCompress()
        {
            Heading("ステップ 3 / 5  詰め方", "排他の組を同期するしかたを選びます。どちらも、Menu では同期しない int を操作し、FX が同期するパラメータに変換します。");
            var groups = AvmpTogglePacking.Groups(module, Draft());
            if (groups.Count == 0)
            {
                AvmpGui.Callout(AvmpCalloutKind.Note, "排他の組がないので、選ぶものはありません。そのまま次へ進んでください。");
                return;
            }
            Option(AvmpTogglePackMode.Bits, "bit数を最小にする",
                $"最終の同期ビット数: {FinalBits(AvmpTogglePackMode.Bits)}",
                "同期 bool に詰めます。切り替えの瞬間、ほかの人には一瞬だけ別の組み合わせが見えることがあります。");
            Option(AvmpTogglePackMode.Int, "同期を安定させる",
                $"最終の同期ビット数: {FinalBits(AvmpTogglePackMode.Int)}",
                "同期 int に詰めます。値が一度に切り替わるので、一瞬のずれはありません。");
        }

        /// <summary>この詰め方にしたときの、scene の同期ビット数(scene を選んでいなければ、このトグルの分だけ)。</summary>
        string FinalBits(AvmpTogglePackMode mode)
        {
            var draft = Draft();
            var mine = draft.Count(t => string.IsNullOrEmpty(t.group) && t.synced)
                       + AvmpTogglePacking.Pack(module, AvmpTogglePacking.Groups(module, draft), mode).Sum(p => p.SyncedBits);
            var v = Variant;
            if (v == null) return $"{mine} bit";
            var old = module.toggles.Count(t => string.IsNullOrEmpty(t.group) && t.synced && !string.IsNullOrEmpty(t.parameter))
                      + AvmpTogglePacking.Pack(module, AvmpTogglePacking.Groups(module)).Sum(p => p.SyncedBits);
            return $"{AvmpValidator.EstimateSyncedBits(family, v) - old + mine} / {AvmpValidator.MaxSyncedBits}";
        }

        void Option(AvmpTogglePackMode mode, string title, string bits, string detail)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (EditorGUILayout.ToggleLeft(title, _packMode == mode, EditorStyles.boldLabel)) _packMode = mode;
                EditorGUILayout.LabelField(bits, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(detail, EditorStyles.wordWrappedMiniLabel);
            }
        }

        // ======================= 4. Shrink =======================

        void DrawShrink()
        {
            Heading("ステップ 4 / 5  Shrink",
                "部分を表示している間に書き込む BlendShape(素体の Shrink など)を選びます。候補は、衣装の MA Shape Changer が書き込んでいるものです。");
            var rows = Included().ToList();
            if (rows.Count == 0) EditorGUILayout.LabelField("(トグルを作る部分がありません)", EditorStyles.miniLabel);
            foreach (var r in rows)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(r.label, EditorStyles.boldLabel);
                    var members = new[] { r }.Concat(Followers(r)).ToList();
                    var linked = members.SelectMany(m => m.part.linkedShapes).ToList();
                    if (linked.Count > 0)
                        EditorGUILayout.LabelField("連動済み(部分の Shape Changer): " + string.Join(", ", linked.Select(s => s.shapeName).Distinct()), EditorStyles.miniLabel);
                    var options = members.SelectMany(m => m.part.shapeCandidates).Concat(r.shapes).Concat(_showActiveShapes ? _report.activeShapes : Enumerable.Empty<AvmpToggleShape>())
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
            Heading("ステップ 5 / 5  置き場所", "トグルを入れる Menu の階層を決めます。無い Sub Menu はビルド時に作ります。");
            _menuPath = EditorGUILayout.TextField("Menu の階層", _menuPath);
            EditorGUILayout.LabelField("Sub Menu の名前を / で区切ります。空欄ならルートに入れます。", EditorStyles.miniLabel);
            EditorGUILayout.Space(6);
            AvmpGui.SubHeading("作るトグル");
            var rows = Included().ToList();
            if (rows.Count == 0) EditorGUILayout.LabelField("(ありません。保存すると、ウィザードで作ったトグルを全て消します)", EditorStyles.miniLabel);
            foreach (var r in rows)
            {
                var shapes = r.shapes.Count > 0 ? $" / Shrink: {string.Join(", ", r.shapes.Select(s => s.shapeName))}" : "";
                if (!string.IsNullOrEmpty(r.group)) shapes += $" / 排他の組「{r.group}」";
                var with = Followers(r).Select(f => f.part.gameObject.name).ToList();
                if (with.Count > 0) shapes += $" / 一緒に出し入れ: {string.Join(", ", with)}";
                EditorGUILayout.LabelField($"・{(string.IsNullOrEmpty(_menuPath) ? "" : _menuPath + "/")}{r.label}({(r.defaultOn ? "最初は表示" : "最初は非表示")}{shapes})", EditorStyles.wordWrappedLabel);
            }
            DrawBits();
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
            var singles = rows.Where(r => string.IsNullOrEmpty(r.group)).ToList();
            if (singles.Any(r => string.IsNullOrEmpty(r.parameter))) return "パラメータが空のトグルがあります。";
            if (rows.Any(r => (r.group ?? "").Contains("/"))) return "排他の組の名前に / は使えません。";
            var dup = singles.GroupBy(r => r.parameter).FirstOrDefault(g => g.Count() > 1);
            if (dup != null) return $"パラメータ「{dup.Key}」が重複しています。";
            if (!string.IsNullOrEmpty(_menuPath) && _menuPath.Split('/').Any(string.IsNullOrEmpty)) return "Menu の階層に空の名前があります。";
            return null;
        }

        /// <summary>下書きを Module に保存する(Undo 対応)。</summary>
        public void Save()
        {
            Undo.RecordObject(module, "AVMP: 衣装メニュー");
            module.toggles = Draft();
            module.togglePackMode = _packMode;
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
