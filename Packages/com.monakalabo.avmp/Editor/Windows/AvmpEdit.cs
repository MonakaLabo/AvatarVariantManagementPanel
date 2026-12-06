using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Windows
{
    public enum AvmpOverrideField
    {
        Default,
        Saved,
        Synced,
    }

    /// <summary>
    /// ウィンドウから行うデータ変更(Undo 対応)。UI から切り離してテストできるようにしている。
    /// </summary>
    public static class AvmpEdit
    {
        // ---------- scene ごとの上書き ----------

        public static AvmpParameterOverride FindOverride(AvmpVariant v, string name) =>
            v.parameterOverrides.LastOrDefault(o => o.name == name);

        public static bool IsOverridden(AvmpVariant v, string name, AvmpOverrideField field)
        {
            var o = FindOverride(v, name);
            if (o == null) return false;
            return field switch
            {
                AvmpOverrideField.Default => o.overrideDefault,
                AvmpOverrideField.Saved => o.overrideSaved,
                _ => o.overrideSynced,
            };
        }

        /// <summary>
        /// このバリアントだけの値を設定する。定義値と同じ値にした場合は上書きを解除する。
        /// </summary>
        public static void SetOverride(AvatarFamily family, AvmpVariant v, AvmpParameter def, AvmpOverrideField field, float value)
        {
            Undo.RecordObject(family, "AVMP: scene の値を変更");
            var o = FindOverride(v, def.name);
            if (o == null)
            {
                o = new AvmpParameterOverride { name = def.name };
                v.parameterOverrides.Add(o);
            }

            var b = value > 0.5f;
            switch (field)
            {
                case AvmpOverrideField.Default:
                    o.defaultValue = value;
                    o.overrideDefault = !Mathf.Approximately(value, def.defaultValue);
                    break;
                case AvmpOverrideField.Saved:
                    o.saved = b;
                    o.overrideSaved = b != def.saved;
                    break;
                case AvmpOverrideField.Synced:
                    o.synced = b;
                    o.overrideSynced = b != def.synced;
                    break;
            }
            Prune(v);
            EditorUtility.SetDirty(family);
        }

        public static void ClearOverride(AvatarFamily family, AvmpVariant v, string name, AvmpOverrideField field)
        {
            var o = FindOverride(v, name);
            if (o == null) return;
            Undo.RecordObject(family, "AVMP: 上書きを解除");
            switch (field)
            {
                case AvmpOverrideField.Default: o.overrideDefault = false; break;
                case AvmpOverrideField.Saved: o.overrideSaved = false; break;
                default: o.overrideSynced = false; break;
            }
            Prune(v);
            EditorUtility.SetDirty(family);
        }

        /// <summary>この scene の値の上書きをすべて解除する。</summary>
        public static void ClearAllOverrides(AvatarFamily family, AvmpVariant v)
        {
            if (v.parameterOverrides.Count == 0) return;
            Undo.RecordObject(family, "AVMP: 上書きを全て解除");
            v.parameterOverrides.Clear();
            EditorUtility.SetDirty(family);
        }

        // ---------- Prefab ----------

        /// <summary>Module の Prefab 設定を変更する(全 scene に適用)。</summary>
        public static void SetPrefab(AvatarModule m, GameObject prefab, string objectName, string parentPath)
        {
            if (m.prefab == prefab && m.prefabObjectName == objectName && m.prefabParentPath == parentPath) return;
            Undo.RecordObject(m, "AVMP: Prefab を編集");
            m.prefab = prefab;
            m.prefabObjectName = objectName ?? "";
            m.prefabParentPath = (parentPath ?? "").Trim().Trim('/');
            EditorUtility.SetDirty(m);
        }

        // ---------- Menu ----------

        public static AvmpMenuEntry AddMenuEntry(AvatarModule m, string slotId = "", string targetPath = "")
        {
            Undo.RecordObject(m, "AVMP: Menu を追加");
            var e = new AvmpMenuEntry { slotId = slotId ?? "", targetPath = targetPath ?? "" };
            m.menuEntries.Add(e);
            EditorUtility.SetDirty(m);
            return e;
        }

        /// <summary>差し込み先とメニューを変更する。slotId を指定すると targetPath は使わない。</summary>
        public static void SetMenuEntry(AvatarModule m, AvmpMenuEntry e, string slotId, string targetPath, VRCExpressionsMenu menu)
        {
            slotId = slotId ?? "";
            targetPath = string.IsNullOrEmpty(slotId) ? (targetPath ?? "").Trim().Trim('/') : "";
            if (e.slotId == slotId && (e.targetPath ?? "") == targetPath && e.menu == menu) return;
            Undo.RecordObject(m, "AVMP: Menu を編集");
            e.slotId = slotId;
            e.targetPath = targetPath;
            e.menu = menu;
            EditorUtility.SetDirty(m);
        }

        public static void RemoveMenuEntry(AvatarModule m, AvmpMenuEntry e)
        {
            Undo.RecordObject(m, "AVMP: Menu を除去");
            m.menuEntries.Remove(e);
            EditorUtility.SetDirty(m);
        }

        public static AvmpMenuSlot AddSlot(AvatarFamily family, string displayName, VRCExpressionsMenu menu, string parentSlotId = "")
        {
            Undo.RecordObject(family, "AVMP: Menu Slot を追加");
            var baseId = Regex.Replace(displayName ?? "", "[^A-Za-z0-9_-]", "_").Trim('_');
            if (string.IsNullOrEmpty(baseId)) baseId = menu != null ? Regex.Replace(menu.name, "[^A-Za-z0-9_-]", "_").Trim('_') : "";
            if (string.IsNullOrEmpty(baseId)) baseId = "slot";
            var id = baseId;
            for (var i = 2; family.menuSlots.Any(s => s.id == id); i++) id = $"{baseId}_{i}";
            var slot = new AvmpMenuSlot { id = id, displayName = displayName ?? "", menu = menu, parentSlotId = parentSlotId ?? "" };
            family.menuSlots.Add(slot);
            EditorUtility.SetDirty(family);
            return slot;
        }

        public static void SetSlot(AvatarFamily family, AvmpMenuSlot s, string displayName, VRCExpressionsMenu menu, string parentSlotId)
        {
            parentSlotId = parentSlotId == s.id ? "" : parentSlotId ?? "";
            if (s.displayName == displayName && s.menu == menu && (s.parentSlotId ?? "") == parentSlotId) return;
            Undo.RecordObject(family, "AVMP: Menu Slot を編集");
            s.displayName = displayName ?? "";
            s.menu = menu;
            s.parentSlotId = parentSlotId;
            EditorUtility.SetDirty(family);
        }

        /// <summary>Slot を外す。子 Slot は1つ上の親に付け替える(外す前の確認には ModulesUsingSlot を使う)。</summary>
        public static void RemoveSlot(AvatarFamily family, AvmpMenuSlot s)
        {
            Undo.RecordObject(family, "AVMP: Menu Slot を除去");
            family.menuSlots.Remove(s);
            foreach (var c in family.menuSlots.Where(c => c.parentSlotId == s.id)) c.parentSlotId = s.parentSlotId;
            EditorUtility.SetDirty(family);
        }

        /// <summary>この Slot にメニューを入れている Module。</summary>
        public static AvatarModule[] ModulesUsingSlot(AvatarFamily family, string slotId) =>
            family.AllModules()
                .Where(m => m.menuEntries.Any(e => e.slotId == slotId)).ToArray();

        // ---------- Layer ----------

        public static AvmpLayer AddLayer(AvatarModule m)
        {
            Undo.RecordObject(m, "AVMP: Layer を追加");
            var l = new AvmpLayer();
            m.layers.Add(l);
            EditorUtility.SetDirty(m);
            return l;
        }

        public static void SetLayer(AvatarModule m, AvmpLayer l, VRCAvatarDescriptor.AnimLayerType type, RuntimeAnimatorController controller, bool matchWriteDefaults)
        {
            if (l.layerType == type && l.controller == controller && l.matchAvatarWriteDefaults == matchWriteDefaults) return;
            Undo.RecordObject(m, "AVMP: Layer を編集");
            l.layerType = type;
            l.controller = controller;
            l.matchAvatarWriteDefaults = matchWriteDefaults;
            EditorUtility.SetDirty(m);
        }

        public static void RemoveLayer(AvatarModule m, AvmpLayer l)
        {
            Undo.RecordObject(m, "AVMP: Layer を除去");
            m.layers.Remove(l);
            EditorUtility.SetDirty(m);
        }

        static void Prune(AvmpVariant v) =>
            v.parameterOverrides.RemoveAll(o => !o.overrideDefault && !o.overrideSaved && !o.overrideSynced);

        // ---------- 共通 Module の除外 ----------

        public static bool IsExcluded(AvmpVariant v, AvatarModule m) => v.excludedCommon.Contains(m);

        public static void SetExcluded(AvatarFamily family, AvmpVariant v, AvatarModule m, bool excluded)
        {
            if (IsExcluded(v, m) == excluded) return;
            Undo.RecordObject(family, excluded ? "AVMP: 共通 Module を個別で無効化" : "AVMP: 共通 Module を個別で有効化");
            if (excluded) v.excludedCommon.Add(m);
            else v.excludedCommon.RemoveAll(x => x == m);
            EditorUtility.SetDirty(family);
        }

        // ---------- scene(バリアント)の追加・削除 ----------

        public static string MakeUniqueId(AvatarFamily family, string baseName)
        {
            var id = Regex.Replace(baseName ?? "", "[^A-Za-z0-9_-]", "_").Trim('_');
            if (string.IsNullOrEmpty(id)) id = "variant";
            var result = id;
            for (var i = 2; family.variants.Any(v => v.id == result); i++) result = $"{id}_{i}";
            return result;
        }

        public static AvmpVariant AddVariant(AvatarFamily family, Object sceneAsset, string displayName = null)
        {
            Undo.RecordObject(family, "AVMP: scene を追加");
            var name = displayName ?? (sceneAsset != null ? sceneAsset.name : "variant");
            var v = new AvmpVariant { id = MakeUniqueId(family, name), displayName = name, sceneHint = sceneAsset };
            family.variants.Add(v);
            EditorUtility.SetDirty(family);
            return v;
        }

        public static void RemoveVariant(AvatarFamily family, AvmpVariant v)
        {
            Undo.RecordObject(family, "AVMP: scene を削除");
            family.variants.Remove(v);
            EditorUtility.SetDirty(family);
        }

        /// <summary>
        /// バリアントのシーンを開き、アバターに AVMP Variant を付ける。シーンは保存しない(利用者が確認して保存)。
        /// 戻り値は結果のメッセージ。
        /// </summary>
        public static string AttachToScene(AvatarFamily family, AvmpVariant v, VRCAvatarDescriptor target = null)
        {
            var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity")) return "scene が設定されていません。";

            var active = EditorSceneManager.GetActiveScene();
            if (active.path != path)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "キャンセルしました。";
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            }

            if (target == null)
            {
                var avatars = Object.FindObjectsByType<VRCAvatarDescriptor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (avatars.Length == 0) return "scene にアバター(VRC Avatar Descriptor)が見つかりません。";
                if (avatars.Length > 1) return $"アバターが {avatars.Length} 体あります。対象のアバターに AVMP Variant を手動で追加してください。";
                target = avatars[0];
            }

            var binding = target.GetComponent<AvmpVariantBinding>();
            if (binding == null) binding = Undo.AddComponent<AvmpVariantBinding>(target.gameObject);
            Undo.RecordObject(binding, "AVMP: AVMP Variant を設定");
            binding.family = family;
            binding.variantId = v.id;
            EditorUtility.SetDirty(binding);
            EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
            return $"{target.name} に AVMP Variant を付けました。シーンを保存してください。";
        }

        // ---------- Module ----------

        /// <summary>Family と同じフォルダの Modules/ に新しい Module を作る。</summary>
        public static AvatarModule CreateModule(AvatarFamily family, string name)
        {
            var dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(family))?.Replace('\\', '/') ?? "Assets";
            var modulesDir = $"{dir}/Modules";
            if (!AssetDatabase.IsValidFolder(modulesDir)) AssetDatabase.CreateFolder(dir, "Modules");

            var module = ScriptableObject.CreateInstance<AvatarModule>();
            var safe = Regex.Replace(string.IsNullOrWhiteSpace(name) ? "NewModule" : name, @"[\\/:*?""<>|]", "_");
            AssetDatabase.CreateAsset(module, AssetDatabase.GenerateUniqueAssetPath($"{modulesDir}/{safe}.asset"));
            Undo.RegisterCreatedObjectUndo(module, "AVMP: Module を作成");
            AddToLibrary(family, module);
            return module;
        }

        /// <summary>Module の名前(アセットの名前)を変える。失敗したらエラーの文、成功したら null。</summary>
        public static string RenameModule(AvatarModule m, string newName)
        {
            newName = Regex.Replace(newName?.Trim() ?? "", @"[\\/:*?""<>|]", "_");
            if (string.IsNullOrEmpty(newName)) return "名前が空です。";
            var path = AssetDatabase.GetAssetPath(m);
            if (string.IsNullOrEmpty(path)) return "Module がアセットとして保存されていません。";
            if (!AssetDatabase.IsMainAsset(m))
            {
                Undo.RecordObject(m, "AVMP: Module の名前を変更");
                m.name = newName;
                EditorUtility.SetDirty(m);
                return null;
            }
            var error = AssetDatabase.RenameAsset(path, newName);
            return string.IsNullOrEmpty(error) ? null : "名前を変更できませんでした: " + error;
        }

        public static void SetDescription(AvatarModule m, string description, List<string> tags)
        {
            Undo.RecordObject(m, "AVMP: Module の説明を変更");
            m.description = description;
            m.tags = tags;
            EditorUtility.SetDirty(m);
        }

        public static void SetBase(AvatarFamily family, AvmpBaseMode mode, RuntimeAnimatorController fx, RuntimeAnimatorController gesture,
            RuntimeAnimatorController action, VRCExpressionsMenu menu, VRCExpressionParameters parameters)
        {
            Undo.RecordObject(family, "AVMP: Base を変更");
            family.baseMode = mode;
            family.baseFx = fx;
            family.baseGesture = gesture;
            family.baseAction = action;
            family.baseMenu = menu;
            family.baseParameters = parameters;
            EditorUtility.SetDirty(family);
        }

        /// <summary>アバターの Descriptor に設定された Playable Layer の controller(未設定・既定なら null)。</summary>
        static RuntimeAnimatorController LayerOf(VRCAvatarDescriptor desc, VRCAvatarDescriptor.AnimLayerType type)
        {
            if (desc == null || !desc.customizeAnimationLayers || desc.baseAnimationLayers == null) return null;
            var l = desc.baseAnimationLayers.FirstOrDefault(x => x.type == type);
            return l.isDefault ? null : l.animatorController;
        }

        /// <summary>
        /// アバターの元になった Prefab(いちばん元)の Descriptor。Prefab のインスタンスでなければ、そのアバター自身。
        /// </summary>
        public static VRCAvatarDescriptor OriginalAvatar(VRCAvatarDescriptor desc)
        {
            if (desc == null) return null;
            var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(desc);
            return src != null ? src : desc;
        }

        /// <summary>
        /// アバターから読み込んだ時の Base(FX / Gesture / Action / Menu / Parameters)。
        /// Descriptor で未設定の項目は今の値のまま。FX は、既に設定されていれば変えない(統合で選んだ改変ベース用の FX を残す為)。
        /// </summary>
        public static (RuntimeAnimatorController fx, RuntimeAnimatorController gesture, RuntimeAnimatorController action,
            VRCExpressionsMenu menu, VRCExpressionParameters parameters) BaseFromAvatar(AvatarFamily family, VRCAvatarDescriptor desc)
        {
            // Unity の Object は ?? だと「参照切れ」を null と見なさないので、!= null で選ぶ
            T Or<T>(T a, T b) where T : Object => a != null ? a : b;
            var custom = desc.customExpressions;
            return (Or(family.baseFx, LayerOf(desc, VRCAvatarDescriptor.AnimLayerType.FX)),
                Or(LayerOf(desc, VRCAvatarDescriptor.AnimLayerType.Gesture), family.baseGesture),
                Or(LayerOf(desc, VRCAvatarDescriptor.AnimLayerType.Action), family.baseAction),
                Or(custom ? desc.expressionsMenu : null, family.baseMenu),
                Or(custom ? desc.expressionParameters : null, family.baseParameters));
        }

        /// <summary>アバターから読み込んでも Base が変わらないか(候補を出すかどうかに使う)。</summary>
        public static bool BaseMatchesAvatar(AvatarFamily family, VRCAvatarDescriptor desc)
        {
            var b = BaseFromAvatar(family, desc);
            return b.fx == family.baseFx && b.gesture == family.baseGesture && b.action == family.baseAction
                   && b.menu == family.baseMenu && b.parameters == family.baseParameters;
        }

        /// <summary>
        /// アバター(元のアバターの Prefab など)の Descriptor から Base を読み込む。使い方(baseMode)は変えない。
        /// 戻り値は、読み込んだ結果の説明。
        /// </summary>
        public static string LoadBaseFromAvatar(AvatarFamily family, VRCAvatarDescriptor desc)
        {
            var b = BaseFromAvatar(family, desc);
            var avatarFx = LayerOf(desc, VRCAvatarDescriptor.AnimLayerType.FX);
            var changed = new List<string>();
            if (b.fx != family.baseFx) changed.Add("FX");
            if (b.gesture != family.baseGesture) changed.Add("Gesture");
            if (b.action != family.baseAction) changed.Add("Action");
            if (b.menu != family.baseMenu) changed.Add("Menu");
            if (b.parameters != family.baseParameters) changed.Add("Parameters");
            if (changed.Count > 0) SetBase(family, family.baseMode, b.fx, b.gesture, b.action, b.menu, b.parameters);
            var msg = changed.Count > 0 ? $"「{desc.name}」から {string.Join(" / ", changed)} を読み込みました。" : $"「{desc.name}」と同じ設定です。";
            if (avatarFx != null && avatarFx != family.baseFx)
            {
                msg += $"FX は「{family.baseFx.name}」のままにしました(置き換えるなら FX の欄で選び直してください)。";
            }
            return msg;
        }

        // ---------- ライブラリと入れ外し(カード画面) ----------

        /// <summary>使われている Module をライブラリに入れる(古い Family 用)。足した数を返す。Undo には積まない。</summary>
        public static int SyncLibrary(AvatarFamily family)
        {
            var missing = family.AllModules().Where(m => !family.modules.Contains(m)).ToList();
            if (missing.Count == 0) return 0;
            family.modules.AddRange(missing);
            EditorUtility.SetDirty(family);
            return missing.Count;
        }

        public static void AddToLibrary(AvatarFamily family, AvatarModule m)
        {
            if (m == null || family.modules.Contains(m)) return;
            Undo.RecordObject(family, "AVMP: Module をライブラリに追加");
            family.modules.Add(m);
            EditorUtility.SetDirty(family);
        }

        /// <summary>Family から Module を外す(共通・全 scene からも外す)。アセットは消さない。</summary>
        public static void RemoveFromLibrary(AvatarFamily family, AvatarModule m)
        {
            Undo.RecordObject(family, "AVMP: Module をライブラリから除去");
            family.modules.RemoveAll(x => x == m);
            family.commonModules.RemoveAll(x => x == m);
            foreach (var v in family.variants)
            {
                v.modules.RemoveAll(x => x == m);
                v.excludedCommon.RemoveAll(x => x == m);
            }
            EditorUtility.SetDirty(family);
        }

        /// <summary>カードが青か。variant が null なら共通部分のカード。</summary>
        public static bool IsIncluded(AvatarFamily family, AvmpVariant variant, AvatarModule m) =>
            variant == null ? family.commonModules.Contains(m) : family.ResolveModules(variant).Contains(m);

        /// <summary>
        /// カードの入れ外し。共通部分なら共通 Module に、scene なら共通 Module は除外の切り替え、それ以外は個別 Module に入れる / 外す。
        /// </summary>
        public static void SetIncluded(AvatarFamily family, AvmpVariant variant, AvatarModule m, bool included)
        {
            if (m == null || IsIncluded(family, variant, m) == included) return;
            AddToLibrary(family, m);
            if (variant == null)
            {
                if (included) AddCommonModule(family, m);
                else RemoveCommonModule(family, m);
            }
            else if (family.commonModules.Contains(m))
            {
                // 共通にも個別にも入っていた場合は、個別のほうも外す
                if (!included && variant.modules.Contains(m)) RemoveVariantModule(family, variant, m);
                SetExcluded(family, variant, m, !included);
            }
            else if (included) AddVariantModule(family, variant, m);
            else RemoveVariantModule(family, variant, m);
        }

        public static void ToggleIncluded(AvatarFamily family, AvmpVariant variant, AvatarModule m) =>
            SetIncluded(family, variant, m, !IsIncluded(family, variant, m));

        public static void AddCommonModule(AvatarFamily family, AvatarModule m)
        {
            if (m == null || family.commonModules.Contains(m)) return;
            Undo.RecordObject(family, "AVMP: 共通 Module を有効化");
            family.commonModules.Add(m);
            EditorUtility.SetDirty(family);
        }

        public static void RemoveCommonModule(AvatarFamily family, AvatarModule m)
        {
            Undo.RecordObject(family, "AVMP: 共通 Module を無効化");
            family.commonModules.Remove(m);
            foreach (var v in family.variants) v.excludedCommon.RemoveAll(x => x == m);
            EditorUtility.SetDirty(family);
        }

        public static void AddVariantModule(AvatarFamily family, AvmpVariant v, AvatarModule m)
        {
            if (m == null || v.modules.Contains(m)) return;
            Undo.RecordObject(family, "AVMP: 個別 Module を有効化");
            v.modules.Add(m);
            EditorUtility.SetDirty(family);
        }

        public static void RemoveVariantModule(AvatarFamily family, AvmpVariant v, AvatarModule m)
        {
            Undo.RecordObject(family, "AVMP: 個別 Module を無効化");
            v.modules.Remove(m);
            EditorUtility.SetDirty(family);
        }

        /// <summary>この Module を使っているバリアント(共通なら除外していないもの)。</summary>
        public static AvmpVariant[] UsedBy(AvatarFamily family, AvatarModule m) =>
            family.variants.Where(v => family.ResolveModules(v).Contains(m)).ToArray();
    }
}
