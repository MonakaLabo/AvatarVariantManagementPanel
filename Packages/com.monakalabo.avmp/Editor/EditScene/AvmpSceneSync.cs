using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>差分の反映で行うこと(確認の画面に出す)。</summary>
    public class AvmpSyncPlan
    {
        public AvmpVariant variant;
        /// <summary>置く Module(入っているのにインスタンスがない)。</summary>
        public readonly List<AvatarModule> toPlace = new List<AvatarModule>();
        /// <summary>取り除くインスタンス(入っていない Module、または消した Module のもの)。</summary>
        public readonly List<AvmpModuleInstance> toRemove = new List<AvmpModuleInstance>();
        /// <summary>同じ Module のインスタンスが2つ以上あるもの(2つ目以降。触らずに知らせる)。</summary>
        public readonly List<AvmpModuleInstance> duplicates = new List<AvmpModuleInstance>();
        /// <summary>Prefab がないので置けない Module(Parameter / Menu / FX だけの Module。ビルドで合成されるので問題ない)。子 Module は含まない。</summary>
        public readonly List<AvatarModule> withoutPrefab = new List<AvatarModule>();

        public bool HasChanges => toPlace.Count > 0 || toRemove.Count > 0;
    }

    /// <summary>差分の反映の結果。</summary>
    public class AvmpSyncResult
    {
        public AvmpSceneOps ops;
        /// <summary>ユーザーに見せること(戻せなかった変更、ヒント、重複など)。</summary>
        public readonly List<string> messages = new List<string>();
    }

    /// <summary>
    /// 編集用 scene のアバターに、設定どおりに Module のインスタンスを置く・取り除く(差分の反映)。
    /// それ以外の物には触らない。scene の保存はしない(呼ぶ側で)。1 回の Undo で戻せる。
    /// </summary>
    public static class AvmpSceneSync
    {
        /// <summary>アバターの中の Module のインスタンス(Module のインスタンスの中にある物は除く)。</summary>
        public static List<AvmpModuleInstance> Instances(GameObject avatar) =>
            avatar.GetComponentsInChildren<AvmpModuleInstance>(true)
                .Where(i => i.transform.parent == null || i.transform.parent.GetComponentInParent<AvmpModuleInstance>(true) == null)
                .ToList();

        /// <summary>何を置き、何を取り除くかを調べる(何も変えない)。</summary>
        public static AvmpSyncPlan Plan(AvatarFamily family, AvmpVariant variant, GameObject avatar)
        {
            var plan = new AvmpSyncPlan { variant = variant };
            var wanted = family.ResolveModules(variant).Distinct().ToList();
            plan.withoutPrefab.AddRange(wanted.Where(m => m.prefab == null && !m.IsChild && !m.IsAvatarParts));
            var seen = new HashSet<AvatarModule>();
            foreach (var inst in Instances(avatar))
            {
                if (inst.module == null || !wanted.Contains(inst.module)) plan.toRemove.Add(inst);
                else if (!seen.Add(inst.module)) plan.duplicates.Add(inst);
            }
            plan.toPlace.AddRange(wanted.Where(m => m.prefab != null && !seen.Contains(m)));
            return plan;
        }

        /// <summary>
        /// 差分を反映する。previous は、この scene の前回の操作(Module ではない物の増減をヒントにするため。初回は null)。
        /// </summary>
        public static AvmpSyncResult Sync(AvatarFamily family, AvmpVariant variant, GameObject avatar, AvmpSceneOps previous = null)
        {
            var result = new AvmpSyncResult { ops = new AvmpSceneOps { variantId = variant.id, scenePath = avatar.scene.path } };
            var ops = result.ops;
            var plan = Plan(family, variant, avatar);
            Undo.SetCurrentGroupName("AVMP: scene に反映");
            var group = Undo.GetCurrentGroup();
            Undo.RecordObject(family, "AVMP: scene に反映");

            foreach (var dup in plan.duplicates)
            {
                result.messages.Add($"{dup.module.name} のインスタンスが 2 つ以上あります({AvmpInstanceRecorder.PathFrom(avatar.transform, dup.transform)})。片方を削除してください。");
            }

            // 取り除く(変更を記録してから)
            foreach (var inst in plan.toRemove)
            {
                var record = AvmpInstanceRecorder.Capture(inst.gameObject, avatar.transform);
                ops.removed.Add(record);
                if (inst.module != null) AvmpInstanceRecorder.StoreRemoved(variant, record);
                Undo.DestroyObjectImmediate(inst.gameObject);
            }

            // 置く(記録があれば戻す)
            foreach (var m in plan.toPlace)
            {
                var record = AvmpInstanceRecorder.TakeRemoved(variant, m);
                var go = Place(m, avatar.transform, record, result.messages);
                ops.placed.Add(AvmpInstanceRecorder.Capture(go, avatar.transform));
            }

            // 子 Module: 親のインスタンスの中の部分を、有効・無効に合わせて表示・非表示にする
            var wanted = family.ResolveModules(variant).ToList();
            foreach (var inst in Instances(avatar).Where(i => i.module != null))
            {
                AvmpParts.Apply(family, inst.gameObject, inst.module, wanted, ops.partsHidden, ops.partsShown, result.messages);
            }
            // Family から除去した子 Module の部分は元に戻す
            AvmpParts.ReleaseRemoved(family, avatar, ops.partsShown, true);
            // アバター本体の部分(最初から付いている服など)
            AvmpParts.ApplyAvatar(family, avatar, wanted, ops.partsHidden, ops.partsShown, result.messages);

            // 操作の後の、すべてのインスタンスの状態
            foreach (var inst in Instances(avatar))
            {
                ops.instances.Add(AvmpInstanceRecorder.Capture(inst.gameObject, avatar.transform));
                ops.hiddenParts.AddRange(AvmpParts.Hidden(inst.gameObject));
            }
            ops.hiddenParts.AddRange(AvmpParts.HiddenOnAvatar(avatar));
            ops.hiddenParts.AddRange(AvmpPartStates.NotApplied(family, avatar));

            // Module ではない物(ヒント。戻さない)
            ops.nonModulePaths = NonModulePaths(avatar);
            if (previous != null)
            {
                ops.nonModuleAdded = ops.nonModulePaths.Except(previous.nonModulePaths).ToList();
                ops.nonModuleRemoved = previous.nonModulePaths.Except(ops.nonModulePaths).ToList();
            }

            AvmpEditingVisibility.Apply(family, avatar);
            EditorUtility.SetDirty(family);
            Undo.CollapseUndoOperations(group);
            return result;
        }

        /// <summary>Module のインスタンスを置く。record があれば、その場所・変更を戻し、ヒントをメッセージに出す。</summary>
        public static GameObject Place(AvatarModule m, Transform avatarRoot, AvmpInstanceRecord record, List<string> messages)
        {
            var parent = FindParent(avatarRoot, record != null ? record.parentPath : m.prefabParentPath);
            if (parent == null)
            {
                parent = avatarRoot;
                var path = record != null ? record.parentPath : m.prefabParentPath;
                messages.Add($"{m.name}: 配置場所 {path} が見つからない為、アバター直下に配置しました。");
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(m.prefab, parent);
            Undo.RegisterCreatedObjectUndo(go, "AVMP: Module を配置する");
            go.name = string.IsNullOrEmpty(m.prefabObjectName) ? m.prefab.name : m.prefabObjectName;
            // Unity のオブジェクトは ?? が使えない(偽の null がある)ので、明示的に調べる
            var marker = go.GetComponent<AvmpModuleInstance>();
            if (marker == null) marker = go.AddComponent<AvmpModuleInstance>();
            marker.module = m;
            if (record == null) return go;

            foreach (var f in AvmpInstanceRecorder.Apply(record, go, avatarRoot))
            {
                messages.Add($"{m.name}: 復元できなかった変更 — {f}");
            }
            if (record.siblingIndex >= 0) go.transform.SetSiblingIndex(Mathf.Min(record.siblingIndex, parent.childCount - 1));
            if (record.hints.Count > 0)
            {
                messages.Add($"{m.name}: 前に無効化したときは、次の変更もありました(まだ復元していません)\n  " + string.Join("\n  ", record.hints));
            }
            return go;
        }

        /// <summary>
        /// アバターにある、Module ではない物(アバタールートからのパス)。
        /// アバターが Prefab のインスタンスなら、後から足した物(Prefab にない物)だけ。そうでなければ直下の子。
        /// </summary>
        public static List<string> NonModulePaths(GameObject avatar)
        {
            IEnumerable<Transform> candidates = PrefabUtility.IsPartOfPrefabInstance(avatar)
                ? PrefabUtility.GetAddedGameObjects(PrefabUtility.GetOutermostPrefabInstanceRoot(avatar)).Select(a => a.instanceGameObject.transform)
                : avatar.transform.Cast<Transform>();
            return candidates
                .Where(t => t != null && t.IsChildOf(avatar.transform) && t.GetComponentInParent<AvmpModuleInstance>(true) == null)
                .Select(t => AvmpInstanceRecorder.PathFrom(avatar.transform, t))
                .Distinct()
                .OrderBy(p => p)
                .ToList();
        }

        static Transform FindParent(Transform avatarRoot, string path) =>
            string.IsNullOrEmpty(path) ? avatarRoot : avatarRoot.Find(path);
    }
}
