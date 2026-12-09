using System.Collections.Generic;
using System.IO;
using System.Linq;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 1 つの編集用 scene で直した Module のインスタンスの状態(位置・設定)を、全 scene に反映する。
    /// その状態から Prefab Variant を作って Module の Prefab にし、各 scene のインスタンスを置き直す(再生成)。
    /// </summary>
    public static class AvmpShareState
    {
        /// <summary>反映の元にするインスタンス(source の編集用 scene が開いていなければ null。理由は problem)。</summary>
        public static GameObject SourceInstance(AvatarFamily family, AvmpVariant source, AvatarModule m, out string problem)
        {
            problem = null;
            if (m == null || m.prefab == null || m.IsChild)
            {
                problem = "Prefab のある Module で使えます。";
                return null;
            }
            if (source == null || !source.HasEditScene)
            {
                problem = "左で、編集用 scene を作った scene を選んでください。";
                return null;
            }
            var path = AssetDatabase.GetAssetPath(source.sceneHint);
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.isLoaded)
            {
                problem = $"「{source.displayName}」の編集用 scene({path})を開いてから実行してください。";
                return null;
            }
            var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, source, new SceneScan());
            var inst = avatar != null ? AvmpSceneSync.Instances(avatar.gameObject).FirstOrDefault(i => i.module == m) : null;
            if (inst == null)
            {
                problem = $"「{source.displayName}」の編集用 scene に、「{m.name}」のインスタンスがありません。";
                return null;
            }
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(inst.gameObject))
            {
                problem = $"「{m.name}」のインスタンスが Prefab のインスタンスではありません(Unpack されています)。";
                return null;
            }
            return inst.gameObject;
        }

        /// <summary>
        /// 反映する。作った Prefab Variant を Module の Prefab にして、全ての編集用 scene で置き直す。
        /// 失敗したら report.errors に理由。作った Variant のパスは variantPath。
        /// </summary>
        public static AvmpGenerateReport Run(AvatarFamily family, AvmpVariant source, AvatarModule m, out string variantPath)
        {
            variantPath = null;
            var report = new AvmpGenerateReport();
            var inst = SourceInstance(family, source, m, out var problem);
            if (inst == null)
            {
                report.errors.Add(problem);
                return report;
            }
            var avatarRoot = inst.GetComponentInParent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>()?.transform;

            // ---- Prefab Variant を作る(AVMP の印を外し、隠した部分は元の表示に戻す) ----
            var dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(m))?.Replace('\\', '/') ?? "Assets";
            variantPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{m.name}_Variant.prefab");
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, variantPath, out var ok);
            if (!ok || saved == null)
            {
                report.errors.Add($"Prefab Variant を保存できませんでした: {variantPath}");
                variantPath = null;
                return report;
            }
            var contents = PrefabUtility.LoadPrefabContents(variantPath);
            try
            {
                foreach (var part in contents.GetComponentsInChildren<AvmpDisabledPart>(true))
                {
                    part.gameObject.tag = string.IsNullOrEmpty(part.previousTag) ? "Untagged" : part.previousTag;
                    part.gameObject.SetActive(part.wasActive);
                    Object.DestroyImmediate(part);
                }
                foreach (var mark in contents.GetComponentsInChildren<AvmpModuleInstance>(true)) Object.DestroyImmediate(mark);
                PrefabUtility.SaveAsPrefabAsset(contents, variantPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            var variant = AssetDatabase.LoadAssetAtPath<GameObject>(variantPath);

            // ---- Module の Prefab を替える(置く場所と名前は、元にしたインスタンスに合わせる) ----
            var parentPath = avatarRoot != null && inst.transform.parent != null && inst.transform.parent != avatarRoot
                ? AnimationUtility.CalculateTransformPath(inst.transform.parent, avatarRoot) : "";
            Undo.RecordObject(m, "AVMP: この scene の状態を全 scene に反映");
            m.prefab = variant;
            m.prefabObjectName = inst.name;
            m.prefabParentPath = parentPath;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            // ---- 各 scene の古いインスタンスを取り除き、再生成で置き直す ----
            foreach (var v in family.variants.Where(v => v.HasEditScene))
            {
                var path = AssetDatabase.GetAssetPath(v.sceneHint);
                var scene = SceneManager.GetSceneByPath(path);
                var opened = false;
                if (!scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened = true;
                }
                try
                {
                    var removed = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AvmpModuleInstance>(true))
                        .Where(i => i.module == m).Select(i => i.gameObject).ToList();
                    foreach (var go in removed) Object.DestroyImmediate(go);
                    if (removed.Count > 0) EditorSceneManager.SaveScene(scene);
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
            var regen = AvmpEditSceneGenerator.Run(family);
            report.errors.AddRange(regen.errors);
            report.entry = regen.entry;
            report.scenes.AddRange(regen.scenes);
            return report;
        }
    }
}
