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

        static readonly Color IncludedCard = new Color(0.22f, 0.48f, 0.92f, 0.55f);
        static readonly Color IncludedBorder = new Color(0.35f, 0.6f, 1f, 0.95f);
        // 共通部分に入っている Module(scene のカードを選んでいるときも)
        static readonly Color FromCommonCard = new Color(0.95f, 0.55f, 0.12f, 0.55f);
        static readonly Color FromCommonBorder = new Color(1f, 0.68f, 0.25f, 0.95f);
        static readonly Color SelectedBorder = new Color(1f, 1f, 1f, 0.8f);
        static readonly Color Divider = new Color(0.5f, 0.5f, 0.5f, 0.8f);
        static readonly Color Red = new Color(1f, 0.35f, 0.35f);

        const float LineH = 16;
        const float ModuleCardW = 220;
        const float CardGap = 6;

        Vector2 _scrollCardsLeft, _scrollCardsRight;
        /// <summary>カードの情報(Layout のときだけ作り直し、Repaint では使い回す)</summary>
        List<AvmpModuleInfo> _cardInfos = new List<AvmpModuleInfo>();
        readonly Dictionary<AvmpVariant, (int total, int individual)> _sceneBits = new Dictionary<AvmpVariant, (int, int)>();
        int _commonBits;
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
                BitsLabel(new Rect(x, r.y + 4 + LineH, w, LineH), bits.total, bits.individual);
                var duplicate = !string.IsNullOrEmpty(v.knownBlueprintId) && family.variants.Count(o => o.knownBlueprintId == v.knownBlueprintId) > 1;
                var bpStyle = new GUIStyle(EditorStyles.miniLabel);
                if (duplicate) bpStyle.normal.textColor = Red;
                var bp = string.IsNullOrEmpty(v.blueprintCheckedAt) ? "Blueprint ID: 未確認"
                    : string.IsNullOrEmpty(v.knownBlueprintId) ? "Blueprint ID: 未設定"
                    : (duplicate ? "⚠ 重複: " : "Blueprint ID: ") + v.knownBlueprintId;
                GUI.Label(new Rect(x, r.y + 4 + LineH * 2, w, LineH), new GUIContent(bp, string.IsNullOrEmpty(v.knownBlueprintId) ? "右クリック →「Blueprint ID を確認」" : v.knownBlueprintId), bpStyle);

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
                EditorGUILayout.HelpBox("scene がありません。「sceneの追加」タブで追加してください。", MessageType.None);
            }
            EditorGUILayout.EndScrollView();
        }

        /// <summary>左のカードを選んだ。ダブルクリックなら詳細ウィンドウを開く。</summary>
        void OnTargetClicked()
        {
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

        static void BitsLabel(Rect r, int bits, int? individual)
        {
            var style = new GUIStyle(EditorStyles.label);
            if (bits > AvmpValidator.MaxSyncedBits) style.normal.textColor = Red;
            var text = $"Parameters: {bits} / {AvmpValidator.MaxSyncedBits} bits";
            if (individual.HasValue) text += $"(うち個別 {individual.Value})";
            // 入りきらないときは短く
            if (style.CalcSize(new GUIContent(text)).x > r.width)
            {
                text = $"{bits} / {AvmpValidator.MaxSyncedBits} bits" + (individual.HasValue ? $"(個別 {individual.Value})" : "");
            }
            var tip = "同期するパラメータのビット数。256 を超えるとアップロードできません";
            if (individual.HasValue) tip += $"\nうち、この scene だけの分(個別 Module と scene に直接置いたもの): {individual.Value} bits";
            GUI.Label(r, new GUIContent(text, tip), style);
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

            _scrollCardsRight = EditorGUILayout.BeginScrollView(_scrollCardsRight);
            if (_cardInfos.Count == 0)
            {
                EditorGUILayout.HelpBox("Module がありません。既存のプロジェクトなら、統合ウィザード(Tools/AVMP/Integrate)で作れます。", MessageType.None);
            }

            // 共通 Module と scene 別 Module に分けて、それぞれ折りたためるようにする
            var commons = _cardInfos.Where(i => i.isCommon).ToList();
            var others = _cardInfos.Where(i => !i.isCommon).ToList();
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
            var badge = info.isCommon && target != null ? "共通" : null;
            var nameW = badge != null ? w - 34 : w;
            var nameStyle = new GUIStyle(EditorStyles.boldLabel);
            if (info.duplicateName) nameStyle.normal.textColor = Red;
            GUI.Label(new Rect(x, y, nameW, LineH), new GUIContent((info.duplicateName ? "⚠ " : "") + info.name,
                info.duplicateName ? "同じ名前の Module がほかにもあります" : m.description), nameStyle);
            if (badge != null) GUI.Label(new Rect(x + w - 32, y, 32, LineH), new GUIContent(badge, "全 scene に入る共通の Module。外すとこの scene だけ除外します"), EditorStyles.miniBoldLabel);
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
