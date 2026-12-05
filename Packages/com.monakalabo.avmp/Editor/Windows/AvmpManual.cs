using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>マニュアル(docs/manual を GitHub Pages で公開したもの)を開く「?」ボタン。</summary>
    public static class AvmpManual
    {
        /// <summary>マニュアルの URL の頭。ページは docs/manual の md の名前(拡張子なし)を足して開く。</summary>
        public const string BaseUrl = "https://monakalabo.github.io/AvatarVariantManagementPanel/";

        /// <summary>目次(docs/manual/README.md)</summary>
        public const string Index = "";
        public const string Terms = "Terms";
        public const string Base = "Base";
        public const string SyncedBits = "SyncedBits";
        public const string Menu = "Menu";
        public const string BlueprintId = "BlueprintId";
        public const string GettingStarted = "GettingStarted";
        public const string Install = "Install";
        public const string Integrate = "Integrate";
        public const string EditScene = "EditScene";
        public const string DataReference = "DataReference";

        public static string Url(string page, string anchor = null) =>
            BaseUrl + (string.IsNullOrEmpty(page) ? "" : page + ".html") + (string.IsNullOrEmpty(anchor) ? "" : "#" + anchor);

        public static void Open(string page, string anchor = null) => Application.OpenURL(Url(page, anchor));

        static GUIStyle _style;

        /// <summary>行の中に小さな「?」ボタンを置く。押すとブラウザでマニュアルを開く。</summary>
        public static void Button(string page, string anchor = null)
        {
            if (_style == null)
            {
                _style = new GUIStyle(EditorStyles.miniButton) { fixedWidth = 18, padding = new RectOffset(0, 0, 0, 0) };
            }
            if (GUILayout.Button(new GUIContent("?", "マニュアルを開く(ブラウザ)"), _style)) Open(page, anchor);
        }
    }
}
