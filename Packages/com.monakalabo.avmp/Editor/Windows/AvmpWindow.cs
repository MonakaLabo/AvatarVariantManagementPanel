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
    /// AVMP のメイン画面。左に「共通部分」と scene のカード、右に Module のカード(AvmpWindow.Cards.cs)。
    /// 詳細は別のウィンドウ(AvmpWindow.Detail.cs)。このファイルは共通の部品と、詳細で使う描画。
    /// </summary>
    public partial class AvmpWindow : EditorWindow
    {
        // 上書き中の表示色
        static readonly Color OverrideTint = new Color(1f, 0.6f, 0.15f, 0.35f);
        static readonly Color SelectedCard = new Color(0.25f, 0.5f, 0.9f, 0.45f);
        static readonly Color CardBg = new Color(0.5f, 0.5f, 0.5f, 0.25f);

        const float RemoveW = 22;
        static GUIStyle _paneStyle;
        /// <summary>枠付きペインの内側の余白(チェックが枠に重ならないように)</summary>
        static GUIStyle PaneStyle => _paneStyle ?? (_paneStyle = new GUIStyle { padding = new RectOffset(5, 3, 3, 3) });

        public AvatarFamily family;
        public string selectedVariantId;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        Vector2 _scrollIssues;
        readonly Dictionary<Object, bool> _foldouts = new Dictionary<Object, bool>();
        Object _newScene;
        string _message;
        bool _showIssues;
        List<AvmpIssue> _issues;
        double _nextBlueprintSync;
        /// <summary>選択中の scene のアバター(開いているときだけ)</summary>
        VRC.SDK3.Avatars.Components.VRCAvatarDescriptor _avatar;
        /// <summary>animation のパス確認の結果(シーン・アセットが変わったら捨てる)</summary>
        readonly Dictionary<(RuntimeAnimatorController, int, string), Dictionary<AnimationClip, List<string>>> _missingCache =
            new Dictionary<(RuntimeAnimatorController, int, string), Dictionary<AnimationClip, List<string>>>();
        readonly HashSet<string> _openKeys = new HashSet<string>();

        [MenuItem("Tools/MonakaLabo/AVMP/Panel")]
        public static AvmpWindow Open()
        {
            // 詳細ウィンドウも同じ型なので、一覧のウィンドウだけを探す
            var w = Resources.FindObjectsOfTypeAll<AvmpWindow>().FirstOrDefault(x => !x.detailOnly) ?? CreateWindow<AvmpWindow>();
            w.Show();
            w.Focus();
            w.titleContent = new GUIContent("AVMP", EditorGUIUtility.IconContent("SceneAsset Icon").image);
            w.minSize = new Vector2(720, 400);
            if (w.family == null) w.family = RememberedFamily();
            return w;
        }

        public static AvmpWindow Open(AvatarFamily family)
        {
            var w = Open();
            w.family = family;
            Remember(family);
            return w;
        }

        /// <summary>履歴の置き場所を確かめた Family(開くたびに 1 回だけ)</summary>
        [System.NonSerialized] AvatarFamily _historyCheckedFor;

        const string LastFamilyKey = "AVMP.LastFamily";

        /// <summary>
        /// 前に開いた Family(このプロジェクトの Library に GUID を覚えておく)。
        /// 覚えていなければ、プロジェクトに Family が 1 つだけならそれ。
        /// </summary>
        public static AvatarFamily RememberedFamily()
        {
            var guid = EditorUserSettings.GetConfigValue(LastFamilyKey);
            var path = string.IsNullOrEmpty(guid) ? null : AssetDatabase.GUIDToAssetPath(guid);
            var f = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<AvatarFamily>(path);
            if (f != null) return f;
            var all = AssetDatabase.FindAssets("t:" + nameof(AvatarFamily));
            return all.Length == 1 ? AssetDatabase.LoadAssetAtPath<AvatarFamily>(AssetDatabase.GUIDToAssetPath(all[0])) : null;
        }

        /// <summary>開いた Family を覚えておく(次に AVMP ウィンドウを開いた時に選んだ状態にする)。</summary>
        public static void Remember(AvatarFamily family)
        {
            if (family == null) return;
            var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(family));
            if (!string.IsNullOrEmpty(guid)) EditorUserSettings.SetConfigValue(LastFamilyKey, guid);
        }

        /// <summary>Family を開いて、その scene のカードを選んだ状態にする(AVMP Variant のインスペクターから)。</summary>
        public static AvmpWindow Open(AvatarFamily family, string variantId)
        {
            var w = Open(family);
            if (family != null && family.variants.Any(v => v.id == variantId))
            {
                w.commonSelected = false;
                w.selectedVariantId = variantId;
            }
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
            // Ctrl+Z で戻した Menu の並びを、すぐ出し直す
            _menuTreeStale = true;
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
                var picked = (AvatarFamily)EditorGUILayout.ObjectField(family, typeof(AvatarFamily), false, GUILayout.Width(260));
                if (picked != family)
                {
                    family = picked;
                    Remember(picked);
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("マニュアル", "使い方と用語の説明(ブラウザで開きます)"), EditorStyles.toolbarButton)) AvmpManual.Open(AvmpManual.Index);
            }

            if (family == null)
            {
                AvmpGui.Paragraph("Avatar Family を指定してください(Project で Create → MonakaLabo → AVMP → Avatar Family)。");
                CompletedGuiCount++;
                return;
            }

            // 前の版は履歴とバックアップを編集用 scene のフォルダに作っていたので、Family の隣に移す
            // (描画の途中でアセットを動かさないよう、次の Editor の更新で。delayCall は Unity が裏にあると呼ばれないことがある)
            if (_historyCheckedFor != family)
            {
                _historyCheckedFor = family;
                var f = family;
                EditorApplication.CallbackFunction move = null;
                move = () =>
                {
                    EditorApplication.update -= move;
                    if (f == null) return;
                    EditScene.AvmpEditSceneGenerator.MoveHistoryNextToFamily(f);
                    EditScene.AvmpRollback.MoveBackupsNextToFamily(f);
                };
                EditorApplication.update += move;
            }

            // 開いている scene の Blueprint ID を時々読み直す(scene は開かない)
            if (Event.current.type == EventType.Layout && EditorApplication.timeSinceStartup > _nextBlueprintSync)
            {
                _nextBlueprintSync = EditorApplication.timeSinceStartup + 2;
                AvmpBlueprint.SyncLoaded(family);
                // 古い Family は Module のライブラリが空なので、使われている Module で埋める
                AvmpEdit.SyncLibrary(family);
            }

            // 元の scene(編集用 scene を作る前の scene)を開いていたら警告
            foreach (var (scene, _, v) in EditScene.AvmpOriginalSceneWarning.LoadedOriginals(family))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    AvmpGui.Callout(AvmpCalloutKind.Warning, EditScene.AvmpOriginalSceneWarning.Message(scene, v));
                    if (GUILayout.Button("編集用 scene を開く", GUILayout.Width(90), GUILayout.Height(38)))
                    {
                        EditScene.AvmpOriginalSceneWarning.OpenEditScene(v);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            EditorGUILayout.Space(2);
            DrawCards();

            DrawFooter();
            CompletedGuiCount++;
        }

        void DrawBaseGroup()
        {
            var key = (Object)family;
            var open = Foldout(key, "Base(アバター標準)", true);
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

        void SceneCardMenu(AvmpVariant v)
        {
            var menu = new GenericMenu();
            if (v.HasEditScene && v.sceneHint != null)
            {
                menu.AddItem(new GUIContent("編集用 scene を開く"), false, () => EditScene.AvmpOriginalSceneWarning.OpenEditScene(v));
                menu.AddItem(new GUIContent("履歴…"), false, () => EditScene.AvmpHistoryWindow.Open(family));
                menu.AddItem(new GUIContent($"「{Label(v)}」を元に新しい scene…"), false, () => EditScene.AvmpDuplicateSceneWindow.Open(family, v));
                menu.AddSeparator("");
            }
            // Project ウィンドウで scene のアセットを光らせる(Module の「Project で表示」と同じ)
            if (v.sceneHint != null) menu.AddItem(new GUIContent(v.HasEditScene ? "編集用 scene を Project で表示" : "scene を Project で表示"), false, () => EditorGUIUtility.PingObject(v.sceneHint));
            if (v.HasEditScene && v.originalScene != null) menu.AddItem(new GUIContent("元の scene を Project で表示"), false, () => EditorGUIUtility.PingObject(v.originalScene));
            if (v.sceneHint != null) menu.AddSeparator("");
            var count = v.parameterOverrides.Count;
            if (count > 0)
            {
                menu.AddItem(new GUIContent($"この scene の値の上書きを全て解除({count} 件)"), false, () =>
                {
                    if (EditorUtility.DisplayDialog("AVMP", $"「{Label(v)}」の値の上書き {count} 件を全て解除し、Module の定義値に戻しますか？", "解除", "キャンセル"))
                    {
                        AvmpEdit.ClearAllOverrides(family, v);
                    }
                });
            }
            else menu.AddDisabledItem(new GUIContent("この scene の値の上書きを全て解除"));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Blueprint ID を確認(全 scene)"), false, () => _message = AvmpBlueprint.Refresh(family));
            menu.AddItem(new GUIContent("Blueprint ID を外す…"), false, () => ConfirmDetach(v));
            menu.ShowAsContext();
        }

        /// <summary>
        /// Blueprint ID を外す確認(scene カードの右クリックと詳細ウィンドウで共通)。
        /// いつ使うか(scene を複製したときの重複)は、マニュアルの Blueprint ID のページに書く。
        /// </summary>
        void ConfirmDetach(AvmpVariant v)
        {
            var choice = EditorUtility.DisplayDialogComplex("AVMP: Blueprint ID を外す",
                $"「{Label(v)}」のアバターの Blueprint ID を外します(VRChat SDK の Detach と同じ)。\n\n" +
                "次回のアップロード時に、新しいアバターとして登録されます(VRChat 上の現在のアバターは変更されず残ります)。",
                "外す", "キャンセル", "マニュアル");
            if (choice == 0) _message = AvmpBlueprint.Detach(family, v);
            else if (choice == 2) AvmpManual.Open(AvmpManual.BlueprintId);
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
                    var prefab = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Prefab", "ビルド時にアバターへ生成する Prefab(空欄なら生成しない)"), m.prefab, typeof(GameObject), false);
                    using (new EditorGUI.DisabledScope(prefab == null))
                    {
                        var name = EditorGUILayout.DelayedTextField(new GUIContent("生成名",
                            "生成する GameObject の名前(空欄なら Prefab の名前)。FX の animation が参照するパスを保つために使います"), m.prefabObjectName ?? "");
                        var parent = EditorGUILayout.DelayedTextField(new GUIContent("配置場所",
                            "生成する親のパス(アバタールートから。例: Armature/Hips)。空欄ならアバター直下"), m.prefabParentPath ?? "");
                        if (EditorGUI.EndChangeCheck()) AvmpEdit.SetPrefab(m, prefab, name, parent);
                    }
                    if (m.prefab != null)
                    {
                        var shown = string.IsNullOrEmpty(m.prefabObjectName) ? m.prefab.name : m.prefabObjectName;
                        var at = string.IsNullOrEmpty(m.prefabParentPath) ? "アバター直下" : m.prefabParentPath;
                        Text($"→ ビルド時に {at} へ「{shown}」として生成", EditorStyles.wordWrappedLabel);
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
            var options = new[] { "Menu の階層を指定" }.Concat(slots.Select(s => "Slot: " + AvmpMenuLayer.SlotLabel(s))).ToArray();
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
                            opts = options.Concat(new[] { $"Slot: {e.slotId}(存在しません)" }).ToArray();
                            slotIndex = opts.Length - 1;
                        }
                        var newIndex = EditorGUILayout.Popup(new GUIContent("配置先", "Slot もしくは Menu の階層"), slotIndex, opts.Select(o => new GUIContent(o)).ToArray(), GUILayout.MinWidth(60));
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
                        var menu = (VRCExpressionsMenu)EditorGUILayout.ObjectField(new GUIContent("Menu", "入れる Menu(Sub Menu として導入します)"), e.menu, typeof(VRCExpressionsMenu), false, GUILayout.MinWidth(60));
                        if (EditorGUI.EndChangeCheck()) AvmpEdit.SetMenuEntry(m, e, e.slotId, e.targetPath, menu);
                        GUILayout.Space(RemoveW + 3);
                    }
                    if (string.IsNullOrEmpty(e.slotId))
                    {
                        using (IndentedRow())
                        {
                            var path = EditorGUILayout.DelayedTextField(new GUIContent("階層",
                                "Sub Menu の名前を / で区切って指定してください(costume/Jacket など)。空欄ならルートに配置します。scene 毎に Menu のコピーが異なっても、名前が同じ場所に導入します"), e.targetPath ?? "");
                            if (path != (e.targetPath ?? "")) AvmpEdit.SetMenuEntry(m, e, "", path, e.menu);
                            if (GUILayout.Button(new GUIContent("▼", "アバターの Menu から選ぶ"), EditorStyles.miniButton, GUILayout.Width(22)))
                            {
                                var root = AvmpMenuLayer.RootMenu(family, _avatar);
                                var gm = new GenericMenu();
                                gm.AddItem(new GUIContent("ルート"), string.IsNullOrEmpty(e.targetPath), () => AvmpEdit.SetMenuEntry(m, e, "", "", e.menu));
                                foreach (var p in AvmpMenuLayer.SubMenuPaths(root))
                                {
                                    gm.AddItem(new GUIContent(p), p == e.targetPath, () => AvmpEdit.SetMenuEntry(m, e, "", p, e.menu));
                                }
                                if (root == null) gm.AddDisabledItem(new GUIContent("(scene を選択して開くか、Family の Base Menu を設定すると候補が表示されます)"));
                                gm.ShowAsContext();
                            }
                        }
                    }
                    var items = e.menu != null ? e.menu.controls.Select(c => c.name).ToArray() : new string[0];
                    using (IndentedRow())
                    {
                        Text(e.menu == null ? "Menu 未設定" : $"項目 {items.Length}: {string.Join(", ", items)}", EditorStyles.wordWrappedLabel);
                    }
                    EditorGUILayout.Space(2);
                }
                AddButton("+ Menu", () => AvmpEdit.AddMenuEntry(m));
            }
        }

        /// <summary>選択中の scene のメニュー構成(Slot・階層ごとに、どの Module の項目が入るか)。</summary>
        void DrawMenuPlan(AvmpVariant v)
        {
            Text($"{Label(v)} の Menu 構成(共通 + 個別)", EditorStyles.boldLabel);
            var root = AvmpMenuLayer.RootMenu(family, _avatar);
            if (root == null)
            {
                Text("アバターの Menu が不明な為、階層指定の項目数は集計できません(scene を開くか、Family の Base Menu を設定してください)。", EditorStyles.wordWrappedLabel);
            }
            var plan = AvmpMenuLayer.Plan(family, v, root);
            if (plan.Count == 0) Text("   (Menu に入る項目はありません)", EditorStyles.miniLabel);
            var red = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(1f, 0.3f, 0.3f) } };
            foreach (var d in plan)
            {
                var count = d.baseCount < 0 ? $"? + {d.AddedCount}" : $"{d.Total} / {AvmpValidator.MaxMenuControls}";
                var label = $"{new string(' ', d.depth * 4)}{d.label}  ({count})";
                Text(d.Over ? label + " 1 階層 8 個まで" : label, d.Over ? red : EditorStyles.boldLabel);
                if (d.baseCount > 0) Text($"{new string(' ', d.depth * 4 + 4)}元からある項目 {d.baseCount}", EditorStyles.miniLabel);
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
            using (new EditorGUILayout.HorizontalScope())
            {
                Text("Menu Slot", EditorStyles.boldLabel);
                AvmpManual.Button(AvmpManual.Menu);
            }
            Text(new GUIContent("Module の Menu の配置先にする Menu に名前を付けておくものです。", "Menu の階層を指定する方法も利用できます。"), EditorStyles.wordWrappedLabel);
            var slots = family.menuSlots;
            foreach (var s in slots.ToList())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var name = EditorGUILayout.DelayedTextField(s.displayName ?? "", GUILayout.MinWidth(60));
                    var menu = (VRCExpressionsMenu)EditorGUILayout.ObjectField(s.menu, typeof(VRCExpressionsMenu), false, GUILayout.MinWidth(80));
                    var parents = slots.Where(p => p != s).ToList();
                    var parentOptions = new[] { "(親無し)" }.Concat(parents.Select(p => "親: " + AvmpMenuLayer.SlotLabel(p))).ToArray();
                    var pi = EditorGUILayout.Popup(parents.FindIndex(p => p.id == s.parentSlotId) + 1, parentOptions, GUILayout.Width(90));
                    if (EditorGUI.EndChangeCheck()) AvmpEdit.SetSlot(family, s, name, menu, pi == 0 ? "" : parents[pi - 1].id);
                    if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(RemoveW)))
                    {
                        var users = AvmpEdit.ModulesUsingSlot(family, s.id);
                        if (users.Length == 0 || EditorUtility.DisplayDialog("AVMP",
                                $"Slot「{AvmpMenuLayer.SlotLabel(s)}」は {string.Join(", ", users.Select(u => u.name))} が使用中です。除去すると、それらの Menu はどこにも入らなくなります。除去しますか？", "除去", "キャンセル"))
                        {
                            AvmpEdit.RemoveSlot(family, s);
                        }
                        GUIUtility.ExitGUI();
                    }
                }
                var used = AvmpEdit.ModulesUsingSlot(family, s.id).Length;
                Text($"   id: {s.id}   項目 {(s.menu != null ? s.menu.controls.Count : 0)} 個 / 使用中の Module {used} 個", EditorStyles.miniLabel);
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
                        var wd = EditorGUILayout.ToggleLeft(new GUIContent("Write Defaults をアバターに合わせる", "MA Merge Animator の設定。統合で作成した Module はオフ"), l.matchAvatarWriteDefaults, EditorStyles.miniLabel);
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
                    var summary = $"{layers.Count} Layer / {layers.SelectMany(x => x.clips).Distinct().Count()} animation";
                    var tip = "Layer と animation の一覧が表示されます";
                    if (missing != null) summary += missing.Count == 0 ? " / パス OK" : $" / パス不明 {missing.Count}";
                    else if (v != null) tip += "。scene を開くと、animation の対象の GameObject がアバターにあるか確認します";
                    if (missing != null && missing.Count > 0) tip = $"animation {missing.Count} 個に、アバターに無い GameObject のパスがあります";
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
                            Text($"{name}  ({(clips.Count == 0 ? "animation 無し" : $"animation {clips.Count}")})", EditorStyles.miniBoldLabel);
                            {
                                foreach (var clip in clips)
                                {
                                    var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
                                    rect.xMin += 12;
                                    if (missing != null && missing.TryGetValue(clip, out var paths))
                                    {
                                        var shown = string.Join(", ", paths.Take(3)) + (paths.Count > 3 ? $" ほか {paths.Count - 3} 個" : "");
                                        EditorGUI.LabelField(rect, new GUIContent($"{clip.name}: 不明 {shown}", string.Join("\n", paths)), EditorStyles.miniLabel);
                                    }
                                    else EditorGUI.LabelField(rect, clip.name, EditorStyles.miniLabel);
                                    HandlePing(rect, clip);
                                }
                            }
                        }
                    }
                }
                AddButton("+ Layer", () => AvmpEdit.AddLayer(m));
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

        /// <summary>Prefab の中の MA Merge Animator(読むだけ)。ビルドでは Prefab と一緒にアバターに入る。</summary>
        void DrawPrefabMergeAnimators(AvatarModule m)
        {
            var merges = AvmpModuleInfo.PrefabMergeAnimators(m).ToList();
            if (merges.Count == 0) return;
            using (IndentedRow()) Text("Prefab の中の MA Merge Animator:", EditorStyles.miniLabel);
            foreach (var a in merges)
            {
                var path = AnimationUtility.CalculateTransformPath(a.transform, m.prefab.transform);
                using (IndentedRow())
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.LabelField(a.layerType.ToString(), GUILayout.Width(76));
                    EditorGUILayout.ObjectField(a.animator, typeof(RuntimeAnimatorController), false, GUILayout.MinWidth(60));
                }
                using (IndentedRow())
                    Text($"{(string.IsNullOrEmpty(path) ? m.prefab.name : path)}　{AvmpMenuLayer.Layers(a.animator).Count} Layers", EditorStyles.miniLabel);
            }
        }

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
            // Layout のときだけ検証し、ほかのイベント(Repaint・クリック)では使い回す
            if (Event.current.type == EventType.Layout || _issues == null) _issues = AvmpValidator.Validate(family);
            var issues = _issues;
            var errors = issues.Count(i => i.severity == AvmpSeverity.Error);
            var warnings = issues.Count(i => i.severity == AvmpSeverity.Warning);

            if (!string.IsNullOrEmpty(_message))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    AvmpGui.Paragraph(_message);
                    if (GUILayout.Button("×", GUILayout.Width(22))) _message = null;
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
                var rect = AvmpGui.Issue(issue);
                if (issue.context != null) HandlePing(rect, issue.context);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
