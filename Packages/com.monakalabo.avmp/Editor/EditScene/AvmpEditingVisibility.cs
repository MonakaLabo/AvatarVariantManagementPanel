using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 「編集中は隠す」Module を、編集用 scene で Scene ビューの表示(Hierarchy の目のアイコン)だけ隠す。
    /// GameObject の有効・無効には触らないので、scene のファイルにもビルドにも影響しない。
    /// 掛けるのは、編集用 scene を開いたとき・反映したとき・設定を変えたとき(その間に利用者が目のアイコンで出した物は、そのままにする)。
    /// </summary>
    [InitializeOnLoad]
    public static class AvmpEditingVisibility
    {
        /// <summary>AVMP が隠した物(scene の GUID:Module の GUID)。設定を切った後に開いた scene で、AVMP が隠した物だけを出すため。</summary>
        const string HiddenKey = "AVMP.EditingHidden";

        static AvmpEditingVisibility()
        {
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        /// <summary>この Module に「編集中は隠す」を付けられるか(隠す GameObject が決まっているか)。</summary>
        public static bool CanHide(AvatarModule m) => m != null && (m.IsChild ? !m.IsState : m.prefab != null);

        /// <summary>設定を変えて、開いている scene にすぐ反映する(1 回の Undo で戻せる)。</summary>
        public static void Set(AvatarFamily family, AvatarModule m, bool hide)
        {
            if (m.hideWhileEditing == hide) return;
            Undo.IncrementCurrentGroup();
            var name = hide ? "AVMP: 編集中は隠す" : "AVMP: 編集中も表示する";
            Undo.SetCurrentGroupName(name);
            var group = Undo.GetCurrentGroup();
            Undo.RecordObject(m, name);
            m.hideWhileEditing = hide;
            EditorUtility.SetDirty(m);
            foreach (var v in family.variants)
            {
                var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
                if (!string.IsNullOrEmpty(path)) ApplyToScene(family, v, SceneManager.GetSceneByPath(path), m);
            }
            Undo.CollapseUndoOperations(group);
        }

        /// <summary>
        /// アバターの Module の表示を設定に合わせる。only を渡すと、その Module と子 Module だけ。
        /// 設定が付いていない物は、AVMP が隠した物(と only)だけを出す。利用者が自分で隠した物には触らない。
        /// </summary>
        public static void Apply(AvatarFamily family, GameObject avatar, AvatarModule only = null)
        {
            var sceneId = AssetDatabase.AssetPathToGUID(avatar.scene.path);
            var recorded = Load();
            var before = recorded.Count;
            var changed = false;
            var targets = Targets(family, avatar).Where(t => only == null || t.module == only || t.module.parent == only).ToList();

            // 親を出すと中の部分も出るので、出すのを先に、隠すのを後にする
            foreach (var (module, go) in targets.Where(t => !t.module.hideWhileEditing))
            {
                var ours = recorded.Remove(Key(sceneId, module));
                // 親ごと隠しているなら、部分だけを出さない
                if ((!ours && module != only) || (module.IsChild && module.parent.hideWhileEditing)) continue;
                // Ctrl+Z などで既に出ているなら触らない(中に、利用者が自分で隠した物があるかもしれない)
                if (SceneVisibilityManager.instance.IsHidden(go)) SceneVisibilityManager.instance.Show(go, true);
            }
            foreach (var (module, go) in targets.Where(t => t.module.hideWhileEditing))
            {
                if (!SceneVisibilityManager.instance.IsHidden(go, true)) SceneVisibilityManager.instance.Hide(go, true);
                if (!string.IsNullOrEmpty(sceneId)) changed |= recorded.Add(Key(sceneId, module));
            }
            if (changed || recorded.Count != before) EditorUserSettings.SetConfigValue(HiddenKey, string.Join(",", recorded));
        }

        /// <summary>アバターの中の、Module ごとの GameObject(親は Module のインスタンス、子 Module は部分)。</summary>
        static IEnumerable<(AvatarModule module, GameObject go)> Targets(AvatarFamily family, GameObject avatar)
        {
            var roots = AvmpSceneSync.Instances(avatar).Where(i => i.module != null).Select(i => (i.module, go: i.gameObject)).ToList();
            foreach (var root in roots) yield return root;
            foreach (var (parent, go) in roots.Concat(AvmpParts.AvatarParents(family).Select(p => (p, avatar))))
            {
                foreach (var child in family.Children(parent).Where(CanHide))
                {
                    var t = AvmpParts.Find(go, child);
                    if (t != null) yield return (child, t.gameObject);
                }
            }
        }

        static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (Application.isBatchMode) return;
            // 次の更新で行う。AVMP が処理のために一時的に開いた scene は、それまでに閉じているので対象にならない
            // (delayCall は Unity が裏にあると呼ばれないことがあるので、update を使う)
            var path = scene.path;
            EditorApplication.CallbackFunction run = null;
            run = () =>
            {
                EditorApplication.update -= run;
                ApplyToOpened(path);
            };
            EditorApplication.update += run;
        }

        /// <summary>開いた scene が Family の scene なら、設定に合わせる。</summary>
        static void ApplyToOpened(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.isLoaded) return;
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(AvatarFamily)))
            {
                var family = AssetDatabase.LoadAssetAtPath<AvatarFamily>(AssetDatabase.GUIDToAssetPath(guid));
                if (family == null) continue;
                foreach (var v in family.variants.Where(v => v.sceneHint != null && AssetDatabase.GetAssetPath(v.sceneHint) == path))
                    ApplyToScene(family, v, scene, null);
            }
        }

        static void ApplyToScene(AvatarFamily family, AvmpVariant v, Scene scene, AvatarModule only)
        {
            if (!scene.isLoaded) return;
            var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
            if (avatar != null) Apply(family, avatar.gameObject, only);
        }

        static string Key(string sceneId, AvatarModule m) => sceneId + ":" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m));

        static HashSet<string> Load() =>
            new HashSet<string>((EditorUserSettings.GetConfigValue(HiddenKey) ?? "").Split(',').Where(s => s.Length > 0));
    }
}
