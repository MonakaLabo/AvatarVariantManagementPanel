using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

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
            Undo.RecordObject(family, "AVMP: 上書きをすべて解除");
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

        static void Prune(AvmpVariant v) =>
            v.parameterOverrides.RemoveAll(o => !o.overrideDefault && !o.overrideSaved && !o.overrideSynced);

        // ---------- 共通 Module の除外 ----------

        public static bool IsExcluded(AvmpVariant v, AvatarModule m) => v.excludedCommon.Contains(m);

        public static void SetExcluded(AvatarFamily family, AvmpVariant v, AvatarModule m, bool excluded)
        {
            if (IsExcluded(v, m) == excluded) return;
            Undo.RecordObject(family, excluded ? "AVMP: 共通 Module を除外" : "AVMP: 除外を解除");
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
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity")) return "シーンが設定されていません。";

            var active = EditorSceneManager.GetActiveScene();
            if (active.path != path)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "キャンセルしました。";
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            }

            if (target == null)
            {
                var avatars = Object.FindObjectsByType<VRCAvatarDescriptor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (avatars.Length == 0) return "シーンにアバター(VRC Avatar Descriptor)が見つかりません。";
                if (avatars.Length > 1) return $"アバターが {avatars.Length} 体あります。付けたいアバターに AVMP Variant を手で追加してください。";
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
            return module;
        }

        public static void AddCommonModule(AvatarFamily family, AvatarModule m)
        {
            if (m == null || family.commonModules.Contains(m)) return;
            Undo.RecordObject(family, "AVMP: 共通 Module を追加");
            family.commonModules.Add(m);
            EditorUtility.SetDirty(family);
        }

        public static void RemoveCommonModule(AvatarFamily family, AvatarModule m)
        {
            Undo.RecordObject(family, "AVMP: 共通 Module を外す");
            family.commonModules.Remove(m);
            foreach (var v in family.variants) v.excludedCommon.RemoveAll(x => x == m);
            EditorUtility.SetDirty(family);
        }

        public static void AddVariantModule(AvatarFamily family, AvmpVariant v, AvatarModule m)
        {
            if (m == null || v.modules.Contains(m)) return;
            Undo.RecordObject(family, "AVMP: 個別 Module を追加");
            v.modules.Add(m);
            EditorUtility.SetDirty(family);
        }

        public static void RemoveVariantModule(AvatarFamily family, AvmpVariant v, AvatarModule m)
        {
            Undo.RecordObject(family, "AVMP: 個別 Module を外す");
            v.modules.Remove(m);
            EditorUtility.SetDirty(family);
        }

        /// <summary>この Module を使っているバリアント(共通なら除外していないもの)。</summary>
        public static AvmpVariant[] UsedBy(AvatarFamily family, AvatarModule m) =>
            family.variants.Where(v => family.ResolveModules(v).Contains(m)).ToArray();
    }
}
