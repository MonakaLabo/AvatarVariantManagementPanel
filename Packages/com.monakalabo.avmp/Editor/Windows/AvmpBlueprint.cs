using System;
using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// scene ごとのアバターの Blueprint ID(VRChat SDK の Pipeline Manager)を読む・外す。
    /// scene を複製して衣装を作ると ID も複製され、アップロードで別の衣装を上書きしてしまうので、重複を見つけるために使う。
    /// </summary>
    public static class AvmpBlueprint
    {
        static Component Pipeline(GameObject avatarRoot) =>
            avatarRoot == null ? null : avatarRoot.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "PipelineManager");

        public static string Read(GameObject avatarRoot)
        {
            var pm = Pipeline(avatarRoot);
            if (pm == null) return "";
            return new SerializedObject(pm).FindProperty("blueprintId")?.stringValue ?? "";
        }

        /// <summary>Blueprint ID を空にする(SDK の Detach と同じ)。Undo 可能。scene は保存しない。</summary>
        public static bool Clear(GameObject avatarRoot)
        {
            var pm = Pipeline(avatarRoot);
            if (pm == null) return false;
            var so = new SerializedObject(pm);
            var prop = so.FindProperty("blueprintId");
            if (prop == null) return false;
            prop.stringValue = "";
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(avatarRoot.scene);
            return true;
        }

        public static string Short(string id) => string.IsNullOrEmpty(id) ? "" : id.Length > 15 ? id.Substring(0, 15) + "…" : id;

        /// <summary>開いている scene のアバターを探す(開いていなければ null)。</summary>
        public static VRCAvatarDescriptor FindLoadedAvatar(AvatarFamily family, AvmpVariant v)
        {
            var path = ScenePath(v);
            if (path == null) return null;
            var scene = SceneManager.GetSceneByPath(path);
            return scene.isLoaded ? AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan()) : null;
        }

        static string ScenePath(AvmpVariant v)
        {
            var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            return string.IsNullOrEmpty(path) || !path.EndsWith(".unity") ? null : path;
        }

        static void Store(AvatarFamily family, AvmpVariant v, string id)
        {
            if (v.knownBlueprintId == id && !string.IsNullOrEmpty(v.blueprintCheckedAt)) return;
            v.knownBlueprintId = id;
            v.blueprintCheckedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            EditorUtility.SetDirty(family);
        }

        /// <summary>開いている scene だけ読み直す(ウィンドウの表示用。scene を開かないので軽い)。</summary>
        public static void SyncLoaded(AvatarFamily family)
        {
            foreach (var v in family.variants)
            {
                var desc = FindLoadedAvatar(family, v);
                if (desc == null) continue;
                Store(family, v, Read(desc.gameObject));
                StoreSceneParameters(family, v, desc);
            }
        }

        /// <summary>scene のアバターの Expression Parameters と、アバターに直接置いた MA のパラメータを覚えておく(閉じていても bits を出すため)。</summary>
        public static void StoreSceneParameters(AvatarFamily family, AvmpVariant v, VRCAvatarDescriptor desc)
        {
            var asset = desc.customExpressions ? desc.expressionParameters : null;
            var list = Validation.AvmpHierarchyParameters.Collect(desc.gameObject, true);
            string Key(IEnumerable<AvmpParameter> ps) => string.Join("|", ps.Select(p => $"{p.name}:{p.type}:{p.synced}"));
            if (v.sceneDescriptorParameters == asset && Key(v.sceneParameters) == Key(list) && !string.IsNullOrEmpty(v.sceneParametersReadAt)) return;
            v.sceneDescriptorParameters = asset;
            v.sceneParameters = list;
            v.sceneParametersReadAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            EditorUtility.SetDirty(family);
        }

        /// <summary>全 scene の Blueprint ID を読む。閉じている scene は一時的に開いて、すぐ閉じる。</summary>
        public static string Refresh(AvatarFamily family)
        {
            var failed = new List<string>();
            foreach (var v in family.variants)
            {
                var path = ScenePath(v);
                if (path == null)
                {
                    failed.Add($"{Label(v)}(scene 未設定)");
                    continue;
                }
                var scene = SceneManager.GetSceneByPath(path);
                var opened = false;
                if (!scene.isLoaded)
                {
                    try
                    {
                        scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                        opened = true;
                    }
                    catch (Exception e)
                    {
                        failed.Add($"{Label(v)}({e.Message})");
                        continue;
                    }
                }
                try
                {
                    var desc = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                    if (desc == null) failed.Add($"{Label(v)}(アバターが見つかりません)");
                    else
                    {
                        Store(family, v, Read(desc.gameObject));
                        StoreSceneParameters(family, v, desc);
                    }
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
            return failed.Count == 0 ? "全 scene の Blueprint ID を確認しました。" : "確認できなかった scene: " + string.Join(", ", failed);
        }

        /// <summary>scene の Blueprint ID を外す。閉じている scene は開いて変更し、開いたままにする(保存は利用者)。</summary>
        public static string Detach(AvatarFamily family, AvmpVariant v)
        {
            var path = ScenePath(v);
            if (path == null) return "scene が設定されていません。";
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var desc = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
            if (desc == null) return $"{Label(v)}: アバターが見つかりません。";
            if (!Clear(desc.gameObject)) return $"{Label(v)}: Pipeline Manager が見つかりません。";
            Store(family, v, "");
            return $"{Label(v)} の Blueprint ID を外しました。この状態でアップロードすると、新しいアバターとして登録されます。scene を確認してから保存してください。";
        }

        static string Label(AvmpVariant v) => string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName;
    }
}
