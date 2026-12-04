using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// カードをダブルクリックしたときに開く詳細ウィンドウ(AvmpWindow を detailOnly で開く。Esc で閉じる)。
    /// Module: 名前・説明・Prefab・Parameters・FX・Menu / 共通部分: Base と Menu Slot / scene: 値の上書き・Blueprint ID・メニュー構成。
    /// </summary>
    public partial class AvmpWindow
    {
        public enum DetailKind { None, Module, Common, Scene }

        public DetailKind detail;
        public AvatarModule detailModule;

        Vector2 _scrollDetail;
        string _renameText;
        AvatarModule _renameFor;

        /// <summary>このウィンドウが詳細ウィンドウ(一覧を持たず、1つのカードの詳細だけを出す)か。</summary>
        public bool detailOnly;

        void OpenModuleDetail(AvatarModule m) =>
            OpenDetail(family, DetailKind.Module, m, commonSelected ? null : selectedVariantId);

        void OpenTargetDetail() =>
            OpenDetail(family, commonSelected ? DetailKind.Common : DetailKind.Scene, null, commonSelected ? null : selectedVariantId);

        /// <summary>
        /// 詳細ウィンドウを開く。詳細ウィンドウは常に1つだけで、開いていればその表示を書き換えて前に出す。
        /// variantId は、Module の詳細では「どの scene を見ながら開いたか」(Layer のパス確認に使う)、scene の詳細ではその scene。
        /// </summary>
        public static AvmpWindow OpenDetail(AvatarFamily family, DetailKind kind, AvatarModule module, string variantId)
        {
            var open = Resources.FindObjectsOfTypeAll<AvmpWindow>().Where(x => x.detailOnly).ToList();
            var w = open.FirstOrDefault();
            // 何かの拍子に2つ以上残っていたら、1つにする
            foreach (var extra in open.Skip(1)) extra.Close();

            var isNew = w == null;
            if (isNew)
            {
                w = CreateInstance<AvmpWindow>();
                w.detailOnly = true;
                w.minSize = new Vector2(420, 300);
            }
            var changed = w.family != family || w.detail != kind || w.detailModule != module || w.selectedVariantId != variantId;
            w.family = family;
            w.detail = kind;
            w.detailModule = module;
            w.selectedVariantId = variantId;
            w.commonSelected = string.IsNullOrEmpty(variantId);
            if (changed)
            {
                // 別のものに切り替えたときは、スクロールと入力途中の名前をリセット
                w._scrollDetail = Vector2.zero;
                w._renameFor = null;
                w._message = null;
                GUI.FocusControl(null);
            }
            w.UpdateDetailTitle();
            w.Show();
            if (isNew)
            {
                // 一覧のウィンドウから少しずらして開く(重なって見えなくならないように)
                var from = focusedWindow != null ? focusedWindow.position : new Rect(100, 100, 900, 600);
                w.position = new Rect(from.x + 60, from.y + 40, 640, Mathf.Max(480, from.height - 60));
            }
            w.Focus();
            w.Repaint();
            return w;
        }

        void UpdateDetailTitle()
        {
            var text = detail == DetailKind.Module ? (detailModule != null ? detailModule.name : "Module")
                : detail == DetailKind.Common ? "共通部分"
                : SelectedVariant != null ? SceneName(SelectedVariant) : "scene";
            var icon = detail == DetailKind.Scene ? "SceneAsset Icon" : detail == DetailKind.Common ? "d_Settings" : "ScriptableObject Icon";
            if (titleContent == null || titleContent.text != text) titleContent = new GUIContent(text, EditorGUIUtility.IconContent(icon).image);
        }

        /// <summary>詳細ウィンドウの中身。</summary>
        void DrawDetailWindow()
        {
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape && GUIUtility.keyboardControl == 0)
            {
                Event.current.Use();
                Close();
                GUIUtility.ExitGUI();
            }

            var missing = family == null ? "Family が見つかりません。"
                : detail == DetailKind.Module && detailModule == null ? "この Module は削除されました。"
                : detail == DetailKind.Scene && SelectedVariant == null ? "この scene は Family から外されました。"
                : detail == DetailKind.None ? "表示するものがありません。" : null;
            if (missing != null)
            {
                EditorGUILayout.HelpBox(missing, MessageType.Info);
                if (GUILayout.Button("閉じる")) Close();
                return;
            }

            if (Event.current.type == EventType.Layout)
            {
                RebuildCardInfo();
                var target = detail == DetailKind.Common ? null : SelectedVariant;
                _avatar = target != null ? AvmpBlueprint.FindLoadedAvatar(family, target) : null;
                UpdateDetailTitle();
            }

            if (!string.IsNullOrEmpty(_message))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(_message, MessageType.Info);
                    if (GUILayout.Button("×", GUILayout.Width(22), GUILayout.Height(38))) _message = null;
                }
            }

            _scrollDetail = EditorGUILayout.BeginScrollView(_scrollDetail, PaneStyle);
            switch (detail)
            {
                case DetailKind.Module: DrawModuleDetail(detailModule); break;
                case DetailKind.Common: DrawCommonDetail(); break;
                case DetailKind.Scene: DrawSceneDetail(SelectedVariant); break;
            }
            EditorGUILayout.Space(10);
            EditorGUILayout.EndScrollView();
        }

        static void Section(string title, string note = null)
        {
            EditorGUILayout.Space(8);
            Text(title, EditorStyles.boldLabel);
            var line = GUILayoutUtility.GetRect(0, 1, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(line, Divider);
            if (!string.IsNullOrEmpty(note)) Text(note, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(2);
        }

        // ===================== Module =====================

        void DrawModuleDetail(AvatarModule m)
        {
            var info = AvmpModuleInfo.Build(family, m);

            // 名前(= アセットの名前)
            if (_renameFor != m)
            {
                _renameFor = m;
                _renameText = m.name;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new LabelWidthScope(40)) _renameText = EditorGUILayout.TextField("名前", _renameText, GUILayout.MinWidth(60));
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_renameText) || _renameText == m.name))
                {
                    if (GUILayout.Button("変更", GUILayout.Width(48)))
                    {
                        var error = AvmpEdit.RenameModule(m, _renameText);
                        _message = error ?? $"名前を「{m.name}」に変えました。";
                        _renameText = m.name;
                        GUI.FocusControl(null);
                    }
                }
            }
            if (info.duplicateName) EditorGUILayout.HelpBox("同じ名前の Module がほかにもあります。見分けられる名前にするのがおすすめです(例: Costume1-Jacket)。", MessageType.Warning);
            Text(new GUIContent(AssetDatabase.GetAssetPath(m)), EditorStyles.miniLabel);

            EditorGUI.BeginChangeCheck();
            Text("説明", EditorStyles.miniBoldLabel);
            var desc = EditorGUILayout.TextArea(m.description ?? "", EditorStyles.textArea, GUILayout.MinHeight(36));
            string tags;
            using (new LabelWidthScope(40)) tags = EditorGUILayout.DelayedTextField(new GUIContent("タグ", "カンマ区切り(例: 衣装, 上着)。検索・絞り込みに使います"), string.Join(", ", m.tags));
            if (EditorGUI.EndChangeCheck())
            {
                AvmpEdit.SetDescription(m, desc, tags.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToList());
            }

            // どこに入っているか
            var where = info.isCommon ? "共通部分(全 scene)" : "個別";
            var excluded = family.variants.Where(v => AvmpEdit.IsExcluded(v, m)).Select(SceneName).ToArray();
            Text($"入っている scene: {(info.references.Count == 0 ? "なし" : string.Join(", ", info.references.Select(SceneName)))}({where}{(excluded.Length > 0 ? $"、除外: {string.Join(", ", excluded)}" : "")})",
                EditorStyles.wordWrappedMiniLabel);
            Text("ここでの変更は、この Module を使うすべての scene に適用されます。scene ごとの値は、一覧で scene のカードをダブルクリックして変えます。", EditorStyles.wordWrappedMiniLabel);

            Section("Prefab", "ビルド時にアバターへ生成する GameObject(MA 対応の外部ギミックなど)。");
            DrawPrefabFields(m);
            if (m.menuRetargets.Count > 0)
            {
                Text("Prefab 内の Menu Installer の入れ先(scene ごとのメニューから名前で探します)", EditorStyles.miniBoldLabel);
                foreach (var r in m.menuRetargets)
                {
                    using (IndentedRow()) Text($"{(string.IsNullOrEmpty(r.installerPath) ? "(ルート)" : r.installerPath)} → {(string.IsNullOrEmpty(r.targetPath) ? "ルート" : r.targetPath)}", EditorStyles.miniLabel);
                }
            }

            Section($"Parameters({info.BitsLabel})");
            DrawTableHeader(true);
            DrawDefinitionRows(m);
            if (m.prefab != null)
            {
                var fromPrefab = AvmpHierarchyParameters.Collect(m.prefab);
                if (fromPrefab.Count > 0)
                {
                    // 多いと FX・Menu が下に押し出されるので、たたんでおけるようにする(既定: 8 個以下なら開く)
                    var key = "prefabParams/" + m.GetInstanceID();
                    var open = _openKeys.Contains(key) || (fromPrefab.Count <= 8 && !_openKeys.Contains(key + "/closed"));
                    var synced = fromPrefab.Count(p => p.synced);
                    var nowOpen = EditorGUILayout.Foldout(open, $"Prefab 内の MA が足すパラメータ {fromPrefab.Count} 個(synced {synced} 個。読み取り専用。変えるときは Prefab 側で)", true);
                    if (nowOpen != open)
                    {
                        _openKeys.Remove(key);
                        _openKeys.Remove(key + "/closed");
                        _openKeys.Add(nowOpen ? key : key + "/closed");
                    }
                    if (nowOpen)
                    {
                        using (new EditorGUI.DisabledScope(true))
                        {
                            foreach (var p in fromPrefab) DrawRowReadOnly(p);
                        }
                    }
                }
            }

            Section($"FX({info.layerCount} Layers)", SelectedVariant != null ? $"アバターに合成する Animator Controller。{SceneName(SelectedVariant)} を開いていると、animation が動かすオブジェクトがあるか確認します。" : "アバターに合成する Animator Controller。一覧で scene のカードを選んでから開くと、その scene で animation が動かすオブジェクトがあるか確認します。");
            DrawLayerEntries(m, SelectedVariant);

            Section($"Menu({info.MenuLabel})", "Module のメニューを入れる先。");
            DrawMenuEntries(m);
        }

        // ===================== 共通部分 =====================

        void DrawCommonDetail()
        {
            Text("共通部分", EditorStyles.boldLabel);
            Text($"全 scene に入る部分です。Parameters: {_commonBits} / {AvmpValidator.MaxSyncedBits} bits、共通の Module {family.commonModules.Count(m => m != null)} 個。",
                EditorStyles.wordWrappedMiniLabel);

            Section("Base", "アバターの土台になる FX / Menu / Parameters。「Descriptor のまま」なら各 scene のアバターの設定をそのまま使い、「Base で差し替える」ならビルド時にここで指定したものに差し替えます。");
            EditorGUI.BeginChangeCheck();
            AvmpBaseMode mode;
            RuntimeAnimatorController fx, gesture, action;
            VRCExpressionsMenu menu;
            VRCExpressionParameters parameters;
            using (new LabelWidthScope(90))
            {
                mode = (AvmpBaseMode)EditorGUILayout.Popup(new GUIContent("使い方"), (int)family.baseMode,
                    new[] { new GUIContent("Descriptor のまま"), new GUIContent("Base で差し替える") });
                fx = (RuntimeAnimatorController)EditorGUILayout.ObjectField("FX", family.baseFx, typeof(RuntimeAnimatorController), false);
                gesture = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Gesture", family.baseGesture, typeof(RuntimeAnimatorController), false);
                action = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Action", family.baseAction, typeof(RuntimeAnimatorController), false);
                menu = (VRCExpressionsMenu)EditorGUILayout.ObjectField("Menu", family.baseMenu, typeof(VRCExpressionsMenu), false);
                parameters = (VRCExpressionParameters)EditorGUILayout.ObjectField("Parameters", family.baseParameters, typeof(VRCExpressionParameters), false);
            }
            if (EditorGUI.EndChangeCheck()) AvmpEdit.SetBase(family, mode, fx, gesture, action, menu, parameters);
            if (family.baseMode == AvmpBaseMode.UseDescriptor)
            {
                Text("「Descriptor のまま」では、上の FX / Gesture / Action / Menu / Parameters はビルドに使いません。統合では、FX と Parameters を素体の基準(アバターに残すもの)として使います。", EditorStyles.wordWrappedMiniLabel);
            }

            Section("Base の Parameters");
            if (family.baseParameters == null)
            {
                Text(family.baseMode == AvmpBaseMode.UseDescriptor
                    ? "未設定です。各 scene のアバターの Descriptor の Parameters を使います(scene のカードの詳細で確認できます)。"
                    : "未設定です。「Base で差し替える」でも、Parameters は各 scene の Descriptor のものを使います。", EditorStyles.wordWrappedMiniLabel);
            }
            else
            {
                DrawTableHeader(false);
                DrawBaseGroup();
            }

            EditorGUILayout.Space(8);
            DrawSlotEditor();
            DrawMenuOrders(null);
        }

        // ===================== scene =====================

        void DrawSceneDetail(AvmpVariant v)
        {
            Text(SceneName(v), EditorStyles.boldLabel);
            _sceneBits.TryGetValue(v, out var bits);
            var uncounted = v.UncountedBits;
            Text(uncounted.HasValue
                    ? $"Parameters: 推定 {AvmpValidator.EstimateSyncedBits(bits.total, v)} / {AvmpValidator.MaxSyncedBits} bits(AVMP の数え {bits.total} + 前回のビルドで数えきれなかった {uncounted.Value:+0;-0;0}。うち個別 {bits.individual})"
                    : $"Parameters: 最低 {bits.total} / {AvmpValidator.MaxSyncedBits} bits(VRCFury などがビルドで足す分は、一度ビルドするまで分かりません。うち個別 {bits.individual})",
                EditorStyles.wordWrappedMiniLabel);
            if (uncounted.HasValue) Text($"前回のビルド({v.lastBuildAt}): 実際 {v.lastBuildBits} bits", EditorStyles.miniLabel);

            Section("scene");
            using (new LabelWidthScope(70))
            {
                EditorGUI.BeginChangeCheck();
                var name = EditorGUILayout.TextField(new GUIContent("表示名", "AVMP の中での名前(id: " + v.id + ")"), v.displayName);
                var scene = EditorGUILayout.ObjectField("scene", v.sceneHint, typeof(SceneAsset), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(family, "AVMP: scene を編集");
                    v.displayName = name;
                    v.sceneHint = scene;
                    EditorUtility.SetDirty(family);
                }
            }
            if (v.HasEditScene)
            {
                using (new EditorGUI.DisabledScope(true))
                using (new LabelWidthScope(70))
                {
                    EditorGUILayout.ObjectField(new GUIContent("元の scene", "編集用 scene を作る前の scene(もう使いません)"), v.originalScene, typeof(SceneAsset), false);
                }
                using (new EditorGUI.DisabledScope(v.sceneHint == null))
                {
                    if (GUILayout.Button("編集用 scene を開く")) EditScene.AvmpOriginalSceneWarning.OpenEditScene(v);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("AVMP Variant を付ける", "シーンを開き、アバターに AVMP Variant を付ける(保存はしない)"))) _message = AvmpEdit.AttachToScene(family, v);
                if (GUILayout.Button(new GUIContent("Family から外す…", "scene 自体は削除しません"), GUILayout.Width(120))
                    && EditorUtility.DisplayDialog("AVMP", $"scene「{Label(v)}」を Family から外しますか？(シーン自体は削除しません。Undo で戻せます)", "外す", "キャンセル"))
                {
                    AvmpEdit.RemoveVariant(family, v);
                    GUIUtility.ExitGUI();
                }
            }

            Section("Blueprint ID");
            var bp = string.IsNullOrEmpty(v.blueprintCheckedAt) ? "未確認"
                : string.IsNullOrEmpty(v.knownBlueprintId) ? "未設定(初回アップロードで発行)" : v.knownBlueprintId;
            EditorGUILayout.SelectableLabel(bp, EditorStyles.label, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (!string.IsNullOrEmpty(v.blueprintCheckedAt)) Text($"確認: {v.blueprintCheckedAt}", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("確認(全 scene)")) _message = AvmpBlueprint.Refresh(family);
                if (GUILayout.Button("外す…")
                    && EditorUtility.DisplayDialog("AVMP: Blueprint ID を外す",
                        $"「{Label(v)}」のアバターの Blueprint ID を外します(VRChat SDK の Detach と同じ)。次にアップロードすると、新しいアバターとして登録されます。scene は保存しないので、確認してから保存してください。", "外す", "キャンセル"))
                {
                    _message = AvmpBlueprint.Detach(family, v);
                }
            }

            Section("この scene での値", "Module の定義値を、この scene だけ変えます(上書き)。変えた値はオレンジで表示されます。");
            if (v.parameterOverrides.Count > 0 && GUILayout.Button($"この scene の上書きをすべて解除({v.parameterOverrides.Count}件)")
                && EditorUtility.DisplayDialog("AVMP", $"「{Label(v)}」の値の上書きをすべて解除しますか？(Undo で戻せます)", "解除", "キャンセル"))
            {
                AvmpEdit.ClearAllOverrides(family, v);
            }
            var syncChanged = v.parameterOverrides.Where(o => o.overrideSynced).Select(o => o.name).ToArray();
            if (syncChanged.Length > 0)
            {
                EditorGUILayout.HelpBox($"Sync を上書き中: {string.Join(", ", syncChanged)}\n他の人から見た挙動が、ほかの scene と変わります。", MessageType.Warning);
            }
            DrawTableHeader(false);
            foreach (var m in family.ResolveModules(v).Where(m => m.parameters.Any(p => !string.IsNullOrEmpty(p.name))).ToList())
            {
                if (!Foldout(m, (family.commonModules.Contains(m) ? "[共通] " : "") + m.name, true)) continue;
                foreach (var p in m.parameters.Where(p => !string.IsNullOrEmpty(p.name))) DrawRowOverride(v, p);
            }

            Section("scene 側のパラメータ", "scene のアバターに直接あるもの(Module ではないもの)。bits の集計に使います。scene を開くと自動で読み直します。");
            Text($"Descriptor の Parameters: {(v.sceneDescriptorParameters != null ? v.sceneDescriptorParameters.name : "-")}" +
                 (string.IsNullOrEmpty(v.sceneParametersReadAt) ? "(未確認)" : $"(確認: {v.sceneParametersReadAt})"), EditorStyles.miniLabel);
            if (v.sceneParameters.Count > 0)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    foreach (var p in v.sceneParameters) DrawRowReadOnly(p);
                }
            }

            EditorGUILayout.Space(8);
            DrawMenuPlan(v);
            DrawMenuOrders(v);
        }
    }
}
