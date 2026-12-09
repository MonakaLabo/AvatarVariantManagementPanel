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

        // ---------- 日本語の折り返し ----------
        // Unity の折り返しは空白でしか改行しないので、日本語の文は「英単語の後の空白」で行が途切れたり、
        // 空白を無くすと英単語の途中で切れたりする。ここでは自分で折り返す:
        // 日本語の文字の間ではどこでも改行でき、英単語(英数字の続き)は途中で切らない。行頭に「、。」)」などを置かない。

        static readonly System.Collections.Generic.Dictionary<string, float> _wrapWidths = new System.Collections.Generic.Dictionary<string, float>();
        static readonly System.Collections.Generic.Dictionary<(string, float, int), string> _wrapped = new System.Collections.Generic.Dictionary<(string, float, int), string>();
        const string NoLineStart = "、。,.)）」』】・ー！？!?:：";

        /// <summary>text を width に収まるよう、改行を入れて返す。</summary>
        public static string WrapJapanese(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text) || width <= 20) return text;
            var key = (text, Mathf.Round(width), style.fontSize);
            if (_wrapped.TryGetValue(key, out var done)) return done;

            // 区切り: 英数字の続き(と後ろの空白)は 1 つ、それ以外は 1 文字ずつ
            var units = new System.Collections.Generic.List<string>();
            for (var i = 0; i < text.Length;)
            {
                var c = text[i];
                if (c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-' || c == '/'))
                {
                    var start = i;
                    while (i < text.Length && text[i] < 128 && (char.IsLetterOrDigit(text[i]) || "_.-/".IndexOf(text[i]) >= 0)) i++;
                    units.Add(text.Substring(start, i - start));
                }
                else units.Add(text[i++].ToString());
            }

            var sb = new System.Text.StringBuilder();
            var line = new System.Text.StringBuilder();
            float Width(string s) => style.CalcSize(new GUIContent(s)).x - style.padding.horizontal;
            foreach (var u in units)
            {
                if (u == "\n")
                {
                    sb.Append(line).Append('\n');
                    line.Clear();
                    continue;
                }
                if (line.Length > 0 && Width(line + u) > width && NoLineStart.IndexOf(u[0]) < 0)
                {
                    sb.Append(line.ToString().TrimEnd()).Append('\n');
                    line.Clear();
                    if (u == " ") continue;
                }
                line.Append(u);
            }
            sb.Append(line);
            var result = sb.ToString();
            if (_wrapped.Count > 500) _wrapped.Clear();
            _wrapped[key] = result;
            return result;
        }

        /// <summary>日本語の文を、自分で折り返して表示する(幅は前回の描画から取る)。</summary>
        public static void JapaneseText(string text, GUIStyle style)
        {
            var width = _wrapWidths.TryGetValue(text, out var w) ? w : EditorGUIUtility.currentViewWidth - 40;
            var noWrap = new GUIStyle(style) { wordWrap = false };
            var wrapped = WrapJapanese(text, style, width - style.padding.horizontal);
            var r = GUILayoutUtility.GetRect(new GUIContent(wrapped), noWrap, GUILayout.ExpandWidth(true), GUILayout.MinWidth(0));
            if (Event.current.type == EventType.Repaint)
            {
                if (r.width > 1 && Mathf.Abs(r.width - width) > 1)
                {
                    // 実際の幅が分かったので、次の描画で折り返し直す
                    _wrapWidths[text] = r.width;
                    if (EditorWindow.focusedWindow != null) EditorWindow.focusedWindow.Repaint();
                    if (EditorWindow.mouseOverWindow != null) EditorWindow.mouseOverWindow.Repaint();
                }
                noWrap.Draw(r, new GUIContent(wrapped), false, false, false, false);
            }
        }

        /// <summary>日本語の説明の文(Paragraph と同じ見た目で、自分で折り返す)。</summary>
        public static void JapaneseParagraph(string text) => JapaneseText(text, ParagraphStyle);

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
