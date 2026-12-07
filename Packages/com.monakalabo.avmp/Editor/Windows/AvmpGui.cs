using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>囲みの種類(GitHub の「&gt; [!NOTE]」などと同じ考え方)</summary>
    public enum AvmpCalloutKind
    {
        /// <summary>補足: 知っておくと良いこと</summary>
        Note,
        /// <summary>ヒント: 操作のコツ</summary>
        Tip,
        /// <summary>重要: 判断を誤ると困ること</summary>
        Important,
        /// <summary>注意: 警告、元に戻しにくい操作</summary>
        Warning,
        /// <summary>警告: エラー、データが消える操作</summary>
        Caution,
    }

    /// <summary>
    /// AVMP の画面で使う説明の部品。説明は普通の大きさの文字で、その場に置く(Paragraph)。
    /// 囲み(Callout)は、ここぞという所だけに使う。Unity 標準の HelpBox は文字が小さいので使わない。
    /// </summary>
    public static class AvmpGui
    {
        static GUIStyle _paragraph, _calloutTitle, _calloutText, _calloutBox;

        static GUIStyle ParagraphStyle => _paragraph ??= new GUIStyle(EditorStyles.wordWrappedLabel) { margin = new RectOffset(4, 4, 2, 6) };

        /// <summary>説明の文(普通の大きさ・折り返しあり)</summary>
        public static void Paragraph(string text) => EditorGUILayout.LabelField(text, ParagraphStyle);

        /// <summary>折り返す長い文のチェックボックス(ToggleLeft は折り返さないため、チェックと文を分けて置く)。</summary>
        public static bool WrappedToggle(bool value, string text)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                value = EditorGUILayout.Toggle(value, GUILayout.Width(16));
                var style = new GUIStyle(EditorStyles.wordWrappedLabel);
                if (GUILayout.Button(text, style)) value = !value;
            }
            return value;
        }

        /// <summary>画面の中の小見出し(太字。上に少し間を空ける)</summary>
        public static void SubHeading(string text)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        public static Color ColorOf(AvmpCalloutKind kind)
        {
            var dark = EditorGUIUtility.isProSkin;
            switch (kind)
            {
                case AvmpCalloutKind.Note: return dark ? new Color(0.35f, 0.62f, 1f) : new Color(0.04f, 0.41f, 0.85f);
                case AvmpCalloutKind.Tip: return dark ? new Color(0.25f, 0.73f, 0.31f) : new Color(0.1f, 0.5f, 0.18f);
                case AvmpCalloutKind.Important: return dark ? new Color(0.67f, 0.5f, 1f) : new Color(0.51f, 0.31f, 0.87f);
                case AvmpCalloutKind.Warning: return dark ? new Color(0.82f, 0.6f, 0.13f) : new Color(0.6f, 0.4f, 0f);
                default: return dark ? new Color(0.97f, 0.32f, 0.29f) : new Color(0.81f, 0.13f, 0.18f);
            }
        }

        public static string TitleOf(AvmpCalloutKind kind)
        {
            switch (kind)
            {
                case AvmpCalloutKind.Note: return "補足";
                case AvmpCalloutKind.Tip: return "ヒント";
                case AvmpCalloutKind.Important: return "重要";
                case AvmpCalloutKind.Warning: return "注意";
                default: return "警告";
            }
        }

        /// <summary>
        /// 左に色の線が付いた囲み。title を省くと種類の名前(「重要」など)を出す。
        /// </summary>
        public static Rect Callout(AvmpCalloutKind kind, string text, string title = null)
        {
            _calloutBox ??= new GUIStyle { padding = new RectOffset(12, 6, 4, 6), margin = new RectOffset(4, 4, 2, 8) };
            _calloutTitle ??= new GUIStyle(EditorStyles.boldLabel);
            _calloutText ??= new GUIStyle(EditorStyles.wordWrappedLabel);
            var color = ColorOf(kind);
            _calloutTitle.normal.textColor = color;

            var rect = EditorGUILayout.BeginVertical(_calloutBox);
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, new Color(color.r, color.g, color.b, 0.08f));
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, rect.height), color);
            }
            EditorGUILayout.LabelField(title ?? TitleOf(kind), _calloutTitle);
            EditorGUILayout.LabelField(text, _calloutText);
            EditorGUILayout.EndVertical();
            return rect;
        }

        /// <summary>エラーの囲み(題は「エラー」)</summary>
        public static Rect Error(string text) => Callout(AvmpCalloutKind.Caution, text, "エラー");

        /// <summary>検証結果の 1 件。エラーはエラー、警告は注意、それ以外は補足の囲みにする。</summary>
        public static Rect Issue(AvmpIssue issue)
        {
            switch (issue.severity)
            {
                case AvmpSeverity.Error: return Error(issue.message);
                case AvmpSeverity.Warning: return Callout(AvmpCalloutKind.Warning, issue.message);
                default: return Callout(AvmpCalloutKind.Note, issue.message);
            }
        }
    }
}
