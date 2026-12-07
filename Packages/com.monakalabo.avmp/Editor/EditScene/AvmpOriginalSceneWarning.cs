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
    /// そこでの変更は、編集用 scene にもアップロードにも入らないため。
    /// 利用者が開いたとき(Single で開いたとき)はダイアログで知らせ、開いている間は Scene ビューの上部と AVMP ウィンドウにも出す。
    /// AVMP 自身がスキャンなどで Additive に開くときはダイアログを出さない。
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
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (mode != OpenSceneMode.Single || Application.isBatchMode) return;
            var path = scene.path;
            // 開いている途中で出さない(読み込みが終わってから)
            EditorApplication.delayCall += () => AskOnOpen(path);
        }

        static void AskOnOpen(string path)
        {
            var hit = LoadedOriginals().FirstOrDefault(o => o.scene.path == path);
            if (hit.variant == null) return;
            var hasEdit = hit.variant.sceneHint != null;
            if (!hasEdit)
            {
                EditorUtility.DisplayDialog("AVMP: 編集用 scene ではありません", Message(hit.scene, hit.variant), "OK");
                return;
            }
            if (EditorUtility.DisplayDialog("AVMP: 編集用 scene ではありません", Message(hit.scene, hit.variant) + "\n\n編集用 scene を開きますか？",
                    "編集用 scene を開く", "このまま開く"))
                OpenEditScene(hit.variant);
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
            // 左上の Tools パレットに重ならないよう、少し右から置く
            const float left = 44;
            var width = Mathf.Min(760, view.position.width - left - 8);
            var text = new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 13, fontStyle = FontStyle.Bold };
            const float iconW = 40, buttonW = 150, pad = 24;
            var heights = list.Select(o => Mathf.Max(52, text.CalcHeight(new GUIContent(Message(o.scene, o.variant)), width - iconW - buttonW - pad) + 16)).ToList();
            GUILayout.BeginArea(new Rect(left, 8, width, heights.Sum() + 4 * list.Count));
            for (var i = 0; i < list.Count; i++)
            {
                var (scene, _, v) = list[i];
                var row = EditorGUILayout.GetControlRect(false, heights[i]);
                // Scene ビューの上で目立つよう、不透明な濃い黄色の帯にする
                EditorGUI.DrawRect(row, new Color(0.45f, 0.33f, 0.05f, 0.95f));
                EditorGUI.DrawRect(new Rect(row.x, row.y, 4, row.height), new Color(1f, 0.75f, 0.1f));
                GUI.Label(new Rect(row.x + 8, row.y + (row.height - 32) / 2, 32, 32), EditorGUIUtility.IconContent("console.warnicon"));
                GUI.Label(new Rect(row.x + iconW + 4, row.y + 8, row.width - iconW - buttonW - pad, row.height - 16), Message(scene, v), text);
                using (new EditorGUI.DisabledScope(v.sceneHint == null))
                    if (GUI.Button(new Rect(row.xMax - buttonW - 8, row.y + (row.height - 32) / 2, buttonW, 32), "編集用 scene を開く")) OpenEditScene(v);
                GUILayout.Space(4);
            }
            GUILayout.EndArea();
            Handles.EndGUI();
        }
    }
}
