using MonakaLabo.AVMP.Editor.Validation;
using UnityEditor;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// 説明の部品(AvmpGui)の見本。エラーなどは実際に起こすのが難しいので、ここで見た目を確認する。
    /// 文は見本用で、実際の画面の文とは限らない。
    /// </summary>
    public class AvmpGuiSamples : EditorWindow
    {
        Vector2 _scroll;

        [MenuItem("Tools/MonakaLabo/AVMP/Debug/表示の見本")]
        static void Open() => GetWindow<AvmpGuiSamples>("AVMP 表示の見本");

        void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            AvmpGui.SubHeading("普通の文(Paragraph)");
            AvmpGui.Paragraph("説明の文はこの大きさで出します。長い文は、ウィンドウの幅に合わせて折り返します。折り返しの様子を見る為の、少し長めの見本の文です。");

            AvmpGui.SubHeading("囲み(Callout)の種類");
            AvmpGui.Callout(AvmpCalloutKind.Note, "知っておくと良いこと。例: 実行すると、対象の scene を開いて反映し保存します。");
            AvmpGui.Callout(AvmpCalloutKind.Tip, "操作のコツ(今はどこでも使っていません)。");
            AvmpGui.Callout(AvmpCalloutKind.Important, "判断を誤ると困ること。例: 改変済みの FX は選ばないでください。");
            AvmpGui.Callout(AvmpCalloutKind.Warning, "注意して欲しいこと。例: 同じ名前の Module が他にもあります。");
            AvmpGui.Callout(AvmpCalloutKind.Caution, "警告(既定の題)。今は題を付け替えて使っています。");

            AvmpGui.SubHeading("エラー");
            AvmpGui.Error("生成ウィザード・履歴・Inspector のエラーはこの形です。例: scene を開けませんでした。");
            AvmpGui.Callout(AvmpCalloutKind.Caution, "基準となる FX が見つかりません。", "適用に失敗しました");

            AvmpGui.SubHeading("検証の結果(AVMP ウィンドウの下・Family の Inspector)");
            AvmpGui.Issue(new AvmpIssue(AvmpSeverity.Error, "見本: Parameters が 256 bits を超えています。", null));
            AvmpGui.Issue(new AvmpIssue(AvmpSeverity.Warning, "見本: Menu の項目が 8 個を超えています。", null));
            AvmpGui.Issue(new AvmpIssue(AvmpSeverity.Info, "見本: 補足の情報です。", null));

            EditorGUILayout.EndScrollView();
        }
    }
}
