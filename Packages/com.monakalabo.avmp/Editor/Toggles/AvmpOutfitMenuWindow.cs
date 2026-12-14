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
        public enum Step { Current, Toggles, ObjectGroups, Exclusive, Compress, Shrink, Place, Done }

        public AvatarFamily family;
        public AvatarModule module;
        public string variantId;
        public Step step;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly string[] StepTitles = { "今あるメニュー", "作るトグル", "オブジェクトグループ", "排他グループ", "詰め方", "Shrink", "置き場所", "完了" };

        /// <summary>部分 1 つ。item が null なら、トグルを作らない。</summary>
        class Row
        {
            public AvmpPartReport part;
            public Item item;
            public bool check;
            public bool Direct => part.control == AvmpPartControl.Direct;
        }

        /// <summary>作るトグル 1 つ(Menu の項目 1 つ)。オブジェクトグループなら、複数の部分を一緒に出し入れする。</summary>
        class Item
        {
            public string label;
            public string parameter;
            public bool defaultOn;
            public bool saved = true;
            public bool synced = true;
            /// <summary>排他グループの名前(空なら単独のトグル)。</summary>
            public string group = "";
            public bool isObjectGroup;
            public bool check;
            public readonly List<Row> parts = new List<Row>();
            public readonly List<AvmpToggleShape> shapes = new List<AvmpToggleShape>();
            /// <summary>選んだアイコン(空なら保存のときに部分の画像から作る)。</summary>
            public Texture2D icon;
            public Texture2D autoIcon;
        }

        /// <summary>カード 1 枚(部分か、オブジェクトグループ)。</summary>
        struct Card
        {
            public Row row;
            public Item item;
            public bool Check { get => item != null ? item.check : row.check; set { if (item != null) item.check = value; else row.check = value; } }
        }

        AvmpOutfitReport _report;
        string _problem;
        readonly List<Row> _rows = new List<Row>();
        readonly List<Item> _items = new List<Item>();
        /// <summary>排他グループ(空の組も残す)。</summary>
        readonly List<string> _groups = new List<string>();
        string _menuPath;
        AvmpTogglePackMode _packMode;
        Vector2 _scroll;
        bool _showActiveShapes;
        /// <summary>選んでいるもの(設定を下に出す)。</summary>
        Row _selRow;
        Item _selItem;
        string _selGroup;
        readonly HashSet<string> _closed = new HashSet<string>();

        AvmpVariant Variant => family?.variants.FirstOrDefault(v => v.id == variantId);

        public static AvmpOutfitMenuWindow Open(AvatarFamily family, AvatarModule module, AvmpVariant variant)
        {
            var w = GetWindow<AvmpOutfitMenuWindow>();
            w.titleContent = new GUIContent("AVMP 衣装メニュー");
            w.minSize = new Vector2(720, 420);
            w.family = family;
            w.module = module;
            w.variantId = variant?.id;
            w.step = Step.Current;
            w.Analyze();
            return w;
        }

        void OnDisable() => AvmpPartThumbnail.Clear();

        /// <summary>開いている編集用 scene の衣装を分析して、下書きを作り直す。</summary>
        public void Analyze()
        {
            _rows.Clear();
            _items.Clear();
            _groups.Clear();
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
            _items.Clear();
            _groups.Clear();
            _selRow = null;
            _selItem = null;
            _selGroup = null;
            AvmpPartThumbnail.Clear();
            _report = report;
            _packMode = module.togglePackMode;
            _menuPath = module.toggles.Select(t => t.menuPath).FirstOrDefault(p => !string.IsNullOrEmpty(p)) ?? $"衣装/{module.name}";
            foreach (var p in _report.parts) _rows.Add(new Row { part = p });

            // 保存してあるトグル
            foreach (var t in module.toggles)
            {
                var rows = t.AllParts().Select(path => _rows.FirstOrDefault(r => r.part.partPath == path && !r.Direct)).Where(r => r != null && r.item == null).ToList();
                if (rows.Count == 0) continue;
                var item = new Item
                {
                    label = t.label, parameter = t.parameter, defaultOn = t.defaultOn, saved = t.saved, synced = t.synced,
                    group = t.group ?? "", isObjectGroup = t.extraParts != null && t.extraParts.Count > 0,
                    icon = t.icon, autoIcon = t.autoIcon,
                };
                item.shapes.AddRange(t.shapes.Select(Clone));
                foreach (var r in rows) { item.parts.Add(r); r.item = item; }
                _items.Add(item);
            }
            // 出し入れできない部分(アバター本体の部分は、出し入れしないことが多いので最初は作らない)
            var avatarRoot = report.instance != null && report.instance.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>() != null;
            foreach (var r in _rows.Where(r => r.item == null && r.part.Missing && !avatarRoot)) NewSingle(r);
            foreach (var g in _items.Select(i => i.group).Where(g => !string.IsNullOrEmpty(g)).Distinct()) _groups.Add(g);
        }

        /// <summary>部分だけのトグルを作る。</summary>
        Item NewSingle(Row r)
        {
            var item = new Item
            {
                label = r.part.gameObject.name,
                parameter = AvmpToggleBuilder.DefaultParameter(module, r.part.gameObject.name),
                defaultOn = r.part.gameObject.activeSelf,
            };
            item.shapes.AddRange(r.part.shapeCandidates.Where(c => NameMatches(r.part.gameObject.name, c.shapeName)).Select(Clone));
            item.parts.Add(r);
            r.item = item;
            _items.Add(item);
            return item;
        }

        /// <summary>部分を項目へ移す(元の項目が単独の部分で空になれば、その BlendShape ごと移して消す)。</summary>
        void MoveRow(Row r, Item to)
        {
            var from = r.item;
            if (from == to) return;
            if (from != null)
            {
                from.parts.Remove(r);
                if (!from.isObjectGroup && from.parts.Count == 0)
                {
                    if (to != null)
                        foreach (var sh in from.shapes.Where(sh => !to.shapes.Any(x => x.rendererPath == sh.rendererPath && x.shapeName == sh.shapeName))) to.shapes.Add(sh);
                    _items.Remove(from);
                    if (_selItem == from) _selItem = null;
                }
            }
            r.item = to;
            if (to != null) to.parts.Add(r);
        }

        string NewName(string prefix, IEnumerable<string> used)
        {
            var set = new HashSet<string>(used);
            var n = 1;
            while (set.Contains(prefix + n)) n++;
            return prefix + n;
        }

        /// <summary>オブジェクトグループを作る。</summary>
        Item NewObjectGroup()
        {
            var name = NewName("objgroup", _items.Select(i => i.label));
            var item = new Item { label = name, parameter = AvmpToggleBuilder.DefaultParameter(module, name), isObjectGroup = true, defaultOn = true };
            _items.Add(item);
            return item;
        }

        string NewGroup()
        {
            var name = NewName("excgroup", _groups);
            _groups.Add(name);
            return name;
        }

        /// <summary>部分を、ほかの部分と一緒に出し入れする(撮影・テスト用)。まとめ先の項目をオブジェクトグループにする。</summary>
        public void SetDraftLink(string partName, string leaderName)
        {
            var row = _rows.FirstOrDefault(x => x.part.gameObject.name == partName);
            var leader = _rows.FirstOrDefault(x => x.part.gameObject.name == leaderName);
            if (row == null || leader == null || row == leader || row.Direct || leader.Direct) return;
            var item = leader.item ?? NewSingle(leader);
            item.isObjectGroup = true;
            MoveRow(row, item);
        }

        /// <summary>部分を排他グループに入れる(撮影・テスト用)。</summary>
        public void SetDraftGroup(string partName, string group)
        {
            var row = _rows.FirstOrDefault(r => r.part.gameObject.name == partName);
            if (row == null || row.Direct) return;
            (row.item ?? NewSingle(row)).group = group;
            if (!_groups.Contains(group)) _groups.Add(group);
        }

        /// <summary>コンパクトモードと、カードの中で開くオブジェクトグループ(撮影・テスト用)。</summary>
        public void SetDraftView(bool compact, string openCard)
        {
            Compact = compact;
            var og = _items.FirstOrDefault(i => i.isObjectGroup && i.label == openCard);
            if (og != null) _openCards.Add(og);
        }

        /// <summary>部分か排他グループを選ぶ(撮影・テスト用)。</summary>
        public void SelectDraft(string name)
        {
            if (_groups.Contains(name)) { Select(group: name); return; }
            var og = _items.FirstOrDefault(i => i.isObjectGroup && i.label == name);
            if (og != null) { Select(item: og); return; }
            Select(row: _rows.FirstOrDefault(r => r.part.gameObject.name == name));
        }

        /// <summary>トグルにする項目(部分が 1 つ以上ある物)。</summary>
        IEnumerable<Item> Included() => _items.Where(i => i.parts.Count > 0);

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
                    case Step.ObjectGroups: DrawObjectGroups(); break;
                    case Step.Exclusive: DrawExclusive(); break;
                    case Step.Compress: DrawCompress(); break;
                    case Step.Shrink: DrawShrink(); break;
                    case Step.Place: DrawPlace(); break;
                    default: DrawDone(); break;
                }
            }
            EditorGUILayout.EndScrollView();
            if (_report != null && (step == Step.Toggles || step == Step.ObjectGroups || step == Step.Exclusive)) DrawSelection();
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
            Heading("ステップ 1 / 7  今あるメニュー",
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
                    if (p.exclusive != null)
                        EditorGUILayout.LabelField("    排他グループ: " + string.Join(" / ", p.exclusive.parts.Select(x => x.gameObject.name)) + "(どれか 1 つだけ表示)", EditorStyles.miniLabel);
                }
            }
            if (_report.exclusiveGroups.Count > 0)
            {
                AvmpGui.SubHeading("衣装にある排他グループ");
                foreach (var g in _report.exclusiveGroups)
                {
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        EditorGUILayout.LabelField(string.Join(" / ", g.parts.Select(x => x.gameObject.name)), EditorStyles.boldLabel);
                        EditorGUILayout.LabelField("    " + g.source, EditorStyles.miniLabel);
                    }
                }
            }
            var missing = _report.MissingParts.Count();
            EditorGUILayout.Space(4);
            if (_report.parts.Count == 0) { }
            else if (missing == 0) AvmpGui.Callout(AvmpCalloutKind.Note, "足りない出し入れはありません。");
            else AvmpGui.Callout(AvmpCalloutKind.Tip, $"出し入れできない部分が {missing} 個あります。次のステップでトグルを作れます。");
        }

        // ======================= 2. 作るトグル =======================

        const float CardW = 200, CardH = 76, Gap = 6;

        void DrawToggles()
        {
            Heading("ステップ 2 / 7  作るトグル",
                "出し入れしたい部分にチェックを入れます。クリックすると下に設定が出て、項目名はダブルクリックで変更できます。");
            using (new EditorGUILayout.HorizontalScope())
            {
                var parts = _rows.Where(r => !r.Direct).ToList();
                AvmpGui.SubHeading($"部分({parts.Count(r => r.item != null)} / {parts.Count})");
                GUILayout.FlexibleSpace();
                Compact = EditorGUILayout.ToggleLeft("コンパクトモード", Compact, GUILayout.Width(120));
            }
            DrawGrid(_rows.Where(r => !r.Direct).Select(r => new Card { row = r }).ToList(), 0, null, true);
            var direct = _rows.Where(r => r.Direct).ToList();
            EditorGUILayout.Space(6);
            if (direct.Count > 0 && Fold("#direct", $"出し入れ済みの部分({direct.Count})", 0, null))
                DrawGrid(direct.Select(r => new Card { row = r }).ToList(), 1);
            DrawBits();
        }

        // ======================= 3. オブジェクトグループ =======================

        void DrawObjectGroups()
        {
            Heading("ステップ 3 / 7  オブジェクトグループ",
                "纏めて切り替えたいオブジェクトを「オブジェクトグループ」として登録します。\n纏めたいオブジェクトのチェックボックスを選択し、「グループ化」ボタンを押してください。");
            var candidates = Included().Where(i => !i.isObjectGroup).Select(i => new Card { row = i.parts[0] }).ToList();
            DrawGroupBar($"オブジェクト({candidates.Count})", () => AddToObjectGroup(Checked(), NewObjectGroup()));
            DrawGrid(candidates, 0);

            var objectGroups = _items.Where(i => i.isObjectGroup).ToList();
            EditorGUILayout.Space(8);
            if (Fold("#objects", $"オブジェクトグループ({objectGroups.Count})", 0, null))
            {
                if (objectGroups.Count == 0) Hint("(ありません。纏めるものがなければ、そのまま次へ進んでください)", 1);
                foreach (var og in objectGroups)
                {
                    if (!Fold("o:" + og.GetHashCode(), og.label, 1, () => CardMenu(new Card { item = og }), () => Select(item: og), _selItem == og, "oh:" + og.GetHashCode(), og.label, n => og.label = n, $"({og.parts.Count})")) continue;
                    if (og.parts.Count == 0) Hint("カードを右クリックして「オブジェクトグループに入れる」で入れます。", 2);
                    DrawGrid(og.parts.Select(r => new Card { row = r }).ToList(), 2, og);
                }
            }
            EmptyMenu("新しいオブジェクトグループを作る", () => AddToObjectGroup(Checked(), NewObjectGroup()));
        }

        // ======================= 4. 排他グループ =======================

        void DrawExclusive()
        {
            Heading("ステップ 4 / 7  排他グループ",
                "同時には表示せず、どれか 1 つだけを表示したいオブジェクト(持ち方の違う同じバッグなど)を「排他グループ」として登録します。\n纏めたいオブジェクトのチェックボックスを選択し、「グループ化」ボタンを押してください。");
            var candidates = Included().Where(i => string.IsNullOrEmpty(i.group))
                .Select(i => i.isObjectGroup ? new Card { item = i } : new Card { row = i.parts[0] }).ToList();
            DrawGroupBar($"オブジェクト({candidates.Count})", () => AddToGroup(Checked(), NewGroup()));
            DrawGrid(candidates, 0);

            EditorGUILayout.Space(8);
            if (Fold("#groups", $"排他グループ({_groups.Count})", 0, null))
            {
                if (_groups.Count == 0) Hint("(ありません。なければ、そのまま次へ進んでください)", 1);
                foreach (var g in _groups.ToList())
                {
                    var members = Included().Where(i => i.group == g).ToList();
                    if (!Fold("g:" + g, g, 1, () => GroupMenu(g), () => Select(group: g), _selGroup == g, "g:" + g, g, n => RenameGroup(g, n), $"({members.Count})")) continue;
                    if (members.Count == 0) Hint("カードを右クリックして「排他グループに入れる」で入れます。", 2);
                    DrawGrid(members.Select(i => i.isObjectGroup ? new Card { item = i } : new Card { row = i.parts[0] }).ToList(), 2);
                }
            }
            EmptyMenu("新しい排他グループを作る", () => AddToGroup(Checked(), NewGroup()));
        }

        /// <summary>見出しと「グループ化」ボタン(2 つ以上チェックしたとき押せる)・コンパクトモード。</summary>
        void DrawGroupBar(string title, System.Action group)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                AvmpGui.SubHeading(title);
                GUILayout.FlexibleSpace();
                Compact = EditorGUILayout.ToggleLeft("コンパクトモード", Compact, GUILayout.Width(120));
                var count = Checked().Count;
                using (new EditorGUI.DisabledScope(count < 2))
                {
                    if (GUILayout.Button(count > 0 ? $"グループ化({count})" : "グループ化", GUILayout.Width(120), GUILayout.Height(22)))
                    {
                        group();
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        void EmptyMenu(string label, System.Action create)
        {
            var e = Event.current;
            if (e.type != EventType.ContextClick) return;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(label), false, () => create());
            if (Checked().Count > 0)
            {
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("チェックを全て外す"), false, ClearChecks);
            }
            menu.ShowAsContext();
            e.Use();
        }

        static void Hint(string text, int depth)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(depth * 16 + 4);
                EditorGUILayout.LabelField(text, EditorStyles.wordWrappedMiniLabel);
            }
        }

        /// <summary>見出し(開閉・クリックで選ぶ・ダブルクリックで名前を変える・右クリックでメニュー)。</summary>
        bool Fold(string key, string label, int depth, System.Action menu, System.Action select = null, bool selected = false,
            object renameKey = null, string name = null, System.Action<string> rename = null, string count = "")
        {
            var rect = GUILayoutUtility.GetRect(10, 20, GUILayout.ExpandWidth(true));
            rect.xMin += depth * 16;
            if (selected) EditorGUI.DrawRect(rect, new Color(0.24f, 0.37f, 0.59f, 0.6f));
            var open = !_closed.Contains(key);
            var e = Event.current;
            var arrow = new Rect(rect.x, rect.y, 16, rect.height);
            var textRect = new Rect(rect.x + 16, rect.y, rect.width - 16, rect.height);
            if (renameKey != null && Equals(_renaming, renameKey))
            {
                EditorGUI.Foldout(arrow, open, GUIContent.none);
                DrawRename(new Rect(textRect.x, textRect.y + 1, Mathf.Min(260, textRect.width), 18), rename);
                if (open) _closed.Remove(key); else _closed.Add(key);
                return open;
            }
            if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition) && e.button == 0)
            {
                if (arrow.Contains(e.mousePosition) || select == null) open = !open;
                else if (e.clickCount == 2 && rename != null) StartRename(renameKey, name);
                else select();
                e.Use();
                Repaint();
            }
            if (e.type == EventType.ContextClick && rect.Contains(e.mousePosition) && menu != null)
            {
                menu();
                e.Use();
            }
            if (e.type == EventType.Repaint)
            {
                EditorStyles.foldout.Draw(arrow, false, false, open, false);
                EditorStyles.boldLabel.Draw(textRect, label + count, false, false, false, false);
            }
            if (open) _closed.Remove(key); else _closed.Add(key);
            return open;
        }

        // ----- 名前の変更(ダブルクリック) -----

        object _renaming;
        string _renameText;
        bool _renameFocused;
        const string RenameControl = "avmp-outfit-rename";

        void StartRename(object key, string current)
        {
            _renaming = key;
            _renameText = current;
            _renameFocused = false;
        }

        void DrawRename(Rect rect, System.Action<string> commit)
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == RenameControl)
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { EndRename(commit); e.Use(); return; }
                if (e.keyCode == KeyCode.Escape) { _renaming = null; e.Use(); Repaint(); return; }
            }
            GUI.SetNextControlName(RenameControl);
            _renameText = GUI.TextField(rect, _renameText ?? "");
            if (!_renameFocused)
            {
                GUI.FocusControl(RenameControl);
                if (e.type == EventType.Repaint) _renameFocused = true;
            }
            else if (e.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != RenameControl) EndRename(commit);
            // ほかの所をクリックしたら決める
            if (e.type == EventType.MouseDown && !rect.Contains(e.mousePosition)) EndRename(commit);
        }

        void EndRename(System.Action<string> commit)
        {
            var text = (_renameText ?? "").Trim();
            _renaming = null;
            GUI.FocusControl(null);
            if (text.Length > 0) commit?.Invoke(text);
            Repaint();
        }

        void RenameGroup(string old, string name)
        {
            if (name == old || _groups.Contains(name)) return;
            foreach (var i in _items.Where(i => i.group == old)) i.group = name;
            _groups[_groups.IndexOf(old)] = name;
            if (_selGroup == old) _selGroup = name;
            if (_closed.Remove("g:" + old)) _closed.Add("g:" + name);
        }

        // ----- カード -----

        static bool Compact
        {
            get => EditorPrefs.GetBool("AVMP.OutfitMenu.Compact", true);
            set => EditorPrefs.SetBool("AVMP.OutfitMenu.Compact", value);
        }

        /// <summary>カードの中で開いているオブジェクトグループ(見出しの開閉とは別)。</summary>
        readonly HashSet<Item> _openCards = new HashSet<Item>();

        float CardHeight(Card c)
        {
            var h = Compact ? 24f : CardH;
            if (c.item != null && _openCards.Contains(c.item)) h += Mathf.Max(1, c.item.parts.Count) * 15 + 4;
            return h;
        }

        void DrawGrid(List<Card> cards, int depth, Item inGroup = null, bool includeMode = false)
        {
            if (cards.Count == 0)
            {
                Hint("(ありません)", depth);
                return;
            }
            var indent = depth * 16 + 4;
            var width = Mathf.Max(CardW, position.width - 30 - indent);
            var cols = Mathf.Max(1, (int)((width + Gap) / (CardW + Gap)));
            for (var i = 0; i < cards.Count; i += cols)
            {
                var lineCards = cards.Skip(i).Take(cols).ToList();
                var height = lineCards.Max(CardHeight);
                var line = GUILayoutUtility.GetRect(width, height + Gap, GUILayout.ExpandWidth(true));
                for (var c = 0; c < lineCards.Count; c++)
                    DrawCard(new Rect(line.x + indent + c * (CardW + Gap), line.y, CardW, CardHeight(lineCards[c])), lineCards[c], inGroup, includeMode);
            }
        }

        void DrawCard(Rect rect, Card card, Item inGroup, bool includeMode = false)
        {
            var e = Event.current;
            var row = card.row;
            var item = card.item;
            var compact = Compact;
            var disabled = row != null && row.Direct;
            var dim = disabled || (row != null && row.item == null);
            var selected = item != null ? _selItem == item : _selRow == row && _selItem == null;
            var baseH = compact ? 24f : CardH;
            var checkRect = new Rect(rect.x + 4, rect.y + 4, 16, 16);

            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, selected ? new Color(0.24f, 0.37f, 0.59f) : new Color(0.22f, 0.22f, 0.22f));
                var border = selected ? new Color(0.45f, 0.62f, 0.95f) : new Color(0.1f, 0.1f, 0.1f);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), border);
                EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), border);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1, rect.height), border);
                EditorGUI.DrawRect(new Rect(rect.xMax - 1, rect.y, 1, rect.height), border);
            }
            var old = GUI.color;
            if (dim) GUI.color = new Color(1, 1, 1, 0.5f);

            // 画像(コンパクトモードでは出さない)
            var thumbW = compact ? 0 : 60;
            if (!compact && e.type == EventType.Repaint)
            {
                var objects = item != null ? item.parts.Select(r => r.part.gameObject) : new[] { row.part.gameObject };
                var tex = AvmpPartThumbnail.Get(objects);
                if (tex != null) GUI.DrawTexture(new Rect(rect.xMax - 60, rect.y + 6, 56, baseH - 12), tex, ScaleMode.ScaleToFit);
            }

            // 三角(オブジェクトグループのカード): カードの中に部分の名前を出す
            var foldW = item != null ? 44 : 0;
            Rect foldRect = compact
                ? new Rect(rect.xMax - thumbW - foldW - 2, rect.y + 4, foldW, 16)
                : new Rect(rect.x + 4, rect.y + baseH - 18, rect.width - thumbW - 8, 16);
            if (item != null)
            {
                var open = _openCards.Contains(item);
                var text = compact ? $"{(open ? "▼" : "▶")} {item.parts.Count}" : $"{(open ? "▼" : "▶")} グループオブジェクト({item.parts.Count})";
                if (GUI.Button(foldRect, new GUIContent(text, "中の部分を表示します"), EditorStyles.miniLabel))
                {
                    if (open) _openCards.Remove(item); else _openCards.Add(item);
                }
                if (open)
                {
                    var y = rect.y + baseH;
                    if (item.parts.Count == 0) GUI.Label(new Rect(rect.x + 22, y, rect.width - 26, 15), "(ありません)", EditorStyles.miniLabel);
                    foreach (var r in item.parts)
                    {
                        GUI.Label(new Rect(rect.x + 22, y, rect.width - 26, 15), new GUIContent("・" + r.part.gameObject.name, PartPath(r)), EditorStyles.miniLabel);
                        y += 15;
                    }
                }
            }

            // チェックと名前(項目名。部分の名前はホバーで出す)
            if (disabled) { }
            else if (includeMode)
            {
                // 作るトグルの段: チェック = トグルを作る
                GUI.color = old;
                var on = row.item != null;
                if (GUI.Toggle(checkRect, on, new GUIContent("", "トグルを作る")) != on)
                {
                    if (on) MoveRow(row, null);
                    else NewSingle(row);
                }
                if (dim) GUI.color = new Color(1, 1, 1, 0.5f);
            }
            else card.Check = GUI.Toggle(checkRect, card.Check, GUIContent.none);
            var nameX = rect.x + (disabled ? 6 : 22);
            var nameRect = new Rect(nameX, rect.y + 3, rect.xMax - nameX - thumbW - (compact ? foldW + 4 : 2), compact ? 18 : 34);
            var renameKey = (object)item ?? row?.item;
            var ownLabel = item != null || (row.item != null && !row.item.isObjectGroup);
            var name = item != null ? item.label : ownLabel ? row.item.label : row.part.gameObject.name;
            var tooltip = item != null ? string.Join("\n", item.parts.Select(PartPath)) : PartPath(row);
            if (ownLabel && renameKey != null && Equals(_renaming, renameKey) && (item != null || inGroup == null))
            {
                GUI.color = old;
                DrawRename(new Rect(nameRect.x, nameRect.y, nameRect.width, 18), text => ((Item)renameKey).label = text);
            }
            else
            {
                var nameStyle = new GUIStyle(EditorStyles.boldLabel) { wordWrap = !compact, clipping = TextClipping.Clip };
                GUI.Label(nameRect, new GUIContent(name, tooltip), nameStyle);
                if (ownLabel && e.type == EventType.MouseDown && e.button == 0 && e.clickCount == 2 && nameRect.Contains(e.mousePosition))
                {
                    StartRename(renameKey, name);
                    e.Use();
                    Repaint();
                }
            }
            if (!compact && item == null)
            {
                string state = null;
                if (disabled) state = "出し入れ済み";
                else if (row.item == null) state = "トグルを作らない";
                if (state != null) GUI.Label(foldRect, state, EditorStyles.miniLabel);
            }
            GUI.color = old;

            // クリックで選ぶ、右クリックでメニュー
            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition) && !checkRect.Contains(e.mousePosition))
            {
                if (item != null) Select(item: item);
                else Select(row: row);
                e.Use();
                Repaint();
            }
            if (e.type == EventType.ContextClick && rect.Contains(e.mousePosition))
            {
                if (!disabled && !includeMode) CardMenu(card, inGroup);
                e.Use();
            }
        }

        string PartPath(Row r) =>
            _report?.instance != null && r.part.gameObject.transform.IsChildOf(_report.instance.transform)
                ? AnimationUtility.CalculateTransformPath(r.part.gameObject.transform, _report.instance.transform)
                : r.part.gameObject.name;

        void Select(Row row = null, Item item = null, string group = null)
        {
            _selRow = row;
            _selItem = item;
            _selGroup = group;
            GUI.FocusControl(null);
        }

        List<Card> Checked()
        {
            var list = new List<Card>();
            list.AddRange(_rows.Where(r => r.check && !r.Direct).Select(r => new Card { row = r }));
            list.AddRange(_items.Where(i => i.check && i.isObjectGroup).Select(i => new Card { item = i }));
            return list;
        }

        void ClearChecks()
        {
            foreach (var r in _rows) r.check = false;
            foreach (var i in _items) i.check = false;
        }

        /// <summary>右クリックしたカードと、チェックしたカード。</summary>
        List<Card> Targets(Card clicked)
        {
            var list = Checked();
            if (!list.Any(c => c.row == clicked.row && c.item == clicked.item)) list.Add(clicked);
            return list;
        }

        void CardMenu(Card clicked, Item inGroup = null)
        {
            var targets = Targets(clicked);
            var many = targets.Count > 1 ? $"({targets.Count} 枚)" : "";
            var menu = new GenericMenu();
            var item = clicked.item ?? clicked.row?.item;
            if (step == Step.Exclusive)
            {
                foreach (var g in _groups) menu.AddItem(new GUIContent($"排他グループに入れる{many}/{g}"), false, () => AddToGroup(targets, g));
                if (_groups.Count > 0) menu.AddSeparator($"排他グループに入れる{many}/");
                menu.AddItem(new GUIContent($"排他グループに入れる{many}/新しい排他グループ"), false, () => AddToGroup(targets, NewGroup()));
                if (item != null && !string.IsNullOrEmpty(item.group))
                {
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent($"排他グループ「{item.group}」から外す"), false, () => { item.group = ""; });
                }
            }
            else
            {
                var ogs = _items.Where(i => i.isObjectGroup && i != clicked.item).ToList();
                foreach (var og in ogs) menu.AddItem(new GUIContent($"オブジェクトグループに入れる{many}/{og.label}"), false, () => AddToObjectGroup(targets, og));
                if (ogs.Count > 0) menu.AddSeparator($"オブジェクトグループに入れる{many}/");
                menu.AddItem(new GUIContent($"オブジェクトグループに入れる{many}/新しいオブジェクトグループ"), false, () => AddToObjectGroup(targets, NewObjectGroup()));
                if (inGroup != null && clicked.row != null)
                {
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent($"オブジェクトグループ「{inGroup.label}」から外す"), false, () => MoveRow(clicked.row, NewSingleFor(clicked.row)));
                }
                if (clicked.item != null)
                    menu.AddItem(new GUIContent("オブジェクトグループを解く"), false, () => Dissolve(clicked.item));
            }
            menu.ShowAsContext();
        }

        void GroupMenu(string g)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("名前や最初に表示する項目を変える"), false, () => Select(group: g));
            menu.AddItem(new GUIContent($"排他グループ「{g}」を消す(中の項目は単独のトグルに戻る)"), false, () =>
            {
                foreach (var i in _items.Where(i => i.group == g)) i.group = "";
                _groups.Remove(g);
                if (_selGroup == g) _selGroup = null;
            });
            menu.ShowAsContext();
        }

        /// <summary>カードの部分(オブジェクトグループなら中の部分全て)。</summary>
        static IEnumerable<Row> Rows(IEnumerable<Card> cards) => cards.SelectMany(c => c.item != null ? c.item.parts.ToList() : new List<Row> { c.row }).Where(r => r != null && !r.Direct).Distinct().ToList();

        void AddToGroup(List<Card> targets, string group)
        {
            foreach (var c in targets)
            {
                var item = c.item ?? c.row.item ?? NewSingle(c.row);
                item.group = group;
            }
            _closed.Remove("#groups");
            _closed.Remove("g:" + group);
            Select(group: group);
            ClearChecks();
            Repaint();
        }

        void AddToObjectGroup(List<Card> targets, Item og)
        {
            foreach (var r in Rows(targets)) MoveRow(r, og);
            foreach (var c in targets.Where(c => c.item != null && c.item != og && c.item.parts.Count == 0)) _items.Remove(c.item);
            _closed.Remove("#objects");
            _closed.Remove("o:" + og.GetHashCode());
            Select(item: og);
            ClearChecks();
            Repaint();
        }

        /// <summary>オブジェクトグループから外した部分の、単独のトグル(BlendShape は移さない)。</summary>
        Item NewSingleFor(Row r)
        {
            var item = new Item
            {
                label = r.part.gameObject.name,
                parameter = AvmpToggleBuilder.DefaultParameter(module, r.part.gameObject.name),
                defaultOn = r.part.gameObject.activeSelf,
            };
            _items.Add(item);
            return item;
        }

        void Dissolve(Item og)
        {
            foreach (var r in og.parts.ToList()) MoveRow(r, NewSingleFor(r));
            _items.Remove(og);
            if (_selItem == og) _selItem = null;
        }

        void NoToggle(List<Card> targets)
        {
            foreach (var c in targets.Where(c => c.item != null).ToList())
            {
                foreach (var r in c.item.parts.ToList()) MoveRow(r, null);
                _items.Remove(c.item);
            }
            foreach (var r in targets.Where(c => c.item == null).Select(c => c.row)) MoveRow(r, null);
        }

        /// <summary>選んでいるものの設定(スクロールの外、ウィンドウの下に出す)。</summary>
        void DrawSelection()
        {
            if (_selGroup != null && !_groups.Contains(_selGroup)) _selGroup = null;
            if (_selItem != null && !_items.Contains(_selItem)) _selItem = null;
            if (_selRow == null && _selItem == null && _selGroup == null) return;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (_selGroup != null)
                {
                    var g = _selGroup;
                    EditorGUILayout.LabelField($"排他グループ「{g}」", EditorStyles.boldLabel);
                    var renamed = EditorGUILayout.DelayedTextField("名前", g);
                    if (!string.IsNullOrEmpty(renamed)) RenameGroup(g, renamed);
                    var members = Included().Where(i => i.group == _selGroup).ToList();
                    var names = new[] { "なし(全て非表示)" }.Concat(members.Select(i => i.label)).ToArray();
                    var current = members.FindIndex(i => i.defaultOn) + 1;
                    var next = EditorGUILayout.Popup("最初に表示する項目", current, names);
                    if (next != current) for (var k = 0; k < members.Count; k++) members[k].defaultOn = k == next - 1;
                    return;
                }
                if (_selItem == null && _selRow.item == null)
                {
                    EditorGUILayout.LabelField(_selRow.part.gameObject.name, EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(_selRow.Direct ? "最初から出し入れできる部分です。" : "この部分は、トグルを作りません。右クリックの「トグルを作る」で作れます。", EditorStyles.wordWrappedMiniLabel);
                    return;
                }
                var item = _selItem ?? _selRow.item;
                EditorGUILayout.LabelField(item.isObjectGroup ? $"オブジェクトグループ: {string.Join(", ", item.parts.Select(r => r.part.gameObject.name))}" : item.parts.FirstOrDefault()?.part.gameObject.name ?? "", EditorStyles.boldLabel);
                item.label = EditorGUILayout.TextField(item.isObjectGroup ? "名前(Menu の項目名)" : "Menu の項目名", item.label);
                var grouped = !string.IsNullOrEmpty(item.group);
                if (grouped)
                {
                    EditorGUILayout.LabelField("排他グループ", item.group);
                    item.defaultOn = EditorGUILayout.Toggle("最初に表示する項目", item.defaultOn);
                    if (item.defaultOn) foreach (var o in _items.Where(o => o != item && o.group == item.group)) o.defaultOn = false;
                }
                else
                {
                    item.defaultOn = EditorGUILayout.Toggle("最初は表示", item.defaultOn);
                    item.parameter = EditorGUILayout.TextField("パラメータ", item.parameter);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    item.saved = EditorGUILayout.ToggleLeft("Saved", item.saved, GUILayout.Width(90));
                    if (!grouped) item.synced = EditorGUILayout.ToggleLeft("Synced", item.synced, GUILayout.Width(90));
                }
                DrawIconField(item);
            }
        }

        /// <summary>下書きのトグル(保存する形)。</summary>
        List<AvmpGeneratedToggle> Draft() => Included().Select(i => new AvmpGeneratedToggle
        {
            partPath = i.parts[0].part.partPath,
            extraParts = i.parts.Skip(1).Select(r => r.part.partPath).ToList(),
            label = i.label,
            parameter = i.parameter,
            defaultOn = i.defaultOn,
            saved = i.saved,
            synced = string.IsNullOrEmpty(i.group) ? i.synced : true,
            group = i.group ?? "",
            menuPath = _menuPath ?? "",
            shapes = i.shapes.Select(Clone).ToList(),
            icon = i.icon,
            autoIcon = i.autoIcon,
        }).ToList();

        /// <summary>このトグルが使う同期ビット数と、排他グループの詰め方。</summary>
        void DrawBits()
        {
            var draft = AvmpTogglePacking.ActiveToggles(family, module, Variant, Draft());
            var single = draft.Count(t => string.IsNullOrEmpty(t.group) && t.synced);
            var groups = AvmpTogglePacking.Groups(module, draft);
            var packs = AvmpTogglePacking.Pack(module, groups, _packMode);
            var packed = packs.Sum(p => p.SyncedBits);
            var lines = new List<string> { $"このトグルの同期ビット数: {single + packed} bit(単独のトグル {single} + 排他グループ {packed})" };
            foreach (var g in groups.Where(g => g.members.Count(m => m.defaultOn) > 1))
                lines.Add($"「{g.name}」は「最初に表示する項目」が複数あります。最初の 1 つだけを表示します。");
            var v = Variant;
            if (v != null)
            {
                var old = OldBits(v);
                var bits = AvmpValidator.EstimateSyncedBits(family, v) - old + single + packed;
                lines.Add($"scene の合計: {bits} / {AvmpValidator.MaxSyncedBits}");
                EditorGUILayout.Space(4);
                AvmpGui.Callout(bits > AvmpValidator.MaxSyncedBits ? AvmpCalloutKind.Caution : AvmpCalloutKind.Note, string.Join("\n", lines));
                return;
            }
            EditorGUILayout.Space(4);
            AvmpGui.Callout(AvmpCalloutKind.Note, string.Join("\n", lines));
        }

        // ======================= 3. 詰め方 =======================

        void DrawCompress()
        {
            Heading("ステップ 5 / 7  詰め方", "排他グループを同期するしかたを選びます。どちらも、Menu では同期しない int を操作し、FX が同期するパラメータに変換します。");
            var groups = AvmpTogglePacking.Groups(module, Draft());
            if (groups.Count == 0)
            {
                AvmpGui.Callout(AvmpCalloutKind.Note, "排他グループがないので、選ぶものはありません。そのまま次へ進んでください。");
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
            var draft = AvmpTogglePacking.ActiveToggles(family, module, Variant, Draft());
            var mine = draft.Count(t => string.IsNullOrEmpty(t.group) && t.synced)
                       + AvmpTogglePacking.Pack(module, AvmpTogglePacking.Groups(module, draft), mode).Sum(p => p.SyncedBits);
            var v = Variant;
            if (v == null) return $"{mine} bit";
            var old = OldBits(v);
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
            Heading("ステップ 6 / 7  Shrink",
                "部分を表示している間に書き込む BlendShape(素体の Shrink など)を選びます。候補は、衣装の MA Shape Changer が書き込んでいるものです。");
            var rows = Included().ToList();
            if (rows.Count == 0) EditorGUILayout.LabelField("(トグルを作る部分がありません)", EditorStyles.miniLabel);
            foreach (var r in rows)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(r.label, EditorStyles.boldLabel);
                    var members = r.parts;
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
            Heading("ステップ 7 / 7  置き場所", "トグルを入れる Menu の階層を決めます。無い Sub Menu はビルド時に作ります。");
            _menuPath = EditorGUILayout.TextField("Menu の階層", _menuPath);
            EditorGUILayout.LabelField("Sub Menu の名前を / で区切ります。空欄ならルートに入れます。", EditorStyles.miniLabel);
            EditorGUILayout.Space(6);
            AvmpGui.SubHeading("作るトグル");
            var rows = Included().ToList();
            if (rows.Count == 0) EditorGUILayout.LabelField("(ありません。保存すると、ウィザードで作ったトグルを全て消します)", EditorStyles.miniLabel);
            foreach (var r in rows)
            {
                var shapes = r.shapes.Count > 0 ? $" / Shrink: {string.Join(", ", r.shapes.Select(s => s.shapeName))}" : "";
                if (!string.IsNullOrEmpty(r.group)) shapes += $" / 排他グループ「{r.group}」";
                if (r.isObjectGroup) shapes += $" / {string.Join(", ", r.parts.Select(f => f.part.gameObject.name))}";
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
            if (rows.Any(r => (r.group ?? "").Contains("/"))) return "排他グループの名前に / は使えません。";
            var dup = singles.GroupBy(r => r.parameter).FirstOrDefault(g => g.Count() > 1);
            if (dup != null) return $"パラメータ「{dup.Key}」が重複しています。";
            if (!string.IsNullOrEmpty(_menuPath) && _menuPath.Split('/').Any(string.IsNullOrEmpty)) return "Menu の階層に空の名前があります。";
            return null;
        }

        /// <summary>下書きを Module に保存する(Undo 対応)。</summary>
        public void Save()
        {
            Undo.RecordObject(module, "AVMP: 衣装メニュー");
            Undo.RecordObject(family, "AVMP: 衣装メニュー");
            MakeAutoIcons();
            var draft = Draft();
            // 消した・まとめたトグル(と使わなくなった Sub Menu)は、前回のビルドのメニューからも忘れる
            AvmpMenuOrderModel.ForgetBuiltItems(family, Gone(module.toggles, draft));
            module.toggles = draft;
            module.togglePackMode = _packMode;
            EditorUtility.SetDirty(module);
            AssetDatabase.SaveAssets();
        }

        /// <summary>アイコンの欄。空なら、保存のときに部分の画像から作るものを小さく見せる。</summary>
        void DrawIconField(Item item)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                item.icon = (Texture2D)EditorGUILayout.ObjectField("アイコン", item.icon, typeof(Texture2D), false, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                var shown = item.icon != null ? item.icon : item.autoIcon != null ? item.autoIcon : AvmpPartThumbnail.Get(item.parts.Select(r => r.part.gameObject), 64);
                var rect = GUILayoutUtility.GetRect(36, 36, GUILayout.Width(36), GUILayout.Height(36));
                if (shown != null) GUI.DrawTexture(rect, shown, ScaleMode.ScaleToFit);
            }
            if (item.icon == null)
                EditorGUILayout.LabelField("空欄なら、保存するときに部分の画像からアイコンを作ります。", EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>撮影用: 保存せずにアイコンだけ作る。</summary>
        public void MakeIconsForShot() => MakeAutoIcons();

        /// <summary>アイコンを選んでいない項目に、部分の画像からアイコンを作る(Assets/AVMPscenes/Icons/{Module}/)。</summary>
        void MakeAutoIcons()
        {
            var folder = $"{AvmpEditSceneGenerator.DefaultFolder}/Icons/{FileName(module.name)}";
            foreach (var item in Included())
            {
                if (item.icon != null) continue;
                var key = string.Join("|", item.parts.Select(r => r.part.partPath));
                var path = $"{folder}/{FileName(item.label)}_{(uint)key.GetHashCode():x8}.png";
                var made = AvmpPartThumbnail.SaveIcon(item.parts.Select(r => r.part.gameObject), path);
                if (made == null) continue;
                // 前に作ったアイコン(名前や部分を変えて場所が変わった物)は消す
                var old = item.autoIcon != null ? AssetDatabase.GetAssetPath(item.autoIcon) : null;
                if (!string.IsNullOrEmpty(old) && old != path && old.StartsWith(folder + "/")) AssetDatabase.DeleteAsset(old);
                item.autoIcon = made;
            }
        }

        static string FileName(string name)
        {
            var s = string.IsNullOrEmpty(name) ? "item" : name;
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace('/', '_');
        }

        /// <summary>保存してあるトグルが、この scene で使う同期ビット数(scene の合計から引いて、作り中のものに置き換える)。</summary>
        int OldBits(AvmpVariant v)
        {
            var active = AvmpTogglePacking.ActiveToggles(family, module, v);
            return active.Count(t => string.IsNullOrEmpty(t.group) && t.synced && !string.IsNullOrEmpty(t.parameter))
                   + AvmpTogglePacking.Pack(module, AvmpTogglePacking.Groups(module, active)).Sum(p => p.SyncedBits);
        }

        /// <summary>前のトグルにあって、新しいトグルに無い Menu の項目(項目名と、作っていた Sub Menu)。</summary>
        static IEnumerable<(string path, string name)> Gone(List<AvmpGeneratedToggle> before, List<AvmpGeneratedToggle> after)
        {
            var now = new HashSet<(string, string)>();
            foreach (var t in after)
            {
                var path = t.menuPath ?? "";
                now.Add((path, t.label));
                var parts = path.Split(new[] { '/' }, System.StringSplitOptions.RemoveEmptyEntries);
                for (var i = 0; i < parts.Length; i++) now.Add((string.Join("/", parts.Take(i)), parts[i]));
            }
            foreach (var t in before)
            {
                var path = t.menuPath ?? "";
                if (!now.Contains((path, t.label))) yield return (path, t.label);
                var parts = path.Split(new[] { '/' }, System.StringSplitOptions.RemoveEmptyEntries);
                for (var i = 0; i < parts.Length; i++)
                    if (!now.Contains((string.Join("/", parts.Take(i)), parts[i]))) yield return (string.Join("/", parts.Take(i)), parts[i]);
            }
        }

        // ======================= 5. 完了 =======================

        void DrawDone()
        {
            Heading("完了", $"「{module.name}」にトグルを {module.toggles.Count} 個保存しました。");
            AvmpGui.Callout(AvmpCalloutKind.Note, "ビルド時に MA のトグルとして追加します。scene と Prefab は変更していません。");
            EditorGUILayout.Space(8);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("続けて、Menu の並び順を整理しますか？", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("作ったトグルは、もう scene の詳細の「Menu の並び」に出ています。ドラッグで並び順や入れる Menu を変更できます。", EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(Variant == null))
                    {
                        if (GUILayout.Button("Menu の並びを開く", GUILayout.Width(160), GUILayout.Height(24)))
                        {
                            OpenMenuOrder();
                            Close();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }

        /// <summary>scene の詳細を開いて、「Menu の並び」までスクロールする。</summary>
        public void OpenMenuOrder()
        {
            var w = Windows.AvmpWindow.OpenDetail(family, Windows.AvmpWindow.DetailKind.Scene, null, variantId);
            w.scrollToMenuOrder = true;
            w.Repaint();
        }

        void DrawNavigation()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                if (step != Step.Current && step != Step.Done && GUILayout.Button("戻る", GUILayout.Width(100), GUILayout.Height(26))) { step--; ClearChecks(); }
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
                else if (GUILayout.Button("次へ", GUILayout.Width(120), GUILayout.Height(26))) { step++; ClearChecks(); }
            }
        }
    }
}
