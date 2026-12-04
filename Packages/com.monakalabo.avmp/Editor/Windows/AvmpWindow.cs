using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// AVMP のメイン画面(設計書 5.1)。
    /// 1段目: 管理画面 / scene の追加・共通 Module の編集、2段目: Parameter / Menu / Layer / Prefab。
    /// </summary>
    public partial class AvmpWindow : EditorWindow
    {
        public enum TopTab { Cards, Manage, Edit }
        public enum SubTab { Parameter, Menu, Layer, Prefab }

        static readonly string[] TopLabels = { "Module(新画面)", "管理画面", "sceneの追加・共通Moduleの編集" };
        static readonly string[] SubLabels = { "Parameter", "Menu", "Layer", "Prefab" };

        // 上書き中の表示色
        static readonly Color OverrideTint = new Color(1f, 0.6f, 0.15f, 0.35f);
        static readonly Color ScenePaneTint = new Color(1f, 0.6f, 0.15f, 0.08f);
        static readonly Color SelectedCard = new Color(0.25f, 0.5f, 0.9f, 0.45f);
        static readonly Color CardBg = new Color(0.5f, 0.5f, 0.5f, 0.25f);

        const float RemoveW = 22;
        static GUIStyle _paneStyle;
        /// <summary>枠付きペインの内側の余白(チェックが枠に重ならないように)</summary>
        static GUIStyle PaneStyle => _paneStyle ?? (_paneStyle = new GUIStyle { padding = new RectOffset(5, 3, 3, 3) });

        public AvatarFamily family;
        public TopTab top;
        public SubTab sub;
        public string selectedVariantId;
        public AvatarModule editingModule;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        Vector2 _scrollLeft, _scrollMid, _scrollRight, _scrollEditL, _scrollEditR, _scrollIssues;
        readonly Dictionary<Object, bool> _foldouts = new Dictionary<Object, bool>();
        Object _newScene;
        string _newModuleName = "NewModule";
        string _message;
        bool _showIssues;
        double _nextBlueprintSync;
        /// <summary>共有 Module のうち、scene ごとの値ではなく定義そのものを編集中のもの</summary>
        readonly HashSet<AvatarModule> _editDefinition = new HashSet<AvatarModule>();
        /// <summary>選択中の scene のアバター(開いているときだけ)</summary>
        VRC.SDK3.Avatars.Components.VRCAvatarDescriptor _avatar;
        /// <summary>animation のパス確認の結果(シーン・アセットが変わったら捨てる)</summary>
        readonly Dictionary<(RuntimeAnimatorController, int, string), Dictionary<AnimationClip, List<string>>> _missingCache =
            new Dictionary<(RuntimeAnimatorController, int, string), Dictionary<AnimationClip, List<string>>>();
        readonly HashSet<string> _openKeys = new HashSet<string>();

        [MenuItem("Tools/AVMP/Panel")]
        public static AvmpWindow Open()
        {
            // 詳細ウィンドウも同じ型なので、一覧のウィンドウだけを探す
            var w = Resources.FindObjectsOfTypeAll<AvmpWindow>().FirstOrDefault(x => !x.detailOnly) ?? CreateWindow<AvmpWindow>();
            w.Show();
            w.Focus();
            w.titleContent = new GUIContent("AVMP", EditorGUIUtility.IconContent("SceneAsset Icon").image);
            w.minSize = new Vector2(720, 400);
            return w;
        }

        public static AvmpWindow Open(AvatarFamily family)
        {
            var w = Open();
            w.family = family;
            return w;
        }

        [OnOpenAsset]
        static bool OnOpenAsset(int instanceId, int line)
        {
            if (!(EditorUtility.InstanceIDToObject(instanceId) is AvatarFamily f)) return false;
            Open(f);
            return true;
        }

        void OnEnable()
        {
            Undo.undoRedoPerformed += OnChanged;
            EditorApplication.hierarchyChanged += OnChanged;
            EditorApplication.projectChanged += OnChanged;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnChanged;
            EditorApplication.hierarchyChanged -= OnChanged;
            EditorApplication.projectChanged -= OnChanged;
        }

        void OnChanged()
        {
            _missingCache.Clear();
            Repaint();
        }

        AvmpVariant SelectedVariant => family != null ? family.FindVariant(selectedVariantId) : null;

        static string Label(AvmpVariant v) => string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;

        // =====================================================================

        void OnGUI()
        {
            if (detailOnly)
            {
                DrawDetailWindow();
                CompletedGuiCount++;
                return;
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField("Family", GUILayout.Width(44));
                family = (AvatarFamily)EditorGUILayout.ObjectField(family, typeof(AvatarFamily), false, GUILayout.Width(260));
                GUILayout.FlexibleSpace();
            }

            if (family == null)
            {
                EditorGUILayout.HelpBox("Avatar Family を指定してください(Project で Create → AVMP → Avatar Family)。", MessageType.Info);
                CompletedGuiCount++;
                return;
            }

            // 開いている scene の Blueprint ID を時々読み直す(scene は開かない)
            if (Event.current.type == EventType.Layout && EditorApplication.timeSinceStartup > _nextBlueprintSync)
            {
                _nextBlueprintSync = EditorApplication.timeSinceStartup + 2;
                AvmpBlueprint.SyncLoaded(family);
                // 古い Family は Module のライブラリが空なので、使われている Module で埋める
                AvmpEdit.SyncLibrary(family);
            }

            top = (TopTab)GUILayout.Toolbar((int)top, TopLabels, GUILayout.Height(26));
            if (top != TopTab.Cards) sub = (SubTab)GUILayout.Toolbar((int)sub, SubLabels);
            EditorGUILayout.Space(4);

            if (top == TopTab.Cards) DrawCards();
            else if (top == TopTab.Manage) DrawManage();
            else DrawEdit();

            DrawFooter();
            CompletedGuiCount++;
        }

        // ===================== 管理画面 =====================

        void DrawManage()
        {
            // 選択中の scene のアバター(開いているときだけ。Menu の階層・Layer のパスの確認に使う)
            if (Event.current.type == EventType.Layout)
            {
                var sv = SelectedVariant;
                _avatar = sv != null ? AvmpBlueprint.FindLoadedAvatar(family, sv) : null;
            }

            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                // 幅に合わせて分ける: 中央(scene カード)は 150〜230、残りを左 55% / 右 45%
                var mid = Mathf.Clamp(position.width * 0.18f, 150, 230);
                var rest = Mathf.Max(200, position.width - mid - 12);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(rest * 0.55f))) DrawCommonPane();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(mid))) DrawSceneCards();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(rest * 0.45f))) DrawVariantPane();
            }
        }

        void DrawCommonPane()
        {
            var v = SelectedVariant;
            var rect = EditorGUILayout.BeginVertical(PaneStyle, GUILayout.ExpandHeight(true));
            if (v != null && Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, ScenePaneTint);
                DrawBorder(rect, new Color(OverrideTint.r, OverrideTint.g, OverrideTint.b, 0.9f));
            }

            if (sub != SubTab.Parameter)
            {
                switch (sub)
                {
                    case SubTab.Prefab:
                        DrawCommonModules(v, "全sceneで共通のPrefab",
                            "ビルド時にアバターへ生成する Prefab です(MA 対応の外部ギミックなど)。変更は全 scene に適用されます。", DrawPrefabFields);
                        break;
                    case SubTab.Menu:
                        DrawCommonModules(v, "全sceneで共通のMenu",
                            "各 Module のメニューを、どこ(Slot またはメニューの階層)に入れるか。変更は全 scene に適用されます。scene を選ぶと、右にその scene のメニュー構成が出ます。", DrawMenuEntries);
                        break;
                    case SubTab.Layer:
                        DrawCommonModules(v, "全sceneで共通のLayer",
                            "各 Module がアバターに合成する Animator Controller。変更は全 scene に適用されます。scene を選んで開いていると、animation が動かすオブジェクトがアバターにあるか確認します。", m => DrawLayerEntries(m, v));
                        break;
                }
                EditorGUILayout.EndVertical();
                return;
            }

            Text(
                v == null ? "全sceneで共通のParameter(定義値・読み取り専用)" : $"{Label(v)} での値(このsceneだけに適用)",
                EditorStyles.boldLabel);

            if (v == null)
            {
                Text("定義値の編集は「共通Moduleの編集」タブで行います。scene を選ぶと、その scene だけの値を編集できます。", EditorStyles.wordWrappedMiniLabel);
            }
            else
            {
                var syncChanged = v.parameterOverrides.Where(o => o.overrideSynced).Select(o => o.name).ToArray();
                if (syncChanged.Length > 0)
                {
                    EditorGUILayout.HelpBox($"Sync を上書き中: {string.Join(", ", syncChanged)}\n他の人から見た挙動が、ほかの scene と変わります。", MessageType.Warning);
                }
            }

            _scrollLeft = EditorGUILayout.BeginScrollView(_scrollLeft);
            DrawTableHeader(false);

            DrawBaseGroup();
            foreach (var m in family.commonModules.Where(m => m != null).ToList())
            {
                var excluded = v != null && AvmpEdit.IsExcluded(v, m);
                var open = ModuleHeader(m, v, excluded);
                if (!open) continue;
                using (new EditorGUI.DisabledScope(excluded))
                {
                    foreach (var p in m.parameters.Where(p => !string.IsNullOrEmpty(p.name)))
                    {
                        if (v == null) DrawRowReadOnly(p);
                        else DrawRowOverride(v, p);
                    }
                    if (m.parameters.Count == 0) EmptyRow();
                }
            }
            if (family.commonModules.Count == 0)
            {
                EditorGUILayout.HelpBox("共通 Module がありません。「共通Moduleの編集」タブで追加してください。", MessageType.None);
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        void DrawBaseGroup()
        {
            var key = (Object)family;
            var open = Foldout(key, "Base(素体標準)", true);
            if (!open) return;
            var bp = family.baseParameters;
            if (bp == null || bp.parameters == null)
            {
                Text("   Family の Base Parameters が未設定です(bit 数には含まれません)。", EditorStyles.miniLabel);
                return;
            }
            using (new EditorGUI.DisabledScope(true))
            {
                foreach (var p in bp.parameters.Where(p => p != null && !string.IsNullOrEmpty(p.name)))
                {
                    DrawRowReadOnly(new AvmpParameter
                    {
                        name = p.name,
                        type = p.valueType == VRCExpressionParameters.ValueType.Bool ? AvmpParameterType.Bool
                            : p.valueType == VRCExpressionParameters.ValueType.Int ? AvmpParameterType.Int : AvmpParameterType.Float,
                        defaultValue = p.defaultValue,
                        saved = p.saved,
                        synced = p.networkSynced,
                    });
                }
            }
        }

        /// <summary>Module の見出し。scene 選択中は除外チェックを出す。戻り値は展開中か。</summary>
        bool ModuleHeader(AvatarModule m, AvmpVariant v, bool excluded)
        {
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight + 4, GUILayout.ExpandWidth(true));
            var x = row.x;
            if (v != null)
            {
                var tRect = new Rect(x, row.y + 2, 18, EditorGUIUtility.singleLineHeight);
                var include = EditorGUI.Toggle(tRect, GUIContent.none, !excluded);
                if (include == excluded) AvmpEdit.SetExcluded(family, v, m, !include);
                x += 18;
            }
            var fRect = new Rect(x + 12, row.y + 2, row.width - (x - row.x) - 12, EditorGUIUtility.singleLineHeight);
            _foldouts.TryGetValue(m, out var open);
            if (!_foldouts.ContainsKey(m)) open = true;
            var label = excluded ? $"{m.name}(この scene では除外)" : m.name;
            using (new EditorGUI.DisabledScope(excluded))
            {
                open = EditorGUI.Foldout(fRect, open, label, true, EditorStyles.foldout);
            }
            _foldouts[m] = open;
            HandlePing(row, m);
            return open;
        }

        void DrawSceneCards()
        {
            Text("scene", EditorStyles.boldLabel);
            _scrollMid = EditorGUILayout.BeginScrollView(_scrollMid);
            var icon = EditorGUIUtility.IconContent("SceneAsset Icon").image;
            foreach (var v in family.variants.ToList())
            {
                var rect = GUILayoutUtility.GetRect(0, 90, GUILayout.ExpandWidth(true));
                rect.height -= 6;
                var selected = v.id == selectedVariantId;
                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(rect, selected ? SelectedCard : CardBg);
                }
                if (icon != null) GUI.DrawTexture(new Rect(rect.x + 8, rect.y + 20, 40, 40), icon, ScaleMode.ScaleToFit);

                var bits = AvmpValidator.CountSyncedBits(family, v);
                var tx = rect.x + 56;
                var lh = 16;
                var red = new Color(1f, 0.3f, 0.3f);
                GUI.Label(new Rect(tx, rect.y + 2, rect.width - 60, lh), Label(v), EditorStyles.boldLabel);
                var tw = rect.width - 60;
                var narrow = tw < 150;
                var nInd = v.modules.Count(m => m != null);
                var nEx = v.excludedCommon.Count(m => m != null);
                GUI.Label(new Rect(tx, rect.y + 18, tw, lh), new GUIContent(narrow ? $"個別 {nInd} / 除外 {nEx}" : $"個別: {nInd}件 / 共通除外: {nEx}件", $"個別 Module {nInd} 件 / 除外している共通 Module {nEx} 件"));
                GUI.Label(new Rect(tx, rect.y + 32, tw, lh), narrow ? $"上書き {v.parameterOverrides.Count}" : $"値の上書き: {v.parameterOverrides.Count}件");
                var style = new GUIStyle(EditorStyles.label);
                if (bits > AvmpValidator.MaxSyncedBits) style.normal.textColor = red;
                GUI.Label(new Rect(tx, rect.y + 46, tw, lh), narrow ? $"{bits} / {AvmpValidator.MaxSyncedBits} bits" : $"合計 {bits} / {AvmpValidator.MaxSyncedBits} bits", style);
                var duplicate = !string.IsNullOrEmpty(v.knownBlueprintId) && family.variants.Count(x => x.knownBlueprintId == v.knownBlueprintId) > 1;
                var bpStyle = new GUIStyle(EditorStyles.miniLabel);
                if (duplicate) bpStyle.normal.textColor = red;
                var bp = string.IsNullOrEmpty(v.blueprintCheckedAt) ? "Blueprint: 未確認(右クリックで確認)"
                    : string.IsNullOrEmpty(v.knownBlueprintId) ? "Blueprint: 未設定(初回アップロードで発行)"
                    : (duplicate ? "⚠ Blueprint 重複: " : "Blueprint: ") + AvmpBlueprint.Short(v.knownBlueprintId);
                if (narrow) bp = bp.Replace("Blueprint", "BP").Replace("(右クリックで確認)", "").Replace("(初回アップロードで発行)", "");
                GUI.Label(new Rect(tx, rect.y + 62, tw, lh), new GUIContent(bp, string.IsNullOrEmpty(v.knownBlueprintId) ? bp : v.knownBlueprintId), bpStyle);

                if (Event.current.type == EventType.ContextClick && rect.Contains(Event.current.mousePosition))
                {
                    SceneCardMenu(v);
                    Event.current.Use();
                }
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && rect.Contains(Event.current.mousePosition))
                {
                    selectedVariantId = selected ? null : v.id;
                    GUI.FocusControl(null);
                    Event.current.Use();
                }
            }
            if (family.variants.Count == 0)
            {
                EditorGUILayout.HelpBox("scene がありません。「sceneの追加」タブで追加してください。", MessageType.None);
            }
            EditorGUILayout.EndScrollView();
        }

        void SceneCardMenu(AvmpVariant v)
        {
            var menu = new GenericMenu();
            var count = v.parameterOverrides.Count;
            if (count > 0)
            {
                menu.AddItem(new GUIContent($"この scene の値の上書きをすべて解除({count}件)"), false, () =>
                {
                    if (EditorUtility.DisplayDialog("AVMP", $"「{Label(v)}」の値の上書き {count} 件をすべて解除し、Module の定義値に戻しますか？(Undo で戻せます)", "解除", "キャンセル"))
                    {
                        AvmpEdit.ClearAllOverrides(family, v);
                    }
                });
            }
            else menu.AddDisabledItem(new GUIContent("この scene の値の上書きをすべて解除"));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Blueprint ID を確認(全 scene)"), false, () => _message = AvmpBlueprint.Refresh(family));
            menu.AddItem(new GUIContent("Blueprint ID を外す…"), false, () =>
            {
                if (EditorUtility.DisplayDialog("AVMP: Blueprint ID を外す",
                        $"「{Label(v)}」のアバターの Blueprint ID を外します(VRChat SDK の Detach と同じ)。\n\n" +
                        "・次にアップロードすると、新しいアバターとして登録されます。VRChat 上の今のアバターは残ります。\n" +
                        "・scene を複製して衣装を作り、ID が重複しているときに使います。\n" +
                        "・scene は保存しないので、確認してから保存してください。", "外す", "キャンセル"))
                {
                    _message = AvmpBlueprint.Detach(family, v);
                }
            });
            menu.ShowAsContext();
        }

        void DrawVariantPane()
        {
            var v = SelectedVariant;
            var what = SubLabels[(int)sub];
            if (v == null)
            {
                Text($"選択中の scene に個別の {what}", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("中央の scene をクリックして選択してください。", MessageType.None);
                return;
            }

            Text($"{Label(v)} に個別の {what}", EditorStyles.boldLabel);
            _scrollRight = EditorGUILayout.BeginScrollView(_scrollRight);
            if (sub == SubTab.Parameter) DrawTableHeader(true);
            foreach (var m in v.modules.Where(m => m != null).ToList())
            {
                var users = AvmpEdit.UsedBy(family, m).Where(x => x != v).Select(Label).ToArray();
                var shared = users.Length > 0;
                var title = shared ? $"{m.name}({string.Join(", ", users)} でも使用)" : m.name;
                if (Foldout(m, title, true, () =>
                    {
                        var menu = new GenericMenu();
                        menu.AddItem(new GUIContent("この scene から外す"), false, () => AvmpEdit.RemoveVariantModule(family, v, m));
                        menu.AddItem(new GUIContent("Module アセットを選択"), false, () => Selection.activeObject = m);
                        menu.ShowAsContext();
                    }))
                {
                    if (sub != SubTab.Parameter)
                    {
                        if (shared) Text($"   {what} は Module ごとの設定です(変更すると共有している scene すべてに適用)。", EditorStyles.wordWrappedMiniLabel);
                        if (sub == SubTab.Prefab) DrawPrefabFields(m);
                        else if (sub == SubTab.Menu) DrawMenuEntries(m);
                        else DrawLayerEntries(m, v);
                    }
                    else if (!shared) DrawDefinitionRows(m);
                    else DrawSharedModuleRows(v, m);
                }
            }
            if (sub == SubTab.Menu)
            {
                EditorGUILayout.Space(8);
                DrawMenuPlan(v);
            }

            EditorGUILayout.Space(6);
            Text("個別 Module を追加", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                _newModuleName = EditorGUILayout.TextField(_newModuleName, GUILayout.MinWidth(40));
                if (GUILayout.Button(new GUIContent("新規作成", "この名前で個別 Module を作って、この scene に追加"), GUILayout.Width(70)))
                {
                    var m = AvmpEdit.CreateModule(family, _newModuleName);
                    AvmpEdit.AddVariantModule(family, v, m);
                }
            }
            AvatarModule existing;
            using (new LabelWidthScope(40)) existing = (AvatarModule)EditorGUILayout.ObjectField(new GUIContent("既存", "既存の Module をこの scene に追加"), null, typeof(AvatarModule), false, GUILayout.MinWidth(0));
            if (existing != null) AvmpEdit.AddVariantModule(family, v, existing);
            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        /// 複数の scene で使っている個別 Module。既定ではこの scene だけの値(上書き)を編集し、
        /// 「定義を編集」をオンにしたときだけ定義そのもの(全 scene に影響)を編集する。
        /// </summary>
        void DrawSharedModuleRows(AvmpVariant v, AvatarModule m)
        {
            var editDef = _editDefinition.Contains(m);
            var t = EditorGUILayout.ToggleLeft(new GUIContent("   定義を編集(この Module を使う全 scene に影響)",
                "オフ: この scene だけの値を変更します(上書き)。オン: Module の定義そのものを変更します。"), editDef, EditorStyles.miniLabel);
            if (t != editDef)
            {
                if (t) _editDefinition.Add(m);
                else _editDefinition.Remove(m);
            }
            if (t)
            {
                DrawDefinitionRows(m);
                return;
            }
            foreach (var p in m.parameters.Where(p => !string.IsNullOrEmpty(p.name))) DrawRowOverride(v, p);
            if (m.parameters.Count == 0) EmptyRow();
        }

        /// <summary>左ペイン(Prefab / Menu / Layer): 共通 Module ごとに中身を描く。定義の編集(全 scene に適用)。</summary>
        void DrawCommonModules(AvmpVariant v, string title, string description, System.Action<AvatarModule> body)
        {
            Text(title, EditorStyles.boldLabel);
            Text(description, EditorStyles.wordWrappedMiniLabel);
            _scrollLeft = EditorGUILayout.BeginScrollView(_scrollLeft);
            foreach (var m in family.commonModules.Where(m => m != null).ToList())
            {
                var excluded = v != null && AvmpEdit.IsExcluded(v, m);
                if (!ModuleHeader(m, v, excluded)) continue;
                using (new EditorGUI.DisabledScope(excluded)) body(m);
            }
            if (family.commonModules.Count == 0)
            {
                EditorGUILayout.HelpBox("共通 Module がありません。「共通Moduleの編集」タブで追加してください。", MessageType.None);
            }
            EditorGUILayout.EndScrollView();
        }

        /// <summary>Module の Prefab 設定(Prefab・生成名・置き場所)。</summary>
        void DrawPrefabFields(AvatarModule m)
        {
            using (new LabelWidthScope(64))
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(RowIndent);
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var prefab = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Prefab", "ビルド時にアバターへ生成する Prefab(空なら生成しない)"), m.prefab, typeof(GameObject), false);
                    using (new EditorGUI.DisabledScope(prefab == null))
                    {
                        var name = EditorGUILayout.DelayedTextField(new GUIContent("生成名",
                            "生成するオブジェクトの名前(空なら Prefab の名前)。FX のアニメーションが参照するパスを保つために使います"), m.prefabObjectName ?? "");
                        var parent = EditorGUILayout.DelayedTextField(new GUIContent("置き場所",
                            "生成する親のパス(アバタールートから。例: Armature/Hips)。空ならアバター直下"), m.prefabParentPath ?? "");
                        if (EditorGUI.EndChangeCheck()) AvmpEdit.SetPrefab(m, prefab, name, parent);
                    }
                    if (m.prefab != null)
                    {
                        var shown = string.IsNullOrEmpty(m.prefabObjectName) ? m.prefab.name : m.prefabObjectName;
                        var at = string.IsNullOrEmpty(m.prefabParentPath) ? "アバター直下" : m.prefabParentPath;
                        Text($"→ ビルド時に {at} へ「{shown}」として生成", EditorStyles.wordWrappedMiniLabel);
                    }
                }
            }
        }

        // ---------- 行のレイアウト ----------

        /// <summary>Module 見出しの下の行の字下げ(各コントロールではなく行の先頭に1回だけ入れる)</summary>
        const float RowIndent = 22;

        /// <summary>字下げした行(横並び)。</summary>
        static EditorGUILayout.HorizontalScope IndentedRow()
        {
            var scope = new EditorGUILayout.HorizontalScope();
            GUILayout.Space(RowIndent);
            return scope;
        }

        /// <summary>ラベルの幅を一時的に変える(狭いペインでフィールドが潰れないように)。</summary>
        readonly struct LabelWidthScope : System.IDisposable
        {
            readonly float _old;
            public LabelWidthScope(float width)
            {
                _old = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = width;
            }
            public void Dispose() => EditorGUIUtility.labelWidth = _old;
        }

        // EditorGUILayout.LabelField は最小幅(ラベル幅 + フィールド幅 ≒ 205px)を持つので、狭いペインがはみ出す。最小幅 0 で描く
        static void Text(string text) => EditorGUILayout.LabelField(text, GUILayout.MinWidth(0));
        static void Text(string text, GUIStyle style) => EditorGUILayout.LabelField(text, style, GUILayout.MinWidth(0));
        static void Text(GUIContent text, GUIStyle style) => EditorGUILayout.LabelField(text, style, GUILayout.MinWidth(0));

        static void AddButton(string label, System.Action onClick)
        {
            using (IndentedRow())
            {
                if (GUILayout.Button(label, EditorStyles.miniButton, GUILayout.Width(110))) onClick();
                GUILayout.FlexibleSpace();
            }
        }

        // ===================== Menu =====================

        /// <summary>Module のメニュー(差し込み先・メニュー・中の項目)。定義の編集(全 scene に適用)。</summary>
        void DrawMenuEntries(AvatarModule m)
        {
            var slots = family.menuSlots;
            var options = new[] { "メニューの階層を指定" }.Concat(slots.Select(s => "Slot: " + AvmpMenuLayer.SlotLabel(s))).ToArray();
            using (new LabelWidthScope(48))
            {
                foreach (var e in m.menuEntries.ToList())
                {
                    // 1行目: 入れる先 + ×、2行目: メニュー、3行目: 階層(階層指定のとき)
                    using (IndentedRow())
                    {
                        EditorGUI.BeginChangeCheck();
                        var opts = options;
                        var slotIndex = string.IsNullOrEmpty(e.slotId) ? 0 : slots.FindIndex(s => s.id == e.slotId) + 1;
                        if (slotIndex == 0 && !string.IsNullOrEmpty(e.slotId))
                        {
                            // 存在しない Slot: そのまま表示して選び直してもらう
                            opts = options.Concat(new[] { $"Slot: {e.slotId}(見つかりません)" }).ToArray();
                            slotIndex = opts.Length - 1;
                        }
                        var newIndex = EditorGUILayout.Popup(new GUIContent("入れる先", "Slot(名前を付けた差し込み口)か、メニューの階層"), slotIndex, opts.Select(o => new GUIContent(o)).ToArray(), GUILayout.MinWidth(60));
                        if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(RemoveW)))
                        {
                            AvmpEdit.RemoveMenuEntry(m, e);
                            GUIUtility.ExitGUI();
                        }
                        if (EditorGUI.EndChangeCheck())
                        {
                            var slotId = newIndex == 0 ? "" : newIndex <= slots.Count ? slots[newIndex - 1].id : e.slotId;
                            AvmpEdit.SetMenuEntry(m, e, slotId, e.targetPath, e.menu);
                        }
                    }
                    using (IndentedRow())
                    {
                        EditorGUI.BeginChangeCheck();
                        var menu = (VRCExpressionsMenu)EditorGUILayout.ObjectField(new GUIContent("メニュー", "入れるメニュー(中の項目がそのまま入ります)"), e.menu, typeof(VRCExpressionsMenu), false, GUILayout.MinWidth(60));
                        if (EditorGUI.EndChangeCheck()) AvmpEdit.SetMenuEntry(m, e, e.slotId, e.targetPath, menu);
                        GUILayout.Space(RemoveW + 3);
                    }
                    if (string.IsNullOrEmpty(e.slotId))
                    {
                        using (IndentedRow())
                        {
                            var path = EditorGUILayout.DelayedTextField(new GUIContent("階層",
                                "サブメニューの名前を / で区切って指定(例: 衣装/上着)。空ならルート。scene ごとにメニューのコピーが違っても、名前で同じ場所に入ります"), e.targetPath ?? "");
                            if (path != (e.targetPath ?? "")) AvmpEdit.SetMenuEntry(m, e, "", path, e.menu);
                            if (GUILayout.Button(new GUIContent("▼", "アバターのメニューから選ぶ"), EditorStyles.miniButton, GUILayout.Width(22)))
                            {
                                var root = AvmpMenuLayer.RootMenu(family, _avatar);
                                var gm = new GenericMenu();
                                gm.AddItem(new GUIContent("ルート"), string.IsNullOrEmpty(e.targetPath), () => AvmpEdit.SetMenuEntry(m, e, "", "", e.menu));
                                foreach (var p in AvmpMenuLayer.SubMenuPaths(root))
                                {
                                    gm.AddItem(new GUIContent(p), p == e.targetPath, () => AvmpEdit.SetMenuEntry(m, e, "", p, e.menu));
                                }
                                if (root == null) gm.AddDisabledItem(new GUIContent("(scene を選んで開くか、Family の Base Menu を設定すると候補が出ます)"));
                                gm.ShowAsContext();
                            }
                        }
                    }
                    var items = e.menu != null ? e.menu.controls.Select(c => c.name).ToArray() : new string[0];
                    using (IndentedRow())
                    {
                        Text(e.menu == null ? "メニュー未設定" : $"項目 {items.Length}: {string.Join(", ", items)}", EditorStyles.wordWrappedMiniLabel);
                    }
                    EditorGUILayout.Space(2);
                }
                AddButton("+ メニュー", () => AvmpEdit.AddMenuEntry(m));
            }
        }

        /// <summary>選択中の scene のメニュー構成(Slot・階層ごとに、どの Module の項目が入るか)。</summary>
        void DrawMenuPlan(AvmpVariant v)
        {
            Text($"{Label(v)} のメニュー構成(共通 + 個別)", EditorStyles.boldLabel);
            var root = AvmpMenuLayer.RootMenu(family, _avatar);
            if (root == null)
            {
                Text("アバターのメニューが分からないので、階層指定の項目数は数えられません(scene を開くか、Family の Base Menu を設定してください)。", EditorStyles.wordWrappedMiniLabel);
            }
            var plan = AvmpMenuLayer.Plan(family, v, root);
            if (plan.Count == 0) Text("   (メニューに入る項目はありません)", EditorStyles.miniLabel);
            var red = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(1f, 0.3f, 0.3f) } };
            foreach (var d in plan)
            {
                var count = d.baseCount < 0 ? $"? + {d.AddedCount}" : $"{d.Total} / {AvmpValidator.MaxMenuControls}";
                var label = $"{new string(' ', d.depth * 4)}{d.label}  ({count})";
                Text(d.Over ? "⚠ " + label + " 1階層 8 個まで" : label, d.Over ? red : EditorStyles.boldLabel);
                if (d.baseCount > 0) Text($"{new string(' ', d.depth * 4 + 4)}もとからある項目 {d.baseCount}", EditorStyles.miniLabel);
                foreach (var (module, menu) in d.added)
                {
                    var names = menu.controls.Select(c => c.name).ToArray();
                    Text($"{new string(' ', d.depth * 4 + 4)}+ {module.name}: {string.Join(", ", names)}", EditorStyles.miniLabel);
                }
            }
        }

        /// <summary>Menu Slot(メニューの差し込み口)の一覧と編集。</summary>
        void DrawSlotEditor()
        {
            Text("Menu Slot(メニューの差し込み口)", EditorStyles.boldLabel);
            Text("Module のメニューを入れる先のメニューに名前を付けておくものです(衣装・ギミックなど)。メニューの階層を名前で指定する方法もあります。", EditorStyles.wordWrappedMiniLabel);
            var slots = family.menuSlots;
            foreach (var s in slots.ToList())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var name = EditorGUILayout.DelayedTextField(s.displayName ?? "", GUILayout.MinWidth(60));
                    var menu = (VRCExpressionsMenu)EditorGUILayout.ObjectField(s.menu, typeof(VRCExpressionsMenu), false, GUILayout.MinWidth(80));
                    var parents = slots.Where(p => p != s).ToList();
                    var parentOptions = new[] { "(親なし)" }.Concat(parents.Select(p => "親: " + AvmpMenuLayer.SlotLabel(p))).ToArray();
                    var pi = EditorGUILayout.Popup(parents.FindIndex(p => p.id == s.parentSlotId) + 1, parentOptions, GUILayout.Width(90));
                    if (EditorGUI.EndChangeCheck()) AvmpEdit.SetSlot(family, s, name, menu, pi == 0 ? "" : parents[pi - 1].id);
                    if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(RemoveW)))
                    {
                        var users = AvmpEdit.ModulesUsingSlot(family, s.id);
                        if (users.Length == 0 || EditorUtility.DisplayDialog("AVMP",
                                $"Slot「{AvmpMenuLayer.SlotLabel(s)}」は {string.Join(", ", users.Select(u => u.name))} が使っています。外すと、それらのメニューは入らなくなります(検証でエラーになります)。外しますか？(Undo で戻せます)", "外す", "キャンセル"))
                        {
                            AvmpEdit.RemoveSlot(family, s);
                        }
                        GUIUtility.ExitGUI();
                    }
                }
                var used = AvmpEdit.ModulesUsingSlot(family, s.id).Length;
                Text($"   id: {s.id}   項目 {(s.menu != null ? s.menu.controls.Count : 0)} 個 / 使っている Module {used} 個", EditorStyles.miniLabel);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                VRCExpressionsMenu add;
                using (new LabelWidthScope(70)) add = (VRCExpressionsMenu)EditorGUILayout.ObjectField("Slot を追加", null, typeof(VRCExpressionsMenu), false);
                if (add != null) AvmpEdit.AddSlot(family, add.name, add);
            }
        }

        // ===================== Layer =====================

        /// <summary>Module のレイヤー(controller)と、中のレイヤー・animation。scene のアバターが開いていればパスを確認する。</summary>
        void DrawLayerEntries(AvatarModule m, AvmpVariant v)
        {
            var avatar = v != null ? _avatar : null;
            var modules = v != null ? family.ResolveModules(v).ToList() : new List<AvatarModule>();
            using (new LabelWidthScope(48))
            {
                foreach (var l in m.layers.ToList())
                {
                    // 1行目: 種類 + controller + ×、2行目: WD 合わせ
                    using (IndentedRow())
                    {
                        EditorGUI.BeginChangeCheck();
                        var type = (VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.AnimLayerType)EditorGUILayout.EnumPopup(l.layerType, GUILayout.Width(76));
                        var controller = (RuntimeAnimatorController)EditorGUILayout.ObjectField(l.controller, typeof(RuntimeAnimatorController), false, GUILayout.MinWidth(60));
                        if (EditorGUI.EndChangeCheck()) AvmpEdit.SetLayer(m, l, type, controller, l.matchAvatarWriteDefaults);
                        if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(RemoveW)))
                        {
                            AvmpEdit.RemoveLayer(m, l);
                            GUIUtility.ExitGUI();
                        }
                    }
                    using (IndentedRow())
                    {
                        var wd = EditorGUILayout.ToggleLeft(new GUIContent("Write Defaults をアバターに合わせる", "MA Merge Animator の設定。統合で作った Module はオフ(元の設定のまま)"), l.matchAvatarWriteDefaults, EditorStyles.miniLabel);
                        if (wd != l.matchAvatarWriteDefaults) AvmpEdit.SetLayer(m, l, l.layerType, l.controller, wd);
                    }
                    if (l.controller == null)
                    {
                        using (IndentedRow()) Text("controller 未設定", EditorStyles.miniLabel);
                        continue;
                    }

                    var layers = AvmpMenuLayer.Layers(l.controller);
                    Dictionary<AnimationClip, List<string>> missing = null;
                    if (avatar != null)
                    {
                        var key = (l.controller, avatar.GetInstanceID(), v.id);
                        if (!_missingCache.TryGetValue(key, out missing))
                        {
                            missing = AvmpMenuLayer.MissingPaths(l.controller, avatar.transform, modules);
                            _missingCache[key] = missing;
                        }
                    }
                    var summary = $"{layers.Count} レイヤー / {layers.SelectMany(x => x.clips).Distinct().Count()} animation";
                    var tip = "開くと、レイヤーと animation の一覧が出ます";
                    if (missing != null) summary += missing.Count == 0 ? " / パス OK" : $" / ⚠ パス不明 {missing.Count}";
                    else if (v != null) tip += "。scene を開くと、animation が動かすオブジェクトがアバターにあるか確認します";
                    if (missing != null && missing.Count > 0) tip = $"animation {missing.Count} 個に、アバターに無いオブジェクトのパスがあります(開いて確認)";
                    var openKey = $"{m.GetInstanceID()}/{l.controller.GetInstanceID()}";
                    var open = _openKeys.Contains(openKey);
                    var style = new GUIStyle(EditorStyles.foldout);
                    if (missing != null && missing.Count > 0) style.normal.textColor = style.onNormal.textColor = new Color(1f, 0.55f, 0.2f);
                    bool nowOpen;
                    using (IndentedRow())
                    {
                        var fr = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight, GUILayout.MinWidth(0));
                        nowOpen = EditorGUI.Foldout(fr, open, new GUIContent(summary, tip), true, style);
                    }
                    if (nowOpen != open)
                    {
                        if (nowOpen) _openKeys.Add(openKey);
                        else _openKeys.Remove(openKey);
                    }
                    if (!nowOpen) continue;
                    using (IndentedRow())
                    using (new EditorGUILayout.VerticalScope())
                    {
                        foreach (var (name, clips) in layers)
                        {
                            Text($"{name}  ({(clips.Count == 0 ? "animation なし" : $"animation {clips.Count}")})", EditorStyles.miniBoldLabel);
                            {
                                foreach (var clip in clips)
                                {
                                    var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
                                    rect.xMin += 12;
                                    if (missing != null && missing.TryGetValue(clip, out var paths))
                                    {
                                        var shown = string.Join(", ", paths.Take(3)) + (paths.Count > 3 ? $" ほか {paths.Count - 3} 個" : "");
                                        EditorGUI.LabelField(rect, new GUIContent($"⚠ {clip.name}: 見つからない {shown}", string.Join("\n", paths)), EditorStyles.miniLabel);
                                    }
                                    else EditorGUI.LabelField(rect, clip.name, EditorStyles.miniLabel);
                                    HandlePing(rect, clip);
                                }
                            }
                        }
                    }
                }
                AddButton("+ レイヤー", () => AvmpEdit.AddLayer(m));
            }
        }

        // ===================== scene の追加・共通 Module の編集 =====================

        void DrawEdit()
        {
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.45f)))
                {
                    _scrollEditL = EditorGUILayout.BeginScrollView(_scrollEditL);
                    DrawSceneList();
                    EditorGUILayout.Space(10);
                    DrawCommonModuleList();
                    if (sub == SubTab.Menu)
                    {
                        EditorGUILayout.Space(10);
                        DrawSlotEditor();
                    }
                    EditorGUILayout.EndScrollView();
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    _scrollEditR = EditorGUILayout.BeginScrollView(_scrollEditR);
                    DrawModuleEditor();
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        void DrawSceneList()
        {
            Text("scene", EditorStyles.boldLabel);
            foreach (var v in family.variants.ToList())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var name = EditorGUILayout.TextField(v.displayName, GUILayout.MinWidth(80));
                    var scene = EditorGUILayout.ObjectField(v.sceneHint, typeof(SceneAsset), false, GUILayout.MinWidth(100));
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(family, "AVMP: scene を編集");
                        v.displayName = name;
                        v.sceneHint = scene;
                        EditorUtility.SetDirty(family);
                    }
                    if (GUILayout.Button(new GUIContent("付ける", "シーンを開き、アバターに AVMP Variant を付ける(保存はしない)"), GUILayout.Width(48)))
                    {
                        _message = AvmpEdit.AttachToScene(family, v);
                    }
                    if (GUILayout.Button("×", GUILayout.Width(22))
                        && EditorUtility.DisplayDialog("AVMP", $"scene「{Label(v)}」を Family から外しますか？(シーン自体は削除しません。Undo で戻せます)", "外す", "キャンセル"))
                    {
                        AvmpEdit.RemoveVariant(family, v);
                    }
                }
                var bp = string.IsNullOrEmpty(v.blueprintCheckedAt) ? "未確認"
                    : string.IsNullOrEmpty(v.knownBlueprintId) ? "未設定" : v.knownBlueprintId;
                Text(new GUIContent($"   id: {v.id}   Blueprint: {(bp.StartsWith("avtr_") ? AvmpBlueprint.Short(bp) : bp)}", bp), EditorStyles.miniLabel);
            }
            if (family.variants.Count > 0 && GUILayout.Button(new GUIContent("Blueprint ID をまとめて確認",
                    "各 scene のアバターの Blueprint ID を読みます(閉じている scene は一時的に開いてすぐ閉じます)。scene を複製して ID が重複していないかの確認に使います")))
            {
                _message = AvmpBlueprint.Refresh(family);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _newScene = EditorGUILayout.ObjectField("sceneを追加", _newScene, typeof(SceneAsset), false);
                using (new EditorGUI.DisabledScope(_newScene == null))
                {
                    if (GUILayout.Button("追加", GUILayout.Width(48)))
                    {
                        var v = AvmpEdit.AddVariant(family, _newScene);
                        _message = $"scene「{Label(v)}」を追加しました。「付ける」でシーンのアバターに AVMP Variant を付けてください。";
                        _newScene = null;
                    }
                }
            }

            EditorGUILayout.Space(4);
            using (new EditorGUI.DisabledScope(family.variants.Count < 2))
            {
                if (GUILayout.Button(new GUIContent("統合開始",
                        "scene ごとに改変済みのアバターを、AVMP の管理に移します(手順に沿って進めます。確認するまで何も変更しません)"),
                        GUILayout.Height(26)))
                {
                    global::MonakaLabo.AVMP.Editor.Integrate.AvmpIntegrateWindow.Open(family);
                }
            }
            if (family.variants.Count < 2) Text("統合開始には scene が2つ以上必要です。", EditorStyles.miniLabel);
        }

        void DrawCommonModuleList()
        {
            Text("共通 Module", EditorStyles.boldLabel);
            foreach (var m in family.commonModules.Where(m => m != null).ToList())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var style = new GUIStyle(EditorStyles.miniButtonLeft) { alignment = TextAnchor.MiddleLeft };
                    if (GUILayout.Toggle(editingModule == m, m.name, style) && editingModule != m)
                    {
                        editingModule = m;
                        GUI.FocusControl(null);
                    }
                    if (GUILayout.Button(new GUIContent("外す", "共通 Module から外す(アセットは削除しない)"), EditorStyles.miniButtonRight, GUILayout.Width(40)))
                    {
                        AvmpEdit.RemoveCommonModule(family, m);
                        if (editingModule == m) editingModule = null;
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _newModuleName = EditorGUILayout.TextField(_newModuleName, GUILayout.MinWidth(60));
                if (GUILayout.Button("共通Moduleを新規作成", GUILayout.MaxWidth(150), GUILayout.MinWidth(90)))
                {
                    editingModule = AvmpEdit.CreateModule(family, _newModuleName);
                    AvmpEdit.AddCommonModule(family, editingModule);
                }
            }
            AvatarModule existing;
            using (new LabelWidthScope(96)) existing = (AvatarModule)EditorGUILayout.ObjectField("既存Moduleを追加", null, typeof(AvatarModule), false);
            if (existing != null)
            {
                AvmpEdit.AddCommonModule(family, existing);
                editingModule = existing;
            }
        }

        void DrawModuleEditor()
        {
            if (editingModule == null)
            {
                EditorGUILayout.HelpBox("左の共通 Module を選ぶと、ここで中身を編集できます(全 scene に適用)。", MessageType.None);
                return;
            }

            var m = editingModule;
            Text($"{m.name}(全 scene に適用)", EditorStyles.boldLabel);
            var users = AvmpEdit.UsedBy(family, m);
            var excluded = family.variants.Where(v => AvmpEdit.IsExcluded(v, m)).Select(Label).ToArray();
            Text($"使用中: {users.Length} scene" + (excluded.Length > 0 ? $"(除外: {string.Join(", ", excluded)})" : ""), EditorStyles.miniLabel);
            EditorGUILayout.Space(4);

            switch (sub)
            {
                case SubTab.Parameter:
                    DrawTableHeader(true);
                    DrawDefinitionRows(m);
                    var overridden = family.variants
                        .Where(v => m.parameters.Any(p => AvmpEdit.FindOverride(v, p.name) != null)).Select(Label).ToArray();
                    if (overridden.Length > 0)
                    {
                        EditorGUILayout.HelpBox($"{string.Join(", ", overridden)} では一部の値を上書きしています(上書きが優先されます)。", MessageType.Info);
                    }
                    break;
                case SubTab.Prefab:
                    DrawPrefabFields(m);
                    break;
                case SubTab.Menu:
                    DrawMenuEntries(m);
                    break;
                default:
                    DrawLayerEntries(m, null);
                    Text("animation が動かすオブジェクトがアバターにあるかは、管理画面で scene を選ぶと確認できます。", EditorStyles.wordWrappedMiniLabel);
                    break;
            }
        }

        // ===================== 表の描画 =====================

        void DrawTableHeader(bool withRemove)
        {
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
            var c = Columns(row, withRemove);
            GUI.Label(c[0], "Name", EditorStyles.miniBoldLabel);
            GUI.Label(c[1], "Type", EditorStyles.miniBoldLabel);
            GUI.Label(c[2], "Default", EditorStyles.miniBoldLabel);
            GUI.Label(c[3], "Saved", EditorStyles.miniBoldLabel);
            GUI.Label(c[4], "Sync", EditorStyles.miniBoldLabel);
        }

        static Rect[] Columns(Rect row, bool withRemove)
        {
            // 狭いときは Type / Default / Saved / Sync の列を詰める(Name に最低 70 は残す)
            var compact = row.width < 330;
            float TypeW = compact ? 40 : 58, DefaultW = compact ? 44 : 64, FlagW = compact ? 34 : 44;
            var indent = compact ? 8f : 16f;
            var fixedW = TypeW + DefaultW + FlagW * 2 + (withRemove ? RemoveW : 0);
            var nameW = Mathf.Max(50, row.width - fixedW - indent);
            var x = row.x + indent;
            var h = row.height;
            var r = new Rect[6];
            r[0] = new Rect(x, row.y, nameW - 4, h); x += nameW;
            r[1] = new Rect(x, row.y, TypeW - 4, h); x += TypeW;
            r[2] = new Rect(x, row.y, DefaultW - 4, h); x += DefaultW;
            var pad = compact ? 6 : 10;
            r[3] = new Rect(x + pad, row.y, FlagW - pad, h); x += FlagW;
            r[4] = new Rect(x + pad, row.y, FlagW - pad, h); x += FlagW;
            r[5] = new Rect(x, row.y, RemoveW, h);
            return r;
        }

        static Rect RowRect() =>
            GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight + 2, GUILayout.ExpandWidth(true));

        static void EmptyRow() => Text("      (パラメータなし)", EditorStyles.miniLabel);

        void DrawRowReadOnly(AvmpParameter p)
        {
            var c = Columns(RowRect(), false);
            using (new EditorGUI.DisabledScope(true))
            {
                GUI.Label(c[0], p.name);
                GUI.Label(c[1], p.type.ToString().ToLower());
                DefaultField(c[2], p.type, p.defaultValue);
                EditorGUI.Toggle(c[3], p.saved);
                EditorGUI.Toggle(c[4], p.synced);
            }
        }

        /// <summary>scene 選択中の共通パラメータ行。編集するとその scene だけの上書きになる。</summary>
        void DrawRowOverride(AvmpVariant v, AvmpParameter def)
        {
            var eff = v.Effective(def);
            var c = Columns(RowRect(), false);
            GUI.Label(c[0], def.name);
            GUI.Label(c[1], def.type.ToString().ToLower());

            OverrideCell(v, def, AvmpOverrideField.Default, c[2], () => DefaultField(c[2], def.type, eff.defaultValue), eff.defaultValue);
            OverrideCell(v, def, AvmpOverrideField.Saved, c[3], () => EditorGUI.Toggle(c[3], eff.saved) ? 1 : 0, eff.saved ? 1 : 0);
            OverrideCell(v, def, AvmpOverrideField.Synced, c[4], () => EditorGUI.Toggle(c[4], eff.synced) ? 1 : 0, eff.synced ? 1 : 0);
        }

        void OverrideCell(AvmpVariant v, AvmpParameter def, AvmpOverrideField field, Rect rect, System.Func<float> draw, float current)
        {
            var overridden = AvmpEdit.IsOverridden(v, def.name, field);
            if (overridden && Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(new Rect(rect.x - 2, rect.y, rect.width + 4, rect.height), OverrideTint);
            }

            if (Event.current.type == EventType.ContextClick && rect.Contains(Event.current.mousePosition))
            {
                var menu = new GenericMenu();
                if (overridden) menu.AddItem(new GUIContent("上書きを解除"), false, () => AvmpEdit.ClearOverride(family, v, def.name, field));
                else menu.AddDisabledItem(new GUIContent("上書きを解除"));
                menu.ShowAsContext();
                Event.current.Use();
                return;
            }

            EditorGUI.BeginChangeCheck();
            var value = draw();
            if (EditorGUI.EndChangeCheck() && !Mathf.Approximately(value, current))
            {
                AvmpEdit.SetOverride(family, v, def, field, value);
            }
        }

        /// <summary>Module の定義値を直接編集する行(全 scene に適用)。</summary>
        void DrawDefinitionRows(AvatarModule m)
        {
            for (var i = 0; i < m.parameters.Count; i++)
            {
                var p = m.parameters[i];
                var c = Columns(RowRect(), true);
                EditorGUI.BeginChangeCheck();
                var name = EditorGUI.DelayedTextField(c[0], p.name);
                var type = (AvmpParameterType)EditorGUI.EnumPopup(c[1], p.type);
                var def = DefaultField(c[2], type, p.defaultValue);
                var saved = EditorGUI.Toggle(c[3], p.saved);
                var synced = EditorGUI.Toggle(c[4], p.synced);
                var remove = GUI.Button(c[5], "×", EditorStyles.miniButton);
                if (EditorGUI.EndChangeCheck() || remove)
                {
                    Undo.RecordObject(m, "AVMP: Parameter を編集");
                    if (remove)
                    {
                        m.parameters.RemoveAt(i);
                    }
                    else
                    {
                        p.name = name;
                        p.type = type;
                        p.defaultValue = def;
                        p.saved = saved;
                        p.synced = synced;
                    }
                    EditorUtility.SetDirty(m);
                    if (remove) GUIUtility.ExitGUI(); // リストを変更したので、この描画は打ち切る
                }
            }

            var add = RowRect();
            if (GUI.Button(new Rect(add.x + 16, add.y, 120, add.height), "+ Parameter", EditorStyles.miniButton))
            {
                Undo.RecordObject(m, "AVMP: Parameter を追加");
                m.parameters.Add(new AvmpParameter { name = $"{m.name}_Param{m.parameters.Count + 1}" });
                EditorUtility.SetDirty(m);
            }
        }

        static float DefaultField(Rect r, AvmpParameterType type, float value)
        {
            switch (type)
            {
                case AvmpParameterType.Bool:
                    return EditorGUI.Toggle(r, value > 0.5f) ? 1 : 0;
                case AvmpParameterType.Int:
                    return Mathf.Clamp(EditorGUI.IntField(r, Mathf.RoundToInt(value)), 0, 255);
                default:
                    return Mathf.Clamp(EditorGUI.FloatField(r, value), -1f, 1f);
            }
        }

        // ===================== 共通部品 =====================

        bool Foldout(Object key, string label, bool defaultOpen, System.Action contextMenu = null)
        {
            var row = GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight + 4, GUILayout.ExpandWidth(true));
            if (!_foldouts.TryGetValue(key, out var open)) open = defaultOpen;
            if (contextMenu != null && Event.current.type == EventType.ContextClick && row.Contains(Event.current.mousePosition))
            {
                contextMenu();
                Event.current.Use();
            }
            open = EditorGUI.Foldout(new Rect(row.x + 12, row.y + 2, row.width - 12, EditorGUIUtility.singleLineHeight), open, label, true);
            _foldouts[key] = open;
            return open;
        }

        static void HandlePing(Rect row, Object target)
        {
            if (Event.current.type == EventType.MouseDown && Event.current.clickCount == 2 && row.Contains(Event.current.mousePosition))
            {
                EditorGUIUtility.PingObject(target);
                Event.current.Use();
            }
        }

        static void DrawBorder(Rect r, Color color)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 2), color);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2, r.width, 2), color);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 2, r.height), color);
            EditorGUI.DrawRect(new Rect(r.xMax - 2, r.y, 2, r.height), color);
        }

        void DrawFooter()
        {
            var issues = AvmpValidator.Validate(family);
            var errors = issues.Count(i => i.severity == AvmpSeverity.Error);
            var warnings = issues.Count(i => i.severity == AvmpSeverity.Warning);

            if (!string.IsNullOrEmpty(_message))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(_message, MessageType.Info);
                    if (GUILayout.Button("×", GUILayout.Width(22), GUILayout.Height(38))) _message = null;
                }
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _showIssues = GUILayout.Toggle(_showIssues, $"検証: エラー {errors} / 警告 {warnings}", EditorStyles.toolbarButton, GUILayout.Width(180));
                GUILayout.FlexibleSpace();
            }
            if (!_showIssues) return;

            _scrollIssues = EditorGUILayout.BeginScrollView(_scrollIssues, GUILayout.Height(110));
            if (issues.Count == 0) Text("問題は見つかりませんでした。");
            foreach (var issue in issues)
            {
                var type = issue.severity == AvmpSeverity.Error ? MessageType.Error
                    : issue.severity == AvmpSeverity.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.HelpBox(issue.message, type);
                if (issue.context != null) HandlePing(GUILayoutUtility.GetLastRect(), issue.context);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
