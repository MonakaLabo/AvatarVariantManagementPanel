using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// 詳細ウィンドウの「メニューの並び」。同じメニューに入る Module(と Module ではない項目)の順番を決める。
    /// 共通部分の詳細では全部、scene の詳細ではその scene に入っているものだけを出す。並びは Family で 1 つ。
    /// </summary>
    public partial class AvmpWindow
    {
        static readonly Color OtherItemColor = new Color(0.6f, 0.6f, 0.6f);

        /// <summary>並びの計算の結果(Layout のときだけ作り直す。Module の Prefab を調べるので重い)。</summary>
        List<(string path, List<AvmpMenuOrderRow> rows)> _menuOrderCache;
        AvmpVariant _menuOrderCacheFor;
        bool _menuOrderCacheCommon;
        double _menuOrderCacheAt;
        /// <summary>メニューごとのドラッグで並べるリスト(行が変わったら作り直す)。</summary>
        readonly Dictionary<string, ReorderableList> _menuOrderLists = new Dictionary<string, ReorderableList>();

        void DrawMenuOrders(AvmpVariant v)
        {
            Section("Menu の並び",
                "同じ Menu に入る Module の順番です。左の ≡ をドラッグして並び順(時計回り)を変更します。並び順は Family で 1 つのみで、scene ではその scene に適用されている項目だけを抜き出して表示します。" +
                "ビルド時に適用するので、再生成は不要です。Module ではない項目は、scene が開いていれば表示されます(VRCFury が追加するものは、一度ビルドすると表示されます)。");

            // 作り直すのは、初回・対象が変わったとき・1 秒おき(Layout のときだけ)
            // ドラッグ中(hotControl があるとき)は作り直さない(リストが入れ替わるとドラッグが切れる)
            var stale = Event.current.type == EventType.Layout && GUIUtility.hotControl == 0 && EditorApplication.timeSinceStartup - _menuOrderCacheAt > 1.0;
            if (stale || _menuOrderCache == null || _menuOrderCacheFor != v || _menuOrderCacheCommon != (v == null))
            {
                _menuOrderCacheAt = EditorApplication.timeSinceStartup;
                _menuOrderCache = AvmpMenuOrderModel.Targets(family, v).Select(p => (p, AvmpMenuOrderModel.Rows(family, v, p))).ToList();
                _menuOrderCacheFor = v;
                _menuOrderCacheCommon = v == null;
            }
            if (_menuOrderCache.Count == 0)
            {
                Text("並べ替える Menu はありません(複数の Module が入る Menu が無い)。", EditorStyles.wordWrappedMiniLabel);
                return;
            }

            foreach (var (path, rows) in _menuOrderCache)
            {
                var order = AvmpMenuOrderModel.Find(family, path);
                var ordered = order != null && order.items.Count > 0;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var items = rows.Sum(r => r.names.Count);
                        Text($"{AvmpMenuOrderModel.PathLabel(path)}  ({items} 項目{(items > 8 ? "。8 個を超える為「次へ」でページが分かれます" : "")})", EditorStyles.boldLabel);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button(new GUIContent("+ 移動…", "他の Menu にある項目(開いている scene と、前回のビルドで検知された項目)を、この Menu に移動します"), EditorStyles.miniButton, GUILayout.Width(60)))
                        {
                            ShowMoveMenu(v, path);
                        }
                        using (new EditorGUI.DisabledScope(!ordered))
                        {
                            if (GUILayout.Button(new GUIContent("並びを削除", "並びを Hierarchy の順に戻します。移動した項目も元に戻ります。"), EditorStyles.miniButton, GUILayout.Width(70)))
                            {
                                AvmpMenuOrderModel.Clear(family, path);
                                _menuOrderCache = null;
                                GUIUtility.ExitGUI();
                            }
                        }
                    }
                    if (!ordered) Text("まだ並びを変更していません(Hierarchy の順)。", EditorStyles.miniLabel);

                    MenuOrderList(v, path, rows).DoLayoutList();
                }
            }
        }

        ReorderableList MenuOrderList(AvmpVariant v, string path, List<AvmpMenuOrderRow> rows)
        {
            if (_menuOrderLists.TryGetValue(path, out var list) && ReferenceEquals(list.list, rows)) return list;
            list = new ReorderableList(rows, typeof(AvmpMenuOrderRow), true, false, false, false)
            {
                headerHeight = 0,
                footerHeight = 0,
                elementHeight = EditorGUIUtility.singleLineHeight + 2,
            };
            list.drawElementCallback = (rect, i, active, focused) => DrawMenuOrderRow(rect, v, path, rows, i);
            list.onReorderCallbackWithDetails = (_, from, to) =>
            {
                AvmpMenuOrderModel.MoveTo(family, v, path, from, to);
                _menuOrderCache = null;
            };
            _menuOrderLists[path] = list;
            return list;
        }

        void DrawMenuOrderRow(Rect rect, AvmpVariant v, string path, List<AvmpMenuOrderRow> rows, int i)
        {
            if (i < 0 || i >= rows.Count) return;
            var r = rows[i];
            rect.y += 1;
            rect.height = EditorGUIUtility.singleLineHeight;
            var color = r.module == null ? OtherItemColor : r.isCommon ? FromCommonBorder : IncludedBorder;
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4, rect.height), color);
            var label = new Rect(rect.x + 8, rect.y, rect.width - 8 - (r.moveFrom ? 24 : 0), rect.height);
            var kind = r.module == null ? (r.moveFrom ? "移行" : "Module ではない") : r.isCommon ? "共通" : "scene";
            // 行には項目名(なければ Module 名)だけ。カーソルを乗せると Module 名・移す元・種類
            var shown = AvmpMenuOrderModel.Plain(r.names.Count > 0 ? string.Join(", ", r.names) : r.module != null ? r.module.name : r.itemName);
            var detail = r.module != null && (r.names.Count > 1 || r.names[0] != r.module.name) ? " — " + string.Join(", ", r.names) : "";
            EditorGUI.LabelField(label, new GUIContent(shown, AvmpMenuOrderModel.Plain($"{r.Label}{detail}") + $"\n{kind}"));
            if (r.moveFrom && GUI.Button(new Rect(rect.xMax - 20, rect.y, 20, rect.height), new GUIContent("×", "移動を取り消す"), EditorStyles.miniButton))
            {
                AvmpMenuOrderModel.RemoveMove(family, path, r.itemName);
                _menuOrderCache = null;
                GUIUtility.ExitGUI();
            }
        }

        void ShowMoveMenu(AvmpVariant v, string path)
        {
            var menu = new GenericMenu();
            var candidates = AvmpMenuOrderModel.MoveCandidates(family, v, path);
            if (candidates.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("移動できる項目がありません(scene を開くか、一度ビルドすると表示されます)"));
            }
            foreach (var (from, name) in candidates)
            {
                // GenericMenu は / で階層になるので、そのままメニューの階層として見せる
                menu.AddItem(new GUIContent($"{AvmpMenuOrderModel.PathLabel(from)}/{AvmpMenuOrderModel.Plain(name)}"), false, () =>
                {
                    AvmpMenuOrderModel.AddMove(family, v, path, from, name);
                    _menuOrderCache = null;
                });
            }
            menu.ShowAsContext();
        }
    }
}
