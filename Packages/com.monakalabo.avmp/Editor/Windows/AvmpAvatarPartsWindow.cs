using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.EditScene;
using MonakaLabo.AVMP.Editor.Integrate;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// アバター本体の部分(最初から付いている服、ギミック一式など)を子 Module にする。
    /// 開いている scene のアバターの直下から選ぶ。部分をまとめる親 Module を作るか、既にある親に足す。
    /// </summary>
    public class AvmpAvatarPartsWindow : EditorWindow
    {
        public AvatarFamily family;
        /// <summary>足す先の親(null なら新しく作る)</summary>
        public AvatarModule parent;
        public string moduleName = "";
        public int sceneIndex;
        public readonly HashSet<string> selected = new HashSet<string>();

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        Vector2 _scroll;
        string _message;

        public static AvmpAvatarPartsWindow Open(AvatarFamily family, AvatarModule parent = null)
        {
            var w = GetWindow<AvmpAvatarPartsWindow>();
            w.titleContent = new GUIContent("AVMP アバター本体の部分");
            w.minSize = new Vector2(480, 360);
            w.family = family;
            w.parent = parent;
            w.moduleName = parent != null ? parent.name : "";
            w.selected.Clear();
            w._message = null;
            w.sceneIndex = 0;
            return w;
        }

        /// <summary>アバターを探せる scene(開いている、Family の scene)。</summary>
        public List<(AvmpVariant variant, GameObject avatar)> Scenes()
        {
            var list = new List<(AvmpVariant, GameObject)>();
            if (family == null) return list;
            foreach (var v in family.variants)
            {
                var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
                if (string.IsNullOrEmpty(path)) continue;
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded) continue;
                var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                if (avatar != null) list.Add((v, avatar.gameObject));
            }
            return list;
        }

        /// <summary>選べる部分(既にどれかの子 Module になっている部分は除く)。</summary>
        public List<string> Candidates(GameObject avatar)
        {
            var used = new HashSet<string>(AvmpParts.AvatarParents(family).SelectMany(family.Children).Select(c => c.partPath));
            return AvmpEdit.AvatarPartCandidates(avatar).Where(p => !used.Contains(p)).ToList();
        }

        /// <summary>選んだ部分で作る(テストからも呼ぶ)。作った・足した親を返す。</summary>
        public AvatarModule Create()
        {
            if (selected.Count == 0) return null;
            if (parent != null)
            {
                AvmpEdit.CreateChildModules(family, parent, selected);
                return parent;
            }
            return AvmpEdit.CreateAvatarPartsModule(family, moduleName, selected);
        }

        void OnGUI()
        {
            if (family == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウの「+ Module」から開いてください。");
                CompletedGuiCount++;
                return;
            }
            AvmpGui.Paragraph("アバターに最初から付いている服やギミックなど、アバター本体の部分を子 Module にします。子 Module は scene ごとに有効・無効を切り替えられます。無効にした部分は、編集用 scene では非表示になり、アップロード時は取り除かれます。");
            EditorGUILayout.Space(4);

            var scenes = Scenes();
            if (scenes.Count == 0)
            {
                AvmpGui.Callout(AvmpCalloutKind.Note, "アバターの直下から部分を選ぶので、Family の scene を開いてください。");
                CompletedGuiCount++;
                return;
            }
            sceneIndex = Mathf.Clamp(sceneIndex, 0, scenes.Count - 1);
            if (scenes.Count > 1)
            {
                sceneIndex = EditorGUILayout.Popup("部分を探す scene", sceneIndex, scenes.Select(s => s.variant.displayName).ToArray());
            }
            var avatar = scenes[sceneIndex].avatar;

            if (parent == null) moduleName = EditorGUILayout.TextField("Module の名前", moduleName);
            else EditorGUILayout.LabelField("足す先", parent.name);

            EditorGUILayout.Space(4);
            AvmpGui.SubHeading($"{avatar.name} の直下");
            var candidates = Candidates(avatar);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (candidates.Count == 0) AvmpGui.Paragraph("子 Module にできる部分がありません(Armature と、Module のインスタンスは選べません)。");
            foreach (var path in candidates)
            {
                var on = selected.Contains(path);
                var now = EditorGUILayout.ToggleLeft(path, on);
                if (now && !on) selected.Add(path);
                else if (!now && on) selected.Remove(path);
            }
            EditorGUILayout.EndScrollView();
            selected.RemoveWhere(p => !candidates.Contains(p));

            if (!string.IsNullOrEmpty(_message)) AvmpGui.Callout(AvmpCalloutKind.Note, _message);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                var nameMissing = parent == null && string.IsNullOrWhiteSpace(moduleName);
                using (new EditorGUI.DisabledScope(selected.Count == 0 || nameMissing))
                {
                    if (GUILayout.Button(parent == null ? "作成" : "追加", GUILayout.Width(100)))
                    {
                        var count = selected.Count;
                        var made = Create();
                        selected.Clear();
                        if (made != null)
                        {
                            parent = made;
                            moduleName = made.name;
                            _message = $"「{made.name}」に子 Module を {count} 個作りました。共通部分で有効にしています。";
                        }
                    }
                }
            }
            CompletedGuiCount++;
        }
    }
}
