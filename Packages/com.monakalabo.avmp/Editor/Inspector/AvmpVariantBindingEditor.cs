using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Inspector
{
    [CustomEditor(typeof(AvmpVariantBinding))]
    public class AvmpVariantBindingEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var familyProp = serializedObject.FindProperty(nameof(AvmpVariantBinding.family));
            var idProp = serializedObject.FindProperty(nameof(AvmpVariantBinding.variantId));

            var family = familyProp.objectReferenceValue as AvatarFamily;
            // この scene のカードを選んだ状態で開く(Family のインスペクターと同じボタン)
            using (new EditorGUI.DisabledScope(family == null))
            {
                if (GUILayout.Button("AVMP ウィンドウで開く", GUILayout.Height(28)))
                {
                    Windows.AvmpWindow.Open(family, idProp.stringValue);
                }
            }
            EditorGUILayout.Space(4);

            EditorGUILayout.PropertyField(familyProp);
            family = familyProp.objectReferenceValue as AvatarFamily;
            if (family == null || family.variants.Count == 0)
            {
                EditorGUILayout.PropertyField(idProp);
                EditorGUILayout.HelpBox("Family を指定し、Variant を 1 つ以上作成してください。", MessageType.Info);
            }
            else
            {
                var ids = family.variants.Select(v => v.id).ToArray();
                var labels = family.variants.Select(v => string.IsNullOrEmpty(v.displayName) ? v.id : $"{v.displayName} ({v.id})").ToArray();
                var index = System.Array.IndexOf(ids, idProp.stringValue);
                var next = EditorGUILayout.Popup("Variant", index, labels);
                if (next != index && next >= 0) idProp.stringValue = ids[next];

                if (index < 0)
                {
                    EditorGUILayout.HelpBox($"Variant '{idProp.stringValue}' が Family にありません。", MessageType.Error);
                }
                else
                {
                    var variant = family.variants[index];
                    var bits = Validation.AvmpValidator.EstimateSyncedBits(family, variant);
                    EditorGUILayout.LabelField("Synced bits", $"{(variant.UncountedBits.HasValue ? "推定" : "最低")} {bits} / {Validation.AvmpValidator.MaxSyncedBits}");
                    EditorGUILayout.LabelField("Modules", EditorStyles.boldLabel);
                    using (new EditorGUI.IndentLevelScope())
                    {
                        foreach (var m in family.ResolveModules(variant))
                        {
                            var scope = family.commonModules.Contains(m) ? "共通" : "個別";
                            EditorGUILayout.LabelField($"[{scope}] {m.name}");
                        }
                    }
                }
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
