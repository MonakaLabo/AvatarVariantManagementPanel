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
        /// <summary>並びが今の状態と食い違っているか(Layout のときだけ求める。描く行の数が途中で変わらないように)</summary>
        bool _layoutStale;

        static readonly string[] SortLabels = { "並び: 登録順", "並び: 名前", "並び: bits", "並び: 参照数", "並び: 入っている順" };

        static readonly Color IncludedCard = new Color(0.22f, 0.48f, 0.92f, 0.55f);
        static readonly Color IncludedBorder = new Color(0.35f, 0.6f, 1f, 0.95f);
        // 共通部分に入っている Module(scene のカードを選んでいるときも)
        static readonly Color FromCommonCard = new Color(0.95f, 0.55f, 0.12f, 0.55f);
        static readonly Color FromCommonBorder = new Color(1f, 0.68f, 0.25f, 0.95f);
        static readonly Color SelectedBorder = new Color(1f, 1f, 1f, 0.8f);
        static readonly Color Divider = new Color(0.5f, 0.5f, 0.5f, 0.8f);
        static readonly Color Red = new Color(1f, 0.35f, 0.35f);
        static readonly Color EditSceneStale = new Color(1f, 0.7f, 0.25f);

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
                _sceneBits[v] = (AvmpValidator.CountSyncedBits(family, v), AvmpValidator.CountIndividualSyncedBits(family, v));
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
                    : string.IsNullOrEmpty(v.knownBlueprintId) ? "Blueprint ID: 未設定"
                    : (duplicate ? "⚠ 重複: " : "Blueprint ID: ") + v.knownBlueprintId;
                GUI.Label(new Rect(x, r.y + 4 + LineH * 2, w, LineH), new GUIContent(bp, string.IsNullOrEmpty(v.knownBlueprintId) ? "右クリック →「Blueprint ID を確認」" : v.knownBlueprintId), bpStyle);
                // 編集用 scene の状態
                var regen = _needsRegenerate.Contains(v);
                var esStyle = new GUIStyle(EditorStyles.miniLabel);
                if (regen) esStyle.normal.textColor = EditSceneStale;
                var es = !v.HasEditScene ? new GUIContent("編集用 scene: まだ生成していません", "左下の「編集用 scene を生成…」で作ります")
                    : regen ? new GUIContent("⟳ 再生成が必要です", "Module の入れ外しを変えたので、編集用 scene に反映してください(左下の「再生成…」)")
                    : new GUIContent($"編集用 scene: {v.generatedAt}", "編集用 scene を最後に生成・再生成した日時");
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
                EditorGUILayout.HelpBox("scene がありません。下の欄に scene ファイルを入れて追加してください。", MessageType.None);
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
            var label = notYet > 0 ? new GUIContent($"編集用 scene を生成…({notYet})", "scene をコピーして編集用 scene を作り、入っている Module を置きます(確認してから実行)")
                : _needsRegenerate.Count > 0 ? new GUIContent($"再生成…({_needsRegenerate.Count})", "Module の入れ外しを、編集用 scene に反映します(確認してから実行)")
                : new GUIContent("再生成…", "編集用 scene は設定どおりです(押すと内容を確認できます)");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(label, GUILayout.Height(24)))
                {
                    EditScene.AvmpGenerateWindow.Open(family);
                    GUIUtility.ExitGUI();
                }
                using (new EditorGUI.DisabledScope(family.history == null))
                {
                    if (GUILayout.Button(new GUIContent("履歴…", "生成・再生成の記録を見て、ある時点に戻す"), GUILayout.Width(56), GUILayout.Height(24)))
                    {
                        EditScene.AvmpHistoryWindow.Open(family);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        /// <summary>scene を Family に追加する欄(scene ファイルを入れると追加)。</summary>
        void DrawAddScene()
        {
            EditorGUILayout.Space(4);
            using (new LabelWidthScope(70))
            {
                _newScene = EditorGUILayout.ObjectField(new GUIContent("+ scene", "scene ファイルを入れると、この Family に追加します"), null, typeof(SceneAsset), false);
            }
            if (_newScene == null) return;
            if (family.variants.Any(v => v.sceneHint == _newScene))
            {
                _message = $"scene「{_newScene.name}」はもう入っています。";
            }
            else
            {
                var v = AvmpEdit.AddVariant(family, _newScene);
                commonSelected = false;
                selectedVariantId = v.id;
                _message = $"scene「{Label(v)}」を追加しました。カードをダブルクリックし、「AVMP Variant を付ける」でシーンのアバターに付けてください。";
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
            GUI.Label(r, new GUIContent(text, BitsTooltip(bits, individual, v)), style);
        }

        static string BitsTooltip(int bits, int? individual, AvmpVariant v)
        {
            var tip = "同期するパラメータのビット数。256 を超えるとアップロードできません。";
            if (v != null)
            {
                var uncounted = v.UncountedBits;
                tip += uncounted.HasValue
                    ? $"\n推定 = AVMP が数えた {bits} + 前回のビルドで数えきれなかった {uncounted.Value:+0;-0;0}(VRCFury などが足した分)。" +
                      $"\n前回のビルド({v.lastBuildAt}): 実際 {v.lastBuildBits} bits、そのときの AVMP の数え {v.lastBuildCountedBits}。"
                    : "\n最低 = AVMP が数えた分。VRCFury などがビルドで足すパラメータは入っていません。" +
                      "\n一度ビルド(アップロード / Build & Test)すると、数えきれなかった分を覚えて「推定」になります。";
            }
            if (individual.HasValue) tip += $"\nうち、この scene だけの分(個別 Module と scene に直接置いたもの): {individual.Value} bits";
            return tip;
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
            Text(target == null ? "共通部分に入れる Module(全 scene に入ります)" : $"「{SceneName(target)}」に入れる Module", EditorStyles.boldLabel);
            Text(target == null
                ? "クリックで 入れる(オレンジ)/ 入れない(灰色)を切り替え。ダブルクリックで詳細。"
                : "オレンジ = 共通部分から入る / 青 = この scene だけに入れる / 灰色 = 入れない。クリックで切り替え、ダブルクリックで詳細。", EditorStyles.miniLabel);

            DrawCardToolbar(target);
            HandleModulePicker();
            if (Event.current.type == EventType.Layout)
            {
                UpdateLayoutState(target);
                _shownInfos = cardQuery.Apply(family, target, _cardInfos, m => LayoutState(m).included);
                _layoutStale = LayoutIsStale(target);
            }
            if (_layoutStale)
            {
                Text("※ 並びは、左のカードをクリックし直す(または別のカードを選んで戻る)と更新されます。", EditorStyles.miniLabel);
            }

            _scrollCardsRight = EditorGUILayout.BeginScrollView(_scrollCardsRight);
            if (_cardInfos.Count == 0)
            {
                EditorGUILayout.HelpBox("Module がありません。「+ Module」で作るか、既存のプロジェクトなら「統合…」で作れます。", MessageType.None);
            }
            else if (_shownInfos.Count == 0)
            {
                EditorGUILayout.HelpBox("条件に合う Module はありません。", MessageType.None);
            }

            // 共通 Module と scene 別 Module に分けて、それぞれ折りたためるようにする
            var commons = _shownInfos.Where(i => LayoutState(i.module).common).ToList();
            var others = _shownInfos.Where(i => !LayoutState(i.module).common).ToList();
            if (commons.Count > 0)
            {
                var label = target == null ? $"共通 Module({commons.Count})"
                    : $"共通 Module({commons.Count(i => AvmpEdit.IsIncluded(family, target, i.module))}/{commons.Count})";
                if (SectionHeader(ref commonSectionOpen, label, "共通部分に入っている Module。全 scene に入ります(scene ごとに除外できます)"))
                {
                    DrawCardGrid(commons, width, target);
                }
            }
            if (others.Count > 0)
            {
                var label = target == null ? $"scene 別 Module({others.Count})"
                    : $"scene 別 Module({others.Count(i => AvmpEdit.IsIncluded(family, target, i.module))}/{others.Count})";
                if (SectionHeader(ref sceneSectionOpen, label, "共通部分に入っていない Module。scene ごとに入れます"))
                {
                    DrawCardGrid(others, width, target);
                }
            }
            EditorGUILayout.EndScrollView();
            HandleModuleDrop(GUILayoutUtility.GetLastRect());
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
            _message = added.Count == 0 ? "その Module はもう入っています。"
                : $"Module {string.Join(", ", added)} を追加しました(灰色 = まだどこにも入っていません。カードをクリックで入れます)。";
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

        /// <summary>覚えている並びと、今の状態が食い違っているか(並びに影響するときだけ)。</summary>
        bool LayoutIsStale(AvmpVariant target)
        {
            var includedMatters = cardQuery.inclusion != AvmpCardInclusion.All || cardQuery.sort == AvmpCardSort.IncludedFirst;
            foreach (var kv in _layoutState)
            {
                if (kv.Key == null) continue;
                if (kv.Value.common != family.commonModules.Contains(kv.Key)) return true;
                if (includedMatters && kv.Value.included != AvmpEdit.IsIncluded(family, target, kv.Key)) return true;
            }
            return false;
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
                if (cardQuery.IsFiltering && GUILayout.Button(new GUIContent("解除", "検索と絞り込みをやめて、すべて表示"), EditorStyles.toolbarButton, GUILayout.Width(40)))
                {
                    cardQuery.ClearFilter();
                    GUI.FocusControl(null);
                }
                GUILayout.FlexibleSpace();
                var ar = GUILayoutUtility.GetRect(new GUIContent("+ Module"), EditorStyles.toolbarDropDown, GUILayout.Width(80));
                if (GUI.Button(ar, new GUIContent("+ Module", "新しく作るか、既存の Module アセットを追加します(Module アセットをここへドラッグしても追加できます)"), EditorStyles.toolbarDropDown))
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent(target == null ? "新しく作る(共通部分に入れる)" : $"新しく作る(「{SceneName(target)}」に入れる)"), false, () =>
                    {
                        var m = AvmpEdit.CreateModule(family, "NewModule");
                        AvmpEdit.SetIncluded(family, target, m, true);
                        OpenModuleDetail(m);
                    });
                    menu.AddItem(new GUIContent("既存の Module アセットを追加…"), false, () =>
                    {
                        _pickerOpen = true;
                        EditorGUIUtility.ShowObjectPicker<AvatarModule>(null, false, "", ModulePickerId);
                    });
                    menu.DropDown(ar);
                }
                using (new EditorGUI.DisabledScope(family.variants.Count < 2))
                {
                    if (GUILayout.Button(new GUIContent("統合…", family.variants.Count < 2
                            ? "統合には scene が2つ以上必要です"
                            : "scene ごとに改変済みのアバターから Module を作ります(手順に沿って進めます)"), EditorStyles.toolbarButton, GUILayout.Width(48)))
                    {
                        global::MonakaLabo.AVMP.Editor.Integrate.AvmpIntegrateWindow.Open(family);
                    }
                }
            }
        }

        GenericMenu FilterMenu()
        {
            var q = cardQuery;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("表示/すべて"), q.inclusion == AvmpCardInclusion.All, () => q.inclusion = AvmpCardInclusion.All);
            menu.AddItem(new GUIContent("表示/入っているものだけ"), q.inclusion == AvmpCardInclusion.Included, () => q.inclusion = AvmpCardInclusion.Included);
            menu.AddItem(new GUIContent("表示/入っていないものだけ"), q.inclusion == AvmpCardInclusion.NotIncluded, () => q.inclusion = AvmpCardInclusion.NotIncluded);
            menu.AddItem(new GUIContent("中身/Prefab がある"), q.needPrefab, () => q.needPrefab = !q.needPrefab);
            menu.AddItem(new GUIContent("中身/Menu がある"), q.needMenu, () => q.needMenu = !q.needMenu);
            menu.AddItem(new GUIContent("中身/FX がある"), q.needFx, () => q.needFx = !q.needFx);
            var tags = family.AllModules().SelectMany(m => m.tags).Where(t => !string.IsNullOrEmpty(t)).Distinct().OrderBy(t => t).ToList();
            menu.AddItem(new GUIContent("タグ/(指定しない)"), string.IsNullOrEmpty(q.tag), () => q.tag = "");
            foreach (var t in tags) menu.AddItem(new GUIContent("タグ/" + t.Replace("/", "／")), q.tag == t, () => q.tag = t);
            if (tags.Count == 0) menu.AddDisabledItem(new GUIContent("タグ/(タグの付いた Module はありません。詳細で付けられます)"));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("すべて解除"), false, q.ClearFilter);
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
            for (var i = 0; i < infos.Count; i += columns)
            {
                var row = infos.Skip(i).Take(columns).ToList();
                var rowH = row.Max(ModuleCardHeight);
                var rowRect = GUILayoutUtility.GetRect(0, rowH + CardGap, GUILayout.ExpandWidth(true));
                for (var c = 0; c < row.Count; c++)
                {
                    var r = new Rect(rowRect.x + c * (cardW + CardGap), rowRect.y, cardW, ModuleCardHeight(row[c]));
                    DrawModuleCard(r, row[c], target);
                }
            }
        }

        float ModuleCardHeight(AvmpModuleInfo info) =>
            8 + LineH * 6 + (_refsOpen.Contains(info.module) ? LineH * Mathf.Max(1, info.references.Count) : 0);

        void DrawModuleCard(Rect r, AvmpModuleInfo info, AvmpVariant target)
        {
            var m = info.module;
            var included = AvmpEdit.IsIncluded(family, target, m);
            var fromCommon = included && (target == null || info.isCommon); // 共通部分に入っている = オレンジ
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, fromCommon ? FromCommonCard : included ? IncludedCard : CardBg);
                if (included) DrawBorder(r, fromCommon ? FromCommonBorder : IncludedBorder);
            }

            var x = r.x + 8;
            var w = r.width - 14;
            var y = r.y + 4;

            // 名前(共通の Module には印)
            // scene で外した共通の Module は「除外」(灰色だけだと、共通かどうか分からないので)
            var badge = info.isCommon && target != null ? (included ? "共通" : "除外") : null;
            var nameW = badge != null ? w - 34 : w;
            var nameStyle = new GUIStyle(EditorStyles.boldLabel);
            if (info.duplicateName) nameStyle.normal.textColor = Red;
            GUI.Label(new Rect(x, y, nameW, LineH), new GUIContent((info.duplicateName ? "⚠ " : "") + info.name,
                info.duplicateName ? "同じ名前の Module がほかにもあります" : m.description), nameStyle);
            if (badge != null) GUI.Label(new Rect(x + w - 32, y, 32, LineH), new GUIContent(badge, included ? "全 scene に入る共通の Module。外すとこの scene だけ除外します" : "共通の Module を、この scene だけ除外しています。クリックで戻します"), EditorStyles.miniBoldLabel);
            y += LineH;

            var prefab = m.prefab != null ? EditorGUIUtility.ObjectContent(m.prefab, typeof(GameObject)) : new GUIContent("-");
            prefab.tooltip = m.prefab != null ? AssetDatabase.GetAssetPath(m.prefab) : "Prefab なし";
            Field(new Rect(x, y, w, LineH), "prefab", prefab);
            y += LineH;
            Field(new Rect(x, y, w, LineH), "parameters", new GUIContent(info.BitsLabel));
            y += LineH;
            Field(new Rect(x, y, w, LineH), "menu", new GUIContent(info.MenuLabel, "メニューを入れる先(親メニュー)"));
            y += LineH;
            Field(new Rect(x, y, w, LineH), "FX", new GUIContent($"{info.layerCount} Layers"));
            y += LineH;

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
                if (info.references.Count == 0) GUI.Label(new Rect(x + 14, y, w - 14, LineH), "(どの scene にも入っていません)", EditorStyles.miniLabel);
                foreach (var v in info.references)
                {
                    GUI.Label(new Rect(x + 14, y, w - 14, LineH), EditorGUIUtility.IconContent("SceneAsset Icon") is GUIContent icon
                        ? new GUIContent(" " + SceneName(v), icon.image) : new GUIContent(SceneName(v)), EditorStyles.miniLabel);
                    y += LineH;
                }
            }

            // クリック: 1回目で入れ外し、ダブルクリックは1回目の切り替えを戻して詳細へ
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition) && !refsRect.Contains(e.mousePosition))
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
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Family から外す(アセットは残す)…"), false, () =>
            {
                if (EditorUtility.DisplayDialog("AVMP", $"「{m.name}」を Family から外しますか？\n共通部分とすべての scene からも外れます。Module のアセットは残ります(Undo で戻せます)。", "外す", "キャンセル"))
                {
                    AvmpEdit.RemoveFromLibrary(family, m);
                }
            });
            menu.ShowAsContext();
        }
    }
}
