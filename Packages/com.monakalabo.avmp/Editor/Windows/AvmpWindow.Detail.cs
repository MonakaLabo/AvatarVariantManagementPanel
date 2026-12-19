using System.Linq;
using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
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
        /// <summary>次の描画で「Menu の並び」までスクロールする(衣装メニューウィザードから開いたとき)。</summary>
        [System.NonSerialized] public bool scrollToMenuOrder;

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
                : detail == DetailKind.Scene && SelectedVariant == null ? "この scene は Family から除去されました。"
                : detail == DetailKind.None ? "表示するものがありません。" : null;
            if (missing != null)
            {
                AvmpGui.Paragraph(missing);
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
                    AvmpGui.Paragraph(_message);
                    if (GUILayout.Button("×", GUILayout.Width(22))) _message = null;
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

        /// <param name="tip">見出しと説明にカーソルを乗せると出す補足(画面に常に出すほどではない説明)</param>
        /// <param name="manual">見出しの右に「?」を出して開くマニュアルのページ(AvmpManual の定数)</param>
        static void Section(string title, string note = null, string tip = null, string manual = null)
        {
            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                Text(new GUIContent(title, tip), EditorStyles.boldLabel);
                if (manual != null) AvmpManual.Button(manual);
            }
            var line = GUILayoutUtility.GetRect(0, 1, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(line, Divider);
            if (!string.IsNullOrEmpty(note)) Text(new GUIContent(note, tip), EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(2);
        }

        // ===================== Module =====================

        static readonly GUIContent HideWhileEditing = new GUIContent("編集中は隠す",
            "Scene ビューに表示しないだけです(Hierarchy の目のアイコン)。アップロードしたアバターには影響しません。編集用 scene を開いたとき・再生成したときに隠します。");

        void DrawModuleDetail(AvatarModule m)
        {
            var info = AvmpModuleInfo.Build(family, m);

            // 名前(= アセットの名前)
            if (_renameFor != m)
            {
                _renameFor = m;
                _renameText = m.name;
            }
            // Enter を押すか、欄から離れた時点で変更する
            string newName;
            using (new LabelWidthScope(40)) newName = EditorGUILayout.DelayedTextField("名前", _renameText, GUILayout.MinWidth(60));
            if (newName != _renameText)
            {
                if (!string.IsNullOrWhiteSpace(newName) && newName != m.name)
                {
                    var error = AvmpEdit.RenameModule(m, newName);
                    _message = error ?? $"名前を「{m.name}」に変更しました。";
                }
                _renameText = m.name;
            }
            if (info.duplicateName) AvmpGui.Callout(AvmpCalloutKind.Warning, "同じ名前の Module が他にもあります。見分けられる名前にすることを推奨します(scene 名 + Module 名など)。");
            Text(new GUIContent(AssetDatabase.GetAssetPath(m)), EditorStyles.miniLabel);

            EditorGUI.BeginChangeCheck();
            Text("説明", EditorStyles.miniBoldLabel);
            var desc = EditorGUILayout.TextArea(m.description ?? "", EditorStyles.textArea, GUILayout.MinHeight(36));
            string tags;
            using (new LabelWidthScope(40)) tags = EditorGUILayout.DelayedTextField(new GUIContent("タグ", "カンマ区切りで複数追加が可能です。検索・絞り込みに使用します"), string.Join(", ", m.tags));
            if (EditorGUI.EndChangeCheck())
            {
                // タグ名の「/」は絞り込みメニューで階層の区切りになる為、使えないようにする
                if (tags.Contains("/"))
                {
                    tags = tags.Replace("/", "");
                    EditorUtility.DisplayDialog("AVMP", "タグに「/」は使えない為、取り除きました", "OK");
                }
                AvmpEdit.SetDescription(m, desc, tags.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToList());
            }

            // どこに入っているか
            var where = info.isCommon ? "共通部分(全 scene)" : "個別";
            var excluded = family.variants.Where(v => AvmpEdit.IsExcluded(v, m)).Select(SceneName).ToArray();
            Text($"有効な scene: {(info.references.Count == 0 ? "なし" : string.Join(", ", info.references.Select(SceneName)))}({where}{(excluded.Length > 0 ? $"、個別で無効化: {string.Join(", ", excluded)}" : "")})",
                EditorStyles.wordWrappedLabel);
            Text(new GUIContent("ここでの変更は、この Module を使う全ての scene に適用されます。", "scene 毎の値は、scene のカードの詳細で変更します。"), EditorStyles.wordWrappedLabel);

            if (EditScene.AvmpEditingVisibility.CanHide(m))
            {
                var hide = EditorGUILayout.ToggleLeft(HideWhileEditing, m.hideWhileEditing);
                if (hide != m.hideWhileEditing) EditScene.AvmpEditingVisibility.Set(family, m, hide);
            }

            if (m.IsState)
            {
                Section("状態の Module", "部分の BlendShape・マテリアルの値を書き込む Module。有効な scene では値を書き込み、無効にした scene では Prefab の値に戻します。部分は消しません。");
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField("親", m.parent, typeof(AvatarModule), false);
                    EditorGUILayout.TextField("部分", m.partPath);
                }
                foreach (var b in m.blendShapes.ToList())
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var v = EditorGUILayout.Slider(b.name, b.value, 0, 100);
                        if (!Mathf.Approximately(v, b.value))
                        {
                            Undo.RecordObject(m, "AVMP: BlendShape の値を変更");
                            b.value = v;
                            EditorUtility.SetDirty(m);
                        }
                        if (GUILayout.Button(new GUIContent("×", "この値を Module から外す(次の再生成で、scene の値は Prefab の値に戻りません)"), GUILayout.Width(22)))
                        {
                            Undo.RecordObject(m, "AVMP: BlendShape を外す");
                            m.blendShapes.Remove(b);
                            EditorUtility.SetDirty(m);
                        }
                    }
                }
                foreach (var s in m.materials.ToList())
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var mat = (Material)EditorGUILayout.ObjectField($"マテリアル {s.index}", s.material, typeof(Material), false);
                        if (mat != s.material)
                        {
                            Undo.RecordObject(m, "AVMP: マテリアルを変更");
                            s.material = mat;
                            EditorUtility.SetDirty(m);
                        }
                        if (GUILayout.Button(new GUIContent("×", "このスロットを Module から外す"), GUILayout.Width(22)))
                        {
                            Undo.RecordObject(m, "AVMP: マテリアルを外す");
                            m.materials.Remove(s);
                            EditorUtility.SetDirty(m);
                        }
                    }
                }
                Text("値を変えたら、「再生成…」で scene に書き込みます。", EditorStyles.wordWrappedLabel);
            }
            else if (m.IsChild)
            {
                Section("子 Module", "親の Module の Prefab の中の部分。無効にすると、編集用 scene では非表示になり、アップロード時は取り除かれます。");
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField("親", m.parent, typeof(AvatarModule), false);
                    EditorGUILayout.TextField("部分", m.partPath);
                }
            }
            else if (m.IsAvatarParts)
            {
                Section("アバターの Prefab", "子 Module にする部分を選ぶ、元のアバターの Prefab。参照するだけで、配置はしません。部分は scene のアバターから名前で探します。");
                var p = (GameObject)EditorGUILayout.ObjectField("Prefab", m.avatarPrefab, typeof(GameObject), false);
                if (p != m.avatarPrefab) AvmpEdit.SetAvatarPrefab(m, p);
                if (GUILayout.Button("部分を子 Module に追加…", GUILayout.Width(180))) AvmpAvatarPartsWindow.Open(family, m);
            }
            else
            {
                Section("Prefab", "ビルド時にアバターへ生成する GameObject(MA 対応の外部ギミックなど)。");
                DrawPrefabFields(m);
            }
            if (m.menuRetargets.Count > 0)
            {
                Text(new GUIContent("Prefab 内の Menu Installer の配置先", "scene 毎の Menu から名前で検索します"), EditorStyles.miniBoldLabel);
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
                var fromPrefab = AvmpHierarchyParameters.OfPrefab(m.prefab);
                if (fromPrefab.Count > 0)
                {
                    // 多いと FX・Menu が下に押し出されるので、たたんでおけるようにする(既定: 8 個以下なら開く)
                    var key = "prefabParams/" + m.GetInstanceID();
                    var open = _openKeys.Contains(key) || (fromPrefab.Count <= 8 && !_openKeys.Contains(key + "/closed"));
                    var synced = fromPrefab.Count(p => p.synced);
                    var nowOpen = EditorGUILayout.Foldout(open, $"Prefab 内の MA が追加する Parameter {fromPrefab.Count} 個(synced {synced} 個。変更は Prefab 側で行ってください)", true);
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

            Section($"FX({info.layerCount} Layers)", "アバターに合成する Animator Controller。",
                SelectedVariant != null ? $"{SceneName(SelectedVariant)} を開いている時は、animation の対象の GameObject があるか確認します。" : "一覧で scene のカードを選んでから開くと、その scene に animation の対象の GameObject があるか確認します。");
            DrawLayerEntries(m, SelectedVariant);
            DrawPrefabMergeAnimators(m);

            Section($"Menu({info.MenuLabel})", "Module の Menu の配置先。", manual: AvmpManual.Menu);
            DrawMenuEntries(m);
        }

        // ===================== 共通部分 =====================

        void DrawCommonDetail()
        {
            Text("共通部分", EditorStyles.boldLabel);
            Text($"全 scene に適用される部分です。Parameters: {_commonBits} / {AvmpValidator.MaxSyncedBits} bits、共通の Module {family.commonModules.Count(m => m != null)} 個。",
                EditorStyles.wordWrappedLabel);

            Section("Base", "アバターの土台になる FX / Menu / Parameters。",
                "「Descriptor のまま」では各 scene のアバターの設定をそのまま使用します。「Base で差し替える」ではビルド時にここで指定したものに差し替えます。", AvmpManual.Base);
            EditorGUI.BeginChangeCheck();
            AvmpBaseMode mode;
            RuntimeAnimatorController fx, gesture, action;
            VRCExpressionsMenu menu;
            VRCExpressionParameters parameters;
            using (new LabelWidthScope(130))
            {
                mode = (AvmpBaseMode)EditorGUILayout.Popup(new GUIContent("使い方"), (int)family.baseMode,
                    new[] { new GUIContent("Descriptor のまま"), new GUIContent("Base で差し替える") });
                fx = (RuntimeAnimatorController)EditorGUILayout.ObjectField("FX", family.baseFx, typeof(RuntimeAnimatorController), false);
                // FX 以外はアバターから読み込める。読み込む欄の下に字下げして並べ、読み込む範囲を見て分かるようにする
                DrawLoadBaseFromAvatar();
                EditorGUI.indentLevel++;
                gesture = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Gesture", family.baseGesture, typeof(RuntimeAnimatorController), false);
                action = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Action", family.baseAction, typeof(RuntimeAnimatorController), false);
                menu = (VRCExpressionsMenu)EditorGUILayout.ObjectField("Menu", family.baseMenu, typeof(VRCExpressionsMenu), false);
                parameters = (VRCExpressionParameters)EditorGUILayout.ObjectField("Parameters", family.baseParameters, typeof(VRCExpressionParameters), false);
                EditorGUI.indentLevel--;
            }
            if (EditorGUI.EndChangeCheck()) AvmpEdit.SetBase(family, mode, fx, gesture, action, menu, parameters);
            if (family.baseMode == AvmpBaseMode.UseDescriptor)
            {
                AvmpGui.Callout(AvmpCalloutKind.Warning, "「Descriptor のまま」では、上の FX / Gesture / Action / Menu / Parameters はビルドに使用しません。");
            }

            Section("Base の Parameters", manual: AvmpManual.Base);
            if (family.baseParameters == null)
            {
                Text(new GUIContent("未設定です。", family.baseMode == AvmpBaseMode.UseDescriptor
                    ? "各 scene のアバターの Descriptor の Parameters を使用します。scene のカードの詳細で確認できます。"
                    : "「Base で差し替える」でも、Parameters は各 scene の Descriptor のものを使用します。"), EditorStyles.wordWrappedLabel);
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

        /// <summary>開いている scene のアバターの元になった Prefab(Base の読み込みの候補。Layout のときに 1 秒毎に取り直す)</summary>
        VRCAvatarDescriptor _baseCandidate;
        double _baseCandidateAt;

        /// <summary>アバター(元のアバターの Prefab など)を入れると、その Descriptor から Base の FX 以外を埋める欄と、候補の提案。</summary>
        void DrawLoadBaseFromAvatar()
        {
            var dropped = (GameObject)EditorGUILayout.ObjectField(
                new GUIContent("アバターから読み込む", "アバター(元のアバターの Prefab など)を入れると、その VRC Avatar Descriptor から、下の Gesture / Action / Menu / Parameters を読み込みます。FX は読み込みません。"),
                null, typeof(GameObject), true);
            if (dropped != null)
            {
                var desc = dropped.GetComponent<VRCAvatarDescriptor>();
                EditorUtility.DisplayDialog("AVMP", desc == null ? $"「{dropped.name}」には VRC Avatar Descriptor がありません。" : AvmpEdit.LoadBaseFromAvatar(family, desc), "OK");
                GUIUtility.ExitGUI();
            }

            if (Event.current.type == EventType.Layout && EditorApplication.timeSinceStartup >= _baseCandidateAt)
            {
                _baseCandidateAt = EditorApplication.timeSinceStartup + 1;
                _baseCandidate = family.variants.Select(v => AvmpEdit.OriginalAvatar(AvmpBlueprint.FindLoadedAvatar(family, v)))
                    .FirstOrDefault(d => d != null && EditorUtility.IsPersistent(d));
            }
            if (_baseCandidate == null || AvmpEdit.BaseMatchesAvatar(family, _baseCandidate)) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                Text(new GUIContent($"元のアバター「{_baseCandidate.name}」から読み込めます。", AssetDatabase.GetAssetPath(_baseCandidate)), EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("読み込む", GUILayout.Width(80)))
                {
                    EditorUtility.DisplayDialog("AVMP", AvmpEdit.LoadBaseFromAvatar(family, _baseCandidate), "OK");
                    GUIUtility.ExitGUI();
                }
            }
        }

        // ===================== scene =====================

        void DrawSceneDetail(AvmpVariant v)
        {
            Text(SceneName(v), EditorStyles.boldLabel);
            _sceneBits.TryGetValue(v, out var bits);
            var uncounted = v.UncountedBits;
            using (new EditorGUILayout.HorizontalScope())
            {
                Text(uncounted.HasValue
                        ? new GUIContent($"Parameters: 推定 {AvmpValidator.EstimateSyncedBits(bits.total, v)} / {AvmpValidator.MaxSyncedBits} bits",
                            $"AVMP の自動集計 {bits.total} + 前回のビルドで集計できなかった {uncounted.Value:+0;-0;0}。うち個別 {bits.individual} bits")
                        : new GUIContent($"Parameters: 最低 {bits.total} / {AvmpValidator.MaxSyncedBits} bits",
                            $"VRCFury などがビルド時に追加する分は、一度ビルドするまで不明です。うち個別 {bits.individual} bits"),
                    EditorStyles.wordWrappedLabel);
                AvmpManual.Button(AvmpManual.SyncedBits);
            }
            if (uncounted.HasValue) Text($"前回のビルド結果({v.lastBuildAt}): {v.lastBuildBits} bits", EditorStyles.miniLabel);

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
                    EditorGUILayout.ObjectField(new GUIContent("元の scene", "編集用 scene を作る前の scene(使用しません)"), v.originalScene, typeof(SceneAsset), false);
                }
                using (new EditorGUI.DisabledScope(v.sceneHint == null))
                {
                    if (GUILayout.Button("編集用 scene を開く")) EditScene.AvmpOriginalSceneWarning.OpenEditScene(v);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("AVMP Variant を付ける", "scene を開き、アバターに AVMP Variant を付ける"))) _message = AvmpEdit.AttachToScene(family, v);
                if (GUILayout.Button(new GUIContent("Family から除去…", "scene 自体は削除しません。編集用 scene は AVMPscenes/unused/ へ移します"), GUILayout.Width(120))
                    && EditorUtility.DisplayDialog("AVMP", $"scene「{Label(v)}」を Family から除去しますか？\n\nscene 自体は削除しません。編集用 scene は AVMPscenes/unused/ へ移します。", "除去", "キャンセル"))
                {
                    AvmpEdit.RemoveVariant(family, v);
                    var moved = AvmpEdit.MoveEditSceneToUnused(family, v);
                    if (moved != null) _message = $"編集用 scene を {moved} へ移しました。";
                    GUIUtility.ExitGUI();
                }
            }

            Section("Blueprint ID", manual: AvmpManual.BlueprintId);
            var bp = string.IsNullOrEmpty(v.blueprintCheckedAt) ? "未確認"
                : string.IsNullOrEmpty(v.knownBlueprintId) ? "未割り当て(初回アップロード時に割り当て)" : v.knownBlueprintId;
            EditorGUILayout.SelectableLabel(bp, EditorStyles.label, GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (!string.IsNullOrEmpty(v.blueprintCheckedAt)) Text($"確認: {v.blueprintCheckedAt}", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("確認(全 scene)")) _message = AvmpBlueprint.Refresh(family);
                if (GUILayout.Button("外す…")) ConfirmDetach(v);
            }

            Section("この scene での値", "Module の定義値を、この scene だけ変えます(上書き)。変えた値はオレンジで表示されます。");
            if (v.parameterOverrides.Count > 0 && GUILayout.Button($"この scene の上書きを全て解除({v.parameterOverrides.Count} 件)")
                && EditorUtility.DisplayDialog("AVMP", $"「{Label(v)}」の値の上書きを全て解除しますか？", "解除", "キャンセル"))
            {
                AvmpEdit.ClearAllOverrides(family, v);
            }
            var syncChanged = v.parameterOverrides.Where(o => o.overrideSynced).Select(o => o.name).ToArray();
            if (syncChanged.Length > 0)
            {
                AvmpGui.Callout(AvmpCalloutKind.Warning, $"Sync を上書き中: {string.Join(", ", syncChanged)}\n自分以外から見た挙動が他の scene と変わります。");
            }
            DrawTableHeader(false);
            foreach (var m in family.ResolveModules(v).Where(m => m.parameters.Any(p => !string.IsNullOrEmpty(p.name))).ToList())
            {
                if (!Foldout(m, (family.commonModules.Contains(m) ? "[共通] " : "") + m.name, true)) continue;
                foreach (var p in m.parameters.Where(p => !string.IsNullOrEmpty(p.name))) DrawRowOverride(v, p);
            }

            Section("scene 側の Parameter", "scene のアバターに直接あるもの(Module ではないもの)。",
                "bits の集計に使用します。scene を開くと自動で再読み込みします。");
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
