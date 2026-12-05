using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Inspector
{
    /// <summary>Family Window ができるまでの暫定 UI: 既定のインスペクター + 検証結果。</summary>
    [CustomEditor(typeof(AvatarFamily))]
    public class AvatarFamilyEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (GUILayout.Button("AVMP ウィンドウで開く", GUILayout.Height(28)))
            {
                global::MonakaLabo.AVMP.Editor.Windows.AvmpWindow.Open((AvatarFamily)target);
            }
            EditorGUILayout.Space();
            DrawFields();

            var family = (AvatarFamily)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Synced bits", EditorStyles.boldLabel);
            foreach (var v in family.variants)
            {
                var bits = AvmpValidator.EstimateSyncedBits(family, v);
                var rect = EditorGUILayout.GetControlRect();
                EditorGUI.ProgressBar(rect, Mathf.Clamp01(bits / (float)AvmpValidator.MaxSyncedBits),
                    $"{(string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName)}: {(v.UncountedBits.HasValue ? "推定" : "最低")} {bits} / {AvmpValidator.MaxSyncedBits}");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            var issues = AvmpValidator.Validate(family);
            if (issues.Count == 0)
            {
                EditorGUILayout.HelpBox("問題は見つかりませんでした。", MessageType.Info);
            }
            foreach (var issue in issues)
            {
                var type = issue.severity switch
                {
                    AvmpSeverity.Error => MessageType.Error,
                    AvmpSeverity.Warning => MessageType.Warning,
                    _ => MessageType.Info,
                };
                EditorGUILayout.HelpBox(issue.message, type);
                if (issue.context != null && GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition)
                    && Event.current.type == EventType.MouseDown)
                {
                    EditorGUIUtility.PingObject(issue.context);
                }
            }
        }

        /// <summary>既定のインスペクターと同じ。名前から自動で付く表示名のうち、表記を揃えたいものだけ変える。</summary>
        void DrawFields()
        {
            serializedObject.Update();
            var p = serializedObject.GetIterator();
            for (var enter = true; p.NextVisible(enter); enter = false)
            {
                using (new EditorGUI.DisabledScope(p.propertyPath == "m_Script"))
                {
                    if (p.propertyPath == nameof(AvatarFamily.baseFx)) EditorGUILayout.PropertyField(p, new GUIContent("Base FX"), true);
                    else EditorGUILayout.PropertyField(p, true);
                }
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
