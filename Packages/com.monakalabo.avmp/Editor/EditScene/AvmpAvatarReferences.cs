using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// Module の Prefab の中からアバター側の物への参照(Prefab には保存できない)を記録し、置いたときにつなぎ直す。
    /// </summary>
    public static class AvmpAvatarReferences
    {
        /// <summary>
        /// go の中の Component から、go の外でアバターの中にある物への参照を集める。
        /// アバターの外(ほかの GameObject など)への参照は記録できないので、outsideAvatar に説明を足す。
        /// </summary>
        public static List<AvmpAvatarReference> Collect(GameObject go, Transform avatarRoot, List<string> outsideAvatar = null)
        {
            var list = new List<AvmpAvatarReference>();
            var inside = new HashSet<Transform>(go.GetComponentsInChildren<Transform>(true));
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is AvmpModuleInstance || c is AvmpDisabledPart) continue;
                var p = new SerializedObject(c).GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var r = p.objectReferenceValue;
                    if (r == null || EditorUtility.IsPersistent(r)) continue;
                    var rt = TransformOf(r);
                    if (rt == null || inside.Contains(rt)) continue;
                    if (avatarRoot == null || !rt.IsChildOf(avatarRoot))
                    {
                        outsideAvatar?.Add($"{Describe(go.transform, c)}.{p.propertyPath} → {rt.name}");
                        continue;
                    }
                    list.Add(new AvmpAvatarReference
                    {
                        targetPath = AvmpInstanceRecorder.PathFrom(go.transform, c.transform),
                        targetType = c.GetType().Name,
                        targetIndex = IndexOf(c),
                        propertyPath = p.propertyPath,
                        referencePath = AvmpInstanceRecorder.PathFrom(avatarRoot, rt),
                        referenceType = r is GameObject ? nameof(GameObject) : r.GetType().Name,
                        referenceIndex = r is Component rc ? IndexOf(rc) : 0,
                    });
                }
            }
            return list;
        }

        /// <summary>
        /// 置いたインスタンスで、記録した参照が空の所を、そのアバターの同じパスの物につなぐ。
        /// 既に何か入っている所(scene で変えた物)と、Prefab のオーバーライドとして空にしてある所は変えない。
        /// つなげなかった所の説明を返す。
        /// </summary>
        public static List<string> Link(AvatarModule m, GameObject instance, Transform avatarRoot, bool undo = true)
        {
            var problems = new List<string>();
            if (m == null || m.avatarReferences == null || m.avatarReferences.Count == 0 || instance == null) return problems;
            var isInstance = PrefabUtility.IsPartOfPrefabInstance(instance);
            var mods = isInstance ? PrefabUtility.GetPropertyModifications(instance) ?? new PropertyModification[0] : new PropertyModification[0];
            foreach (var r in m.avatarReferences)
            {
                var where = $"{m.name}: {(string.IsNullOrEmpty(r.targetPath) ? instance.name : r.targetPath)} の {r.targetType}.{r.propertyPath}";
                var target = Find(instance.transform, r.targetPath, r.targetType, r.targetIndex, out _);
                if (target == null)
                {
                    problems.Add($"{where}: Prefab の中に見つからないので、アバター側の {Path(r)} につなげませんでした");
                    continue;
                }
                var so = new SerializedObject(target);
                var p = so.FindProperty(r.propertyPath);
                if (p == null || p.propertyType != SerializedPropertyType.ObjectReference)
                {
                    problems.Add($"{where}: 項目が見つからないので、アバター側の {Path(r)} につなげませんでした");
                    continue;
                }
                if (p.objectReferenceValue != null) continue;
                if (isInstance)
                {
                    // オーバーライドで空にしてある(scene で外した)物は、そのままにする
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(target);
                    if (source != null && mods.Any(x => x.target == source && x.propertyPath == r.propertyPath)) continue;
                }
                var reference = Find(avatarRoot, r.referencePath, r.referenceType, r.referenceIndex, out var why);
                if (reference == null)
                {
                    problems.Add($"{where}: アバター側の {Path(r)} は、{why}ので、空のままです");
                    continue;
                }
                if (undo) Undo.RecordObject(target, "AVMP: アバター側への参照をつなぐ");
                p.objectReferenceValue = reference;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (p.objectReferenceValue == null)
                {
                    problems.Add($"{where}: アバター側の {Path(r)} を入れられませんでした(型が合いません)");
                    continue;
                }
                if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }
            return problems;
        }

        static string Path(AvmpAvatarReference r) =>
            (string.IsNullOrEmpty(r.referencePath) ? "(アバターのルート)" : r.referencePath) + $"({r.referenceType})";

        /// <summary>root からのパスで物を探す。途中に同じ名前が複数あって決められないときも null(理由を why に入れる)。</summary>
        static Object Find(Transform root, string path, string typeName, int index, out string why)
        {
            why = "見つからない";
            if (root == null) return null;
            var t = root;
            if (!string.IsNullOrEmpty(path))
            {
                foreach (var name in path.Split('/'))
                {
                    var hits = t.Cast<Transform>().Where(c => c.name == name).ToList();
                    if (hits.Count == 0) return null;
                    if (hits.Count > 1)
                    {
                        why = $"同じ名前({name})が {hits.Count} 個あって決められない";
                        return null;
                    }
                    t = hits[0];
                }
            }
            if (typeName == nameof(GameObject)) return t.gameObject;
            var list = t.GetComponents<Component>().Where(c => c != null && c.GetType().Name == typeName).ToList();
            return index >= 0 && index < list.Count ? list[index] : null;
        }

        static int IndexOf(Component c) =>
            c.GetComponents(c.GetType()).Where(x => x.GetType() == c.GetType()).ToList().IndexOf(c);

        static Transform TransformOf(Object o) =>
            o is GameObject go ? go.transform : o is Component c ? c.transform : null;

        static string Describe(Transform root, Component c)
        {
            var path = AvmpInstanceRecorder.PathFrom(root, c.transform);
            return $"{(string.IsNullOrEmpty(path) ? root.name : path)} の {c.GetType().Name}";
        }
    }
}
