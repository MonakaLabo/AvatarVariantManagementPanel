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
    public class AvmpWindow : EditorWindow
    {
        public enum TopTab { Manage, Edit }
        public enum SubTab { Parameter, Menu, Layer, Prefab }

        static readonly string[] TopLabels = { "管理画面", "sceneの追加・共通Moduleの編集" };
        static readonly string[] SubLabels = { "Parameter", "Menu", "Layer", "Prefab" };

        // 上書き中の表示色
        static readonly Color OverrideTint = new Color(1f, 0.6f, 0.15f, 0.35f);
        static readonly Color ScenePaneTint = new Color(1f, 0.6f, 0.15f, 0.08f);
        static readonly Color SelectedCard = new Color(0.25f, 0.5f, 0.9f, 0.45f);
        static readonly Color CardBg = new Color(0.5f, 0.5f, 0.5f, 0.25f);

        const float TypeW = 58, DefaultW = 64, FlagW = 44, RemoveW = 22;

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

        [MenuItem("Tools/AVMP/Panel")]
        public static AvmpWindow Open()
        {
            var w = GetWindow<AvmpWindow>();
            w.titleContent = new GUIContent("AVMP", EditorGUIUtility.IconContent("SceneAsset Icon").image);
            w.minSize = new Vector2(820, 420);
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

        void OnEnable() => Undo.undoRedoPerformed += Repaint;
        void OnDisable() => Undo.undoRedoPerformed -= Repaint;

        AvmpVariant SelectedVariant => family != null ? family.FindVariant(selectedVariantId) : null;

        static string Label(AvmpVariant v) => string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;

        // =====================================================================

        void OnGUI()
        {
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
            }

            top = (TopTab)GUILayout.Toolbar((int)top, TopLabels, GUILayout.Height(26));
            sub = (SubTab)GUILayout.Toolbar((int)sub, SubLabels);
            EditorGUILayout.Space(4);

            if (top == TopTab.Manage) DrawManage();
            else DrawEdit();

            DrawFooter();
            CompletedGuiCount++;
        }

        // ===================== 管理画面 =====================

        void DrawManage()
        {
            if (sub == SubTab.Menu || sub == SubTab.Layer)
            {
                EditorGUILayout.HelpBox($"管理画面の {SubLabels[(int)sub]} タブは今後のバージョンで実装予定です。それまでは「共通Moduleの編集」タブで編集できます。", MessageType.Info);
                GUILayout.FlexibleSpace();
                return;
            }

            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(position.width * 0.42f))) DrawCommonPane();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(230))) DrawSceneCards();
                using (new EditorGUILayout.VerticalScope()) DrawVariantPane();
            }
        }

        void DrawCommonPane()
        {
            var v = SelectedVariant;
            var rect = EditorGUILayout.BeginVertical(GUILayout.ExpandHeight(true));
            if (v != null && Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, ScenePaneTint);
                DrawBorder(rect, new Color(OverrideTint.r, OverrideTint.g, OverrideTint.b, 0.9f));
            }

            if (sub == SubTab.Prefab)
            {
                DrawCommonPrefabs(v);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.LabelField(
                v == null ? "全sceneで共通のParameter(定義値・読み取り専用)" : $"{Label(v)} での値(このsceneだけに適用)",
                EditorStyles.boldLabel);

            if (v == null)
            {
                EditorGUILayout.LabelField("定義値の編集は「共通Moduleの編集」タブで行います。scene を選ぶと、その scene だけの値を編集できます。", EditorStyles.wordWrappedMiniLabel);
            }
            else
            {
                var syncChanged = v.parameterOverrides.Where(o => o.overrideSynced).Select(o => o.name).ToArray();
                if (syncChanged.Length > 0)
                {
                    EditorGUILayout.HelpBox($"Sync を上書き中: {string.Join(", ", syncChanged)}\n他の人から見た挙動が、ほかの scene と変わります。", MessageType.Warning);
                }
            }

            DrawTableHeader(false);
            _scrollLeft = EditorGUILayout.BeginScrollView(_scrollLeft);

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
                EditorGUILayout.LabelField("   Family の Base Parameters が未設定です(bit 数には含まれません)。", EditorStyles.miniLabel);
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
            EditorGUILayout.LabelField("scene", EditorStyles.boldLabel);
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
                GUI.Label(new Rect(tx, rect.y + 18, rect.width - 60, lh), $"個別: {v.modules.Count(m => m != null)}件 / 共通除外: {v.excludedCommon.Count(m => m != null)}件");
                GUI.Label(new Rect(tx, rect.y + 32, rect.width - 60, lh), $"値の上書き: {v.parameterOverrides.Count}件");
                var style = new GUIStyle(EditorStyles.label);
                if (bits > AvmpValidator.MaxSyncedBits) style.normal.textColor = red;
                GUI.Label(new Rect(tx, rect.y + 46, rect.width - 60, lh), $"合計 {bits} / {AvmpValidator.MaxSyncedBits} bits", style);
                var duplicate = !string.IsNullOrEmpty(v.knownBlueprintId) && family.variants.Count(x => x.knownBlueprintId == v.knownBlueprintId) > 1;
                var bpStyle = new GUIStyle(EditorStyles.miniLabel);
                if (duplicate) bpStyle.normal.textColor = red;
                var bp = string.IsNullOrEmpty(v.blueprintCheckedAt) ? "Blueprint: 未確認(右クリックで確認)"
                    : string.IsNullOrEmpty(v.knownBlueprintId) ? "Blueprint: 未設定(初回アップロードで発行)"
                    : (duplicate ? "⚠ Blueprint 重複: " : "Blueprint: ") + AvmpBlueprint.Short(v.knownBlueprintId);
                GUI.Label(new Rect(tx, rect.y + 62, rect.width - 60, lh), new GUIContent(bp, v.knownBlueprintId), bpStyle);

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
            var what = sub == SubTab.Prefab ? "Prefab" : "Parameter";
            if (v == null)
            {
                EditorGUILayout.LabelField($"選択中の scene に個別の {what}", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("中央の scene をクリックして選択してください。", MessageType.None);
                return;
            }

            EditorGUILayout.LabelField($"{Label(v)} に個別の {what}", EditorStyles.boldLabel);
            if (sub == SubTab.Parameter) DrawTableHeader(true);
            _scrollRight = EditorGUILayout.BeginScrollView(_scrollRight);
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
                    if (sub == SubTab.Prefab)
                    {
                        if (shared) EditorGUILayout.LabelField("   Prefab は Module ごとの設定です(変更すると共有している scene すべてに適用)。", EditorStyles.wordWrappedMiniLabel);
                        DrawPrefabFields(m);
                    }
                    else if (!shared) DrawDefinitionRows(m);
                    else DrawSharedModuleRows(v, m);
                }
            }

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                _newModuleName = EditorGUILayout.TextField(_newModuleName);
                if (GUILayout.Button("個別Moduleを新規作成", GUILayout.Width(150)))
                {
                    var m = AvmpEdit.CreateModule(family, _newModuleName);
                    AvmpEdit.AddVariantModule(family, v, m);
                }
            }
            var existing = (AvatarModule)EditorGUILayout.ObjectField("既存Moduleを追加", null, typeof(AvatarModule), false);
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

        void DrawCommonPrefabs(AvmpVariant v)
        {
            EditorGUILayout.LabelField("全sceneで共通のPrefab", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("ビルド時にアバターへ生成する Prefab です(MA 対応の外部ギミックなど)。変更は全 scene に適用されます。scene を選ぶと、その scene で除外している Module が分かります。", EditorStyles.wordWrappedMiniLabel);
            _scrollLeft = EditorGUILayout.BeginScrollView(_scrollLeft);
            foreach (var m in family.commonModules.Where(m => m != null).ToList())
            {
                var excluded = v != null && AvmpEdit.IsExcluded(v, m);
                if (!ModuleHeader(m, v, excluded)) continue;
                using (new EditorGUI.DisabledScope(excluded)) DrawPrefabFields(m);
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
            using (new EditorGUI.IndentLevelScope(2))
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
                    EditorGUILayout.LabelField($"→ ビルド時に {at} へ「{shown}」として生成", EditorStyles.miniLabel);
                }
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
            EditorGUILayout.LabelField("scene", EditorStyles.boldLabel);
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
                EditorGUILayout.LabelField($"   id: {v.id}   Blueprint: {bp}", EditorStyles.miniLabel);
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
            if (family.variants.Count < 2) EditorGUILayout.LabelField("統合開始には scene が2つ以上必要です。", EditorStyles.miniLabel);
        }

        void DrawCommonModuleList()
        {
            EditorGUILayout.LabelField("共通 Module", EditorStyles.boldLabel);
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
                _newModuleName = EditorGUILayout.TextField(_newModuleName);
                if (GUILayout.Button("共通Moduleを新規作成", GUILayout.Width(150)))
                {
                    editingModule = AvmpEdit.CreateModule(family, _newModuleName);
                    AvmpEdit.AddCommonModule(family, editingModule);
                }
            }
            var existing = (AvatarModule)EditorGUILayout.ObjectField("既存Moduleを追加", null, typeof(AvatarModule), false);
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
            EditorGUILayout.LabelField($"{m.name}(全 scene に適用)", EditorStyles.boldLabel);
            var users = AvmpEdit.UsedBy(family, m);
            var excluded = family.variants.Where(v => AvmpEdit.IsExcluded(v, m)).Select(Label).ToArray();
            EditorGUILayout.LabelField($"使用中: {users.Length} scene" + (excluded.Length > 0 ? $"(除外: {string.Join(", ", excluded)})" : ""), EditorStyles.miniLabel);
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
                default:
                    // 専用 UI ができるまでは、アセットの項目をそのまま編集できるようにしておく
                    var so = new SerializedObject(m);
                    so.Update();
                    var prop = sub == SubTab.Menu ? nameof(AvatarModule.menuEntries) : nameof(AvatarModule.layers);
                    EditorGUILayout.PropertyField(so.FindProperty(prop), true);
                    so.ApplyModifiedProperties();
                    EditorGUILayout.HelpBox("専用の編集画面は今後のバージョンで実装予定です。", MessageType.None);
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
            const float indent = 16;
            var fixedW = TypeW + DefaultW + FlagW * 2 + (withRemove ? RemoveW : 0);
            var nameW = Mathf.Max(60, row.width - fixedW - indent);
            var x = row.x + indent;
            var h = row.height;
            var r = new Rect[6];
            r[0] = new Rect(x, row.y, nameW - 4, h); x += nameW;
            r[1] = new Rect(x, row.y, TypeW - 4, h); x += TypeW;
            r[2] = new Rect(x, row.y, DefaultW - 4, h); x += DefaultW;
            r[3] = new Rect(x + 10, row.y, FlagW - 10, h); x += FlagW;
            r[4] = new Rect(x + 10, row.y, FlagW - 10, h); x += FlagW;
            r[5] = new Rect(x, row.y, RemoveW, h);
            return r;
        }

        static Rect RowRect() =>
            GUILayoutUtility.GetRect(0, EditorGUIUtility.singleLineHeight + 2, GUILayout.ExpandWidth(true));

        static void EmptyRow() => EditorGUILayout.LabelField("      (パラメータなし)", EditorStyles.miniLabel);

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
            if (issues.Count == 0) EditorGUILayout.LabelField("問題は見つかりませんでした。");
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
