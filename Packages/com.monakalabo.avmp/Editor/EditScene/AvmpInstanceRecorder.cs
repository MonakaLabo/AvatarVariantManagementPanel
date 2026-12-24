using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 編集用 scene に置いた Module のインスタンスの変更(Prefab のオーバーライド)を記録し、また入れたときに戻す。
    /// 足した子オブジェクト・コンポーネントは戻せないので、名前をヒントとして残す。
    /// </summary>
    public static class AvmpInstanceRecorder
    {
        /// <summary>Prefab のインスタンスではない物を記録したときのヒント。</summary>
        public const string NotPrefabHint = "Prefab のインスタンスではないので、scene での変更を記録できません(有効に戻すと、Prefab から置き直します)";

        public static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        /// <summary>ファイル名に使う日時(例: 20261204-1830。: は使えない)。</summary>
        public static string FileStamp(DateTime t) => t.ToString("yyyyMMdd-HHmm");

        /// <summary>インスタンスの今の状態を記録する。</summary>
        public static AvmpInstanceRecord Capture(GameObject instance, Transform avatarRoot)
        {
            var marker = instance.GetComponent<AvmpModuleInstance>();
            var record = new AvmpInstanceRecord
            {
                module = marker != null ? marker.module : null,
                moduleName = marker != null && marker.module != null ? marker.module.name : null,
                objectName = instance.name,
                parentPath = PathFrom(avatarRoot, instance.transform.parent),
                siblingIndex = instance.transform.GetSiblingIndex(),
                recordedAt = Now(),
            };
            // scene で作った物にそのまま印が付いている場合など。Prefab との違いが無いので、何も記録できない
            if (!PrefabUtility.IsPartOfPrefabInstance(instance))
            {
                record.hints.Add(NotPrefabHint);
                return record;
            }

            var source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            var sourceRoot = source != null ? source.transform : null;
            // 子 Module を無効にして隠した部分の表示・Tag は AVMP が付けたもの(有効化設定から決まる)なので記録しない
            var hiddenParts = new HashSet<Object>(instance.GetComponentsInChildren<AvmpDisabledPart>(true)
                .Select(p => (Object)PrefabUtility.GetCorrespondingObjectFromSource(p.gameObject)).Where(o => o != null));
            foreach (var mod in PrefabUtility.GetPropertyModifications(instance) ?? new PropertyModification[0])
            {
                if (mod.target == null) continue;
                if (hiddenParts.Contains(mod.target) && (mod.propertyPath == "m_IsActive" || mod.propertyPath == "m_TagString")) continue;
                var change = new AvmpPropertyChange
                {
                    target = mod.target,
                    targetPath = sourceRoot != null ? PathFrom(sourceRoot, TransformOf(mod.target)) : "",
                    targetType = mod.target.GetType().Name,
                    propertyPath = mod.propertyPath,
                    value = mod.value,
                    objectReference = mod.objectReference,
                };
                // scene の中の物への参照はアセットに保存できないので、パスで持つ
                if (mod.objectReference != null && !EditorUtility.IsPersistent(mod.objectReference))
                {
                    var t = TransformOf(mod.objectReference);
                    change.objectReference = null;
                    change.sceneReferenceType = mod.objectReference.GetType().Name;
                    change.sceneReferencePath = t != null && avatarRoot != null && t.IsChildOf(avatarRoot) ? PathFrom(avatarRoot, t) : null;
                    if (change.sceneReferencePath == null)
                    {
                        record.hints.Add($"アバター外の物を参照: {mod.propertyPath} → {mod.objectReference.name}");
                    }
                }
                record.changes.Add(change);
            }

            // 記録では戻せない変更は、名前をヒントとして残す
            foreach (var added in PrefabUtility.GetAddedGameObjects(instance))
            {
                record.hints.Add($"追加した子 GameObject: {PathFrom(instance.transform, added.instanceGameObject.transform)}");
            }
            foreach (var added in PrefabUtility.GetAddedComponents(instance))
            {
                var c = added.instanceComponent;
                if (c == null || c is AvmpModuleInstance || c is AvmpDisabledPart) continue; // 印は AVMP が付けたもの
                record.hints.Add($"追加した Component: {c.GetType().Name}({Where(instance.transform, c.transform)})");
            }
            foreach (var removed in PrefabUtility.GetRemovedComponents(instance))
            {
                var c = removed.assetComponent;
                if (c == null) continue;
                record.hints.Add($"除去した Component: {c.GetType().Name}({Where(sourceRoot, c.transform)})");
            }
            foreach (var removed in PrefabUtility.GetRemovedGameObjects(instance))
            {
                var go = removed.assetGameObject;
                if (go == null) continue;
                record.hints.Add($"除去した子 GameObject: {Where(sourceRoot, go.transform)}");
            }
            return record;
        }

        /// <summary>
        /// 記録した変更をインスタンスに当てる。戻せなかった変更の説明を返す(Prefab の作りが変わって対象が見つからない、など)。
        /// </summary>
        public static List<string> Apply(AvmpInstanceRecord record, GameObject instance, Transform avatarRoot, bool replace = false)
        {
            var failed = new List<string>();
            var source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            // replace: 今の変更を捨てて、記録の変更だけにする(ロールバック用)
            var mods = replace ? new List<PropertyModification>() : (PrefabUtility.GetPropertyModifications(instance) ?? new PropertyModification[0]).ToList();
            foreach (var c in record.changes)
            {
                var target = c.target != null ? c.target : FindInPrefab(source, c.targetPath, c.targetType);
                if (target == null)
                {
                    failed.Add($"{(string.IsNullOrEmpty(c.targetPath) ? "(ルート)" : c.targetPath)} の {c.targetType}.{c.propertyPath}(Prefab に見つかりません)");
                    continue;
                }
                var reference = c.objectReference;
                if (!string.IsNullOrEmpty(c.sceneReferencePath) || !string.IsNullOrEmpty(c.sceneReferenceType))
                {
                    reference = FindInScene(avatarRoot, c.sceneReferencePath, c.sceneReferenceType);
                    if (reference == null)
                    {
                        failed.Add($"{c.propertyPath} の参照先 {c.sceneReferencePath ?? "(アバター外)"}(scene に見つかりません)");
                        continue;
                    }
                }
                mods.RemoveAll(m => m.target == target && m.propertyPath == c.propertyPath);
                mods.Add(new PropertyModification { target = target, propertyPath = c.propertyPath, value = c.value, objectReference = reference });
            }
            PrefabUtility.SetPropertyModifications(instance, mods.ToArray());
            if (!string.IsNullOrEmpty(record.objectName)) instance.name = record.objectName;
            return failed;
        }

        /// <summary>Module ごとに最新の 1 件だけ残す。</summary>
        public static void StoreRemoved(AvmpVariant variant, AvmpInstanceRecord record)
        {
            variant.removedRecords.RemoveAll(r => r == null || r.module == record.module);
            variant.removedRecords.Add(record);
        }

        /// <summary>記録を取り出して消す(なければ null)。</summary>
        public static AvmpInstanceRecord TakeRemoved(AvmpVariant variant, AvatarModule module)
        {
            var r = variant.removedRecords.LastOrDefault(x => x != null && x.module == module);
            if (r != null) variant.removedRecords.Remove(r);
            return r;
        }

        // ---------- パス ----------

        /// <summary>root からのパス(root 自身なら空)。</summary>
        public static string PathFrom(Transform root, Transform t)
        {
            if (root == null || t == null || t == root) return "";
            return AnimationUtility.CalculateTransformPath(t, root);
        }

        static string Where(Transform root, Transform t)
        {
            var p = PathFrom(root, t);
            return string.IsNullOrEmpty(p) ? "ルート" : p;
        }

        static Transform TransformOf(Object o) =>
            o is GameObject go ? go.transform : o is Component c ? c.transform : null;

        static Object FindInPrefab(GameObject prefab, string path, string typeName)
        {
            if (prefab == null) return null;
            var t = string.IsNullOrEmpty(path) ? prefab.transform : prefab.transform.Find(path);
            return Pick(t, typeName);
        }

        static Object FindInScene(Transform avatarRoot, string path, string typeName)
        {
            if (avatarRoot == null || path == null) return null;
            var t = path.Length == 0 ? avatarRoot : avatarRoot.Find(path);
            return Pick(t, typeName);
        }

        static Object Pick(Transform t, string typeName)
        {
            if (t == null) return null;
            if (typeName == nameof(GameObject)) return t.gameObject;
            if (typeName == nameof(Transform)) return t;
            return t.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);
        }
    }
}
