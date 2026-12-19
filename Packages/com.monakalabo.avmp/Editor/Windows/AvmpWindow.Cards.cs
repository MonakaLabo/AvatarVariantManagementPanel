using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// メイン画面(v0.8): 左に「共通部分」と scene のカード、右に Module のカード。
    /// 左で選んだカードに入れる Module を、右のカードのクリックで切り替える(青 = 入れる / 灰色 = 入れない)。
    /// </summary>
    public partial class AvmpWindow
    {
        /// <summary>左ペインで「共通部分」のカードを選んでいるか(false なら selectedVariantId の scene)。</summary>
        public bool commonSelected = true;
        /// <summary>右ペインの「共通 Module」「scene 別 Module」の見出しを開いているか。</summary>
        public bool commonSectionOpen = true, sceneSectionOpen = true;
        /// <summary>右ペインの検索・絞り込み・並べ替え。</summary>
        public AvmpCardQuery cardQuery = new AvmpCardQuery();
        /// <summary>条件を通したカード(Layout のときだけ作り直す。キー入力の途中で並ぶ数が変わらないように)</summary>
        List<AvmpModuleInfo> _shownInfos = new List<AvmpModuleInfo>();
        /// <summary>
        /// カードを並べるときに使う状態(共通か・入っているか)。左で選ぶカードを変えたときだけ取り直す。
        /// クリックで入れ外ししても、カードはその場に残り色だけ変わる(ダブルクリックできるように)。
        /// </summary>
        readonly Dictionary<AvatarModule, (bool common, bool included)> _layoutState = new Dictionary<AvatarModule, (bool, bool)>();
        string _layoutKey;

        static readonly string[] SortLabels = { "並び: 登録順", "並び: 名前", "並び: bits", "並び: 参照数", "並び: 有効順" };

        static readonly Color IncludedCard = new Color(0.22f, 0.48f, 0.92f, 0.55f);
        static readonly Color IncludedBorder = new Color(0.35f, 0.6f, 1f, 0.95f);
        // 共通部分に入っている Module(scene のカードを選んでいるときも)
        static readonly Color FromCommonCard = new Color(0.95f, 0.55f, 0.12f, 0.55f);
        static readonly Color FromCommonBorder = new Color(1f, 0.68f, 0.25f, 0.95f);
        static readonly Color SelectedBorder = new Color(1f, 1f, 1f, 0.8f);
        static readonly Color Divider = new Color(0.5f, 0.5f, 0.5f, 0.8f);
        static readonly Color Red = new Color(1f, 0.35f, 0.35f);
        static readonly Color EditSceneStale = new Color(1f, 0.7f, 0.25f);
        // 子 Module のカードの左端の印
        static readonly Color ChildLine = new Color(0.85f, 0.85f, 0.85f, 0.9f);

        const float LineH = 16;
        const float ModuleCardW = 220;
        const float CardGap = 6;

        Vector2 _scrollCardsLeft, _scrollCardsRight;
        /// <summary>カードの情報(Layout のときだけ作り直し、Repaint では使い回す)</summary>
        List<AvmpModuleInfo> _cardInfos = new List<AvmpModuleInfo>();
        readonly Dictionary<AvmpVariant, (int total, int individual)> _sceneBits = new Dictionary<AvmpVariant, (int, int)>();
        /// <summary>編集用 scene の再生成が必要な scene(Layout のときだけ作り直す)</summary>
        readonly HashSet<AvmpVariant> _needsRegenerate = new HashSet<AvmpVariant>();
        int _commonBits;
        bool _pickerOpen;
        /// <summary>「既存の Module アセットを追加…」の Object Picker を見分ける番号(ほかの欄と重ならない値)</summary>
        const int ModulePickerId = 0x41564D50;
        readonly HashSet<AvatarModule> _refsOpen = new HashSet<AvatarModule>();
        /// <summary>子 Module のカードを開いている親の Module。</summary>
        public readonly HashSet<AvatarModule> partsOpen = new HashSet<AvatarModule>();

        /// <summary>左で選んでいるカードの scene(共通部分なら null)。</summary>
        AvmpVariant CardTarget => commonSelected ? null : SelectedVariant;

        void DrawCards()
        {
            if (!commonSelected && SelectedVariant == null) commonSelected = true;
            if (Event.current.type == EventType.Layout)
            {
                RebuildCardInfo();
                // 選択中の scene のアバター(開いているときだけ。Menu の階層・Layer のパスの確認に使う)
                _avatar = CardTarget != null ? AvmpBlueprint.FindLoadedAvatar(family, CardTarget) : null;
            }

            var leftW = Mathf.Clamp(position.width * 0.26f, 190, 270);
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(leftW))) DrawTargetCards();
                GUILayout.Space(4);
                using (new EditorGUILayout.VerticalScope()) DrawModuleCards(position.width - leftW - 12);
            }
        }

        void RebuildCardInfo()
        {
            _cardInfos = AvmpModuleInfo.BuildAll(family);
            _commonBits = AvmpValidator.CountCommonSyncedBits(family);
            _sceneBits.Clear();
            foreach (var v in family.variants)
            {
                _sceneBits[v] = AvmpValidator.CountSceneBits(family, v);
            }
            _needsRegenerate.Clear();
            foreach (var v in family.variants)
            {
                if (EditScene.AvmpEditSceneGenerator.NeedsRegenerate(family, v)) _needsRegenerate.Add(v);
            }
        }

        // ===================== 左: 共通部分と scene =====================

        void DrawTargetCards()
        {
            _scrollCardsLeft = EditorGUILayout.BeginScrollView(_scrollCardsLeft);

            // 共通部分(常に一番上)
            var rect = CardRect(4);
            DrawCardBg(rect, commonSelected);
            var x = rect.x + 8;
            var w = rect.width - 14;
            GUI.Label(new Rect(x, rect.y + 4, w, LineH), "共通部分", EditorStyles.boldLabel);
            BitsLabel(new Rect(x, rect.y + 4 + LineH, w, LineH), _commonBits, null);
            GUI.Label(new Rect(x, rect.y + 4 + LineH * 2, w, LineH), new GUIContent(BaseSummary(), BaseTooltip()), EditorStyles.miniLabel);
            if (Clicked(rect))
            {
                commonSelected = true;
                OnTargetClicked();
            }

            // 水平線で区切る
            GUILayout.Space(4);
            var line = GUILayoutUtility.GetRect(0, 2, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(line, Divider);
            GUILayout.Space(6);

            foreach (var v in family.variants.ToList())
            {
                var r = CardRect(4);
                var selected = !commonSelected && v.id == selectedVariantId;
                DrawCardBg(r, selected);
                GUI.Label(new Rect(x, r.y + 4, w, LineH), new GUIContent(SceneName(v), Label(v)), EditorStyles.boldLabel);
                _sceneBits.TryGetValue(v, out var bits);
                BitsLabel(new Rect(x, r.y + 4 + LineH, w, LineH), bits.total, bits.individual, v);
                var duplicate = !string.IsNullOrEmpty(v.knownBlueprintId) && family.variants.Count(o => o.knownBlueprintId == v.knownBlueprintId) > 1;
                var bpStyle = new GUIStyle(EditorStyles.miniLabel);
                if (duplicate) bpStyle.normal.textColor = Red;
                var bp = string.IsNullOrEmpty(v.blueprintCheckedAt) ? "Blueprint ID: 未確認"
                    : string.IsNullOrEmpty(v.knownBlueprintId) ? "Blueprint ID: 未割り当て"
                    : (duplicate ? "重複: " : "Blueprint ID: ") + v.knownBlueprintId;
                GUI.Label(new Rect(x, r.y + 4 + LineH * 2, w, LineH), new GUIContent(bp, string.IsNullOrEmpty(v.knownBlueprintId) ? "右クリック →「Blueprint ID を確認」" : v.knownBlueprintId), bpStyle);
                // 編集用 scene の状態
                var regen = _needsRegenerate.Contains(v);
                var esStyle = new GUIStyle(EditorStyles.miniLabel);
                if (regen) esStyle.normal.textColor = EditSceneStale;
                var es = !v.HasEditScene ? new GUIContent("編集用 scene: 未生成", "左下の「編集用 scene を生成…」で生成します")
                    : regen ? new GUIContent("⟳ 再生成が必要です", "Module の有効化設定を変更したので、編集用 scene に反映してください(左下の「再生成…」)")
                    : new GUIContent($"編集用 scene: {v.generatedAt}", "編集用 scene を最後に(再)生成した日時");
                GUI.Label(new Rect(x, r.y + 4 + LineH * 3, w, LineH), es, esStyle);

                if (Event.current.type == EventType.ContextClick && r.Contains(Event.current.mousePosition))
                {
                    SceneCardMenu(v);
                    Event.current.Use();
                }
                if (Clicked(r))
                {
                    commonSelected = false;
                    selectedVariantId = v.id;
                    OnTargetClicked();
                }
            }
            if (family.variants.Count == 0)
            {
                AvmpGui.Paragraph("scene がありません。下の欄で scene ファイルを指定して追加してください。");
            }
            DrawAddScene();
            DrawGenerateButton();
            EditorGUILayout.EndScrollView();
        }

        /// <summary>編集用 scene の生成・再生成のウィザードを開くボタン。</summary>
        void DrawGenerateButton()
        {
            if (family.variants.Count == 0) return;
            EditorGUILayout.Space(4);
            var notYet = family.variants.Count(v => !v.HasEditScene);
            var label = notYet > 0 ? new GUIContent($"編集用 scene を生成…({notYet})", "scene をコピーして編集用 scene を作成し、有効な Module を配置します")
                : _needsRegenerate.Count > 0 ? new GUIContent($"再生成…({_needsRegenerate.Count})", "Module の有効化設定を、編集用 scene に反映します")
                : new GUIContent("再生成…", "編集用 scene は設定通りです。押すと内容を確認できます。");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(label, GUILayout.Height(24)))
                {
                    EditScene.AvmpGenerateWindow.Open(family);
                    GUIUtility.ExitGUI();
                }
                using (new EditorGUI.DisabledScope(family.history == null))
                {
                    if (GUILayout.Button(new GUIContent("履歴…", "(再)生成の記録を確認し、ある時点にロールバックする"), GUILayout.Width(56), GUILayout.Height(24)))
                    {
                        EditScene.AvmpHistoryWindow.Open(family);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            using (new EditorGUI.DisabledScope(!family.variants.Any(v => v.HasEditScene)))
            {
                if (GUILayout.Button(new GUIContent("全ての scene をアップロード…", "編集用 scene のアバターを、順にビルドしてアップロードする"), GUILayout.Height(24)))
                {
                    Upload.AvmpUploadWindow.Open(family);
                    GUIUtility.ExitGUI();
                }
            }
        }

        /// <summary>scene を Family に追加する欄(scene ファイルを入れると追加)。</summary>
        void DrawAddScene()
        {
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            using (new LabelWidthScope(70))
            {
                _newScene = EditorGUILayout.ObjectField(new GUIContent("+ scene", "scene ファイルを入れると、この Family に追加します"), null, typeof(SceneAsset), false);
                if (GUILayout.Button(new GUIContent("新規…", "アバターの Prefab だけを置いた scene を作り、Family に追加して編集用 scene を作ります"), GUILayout.Width(52)))
                {
                    EditScene.AvmpNewSceneWindow.Open(family);
                    GUIUtility.ExitGUI();
                }
            }
            if (_newScene == null) return;
            if (family.variants.Any(v => v.sceneHint == _newScene))
            {
                _message = $"scene「{_newScene.name}」は既に追加されています。";
            }
            else
            {
                var v = AvmpEdit.AddVariant(family, _newScene);
                commonSelected = false;
                selectedVariantId = v.id;
                _message = $"scene「{Label(v)}」を追加しました。カードをダブルクリックし、「AVMP Variant を付ける」で scene のアバターに Component を追加してください。";
            }
            _newScene = null;
            GUIUtility.ExitGUI();
        }

        /// <summary>左のカードを選んだ。ダブルクリックなら詳細ウィンドウを開く。</summary>
        void OnTargetClicked()
        {
            // 同じカードをクリックし直したときも、並びを新しい状態にする
            RefreshCardLayout();
            GUI.FocusControl(null);
            if (Event.current.clickCount == 2) OpenTargetDetail();
        }

        static Rect CardRect(int lines)
        {
            var r = GUILayoutUtility.GetRect(0, 8 + LineH * lines + 6, GUILayout.ExpandWidth(true));
            r.height -= 6;
            return r;
        }

        static void DrawCardBg(Rect r, bool selected)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(r, selected ? SelectedCard : CardBg);
            if (selected) DrawBorder(r, SelectedBorder);
        }

        /// <summary>
        /// 同期 bit 数の表示。scene(v あり)は目安として出す: まだビルドしていなければ「最低」(AVMP が数えた分)、
        /// ビルドしていれば「推定」(AVMP が数えた分 + 前回のビルドで数えきれなかった分)。
        /// </summary>
        static void BitsLabel(Rect r, int bits, int? individual, AvmpVariant v = null)
        {
            var style = new GUIStyle(EditorStyles.label);
            var shown = v != null ? AvmpValidator.EstimateSyncedBits(bits, v) : bits;
            if (shown > AvmpValidator.MaxSyncedBits) style.normal.textColor = Red;
            var prefix = v == null ? "Parameters: " : v.UncountedBits.HasValue ? "推定 " : "最低 ";
            var text = $"{prefix}{shown} / {AvmpValidator.MaxSyncedBits} bits";
            if (individual.HasValue) text += $"(うち個別 {individual.Value})";
            // 入りきらないときは短く
            if (style.CalcSize(new GUIContent(text)).x > r.width)
            {
                text = $"{(v == null ? "" : prefix)}{shown} / {AvmpValidator.MaxSyncedBits}" + (individual.HasValue ? $"(個別 {individual.Value})" : "");
            }
            // 「推定」「最低」の意味や内訳は、詳細ウィンドウのツールチップとマニュアル(SyncedBits)に書く
            GUI.Label(r, new GUIContent(text, "同期する Parameter の bit 数。256 を超えるとアップロードできません。"), style);
        }

        static string SceneName(AvmpVariant v) => v.sceneHint != null ? v.sceneHint.name : Label(v);

        string BaseSummary()
        {
            if (family.baseMode == AvmpBaseMode.UseDescriptor) return "Base: 各 scene の Descriptor のまま";
            var names = new[] { family.baseFx, (Object)family.baseMenu, family.baseParameters }.Where(o => o != null).Select(o => o.name).ToList();
            return names.Count == 0 ? "Base: 未設定" : "Base: " + string.Join(" / ", names);
        }

        string BaseTooltip() =>
            $"FX: {(family.baseFx ? family.baseFx.name : "-")}\nMenu: {(family.baseMenu ? family.baseMenu.name : "-")}\nParameters: {(family.baseParameters ? family.baseParameters.name : "-")}";

        /// <summary>左クリック(1回目)でカードを選ぶ。</summary>
        static bool Clicked(Rect r)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !r.Contains(e.mousePosition)) return false;
            e.Use();
            return true;
        }

        // ===================== 右: Module のカード =====================

        void DrawModuleCards(float width)
        {
            var target = CardTarget;
            using (new EditorGUILayout.HorizontalScope())
            {
                Text(target == null ? "共通部分で有効化する Module(全 scene で有効になります)" : $"「{SceneName(target)}」で有効化する Module", EditorStyles.boldLabel);
                AvmpManual.Button(AvmpManual.Terms);
            }
            Text(target == null
                ? "クリックで 有効 / 無効 を切替。ダブルクリックで詳細を表示します。"
                : "橙 / 青 = 共通部分 / scene 個別で有効な Module、灰色 = 無効な Module。クリックで切替、ダブルクリックで詳細を表示します。", EditorStyles.miniLabel);

            DrawCardToolbar(target);
            DrawPrefabDropZones(target);
            HandleModulePicker();
            if (Event.current.type == EventType.Layout)
            {
                UpdateLayoutState(target);
                _shownInfos = cardQuery.Apply(family, target, _cardInfos, m => LayoutState(m).included);
            }

            _scrollCardsRight = EditorGUILayout.BeginScrollView(_scrollCardsRight);
            if (_cardInfos.Count == 0)
            {
                AvmpGui.Paragraph("Module がありません。「+ Module」で作成するか、既存のプロジェクトなら「統合…」で作成できます。");
            }
            else if (_shownInfos.Count == 0)
            {
                AvmpGui.Paragraph("条件に合う Module がありません。");
            }

            // 共通 Module と scene 別 Module に分けて、それぞれ折りたためるようにする
            // 子 Module は親のカードの後ろに並べる(親を開いているときだけ。検索・絞り込み中は普通に並べる)
            var commons = Nest(_shownInfos.Where(i => LayoutState(i.module).common && !NestedChild(i.module)).ToList());
            var others = Nest(_shownInfos.Where(i => !LayoutState(i.module).common && !NestedChild(i.module)).ToList());
            if (commons.Count > 0)
            {
                var label = target == null ? $"共通 Module({commons.Count})"
                    : $"共通 Module({commons.Count(i => AvmpEdit.IsIncluded(family, target, i.module))}/{commons.Count})";
                if (SectionHeader(ref commonSectionOpen, label, "共通部分で有効な Module。標準で全 scene で有効になり、個別で無効化できます"))
                {
                    DrawCardGrid(commons, width, target);
                }
            }
            if (others.Count > 0)
            {
                var label = target == null ? $"scene 別 Module({others.Count})"
                    : $"scene 別 Module({others.Count(i => AvmpEdit.IsIncluded(family, target, i.module))}/{others.Count})";
                if (SectionHeader(ref sceneSectionOpen, label, "共通部分で有効ではない Module。scene 毎に有効化します"))
                {
                    DrawCardGrid(others, width, target);
                }
            }
            EditorGUILayout.EndScrollView();
            HandleModuleDrop(GUILayoutUtility.GetLastRect());
        }

        /// <summary>親のカードの後ろに並べる子 Module か。</summary>
        bool NestedChild(AvatarModule m) =>
            !cardQuery.IsFiltering && m.parent != null && _cardInfos.Any(i => i.module == m.parent);

        /// <summary>開いている親のカードの後ろに、子 Module のカードを足す。</summary>
        List<AvmpModuleInfo> Nest(List<AvmpModuleInfo> infos)
        {
            if (cardQuery.IsFiltering) return infos;
            var list = new List<AvmpModuleInfo>();
            foreach (var info in infos)
            {
                list.Add(info);
                if (partsOpen.Contains(info.module)) list.AddRange(_cardInfos.Where(i => i.module.parent == info.module));
            }
            return list;
        }

        /// <summary>子 Module の数(カードの情報から)。</summary>
        int ChildCount(AvatarModule m) => _cardInfos.Count(i => i.module.parent == m);

        /// <summary>テスト用: いま右ペインにカードを並べている Module(見出しを開いている分)。</summary>
        public List<AvatarModule> ShownCardModules()
        {
            var list = new List<AvatarModule>();
            if (commonSectionOpen) list.AddRange(Nest(_shownInfos.Where(i => LayoutState(i.module).common && !NestedChild(i.module)).ToList()).Select(i => i.module));
            if (sceneSectionOpen) list.AddRange(Nest(_shownInfos.Where(i => !LayoutState(i.module).common && !NestedChild(i.module)).ToList()).Select(i => i.module));
            return list;
        }

        /// <summary>「既存の Module アセットを追加…」で選んだもの(ライブラリに入れる。入れ外しはカードで)。</summary>
        void HandleModulePicker()
        {
            var e = Event.current;
            if (!_pickerOpen || e.type != EventType.ExecuteCommand || e.commandName != "ObjectSelectorClosed") return;
            if (EditorGUIUtility.GetObjectPickerControlID() != ModulePickerId) return;
            _pickerOpen = false;
            if (EditorGUIUtility.GetObjectPickerObject() is AvatarModule m) AddExistingModules(new[] { m });
            e.Use();
        }

        /// <summary>撮影用: ドラッグしているものとして扱う Prefab(null なら実際のドラッグ)。</summary>
        public static List<GameObject> ShotDraggedPrefabs;

        /// <summary>ドラッグしている、Project の Prefab(無ければ空)。</summary>
        static List<GameObject> DraggedPrefabs() =>
            ShotDraggedPrefabs != null ? ShotDraggedPrefabs : (DragAndDrop.objectReferences ?? new UnityEngine.Object[0]).OfType<GameObject>().Where(g => EditorUtility.IsPersistent(g)).ToList();

        /// <summary>
        /// Prefab をドラッグしている間だけ、落とし先(共通部分 / この scene / ライブラリ)を出す。
        /// 落とすと Prefab から Module を作り、その場所で有効にする。
        /// </summary>
        void DrawPrefabDropZones(AvmpVariant target)
        {
            var prefabs = DraggedPrefabs();
            if (prefabs.Count == 0 || DragAndDrop.objectReferences.OfType<AvatarModule>().Any()) return;
            var zones = new List<(string label, AvmpVariant variant, bool enable)> { ("共通部分で有効化", null, true) };
            if (target != null) zones.Add(($"「{SceneName(target)}」で有効化", target, true));
            zones.Add(("ライブラリに追加(無効のまま)", null, false));

            Text("ドロップすると、Prefab から Module を作ります", EditorStyles.miniBoldLabel);
            var row = GUILayoutUtility.GetRect(0, 40, GUILayout.ExpandWidth(true));
            var w = (row.width - CardGap * (zones.Count - 1)) / zones.Count;
            var e = Event.current;
            for (var i = 0; i < zones.Count; i++)
            {
                var r = new Rect(row.x + i * (w + CardGap), row.y, w, row.height);
                var hover = r.Contains(e.mousePosition);
                if (e.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(r, hover ? (zones[i].variant == null && zones[i].enable ? FromCommonCard : IncludedCard) : CardBg);
                    DrawBorder(r, zones[i].variant == null && zones[i].enable ? FromCommonBorder : zones[i].enable ? IncludedBorder : Color.gray);
                    GUI.Label(r, zones[i].label, new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter });
                }
                if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && hover)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (e.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        CreateModulesFromPrefabs(prefabs, zones[i].variant, zones[i].enable, zones[i].label);
                    }
                    e.Use();
                }
            }
            if (e.type == EventType.DragUpdated) Repaint();
            EditorGUILayout.Space(4);
        }

        void CreateModulesFromPrefabs(List<GameObject> prefabs, AvmpVariant variant, bool enable, string where)
        {
            var made = new List<string>();
            var problems = new List<string>();
            foreach (var p in prefabs)
            {
                var problem = AvmpEdit.PrefabProblem(p);
                if (problem != null)
                {
                    problems.Add(problem);
                    continue;
                }
                made.Add(AvmpEdit.CreateModuleFromPrefab(family, p, variant, enable).name);
            }
            if (problems.Count > 0) EditorUtility.DisplayDialog("AVMP", string.Join("\n\n", problems), "OK");
            if (made.Count > 0)
            {
                _message = $"Module {string.Join(", ", made)} を作りました({where})。"
                    + (enable && family.variants.Any(v => v.HasEditScene) ? "「再生成…」で編集用 scene に配置します。" : "");
            }
            RefreshCardLayout();
            Repaint();
        }

        /// <summary>Module アセットを右ペインにドラッグして追加する。</summary>
        void HandleModuleDrop(Rect area)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !area.Contains(e.mousePosition)) return;
            var modules = DragAndDrop.objectReferences.OfType<AvatarModule>().ToArray();
            if (modules.Length == 0) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                AddExistingModules(modules);
            }
            e.Use();
        }

        void AddExistingModules(IEnumerable<AvatarModule> modules)
        {
            var added = new List<string>();
            foreach (var m in modules)
            {
                if (family.AllModules().Contains(m)) continue;
                AvmpEdit.AddToLibrary(family, m);
                added.Add(m.name);
            }
            _message = added.Count == 0 ? "その Module は既に有効です。"
                : $"Module {string.Join(", ", added)} を追加しました。まだどの scene でも有効になっていません。";
            Repaint();
        }

        /// <summary>左で選ぶカード(または Family)が変わったら、並べるための状態を取り直す。</summary>
        void UpdateLayoutState(AvmpVariant target)
        {
            var key = $"{family.GetInstanceID()}/{(target == null ? "common" : target.id)}";
            if (key == _layoutKey) return;
            _layoutKey = key;
            _layoutState.Clear();
        }

        /// <summary>並べるための状態。まだ覚えていない Module(新しく追加したもの)は今の状態で覚える。</summary>
        (bool common, bool included) LayoutState(AvatarModule m)
        {
            if (!_layoutState.TryGetValue(m, out var s))
            {
                s = (family.commonModules.Contains(m), AvmpEdit.IsIncluded(family, CardTarget, m));
                _layoutState[m] = s;
            }
            return s;
        }

        /// <summary>テスト用: いま共通 Module の見出しに並べているか。</summary>
        public bool ShownInCommonSection(AvatarModule m) => _shownInfos.Any(i => i.module == m && LayoutState(m).common);

        /// <summary>テスト用: 並びを取り直す(左で別のカードを選んで戻ったのと同じ)。</summary>
        public void RefreshCardLayout() => _layoutKey = null;

        void DrawCardToolbar(AvmpVariant target)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                cardQuery.search = GUILayout.TextField(cardQuery.search ?? "", EditorStyles.toolbarSearchField, GUILayout.MinWidth(80), GUILayout.MaxWidth(240));
                cardQuery.sort = (AvmpCardSort)EditorGUILayout.Popup((int)cardQuery.sort, SortLabels, EditorStyles.toolbarPopup, GUILayout.Width(120));
                // 検索以外の絞り込みをしているときは印を付ける
                var narrowed = cardQuery.inclusion != AvmpCardInclusion.All || cardQuery.needPrefab || cardQuery.needMenu || cardQuery.needFx || !string.IsNullOrEmpty(cardQuery.tag);
                var filterLabel = narrowed ? "絞り込み ●" : "絞り込み";
                var fr = GUILayoutUtility.GetRect(new GUIContent(filterLabel), EditorStyles.toolbarDropDown, GUILayout.Width(84));
                if (GUI.Button(fr, filterLabel, EditorStyles.toolbarDropDown)) FilterMenu().DropDown(fr);
                if (cardQuery.IsFiltering && GUILayout.Button(new GUIContent("解除", "検索と絞り込みを解除して、全て表示"), EditorStyles.toolbarButton, GUILayout.Width(40)))
                {
                    cardQuery.ClearFilter();
                    GUI.FocusControl(null);
                }
                GUILayout.FlexibleSpace();
                var ar = GUILayoutUtility.GetRect(new GUIContent("+ Module"), EditorStyles.toolbarDropDown, GUILayout.Width(80));
                if (GUI.Button(ar, new GUIContent("+ Module", "新規作成するか、既存の Module アセットを追加します(Module アセットをここへドラッグしても追加できます)"), EditorStyles.toolbarDropDown))
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent(target == null ? "新規作成(共通部分で有効化)" : $"新規作成(「{SceneName(target)}」で有効化)"), false, () =>
                    {
                        var m = AvmpEdit.CreateModule(family, "NewModule");
                        AvmpEdit.SetIncluded(family, target, m, true);
                        OpenModuleDetail(m);
                    });
                    menu.AddItem(new GUIContent("アバター本体の部分から作成…"), false, () => AvmpAvatarPartsWindow.Open(family));
                    menu.AddItem(new GUIContent("既存の Module アセットを追加…"), false, () =>
                    {
                        _pickerOpen = true;
                        EditorGUIUtility.ShowObjectPicker<AvatarModule>(null, false, "", ModulePickerId);
                    });
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent("Modules フォルダーを整理…"), false, () => OrganizeModuleFolders(family));
                    menu.DropDown(ar);
                }
                using (new EditorGUI.DisabledScope(family.variants.Count < 2))
                {
                    if (GUILayout.Button(new GUIContent("統合…", family.variants.Count < 2
                            ? "統合には scene が 2 つ以上必要です"
                            : "scene 毎に改変済みのアバターから Module を作成します"), EditorStyles.toolbarButton, GUILayout.Width(48)))
                    {
                        global::MonakaLabo.AVMP.Editor.Integrate.AvmpIntegrateWindow.Open(family);
                    }
                }
            }
        }

        /// <summary>Module を Module ごとのフォルダへ移す(確かめてから)。</summary>
        static void OrganizeModuleFolders(AvatarFamily family)
        {
            var plan = AvmpModuleFolders.Plan(family);
            if (plan.Count == 0)
            {
                EditorUtility.DisplayDialog("AVMP", "整理する物はありません。Module は、もう Module ごとのフォルダーに入っています。", "OK");
                return;
            }
            var unused = plan.Where(m => m.unused).ToList();
            plan = plan.Where(m => !m.unused).ToList();
            var folders = plan.Select(m => System.IO.Path.GetDirectoryName(m.to)?.Replace('\\', '/')).Distinct().ToList();
            var lines = folders.Take(8).Select(f => $"・{System.IO.Path.GetFileName(f)}/ へ {plan.Count(m => System.IO.Path.GetDirectoryName(m.to)?.Replace('\\', '/') == f)} 個");
            var more = folders.Count > 8 ? $"\n…ほか {folders.Count - 8} フォルダー" : "";
            var text = plan.Count == 0 ? "" :
                $"Module {plan.Count(m => m.asset is AvatarModule)} 個と、その Module だけが使う Prefab などを、Module ごとのフォルダーへ移します。\n\n{string.Join("\n", lines)}{more}\n\n";
            if (unused.Count > 0)
            {
                var names = unused.Where(m => m.asset is AvatarModule).Select(m => m.asset.name).ToList();
                text += $"どの Family でも使われていない Module {names.Count} 個を、Modules/unused/ へ移します(消しません)。\n"
                        + string.Join("\n", names.Take(8).Select(x => "・" + x)) + (names.Count > 8 ? $"\n…ほか {names.Count - 8} 個" : "") + "\n\n";
            }
            if (!EditorUtility.DisplayDialog("AVMP", text + "ファイル名と参照はそのままです(scene や Family からの参照は切れません)。",
                    "移す", "キャンセル")) return;
            var errors = AvmpModuleFolders.Apply(family, plan.Concat(unused).ToList());
            EditorUtility.DisplayDialog("AVMP", errors.Count == 0 ? "整理しました。" : "移せなかった物があります:\n" + string.Join("\n", errors.Take(10)), "OK");
        }

        GenericMenu FilterMenu()
        {
            var q = cardQuery;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("表示/全て"), q.inclusion == AvmpCardInclusion.All, () => q.inclusion = AvmpCardInclusion.All);
            menu.AddItem(new GUIContent("表示/有効のみ"), q.inclusion == AvmpCardInclusion.Included, () => q.inclusion = AvmpCardInclusion.Included);
            menu.AddItem(new GUIContent("表示/無効のみ"), q.inclusion == AvmpCardInclusion.NotIncluded, () => q.inclusion = AvmpCardInclusion.NotIncluded);
            menu.AddItem(new GUIContent("中身/Prefab がある"), q.needPrefab, () => q.needPrefab = !q.needPrefab);
            menu.AddItem(new GUIContent("中身/Menu がある"), q.needMenu, () => q.needMenu = !q.needMenu);
            menu.AddItem(new GUIContent("中身/FX がある"), q.needFx, () => q.needFx = !q.needFx);
            var tags = family.AllModules().SelectMany(m => m.tags).Where(t => !string.IsNullOrEmpty(t)).Distinct().OrderBy(t => t).ToList();
            menu.AddItem(new GUIContent("タグ/(指定しない)"), string.IsNullOrEmpty(q.tag), () => q.tag = "");
            foreach (var t in tags) menu.AddItem(new GUIContent("タグ/" + t.Replace("/", "／")), q.tag == t, () => q.tag = t);
            if (tags.Count == 0) menu.AddDisabledItem(new GUIContent("タグ/(タグの付いた Module はありません。詳細画面にてタグ付けが可能です)"));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("全て解除"), false, q.ClearFilter);
            return menu;
        }

        /// <summary>折りたためる見出し(三角 + 名前 + 右に水平線)。戻り値は開いているか。</summary>
        static bool SectionHeader(ref bool open, string label, string tooltip)
        {
            EditorGUILayout.Space(4);
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight + 4, GUILayout.ExpandWidth(true));
            var content = new GUIContent(label, tooltip);
            var labelW = EditorStyles.foldoutHeader.CalcSize(content).x + 16;
            var foldRect = new Rect(row.x, row.y + 2, Mathf.Min(labelW, row.width), EditorGUIUtility.singleLineHeight);
            var style = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
            var now = EditorGUI.Foldout(foldRect, open, content, true, style);
            if (Event.current.type == EventType.Repaint)
            {
                var lineX = foldRect.xMax + 6;
                EditorGUI.DrawRect(new Rect(lineX, row.y + row.height / 2, Mathf.Max(0, row.xMax - lineX - 4), 1), Divider);
            }
            if (now != open)
            {
                open = now;
                // 並ぶカードの数が変わるので、この回の描画は打ち切って描き直す
                GUIUtility.ExitGUI();
            }
            return open;
        }

        void DrawCardGrid(List<AvmpModuleInfo> infos, float width, AvmpVariant target)
        {
            var columns = Mathf.Max(1, Mathf.FloorToInt((width - 16 + CardGap) / (ModuleCardW + CardGap)));
            var cardW = Mathf.Max(160, (width - 16 - CardGap * (columns - 1)) / columns);
            // 開いた親と、その後ろの子のカードは 1 つのまとまりにして、前後で行を変える
            var groups = new List<List<AvmpModuleInfo>>();
            List<AvmpModuleInfo> loose = null;
            for (var i = 0; i < infos.Count; i++)
            {
                var m = infos[i].module;
                var kids = 0;
                while (i + 1 + kids < infos.Count && infos[i + 1 + kids].module.parent == m) kids++;
                if (kids == 0)
                {
                    if (loose == null) groups.Add(loose = new List<AvmpModuleInfo>());
                    loose.Add(infos[i]);
                    continue;
                }
                groups.Add(infos.Skip(i).Take(kids + 1).ToList());
                loose = null;
                i += kids;
            }
            foreach (var group in groups)
            {
                // 開いた親: 親を左の列に置き、子はその右の列にまとめて並べる(親から線でつなぐ)
                if (columns >= 2 && group.Count > 1 && group[1].module.parent == group[0].module)
                {
                    DrawNestedGroup(group, columns, cardW, target);
                    continue;
                }
                for (var i = 0; i < group.Count; i += columns)
                {
                    var row = group.Skip(i).Take(columns).ToList();
                    var rowH = row.Max(ModuleCardHeight);
                    var rowRect = GUILayoutUtility.GetRect(0, rowH + CardGap, GUILayout.ExpandWidth(true));
                    for (var c = 0; c < row.Count; c++)
                    {
                        var r = new Rect(rowRect.x + c * (cardW + CardGap), rowRect.y, cardW, ModuleCardHeight(row[c]));
                        DrawModuleCard(r, row[c], target);
                    }
                }
            }
        }

        /// <summary>親のカードを左の列に、子のカードを右の列に並べる。親の下から最後の行まで線を引き、子とつなぐ。</summary>
        void DrawNestedGroup(List<AvmpModuleInfo> group, int columns, float cardW, AvmpVariant target)
        {
            var parent = group[0];
            var kids = group.Skip(1).ToList();
            var kidCols = columns - 1;
            var rows = new List<List<AvmpModuleInfo>>();
            for (var i = 0; i < kids.Count; i += kidCols) rows.Add(kids.Skip(i).Take(kidCols).ToList());
            var rowHeights = rows.Select(row => row.Max(ModuleCardHeight)).ToList();
            var parentH = ModuleCardHeight(parent);
            var total = Mathf.Max(parentH, rowHeights.Sum() + CardGap * (rows.Count - 1));
            var rect = GUILayoutUtility.GetRect(0, total + CardGap, GUILayout.ExpandWidth(true));

            var kidX = rect.x + cardW + CardGap;
            var y = rect.y;
            var lastMid = y;
            for (var ri = 0; ri < rows.Count; ri++)
            {
                for (var c = 0; c < rows[ri].Count; c++)
                {
                    DrawModuleCard(new Rect(kidX + c * (cardW + CardGap), y, cardW, ModuleCardHeight(rows[ri][c])), rows[ri][c], target);
                }
                // 線の高さ: 最後の行の、左端のカードの下端
                lastMid = y + ModuleCardHeight(rows[ri][0]);
                y += rowHeights[ri] + CardGap;
            }
            var parentRect = new Rect(rect.x, rect.y, cardW, parentH);
            DrawModuleCard(parentRect, parent, target);

            // 線: 親の下の中央から、最後の行の左端のカードの下端まで下ろして、子の列の手前まで(線の下端をカードの下端にそろえる)
            if (Event.current.type == EventType.Repaint && lastMid > parentRect.yMax)
            {
                const float t = 2;
                var lineX = Mathf.Round(parentRect.center.x - t / 2);
                var bottom = lastMid - t;
                EditorGUI.DrawRect(new Rect(lineX, parentRect.yMax, t, bottom - parentRect.yMax + t), ChildLine);
                EditorGUI.DrawRect(new Rect(lineX, bottom, kidX - CardGap - lineX, t), ChildLine);
            }
        }

        float ModuleCardHeight(AvmpModuleInfo info) =>
            8 + LineH * (3 + InfoLines(info)) + (_refsOpen.Contains(info.module) ? LineH * Mathf.Max(1, info.references.Count) : 0)
            + (ChildCount(info.module) > 0 ? LineH : 0);

        /// <summary>parameters・menu・FX の行の数。子 Module のカードは中身のある行だけ出す(小さくする)。</summary>
        static int InfoLines(AvmpModuleInfo info) => !info.module.IsChild ? 3
            : (info.totalBits > 0 ? 1 : 0) + (info.menuParents.Count > 0 ? 1 : 0) + (info.layerCount > 0 ? 1 : 0);

        void DrawModuleCard(Rect r, AvmpModuleInfo info, AvmpVariant target)
        {
            var m = info.module;
            var included = AvmpEdit.IsIncluded(family, target, m);
            var fromCommon = included && (target == null || info.isCommon); // 共通部分に入っている = オレンジ
            var parentOff = AvmpEdit.ParentDisabled(family, target, m);
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, fromCommon ? FromCommonCard : included ? IncludedCard : CardBg);
                if (included) DrawBorder(r, fromCommon ? FromCommonBorder : IncludedBorder);
                // 子 Module は左端に印
                if (m.IsChild) EditorGUI.DrawRect(new Rect(r.x, r.y, 4, r.height), ChildLine);
            }

            var x = r.x + 8;
            var w = r.width - 14;
            var y = r.y + 4;

            // 名前(共通の Module には印)
            // scene で無効化した共通の Module は「無効」(灰色だけだと、共通かどうか分からないので)
            var badge = info.isCommon && target != null ? (included ? "共通" : "無効") : null;
            var badgeTip = included ? "全 scene で有効になる共通の Module。除去すると個別で無効化します" : "共通の Module を個別で無効化しています。";
            if (parentOff && included)
            {
                badge = "親が無効";
                badgeTip = $"親の Module「{m.parent.name}」が無効なので、この子 Module も働きません。";
            }
            var badgeW = badge != null ? EditorStyles.miniBoldLabel.CalcSize(new GUIContent(badge)).x + 2 : 0;
            var nameW = badge != null ? w - badgeW - 2 : w;
            var nameStyle = new GUIStyle(EditorStyles.boldLabel);
            if (info.duplicateName) nameStyle.normal.textColor = Red;
            GUI.Label(new Rect(x, y, nameW, LineH), new GUIContent(CardName(info),
                info.duplicateName ? "同じ名前の Module が他にもあります" : m.description), nameStyle);
            if (badge != null) GUI.Label(new Rect(x + w - badgeW, y, badgeW, LineH), new GUIContent(badge, badgeTip), EditorStyles.miniBoldLabel);
            y += LineH;

            if (m.IsState)
            {
                Field(new Rect(x, y, w, LineH), "state", new GUIContent($"{m.partPath}(BlendShape {m.blendShapes.Count}・マテリアル {m.materials.Count})",
                    $"「{m.partPath}」に書き込む値。無効にした scene では Prefab の値に戻ります"));
            }
            else if (m.IsChild)
            {
                Field(new Rect(x, y, w, LineH), "part", new GUIContent(m.partPath, $"親「{m.parent.name}」の Prefab の中の GameObject"));
            }
            else
            {
                var prefab = m.prefab != null ? EditorGUIUtility.ObjectContent(m.prefab, typeof(GameObject)) : new GUIContent("-");
                prefab.tooltip = m.prefab != null ? AssetDatabase.GetAssetPath(m.prefab) : "Prefab 無し";
                Field(new Rect(x, y, w, LineH), "prefab", prefab);
            }
            y += LineH;
            // 子 Module のカードは中身のある行だけ
            if (!m.IsChild || info.totalBits > 0)
            {
                Field(new Rect(x, y, w, LineH), "parameters", new GUIContent(info.BitsLabel));
                y += LineH;
            }
            if (!m.IsChild || info.menuParents.Count > 0)
            {
                Field(new Rect(x, y, w, LineH), "menu", new GUIContent(info.MenuLabel, "Menu の配置先(親 Menu)"));
                y += LineH;
            }
            if (!m.IsChild || info.layerCount > 0)
            {
                Field(new Rect(x, y, w, LineH), "FX", new GUIContent($"{info.layerCount} Layers"));
                y += LineH;
            }

            // 子 Module(折りたたみ。開くと親のカードの後ろに子のカードが並ぶ。ここのクリックでは入れ外ししない)
            var partsRect = Rect.zero;
            var children = ChildCount(m);
            if (children > 0)
            {
                partsRect = new Rect(x, y, w, LineH);
                var po = partsOpen.Contains(m);
                var pn = EditorGUI.Foldout(partsRect, po, $"子 Module({children})", true);
                y += LineH;
                if (pn != po)
                {
                    if (pn) partsOpen.Add(m);
                    else partsOpen.Remove(m);
                    // 並ぶカードの数が変わるので、この回の描画は打ち切って描き直す
                    GUIUtility.ExitGUI();
                }
            }

            // 参照先一覧(折りたたみ。ここのクリックでは入れ外ししない)
            var refsRect = new Rect(x, y, w, LineH);
            var open = _refsOpen.Contains(m);
            var refsLabel = $"参照先一覧({info.references.Count})";
            var nowOpen = EditorGUI.Foldout(refsRect, open, refsLabel, true);
            if (nowOpen != open)
            {
                if (nowOpen) _refsOpen.Add(m);
                else _refsOpen.Remove(m);
            }
            y += LineH;
            if (nowOpen)
            {
                if (info.references.Count == 0) GUI.Label(new Rect(x + 14, y, w - 14, LineH), "(どの scene でも有効になっていません)", EditorStyles.miniLabel);
                foreach (var v in info.references)
                {
                    GUI.Label(new Rect(x + 14, y, w - 14, LineH), EditorGUIUtility.IconContent("SceneAsset Icon") is GUIContent icon
                        ? new GUIContent(" " + SceneName(v), icon.image) : new GUIContent(SceneName(v)), EditorStyles.miniLabel);
                    y += LineH;
                }
            }

            // クリック: 1回目で入れ外し、ダブルクリックは1回目の切り替えを戻して詳細へ
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition) && !refsRect.Contains(e.mousePosition) && !partsRect.Contains(e.mousePosition))
            {
                AvmpEdit.ToggleIncluded(family, target, m);
                if (e.clickCount == 2) OpenModuleDetail(m);
                GUI.FocusControl(null);
                e.Use();
            }
            if (e.type == EventType.ContextClick && r.Contains(e.mousePosition))
            {
                ModuleCardMenu(m);
                e.Use();
            }
        }

        /// <summary>カードに出す名前。子 Module は「親の名前_」を省く。</summary>
        static string CardName(AvmpModuleInfo info)
        {
            var m = info.module;
            if (!m.IsChild) return info.name;
            var prefix = m.parent.name + "_";
            return "└ " + (info.name.StartsWith(prefix) && info.name.Length > prefix.Length ? info.name.Substring(prefix.Length) : info.name);
        }

        /// <summary>選んでいる scene のインスタンスの状態(位置・設定)を、全 scene に反映する(確認してから)。</summary>
        void ShareStateDialog(AvatarModule m, AvmpVariant source)
        {
            if (EditScene.AvmpShareState.SourceInstance(family, source, m, out var problem) == null)
            {
                EditorUtility.DisplayDialog("AVMP", problem, "OK");
                return;
            }
            var msg = $"「{SceneName(source)}」の編集用 scene にある「{m.name}」の状態(位置・設定など)から Prefab Variant を作り、この Module の Prefab にします。\n\n" +
                      "そのうえで、全ての編集用 scene でこの Module を置き直します(再生成)。\n" +
                      "ほかの scene でこの Module のインスタンスに加えた変更は、失われます。\n" +
                      "開いている scene は保存します。元の Prefab は変更しません。";
            if (!EditorUtility.DisplayDialog("AVMP: 全 scene に反映", msg, "反映", "キャンセル")) return;
            var report = EditScene.AvmpShareState.Run(family, source, m, out var variantPath);
            if (report.errors.Count > 0)
            {
                EditorUtility.DisplayDialog("AVMP", string.Join("\n", report.errors), "OK");
            }
            else
            {
                _message = $"「{m.name}」の Prefab を {variantPath} にして、全ての scene で置き直しました。";
            }
            RefreshCardLayout();
            Repaint();
        }

        static void Field(Rect r, string label, GUIContent value)
        {
            const float lw = 72;
            GUI.Label(new Rect(r.x, r.y, lw, r.height), label, EditorStyles.miniLabel);
            GUI.Label(new Rect(r.x + lw, r.y, r.width - lw, r.height), value, EditorStyles.label);
        }

        void ModuleCardMenu(AvatarModule m)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("詳細を開く"), false, () => OpenModuleDetail(m));
            menu.AddItem(new GUIContent("Project で表示"), false, () => EditorGUIUtility.PingObject(m));
            if (m.prefab != null) menu.AddItem(new GUIContent("Prefab を Project で表示"), false, () => EditorGUIUtility.PingObject(m.prefab));
            if (m.prefab != null && !m.IsChild)
            {
                menu.AddItem(new GUIContent("Prefab の中の部分を子 Module にする…"), false, () => AvmpAvatarPartsWindow.Open(family, m));
                var src = CardTarget;
                if (src == null) menu.AddDisabledItem(new GUIContent("この scene の状態を全 scene に反映…(左で scene を選んでください)"));
                else menu.AddItem(new GUIContent($"「{SceneName(src)}」の状態を全 scene に反映…"), false, () => ShareStateDialog(m, src));
            }
            if (m.IsAvatarParts)
            {
                menu.AddItem(new GUIContent("アバター本体の部分を子 Module に追加…"), false, () => AvmpAvatarPartsWindow.Open(family, m));
                var src = CardTarget;
                if (src == null) menu.AddDisabledItem(new GUIContent("この scene の状態を全 scene に反映…(左で scene を選んでください)"));
                else menu.AddItem(new GUIContent($"「{SceneName(src)}」の状態(BlendShape・マテリアル)を全 scene に反映…"), false, () => AvmpPartStateWindow.Open(family, m, src));
            }
            if ((m.prefab != null || m.IsAvatarParts) && !m.IsChild)
            {
                var src = CardTarget;
                if (src == null) menu.AddDisabledItem(new GUIContent("衣装メニューウィザード…(左で scene を選んでください)"));
                else menu.AddItem(new GUIContent("衣装メニューウィザード…"), false, () => Toggles.AvmpOutfitMenuWindow.Open(family, m, src));
            }
            if (EditScene.AvmpEditingVisibility.CanHide(m))
                menu.AddItem(new GUIContent("編集中は隠す"), m.hideWhileEditing, () => EditScene.AvmpEditingVisibility.Set(family, m, !m.hideWhileEditing));
            menu.AddItem(new GUIContent("書き出し…"), false, () => Share.AvmpExportWindow.Open(family, m));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Family から除去(アセットは残す)…"), false, () =>
            {
                var hasEditScene = family.variants.Any(v => v.HasEditScene);
                if (!hasEditScene)
                {
                    if (EditorUtility.DisplayDialog("AVMP", $"「{m.name}」を Family から除去しますか？\n共通部分と全ての scene からも除去されます。Module のアセットは残ります。", "除去", "キャンセル"))
                        AvmpEdit.RemoveFromLibrary(family, m);
                    return;
                }
                var choice = EditorUtility.DisplayDialogComplex("AVMP", $"「{m.name}」を Family から除去しますか？\n共通部分と全ての scene からも除去されます。Module のアセットは残ります。\n\n" +
                    "「除去して再生成」では、続けて全ての編集用 scene を再生成し、この Module で置いた物・隠した部分・書き込んだ値を元に戻します。",
                    "除去して再生成", "キャンセル", "除去のみ");
                if (choice == 1) return;
                AvmpEdit.RemoveFromLibrary(family, m);
                if (choice == 0)
                {
                    if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                    var report = EditScene.AvmpEditSceneGenerator.Run(family);
                    if (report.errors.Count > 0) EditorUtility.DisplayDialog("AVMP", string.Join("\n", report.errors), "OK");
                    else _message = $"「{m.name}」を除去して、全ての編集用 scene を再生成しました。";
                }
                RefreshCardLayout();
                Repaint();
            });
            menu.ShowAsContext();
        }
    }
}
