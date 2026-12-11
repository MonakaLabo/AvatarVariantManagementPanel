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
    /// Prefab の中の部分を選んで子 Module にする。
    /// アバター本体の部分(最初から付いている服など): アバターの Prefab の直下から選ぶ。部分をまとめる親 Module(アバターの Prefab を参照する)を作るか、既にある親に足す。
    /// 衣装: 衣装の Module の Prefab の直下から選び、その Module の子 Module にする。
    /// </summary>
    public class AvmpAvatarPartsWindow : EditorWindow
    {
        public AvatarFamily family;
        /// <summary>足す先の親(null なら新しく作る)</summary>
        public AvatarModule parent;
        public GameObject avatarPrefab;
        public string moduleName = "";
        public readonly HashSet<string> selected = new HashSet<string>();

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        /// <summary>衣装(Prefab のある Module)の部分を選んでいるか。</summary>
        public bool CostumeMode => parent != null && parent.prefab != null && !parent.IsChild;

        Vector2 _scroll;
        string _message;
        /// <summary>最初のチェックを付けた Prefab(Prefab が変わったら付け直す)</summary>
        GameObject _defaultsFor;

        public static AvmpAvatarPartsWindow Open(AvatarFamily family, AvatarModule parent = null)
        {
            var w = GetWindow<AvmpAvatarPartsWindow>();
            w.titleContent = new GUIContent(parent != null && parent.prefab != null ? "AVMP 衣装の部分" : "AVMP アバター本体の部分");
            w.minSize = new Vector2(480, 360);
            w.family = family;
            w.parent = parent;
            w.avatarPrefab = parent != null && parent.prefab != null ? parent.prefab
                : parent != null && parent.avatarPrefab != null ? parent.avatarPrefab : FindAvatarPrefab(family);
            w.moduleName = parent != null ? parent.name : w.avatarPrefab != null ? w.avatarPrefab.name : "";
            w._message = null;
            w.SelectDefaults();
            return w;
        }

        /// <summary>開いている Family の scene のアバターの、元の Prefab(最初に見つかったもの)。</summary>
        public static GameObject FindAvatarPrefab(AvatarFamily family)
        {
            if (family == null) return null;
            foreach (var v in family.variants)
            {
                var path = v.sceneHint != null ? AssetDatabase.GetAssetPath(v.sceneHint) : null;
                if (string.IsNullOrEmpty(path)) continue;
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded) continue;
                var avatar = AvmpIntegrationScanner.FindAvatar(scene, family, v, new SceneScan());
                var prefab = avatar != null ? AvmpEdit.SourcePrefab(avatar.gameObject) : null;
                if (prefab != null) return prefab;
            }
            return null;
        }

        /// <summary>
        /// 部分を足す先。開いたときの親か、無ければ同じアバターの Prefab の親(既にあれば、もう一度作らずにそこへ足す)。
        /// </summary>
        public AvatarModule Target => parent != null ? parent
            : avatarPrefab != null ? AvmpParts.AvatarParents(family).FirstOrDefault(p => p.avatarPrefab == avatarPrefab) : null;

        /// <summary>選べる部分(この Prefab の部分で、既に子 Module になっている部分は除く)。</summary>
        public List<string> Candidates()
        {
            if (avatarPrefab == null) return new List<string>();
            if (CostumeMode)
            {
                var existing = new HashSet<string>(family.Children(parent).Where(c => !c.IsState).Select(c => c.partPath));
                return AvmpEdit.PartCandidates(parent.prefab).Where(p => !existing.Contains(p)).ToList();
            }
            var parents = parent != null ? new List<AvatarModule> { parent }
                : AvmpParts.AvatarParents(family).Where(p => p.avatarPrefab == avatarPrefab).ToList();
            var used = new HashSet<string>(parents.SelectMany(family.Children).Where(c => !c.IsState).Select(c => c.partPath));
            return AvmpEdit.AvatarPartCandidates(avatarPrefab).Where(p => !used.Contains(p)).ToList();
        }

        /// <summary>部分にメッシュ(Renderer)があるか。</summary>
        public bool HasMesh(string path)
        {
            var t = avatarPrefab != null ? avatarPrefab.transform.Find(path) : null;
            return t != null && t.GetComponentsInChildren<Renderer>(true).Length > 0;
        }

        /// <summary>
        /// アバターの素体か(アバター本体の部分のときだけ)。VRC Avatar Descriptor が口パク・まぶたに使うメッシュを含む部分と、
        /// 名前に body を含む部分(Body、Body_base など)。
        /// </summary>
        public bool IsBody(string path)
        {
            if (CostumeMode || avatarPrefab == null) return false;
            var t = avatarPrefab.transform.Find(path);
            if (t == null) return false;
            if (t.name.ToLowerInvariant().Contains("body")) return true;
            var desc = avatarPrefab.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>();
            if (desc == null) return false;
            var face = new[] { desc.VisemeSkinnedMesh, desc.customEyeLookSettings.eyelidsSkinnedMesh };
            return face.Any(f => f != null && f.transform.IsChildOf(t));
        }

        /// <summary>最初のチェック: メッシュのある部分に付ける(素体は除く)。</summary>
        public void SelectDefaults()
        {
            selected.Clear();
            foreach (var p in Candidates().Where(p => HasMesh(p) && !IsBody(p))) selected.Add(p);
            _defaultsFor = avatarPrefab;
        }

        /// <summary>選んだ部分で作る(テストからも呼ぶ)。作った・足した親を返す。</summary>
        public AvatarModule Create()
        {
            if (selected.Count == 0 || avatarPrefab == null) return null;
            if (CostumeMode)
            {
                AvmpEdit.CreateChildModules(family, parent, selected);
                return parent;
            }
            var target = Target;
            if (target != null)
            {
                if (target.avatarPrefab == null) AvmpEdit.SetAvatarPrefab(target, avatarPrefab);
                AvmpEdit.CreateChildModules(family, target, selected);
                return target;
            }
            return AvmpEdit.CreateAvatarPartsModule(family, moduleName, avatarPrefab, selected);
        }

        void OnGUI()
        {
            if (family == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウの「+ Module」から開いてください。");
                CompletedGuiCount++;
                return;
            }
            // 英単語の後の空白で改行されないように、空白を改行しない空白にする
            AvmpGui.JapaneseParagraph((CostumeMode
                ? $"衣装「{parent.name}」の Prefab の中の部分(上着・靴など)を子 Module にします。子 Module は「{parent.name}」と同じ所で有効になり、scene ごとに有効・無効を切り替えられます。無効にした部分は、編集用 scene では非表示になり、アップロード時は取り除かれます。"
                : "アバターに最初から付いている服など、アバターの Prefab の中の部分を子 Module にします。子 Module は scene ごとに有効・無効を切り替えられます。無効にした部分は、編集用 scene では非表示になり、アップロード時は取り除かれます。"));
            EditorGUILayout.Space(4);

            using (new EditorGUI.DisabledScope(CostumeMode || (parent != null && parent.avatarPrefab != null)))
            {
                var p = (GameObject)EditorGUILayout.ObjectField(CostumeMode ? "衣装の Prefab" : "アバターの Prefab", avatarPrefab, typeof(GameObject), false);
                if (p != avatarPrefab)
                {
                    if (parent == null && (string.IsNullOrEmpty(moduleName) || (avatarPrefab != null && moduleName == avatarPrefab.name))) moduleName = p != null ? p.name : "";
                    avatarPrefab = p;
                }
            }
            if (avatarPrefab == null)
            {
                AvmpGui.Callout(AvmpCalloutKind.Note, "アバターの Prefab を指定してください(Family の scene を開いてから開くと、scene のアバターの Prefab が入ります)。");
                CompletedGuiCount++;
                return;
            }

            var target = Target;
            if (target == null) moduleName = EditorGUILayout.TextField("Module の名前", moduleName);
            else EditorGUILayout.LabelField("足す先", target.name);

            EditorGUILayout.Space(4);
            AvmpGui.SubHeading($"{avatarPrefab.name} の直下");
            AvmpGui.JapaneseParagraph((CostumeMode
                ? "子 Module にする部分にチェックを付けてください。チェックしない部分は、今のまま衣装と一緒に入ります。"
                : "子 Module にする部分(服など)にチェックを付けてください。チェックしない部分(素体、ギミックなど)は、今のままアバターに残ります。"));
            if (_defaultsFor != avatarPrefab) SelectDefaults();
            var candidates = Candidates();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (candidates.Count == 0) AvmpGui.Paragraph(CostumeMode
                ? "子 Module にできる部分がありません(メッシュのある、直下の GameObject を選べます。Armature は選べません)。"
                : "子 Module にできる部分がありません(Armature は選べません)。");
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
                var nameMissing = target == null && string.IsNullOrWhiteSpace(moduleName);
                using (new EditorGUI.DisabledScope(selected.Count == 0 || nameMissing))
                {
                    if (GUILayout.Button(target == null ? "作成" : "追加", GUILayout.Width(100)))
                    {
                        var count = selected.Count;
                        var made = Create();
                        selected.Clear();
                        if (made != null)
                        {
                            parent = made;
                            moduleName = made.name;
                            _message = CostumeMode
                                ? $"「{made.name}」に子 Module を {count} 個作りました。「{made.name}」と同じ所で有効にしています。"
                                : $"「{made.name}」に子 Module を {count} 個作りました。共通部分で有効にしています。";
                            // AVMP ウィンドウで、作った子 Module を開いて見せる
                            foreach (var aw in Resources.FindObjectsOfTypeAll<AvmpWindow>())
                            {
                                aw.partsOpen.Add(made);
                                aw.RefreshCardLayout();
                                aw.Repaint();
                            }
                        }
                    }
                }
            }
            CompletedGuiCount++;
        }
    }
}
