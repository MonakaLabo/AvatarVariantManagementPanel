using System.Collections.Generic;
using System.IO;
using System.Linq;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.Core;
using VRC.SDK3.Avatars.Components;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// アバターの Prefab だけを置いた scene を作り、Family に足して、編集用 scene を作る。
    /// 元にする scene は Family のフォルダの Scenes/ に置く(以後は編集用 scene を使う)。
    /// </summary>
    public static class AvmpNewScene
    {
        /// <summary>元にする scene の置き場所。</summary>
        public static string SourcePath(AvatarFamily family, string name)
        {
            var dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(family))?.Replace('\\', '/') ?? "Assets";
            return $"{dir}/Scenes/{name}.unity";
        }

        /// <summary>作れないなら理由(作れるなら null)。</summary>
        public static string Problem(AvatarFamily family, GameObject avatarPrefab, string name)
        {
            if (avatarPrefab == null) return "アバターの Prefab を指定してください。";
            if (avatarPrefab.GetComponent<VRCAvatarDescriptor>() == null) return $"「{avatarPrefab.name}」には VRC Avatar Descriptor がありません。アバターの Prefab を指定してください。";
            if (string.IsNullOrWhiteSpace(name)) return "scene の名前を入れてください。";
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "scene の名前に使えない文字があります。";
            var source = SourcePath(family, name.Trim());
            if (File.Exists(source)) return $"{source} が既にあります。別の名前にしてください。";
            var dest = $"{AvmpEditSceneGenerator.Folder}/{name.Trim()}.unity";
            if (File.Exists(dest)) return $"{dest} が既にあります。別の名前にしてください。";
            if (family.variants.Any(v => v.displayName == name.Trim())) return $"「{name.Trim()}」という scene は既に Family にあります。";
            return null;
        }

        /// <summary>作る。失敗したら report.errors に理由が入る。作った scene の Variant を返す(失敗なら null)。</summary>
        public static AvmpVariant Create(AvatarFamily family, GameObject avatarPrefab, string name, out AvmpGenerateReport report)
        {
            report = new AvmpGenerateReport();
            var problem = Problem(family, avatarPrefab, name);
            if (problem != null)
            {
                report.errors.Add(problem);
                return null;
            }
            name = name.Trim();
            var source = SourcePath(family, name);
            Directory.CreateDirectory(Path.GetDirectoryName(source));

            // 開いている scene が未保存だと Additive で新しく作れないので、空の scene ファイルを作って開く
            File.WriteAllText(source, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            AssetDatabase.ImportAsset(source);
            var scene = EditorSceneManager.OpenScene(source, OpenSceneMode.Additive);
            AvmpVariant v;
            try
            {
                var light = new GameObject("Directional Light");
                SceneManagerMove(light, scene);
                var l = light.AddComponent<Light>();
                l.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(50, -30, 0);

                var avatar = (GameObject)PrefabUtility.InstantiatePrefab(avatarPrefab, scene);
                avatar.transform.localPosition = Vector3.zero;
                // 新しいアバターとしてアップロードする(Prefab に Blueprint ID が入っていても外す)
                var pm = avatar.GetComponent<PipelineManager>();
                if (pm != null && !string.IsNullOrEmpty(pm.blueprintId))
                {
                    pm.blueprintId = "";
                    PrefabUtility.RecordPrefabInstancePropertyModifications(pm);
                }

                v = AvmpEdit.AddVariant(family, AssetDatabase.LoadAssetAtPath<SceneAsset>(source), name);
                var binding = avatar.GetComponent<AvmpVariantBinding>();
                if (binding == null) binding = avatar.AddComponent<AvmpVariantBinding>();
                binding.family = family;
                binding.variantId = v.id;
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();

            report = AvmpEditSceneGenerator.Run(family, new[] { v });
            return v;
        }

        static void SceneManagerMove(GameObject go, UnityEngine.SceneManagement.Scene scene) =>
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
    }

    /// <summary>アバターだけの scene を作る、小さなウィンドウ。</summary>
    public class AvmpNewSceneWindow : EditorWindow
    {
        public AvatarFamily family;
        public GameObject avatarPrefab;
        public string sceneName = "";
        string _result;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        public static AvmpNewSceneWindow Open(AvatarFamily family)
        {
            var w = GetWindow<AvmpNewSceneWindow>(true, "AVMP 新しい scene", true);
            w.minSize = new Vector2(440, 220);
            w.family = family;
            w.avatarPrefab = DefaultAvatar(family);
            w.sceneName = "";
            w._result = null;
            return w;
        }

        /// <summary>最初に入れておくアバター: アバター本体の部分の Prefab、なければ開いている scene のアバターの Prefab。</summary>
        public static GameObject DefaultAvatar(AvatarFamily family)
        {
            var fromParts = AvmpParts.AvatarParents(family).Select(p => p.avatarPrefab).FirstOrDefault(p => p != null);
            return fromParts != null ? fromParts : AvmpAvatarPartsWindow.FindAvatarPrefab(family);
        }

        void OnGUI()
        {
            if (family == null)
            {
                CompletedGuiCount++;
                return;
            }
            AvmpGui.Paragraph("アバターの Prefab だけを置いた scene を作り、Family に追加して編集用 scene を作ります。Module は共通部分で有効なものが入ります。".Replace(' ', ' '));
            EditorGUILayout.Space(4);
            avatarPrefab = (GameObject)EditorGUILayout.ObjectField("アバターの Prefab", avatarPrefab, typeof(GameObject), false);
            sceneName = EditorGUILayout.TextField("scene の名前", sceneName);
            var problem = AvmpNewScene.Problem(family, avatarPrefab, sceneName);
            if (problem != null && (avatarPrefab != null || !string.IsNullOrEmpty(sceneName))) AvmpGui.Callout(AvmpCalloutKind.Note, problem);
            else if (problem == null)
            {
                EditorGUILayout.LabelField("作る scene", $"{AvmpEditSceneGenerator.Folder}/{sceneName.Trim()}.unity", EditorStyles.miniLabel);
            }
            if (!string.IsNullOrEmpty(_result)) AvmpGui.Callout(AvmpCalloutKind.Note, _result);

            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(problem != null))
                {
                    if (GUILayout.Button("作成", GUILayout.Width(100), GUILayout.Height(24)))
                    {
                        var v = AvmpNewScene.Create(family, avatarPrefab, sceneName, out var report);
                        if (report.errors.Count > 0)
                        {
                            EditorUtility.DisplayDialog("AVMP", string.Join("\n", report.errors), "OK");
                        }
                        else if (v != null)
                        {
                            _result = $"scene「{v.displayName}」を作りました。";
                            sceneName = "";
                            foreach (var aw in Resources.FindObjectsOfTypeAll<AvmpWindow>()) aw.Repaint();
                        }
                        GUIUtility.ExitGUI();
                    }
                }
            }
            CompletedGuiCount++;
        }
    }
}
