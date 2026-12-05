using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 元の scene(編集用 scene を生成する前から使っていた scene)を開いていたら警告する。
    /// そこでの変更は、編集用 scene にもアップロードにも入らないため。Scene ビューの上部と AVMP ウィンドウに出す。
    /// </summary>
    [InitializeOnLoad]
    public static class AvmpOriginalSceneWarning
    {
        /// <summary>元の scene のパス → (Family, scene)</summary>
        static Dictionary<string, (AvatarFamily family, AvmpVariant variant)> _originals;

        static AvmpOriginalSceneWarning()
        {
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.projectChanged += Invalidate;
        }

        /// <summary>Family を変えたとき(生成した後など)に呼ぶ。</summary>
        public static void Invalidate() => _originals = null;

        static Dictionary<string, (AvatarFamily family, AvmpVariant variant)> Originals()
        {
            if (_originals != null) return _originals;
            _originals = new Dictionary<string, (AvatarFamily family, AvmpVariant variant)>();
            foreach (var guid in AssetDatabase.FindAssets("t:AvatarFamily"))
            {
                var f = AssetDatabase.LoadAssetAtPath<AvatarFamily>(AssetDatabase.GUIDToAssetPath(guid));
                if (f == null) continue;
                foreach (var v in f.variants.Where(v => v.originalScene != null))
                {
                    var path = AssetDatabase.GetAssetPath(v.originalScene);
                    if (!string.IsNullOrEmpty(path)) _originals[path] = (f, v);
                }
            }
            return _originals;
        }

        /// <summary>開いている元の scene。family を渡すと、その Family のものだけ。</summary>
        public static List<(Scene scene, AvatarFamily family, AvmpVariant variant)> LoadedOriginals(AvatarFamily family = null)
        {
            var list = new List<(Scene, AvatarFamily, AvmpVariant)>();
            var originals = Originals();
            if (originals.Count == 0) return list;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded || !originals.TryGetValue(s.path, out var o)) continue;
                if (family != null && o.family != family) continue;
                list.Add((s, o.family, o.variant));
            }
            return list;
        }

        public static string Message(Scene scene, AvmpVariant v) =>
            $"「{scene.name}」は AVMP で編集用 scene を作る前の scene です。ここでの変更は、編集用 scene にもアップロードにも入りません。編集用 scene: {EditScenePath(v)}";

        static string EditScenePath(AvmpVariant v) => v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : "(無し)";

        /// <summary>編集用 scene を開く(保存していない変更があれば確認する)。</summary>
        public static void OpenEditScene(AvmpVariant v)
        {
            var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
            if (string.IsNullOrEmpty(path) || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        static void OnSceneGui(SceneView view)
        {
            var list = LoadedOriginals();
            if (list.Count == 0) return;
            Handles.BeginGUI();
            var height = 46 * list.Count;
            GUILayout.BeginArea(new Rect(8, 8, Mathf.Min(560, view.position.width - 16), height));
            foreach (var (scene, _, v) in list)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox, GUILayout.Height(40)))
                {
                    GUILayout.Label(EditorGUIUtility.IconContent("console.warnicon"), GUILayout.Width(32), GUILayout.Height(32));
                    GUILayout.Label(Message(scene, v), EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("編集用 scene を開く", GUILayout.Width(90), GUILayout.Height(32))) OpenEditScene(v);
                }
            }
            GUILayout.EndArea();
            Handles.EndGUI();
        }
    }
}
