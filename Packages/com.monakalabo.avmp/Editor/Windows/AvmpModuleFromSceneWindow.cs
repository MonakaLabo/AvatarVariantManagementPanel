using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>Hierarchy の右クリックから開く。scene に直接置いた物から Module を作る。</summary>
    public class AvmpModuleFromSceneWindow : EditorWindow
    {
        AvmpModuleFromScene.Source _src;
        List<AvmpModuleFromScene.Other> _others;
        string _name;
        public bool common = true;
        readonly List<string> _log = new List<string>();
        AvatarModule _made;
        Vector2 _scroll;

        [MenuItem("GameObject/AVMP/Module にする…", false, 0)]
        static void OpenFromMenu() => Open(Selection.activeGameObject);

        [MenuItem("GameObject/AVMP/Module にする…", true)]
        static bool CanOpen() => Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid();

        public static AvmpModuleFromSceneWindow Open(GameObject go)
        {
            var src = AvmpModuleFromScene.Find(go, out var reason);
            if (src == null)
            {
                EditorUtility.DisplayDialog("AVMP", reason, "OK");
                return null;
            }
            var w = CreateInstance<AvmpModuleFromSceneWindow>();
            w.titleContent = new GUIContent("Module にする");
            w.minSize = new Vector2(480, 360);
            w._src = src;
            w._name = go.name;
            EditorUtility.DisplayProgressBar("AVMP", "ほかの scene に同じ物があるか調べています…", 0.5f);
            try { w._others = AvmpModuleFromScene.Scan(src); }
            finally { EditorUtility.ClearProgressBar(); }
            w.Show();
            return w;
        }

        void OnGUI()
        {
            if (_src == null || _src.target == null) { EditorGUILayout.HelpBox("選んだオブジェクトが見つかりません。開き直してください。", MessageType.Warning); return; }
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField($"{_src.target.name} を Module にする", EditorStyles.boldLabel);
            AvmpGui.Paragraph("scene に直接置いた物(インストーラーで入れたギミックなど)を Prefab として保存し、Module にします。置いてある物は消さずに、Module のインスタンスとして扱います。");
            EditorGUILayout.Space(6);

            using (new EditorGUI.DisabledScope(_made != null))
            {
                _name = EditorGUILayout.TextField("Module の名前", _name);
                EditorGUILayout.Space(4);
                common = GUILayout.Toggle(common, "共通 Module にする(全部の scene に入れる)", EditorStyles.radioButton);
                common = !GUILayout.Toggle(!common, $"個別 Module にする(選んだ scene だけ)", EditorStyles.radioButton);

                EditorGUILayout.Space(6);
                AvmpGui.SubHeading("scene");
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ToggleLeft($"{_src.variant.displayName}(選んだ物がある scene)", true);
                foreach (var o in _others)
                {
                    var note = o.problem != null ? $"調べられませんでした: {o.problem}" : o.found ? "同じ物があります。印を付けて Module のインスタンスにします" : "ありません。ビルドのときに Prefab から置きます";
                    o.enable = EditorGUILayout.ToggleLeft(new GUIContent($"{o.variant.displayName} — {note}"), o.enable);
                }
                AvmpGui.Paragraph(common
                    ? "チェックを外した scene では、共通 Module を個別で無効化します。"
                    : "チェックした scene で、個別 Module を有効にします。");
            }

            EditorGUILayout.Space(8);
            if (_made == null)
            {
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_name)))
                {
                    if (GUILayout.Button("Module にする", GUILayout.Height(28)))
                    {
                        _made = AvmpModuleFromScene.Apply(_src, _name.Trim(), common, _others, _log);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            else
            {
                AvmpGui.Callout(AvmpCalloutKind.Note, string.Join("\n", _log), "完了");
                if (GUILayout.Button("Module を表示")) EditorGUIUtility.PingObject(_made);
            }
            EditorGUILayout.EndScrollView();
        }

        /// <summary>テスト用: 作る。</summary>
        public AvatarModule ApplyForTest() => _made = AvmpModuleFromScene.Apply(_src, _name.Trim(), common, _others, _log);
        public List<AvmpModuleFromScene.Other> OthersForTest => _others;
    }
}
