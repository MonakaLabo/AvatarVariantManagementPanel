using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 子 Module の部分(親の Prefab のインスタンスの中の GameObject)を扱う。
    /// 編集用 scene では無効な部分を非表示・EditorOnly にし(印を付けて元の状態を持つ)、ビルドでは取り除く。
    /// </summary>
    public static class AvmpParts
    {
        /// <summary>親のインスタンスの中の、子 Module の部分(見つからなければ null)。</summary>
        public static Transform Find(GameObject parentInstance, AvatarModule child) =>
            parentInstance == null || string.IsNullOrEmpty(child.partPath) ? null : parentInstance.transform.Find(child.partPath);

        /// <summary>
        /// 編集用 scene で、親のインスタンスの部分を子 Module の有効・無効に合わせる(Undo 対応)。
        /// 隠した・戻した子 Module を hidden / shown に足す。見つからない部分はメッセージに出す。
        /// </summary>
        public static void Apply(AvatarFamily family, GameObject parentInstance, AvatarModule parent, ICollection<AvatarModule> wanted,
            List<AvatarModule> hidden, List<AvatarModule> shown, List<string> messages)
        {
            foreach (var child in family.Children(parent))
            {
                var t = Find(parentInstance, child);
                if (t == null)
                {
                    messages?.Add($"{child.name}: {parent.name} の中に {child.partPath} が見つかりません。");
                    continue;
                }
                // 状態の Module: 部分は消さず、値を書き込む・戻す
                if (child.IsState)
                {
                    AvmpPartStates.Apply(t.gameObject, child, wanted.Contains(child), true);
                    continue;
                }
                var mark = t.GetComponent<AvmpDisabledPart>();
                if (wanted.Contains(child))
                {
                    if (mark == null) continue;
                    Undo.RecordObject(t.gameObject, "AVMP: 子 Module を有効化");
                    t.gameObject.tag = string.IsNullOrEmpty(mark.previousTag) ? "Untagged" : mark.previousTag;
                    t.gameObject.SetActive(mark.wasActive);
                    Undo.DestroyObjectImmediate(mark);
                    shown?.Add(child);
                }
                else if (mark != null)
                {
                    // 印はあるのに表示されている(ロールバックで表示・Tag の変更が戻った時など)なら、隠し直す
                    var go = t.gameObject;
                    if (!go.activeSelf && go.CompareTag("EditorOnly")) continue;
                    Undo.RecordObject(go, "AVMP: 子 Module を無効化");
                    go.tag = "EditorOnly";
                    go.SetActive(false);
                }
                else
                {
                    Hide(t.gameObject, child, t.gameObject.activeSelf, t.tag);
                    hidden?.Add(child);
                }
            }
        }

        /// <summary>
        /// Family から除去した子 Module の印が root の中に残っていたら、部分を元に戻す(隠していた部分は表示し、書き込んだ値は Prefab の値に戻す)。
        /// undo なら Undo に記録する(ビルドでは記録しない)。表示に戻した子 Module を shown に足す。
        /// </summary>
        public static void ReleaseRemoved(AvatarFamily family, GameObject root, List<AvatarModule> shown, bool undo)
        {
            var all = new HashSet<AvatarModule>(family.AllModules());
            foreach (var mark in root.GetComponentsInChildren<AvmpDisabledPart>(true))
            {
                if (mark.module != null && all.Contains(mark.module)) continue;
                var go = mark.gameObject;
                if (undo) Undo.RecordObject(go, "AVMP: 除去した子 Module の部分を戻す");
                go.tag = string.IsNullOrEmpty(mark.previousTag) ? "Untagged" : mark.previousTag;
                go.SetActive(mark.wasActive);
                if (mark.module != null) shown?.Add(mark.module);
                if (undo) Undo.DestroyObjectImmediate(mark);
                else Object.DestroyImmediate(mark);
            }
            foreach (var applied in root.GetComponentsInChildren<AvmpAppliedState>(true))
            {
                if (applied.module != null && all.Contains(applied.module)) continue;
                if (applied.module != null) AvmpPartStates.Apply(applied.gameObject, applied.module, false, undo);
                else if (undo) Undo.DestroyObjectImmediate(applied);
                else Object.DestroyImmediate(applied);
            }
        }

        /// <summary>部分を隠して印を付ける(Undo 対応)。wasActive / previousTag は、有効に戻したときの状態。</summary>
        public static void Hide(GameObject go, AvatarModule child, bool wasActive, string previousTag)
        {
            var mark = go.GetComponent<AvmpDisabledPart>();
            if (mark == null) mark = Undo.AddComponent<AvmpDisabledPart>(go);
            Undo.RecordObject(mark, "AVMP: 子 Module を無効化");
            mark.module = child;
            mark.wasActive = wasActive;
            mark.previousTag = string.IsNullOrEmpty(previousTag) || previousTag == "EditorOnly" ? "Untagged" : previousTag;
            Undo.RecordObject(go, "AVMP: 子 Module を無効化");
            go.tag = "EditorOnly";
            go.SetActive(false);
        }

        /// <summary>アバター本体の部分をまとめる親(この Family の全て。有効・無効に関わらず)。</summary>
        public static List<AvatarModule> AvatarParents(AvatarFamily family) =>
            family.AllModules().Where(m => m != null && m.IsAvatarParts).Distinct().ToList();

        /// <summary>編集用 scene で、アバター本体の部分の子 Module を有効・無効に合わせる(全ての親の分)。</summary>
        public static void ApplyAvatar(AvatarFamily family, GameObject avatar, ICollection<AvatarModule> wanted,
            List<AvatarModule> hidden, List<AvatarModule> shown, List<string> messages)
        {
            foreach (var parent in AvatarParents(family)) Apply(family, avatar, parent, wanted, hidden, shown, messages);
        }

        /// <summary>アバター本体の部分で、今隠している子 Module(Module のインスタンスの中の物は含めない)。</summary>
        public static List<AvatarModule> HiddenOnAvatar(GameObject avatar) =>
            avatar.GetComponentsInChildren<AvmpDisabledPart>(true).Select(p => p.module)
                .Where(m => m != null && m.parent != null && m.parent.IsAvatarParts).ToList();

        /// <summary>編集用 scene で、親のインスタンスの中で今隠している子 Module。</summary>
        public static List<AvatarModule> Hidden(GameObject parentInstance) =>
            parentInstance.GetComponentsInChildren<AvmpDisabledPart>(true).Select(p => p.module).Where(m => m != null).ToList();

        /// <summary>
        /// ビルド: 無効な子 Module の部分を取り除き、有効な部分は(編集用 scene で隠したままでも)元に戻す。
        /// 取り除く部分だけを切り替える MA Menu Item(MA Object Toggle)も取り除く。取り除いた Menu Item の数を返す。
        /// </summary>
        public static int ApplyForBuild(AvatarFamily family, GameObject parentInstance, AvatarModule parent, ICollection<AvatarModule> wanted)
        {
            var remove = new List<GameObject>();
            foreach (var child in family.Children(parent))
            {
                var t = Find(parentInstance, child);
                if (t == null)
                {
                    Debug.LogWarning($"[AVMP] 子 Module '{child.name}' の部分 '{child.partPath}' が '{parentInstance.name}' の中に見つかりません");
                    continue;
                }
                if (child.IsState)
                {
                    AvmpPartStates.Apply(t.gameObject, child, wanted.Contains(child), false);
                    continue;
                }
                var mark = t.GetComponent<AvmpDisabledPart>();
                if (wanted.Contains(child))
                {
                    if (mark == null) continue;
                    t.gameObject.tag = string.IsNullOrEmpty(mark.previousTag) ? "Untagged" : mark.previousTag;
                    t.gameObject.SetActive(mark.wasActive);
                    Object.DestroyImmediate(mark);
                }
                else remove.Add(t.gameObject);
            }
            if (remove.Count == 0) return 0;

            bool InRemoved(GameObject go) => go != null && remove.Any(r => go.transform.IsChildOf(r.transform));
            var menuItems = parentInstance.GetComponentsInChildren<ModularAvatarMenuItem>(true)
                .Where(mi => !InRemoved(mi.gameObject))
                .Where(mi => mi.GetComponentsInChildren<ModularAvatarMenuItem>(true).Length == 1) // サブメニューの親は残す
                .Where(mi =>
                {
                    var targets = mi.GetComponentsInChildren<ModularAvatarObjectToggle>(true)
                        .SelectMany(o => o.Objects).Select(o => o.Object?.Get(mi)).ToList();
                    return targets.Count > 0 && targets.All(InRemoved);
                })
                .Select(mi => mi.gameObject).ToList();
            foreach (var go in menuItems) Object.DestroyImmediate(go);
            foreach (var go in remove) Object.DestroyImmediate(go);
            return menuItems.Count;
        }
    }
}
