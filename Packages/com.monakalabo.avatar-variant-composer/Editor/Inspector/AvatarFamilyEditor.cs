using MonakaLabo.AvatarVariantComposer.Editor.Validation;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AvatarVariantComposer.Editor.Inspector
{
    /// <summary>Family Window ができるまでの暫定 UI: 既定のインスペクター + 検証結果。</summary>
    [CustomEditor(typeof(AvatarFamily))]
    public class AvatarFamilyEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var family = (AvatarFamily)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Synced bits", EditorStyles.boldLabel);
            foreach (var v in family.variants)
            {
                var bits = AvcValidator.CountSyncedBits(family, v);
                var rect = EditorGUILayout.GetControlRect();
                EditorGUI.ProgressBar(rect, Mathf.Clamp01(bits / (float)AvcValidator.MaxSyncedBits),
                    $"{(string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName)}: {bits} / {AvcValidator.MaxSyncedBits}");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            var issues = AvcValidator.Validate(family);
            if (issues.Count == 0)
            {
                EditorGUILayout.HelpBox("問題は見つかりませんでした。", MessageType.Info);
            }
            foreach (var issue in issues)
            {
                var type = issue.severity switch
                {
                    AvcSeverity.Error => MessageType.Error,
                    AvcSeverity.Warning => MessageType.Warning,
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
    }
}
