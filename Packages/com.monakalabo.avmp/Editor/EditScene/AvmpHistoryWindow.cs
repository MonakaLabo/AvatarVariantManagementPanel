using System.Collections.Generic;
using System.IO;
using System.Linq;
using MonakaLabo.AVMP.Editor.Windows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MonakaLabo.AVMP.Editor.EditScene
{
    /// <summary>
    /// 編集用 scene の履歴(生成・再生成・ロールバック・復元)を、縦の時系列(新しい順)で見るウィンドウ。
    /// 点 1 つが操作 1 回。ロールバック・復元は、左の括弧で戻した先の点と結ぶ。
    /// 点を開くと、scene を選んでその時点に戻せる。バックアップは、取ったときの操作の点の下に出す。
    /// </summary>
    public class AvmpHistoryWindow : EditorWindow
    {
        public AvatarFamily family;
        /// <summary>「この時点に戻す」を開いている履歴の件の番号(-1 なら閉じている)。</summary>
        public int selected = -1;
        /// <summary>表示する scene(variantId)。空なら全て。</summary>
        public string sceneFilter;

        /// <summary>テスト用: OnGUI が例外なく最後まで描画された回数。</summary>
        public static int CompletedGuiCount;

        static readonly Color AddColor = new Color(0.45f, 0.75f, 1f);
        static readonly Color RemoveColor = new Color(1f, 0.55f, 0.35f);
        static readonly Color LineColor = new Color(0.5f, 0.5f, 0.5f, 0.8f);

        const float LaneWidth = 8f;
        const float NodeSize = 12f;
        /// <summary>縦の線から一番内側の括弧までの間(矢印の横線が見える長さを取る)。</summary>
        const float ArcGap = 18f;

        AvmpGenerateReport _report;
        string _reportTitle;
        List<AvmpBackupInfo> _backups;
        Vector2 _scroll;
        readonly HashSet<int> _openChanges = new HashSet<int>();
        /// <summary>「この時点に戻す」で選んだ scene(selected の件の分)。</summary>
        readonly Dictionary<string, bool> _checks = new Dictionary<string, bool>();
        int _checksFor = -1;
        /// <summary>点の縦の位置(scroll の中の座標。Repaint のときに記録)。</summary>
        float[] _nodeY = new float[0];

        public static AvmpHistoryWindow Open(AvatarFamily family)
        {
            var w = GetWindow<AvmpHistoryWindow>();
            w.titleContent = new GUIContent("AVMP 変更履歴");
            w.minSize = new Vector2(520, 360);
            w.family = family;
            w.selected = -1;
            w._report = null;
            w._backups = null;
            w._openChanges.Clear();
            if (w.sceneFilter != null && family.FindVariant(w.sceneFilter) == null) w.sceneFilter = null;
            return w;
        }

        void OnFocus() => _backups = null;

        void OnGUI()
        {
            if (family == null)
            {
                AvmpGui.Paragraph("AVMP ウィンドウの「履歴…」を押すと、Family の変更履歴がこのウィンドウに表示されます。");
                CompletedGuiCount++;
                return;
            }
            if (_backups == null) _backups = AvmpRollback.Backups(family);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{family.name} の履歴", new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 }, GUILayout.Height(20));
                AvmpManual.Button(AvmpManual.EditScene, "履歴");
            }
            EditorGUILayout.LabelField("生成・再生成・ロールバック・復元の記録です。項目を開くと中身が見られ、scene 毎にその時点まで戻すことができます(有効化設定と Module のインスタンス。Module の中身や、Module ではない物は戻せません)。", EditorStyles.wordWrappedLabel);
            var entries = family.history != null ? family.history.entries : new List<AvmpHistoryEntry>();
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawLegend();
                DrawFilter(entries);
            }
            EditorGUILayout.Space(4);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawReport();
            if (entries.Count == 0) AvmpGui.Paragraph("まだ履歴がありません。AVMP ウィンドウの「編集用 scene を生成…」で履歴が開始します。");
            else DrawTimeline(entries);
            EditorGUILayout.EndScrollView();
            CompletedGuiCount++;
        }

        // ======================= 種類 =======================

        static string KindLabel(AvmpHistoryKind k) => k switch
        {
            AvmpHistoryKind.Generate => "生成",
            AvmpHistoryKind.Regenerate => "再生成",
            AvmpHistoryKind.Restore => "復元",
            _ => "ロールバック",
        };

        static Color KindColor(AvmpHistoryKind k) => k switch
        {
            AvmpHistoryKind.Generate => new Color(0.4f, 0.8f, 0.45f),
            AvmpHistoryKind.Regenerate => new Color(0.45f, 0.7f, 1f),
            AvmpHistoryKind.Restore => new Color(0.78f, 0.55f, 1f),
            _ => new Color(1f, 0.65f, 0.3f),
        };

        /// <summary>点の形: 生成・ロールバックは ●、再生成は ■、復元は ◆。</summary>
        static string KindGlyph(AvmpHistoryKind k) => k switch
        {
            AvmpHistoryKind.Regenerate => "■",
            AvmpHistoryKind.Restore => "◆",
            _ => "●",
        };

        static void DrawLegend()
        {
            foreach (var k in new[] { AvmpHistoryKind.Generate, AvmpHistoryKind.Regenerate, AvmpHistoryKind.Rollback, AvmpHistoryKind.Restore })
            {
                var style = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = KindColor(k) }, hover = { textColor = KindColor(k) } };
                GUILayout.Label($"{KindGlyph(k)} {KindLabel(k)}", style, GUILayout.ExpandWidth(false));
                GUILayout.Space(6);
            }
            GUILayout.FlexibleSpace();
        }

        /// <summary>表示する scene を選ぶ(全て、またはどれか 1 つ)。履歴に出てくる scene だけ並べる。</summary>
        void DrawFilter(List<AvmpHistoryEntry> entries)
        {
            var ids = entries.SelectMany(e => e.scenes).Select(o => o.variantId).Distinct().ToList();
            if (ids.Count < 2 && string.IsNullOrEmpty(sceneFilter)) return;
            var options = new[] { "全て" }.Concat(ids.Select(SceneName)).ToArray();
            var current = string.IsNullOrEmpty(sceneFilter) ? 0 : ids.IndexOf(sceneFilter) + 1;
            GUILayout.Label("表示する scene", EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
            var next = EditorGUILayout.Popup(Mathf.Max(current, 0), options, GUILayout.Width(140));
            var nextId = next == 0 ? null : ids[next - 1];
            if (nextId != sceneFilter)
            {
                sceneFilter = nextId;
                selected = -1;
                _checksFor = -1;
            }
        }

        /// <summary>絞り込みで見せる、この件の scene の操作。</summary>
        IEnumerable<AvmpSceneOps> Ops(AvmpHistoryEntry e) =>
            string.IsNullOrEmpty(sceneFilter) ? e.scenes : e.scenes.Where(o => o.variantId == sceneFilter);

        bool Shown(AvmpHistoryEntry e) => string.IsNullOrEmpty(sceneFilter) || e.scenes.Any(o => o.variantId == sceneFilter);

        static string Short(string at) => at != null && at.Length >= 16 ? at.Substring(5, 11).Replace('-', '/') : at;

        string SceneName(string variantId)
        {
            var v = family.FindVariant(variantId);
            return v == null ? variantId : AvmpRollback.Label(v);
        }

        // ======================= 時系列 =======================

        /// <summary>ロールバック・復元の括弧(from は新しい件、to は戻した先)と、重ならないように割り当てた列。</summary>
        struct Arc
        {
            public int from, to, lane;
            public Color color;
        }

        List<Arc> Arcs(List<AvmpHistoryEntry> entries)
        {
            var arcs = new List<Arc>();
            for (var i = 0; i < entries.Count; i++)
            {
                if (!Shown(entries[i])) continue;
                var k = AvmpRollback.KindOf(entries[i]);
                if (k != AvmpHistoryKind.Rollback && k != AvmpHistoryKind.Restore) continue;
                var t = AvmpRollback.TargetIndex(family.history, i);
                // 絞り込み中は、その時点のこの scene の状態を作った件(見えている件)を指す
                while (t >= 0 && !Shown(entries[t])) t--;
                if (t >= 0) arcs.Add(new Arc { from = i, to = t, color = KindColor(k) });
            }
            // 短い括弧から内側の列に入れる。範囲が重なる括弧は別の列
            var placed = new List<Arc>();
            foreach (var a in arcs.OrderBy(a => a.from - a.to))
            {
                var lane = 0;
                while (placed.Any(p => p.lane == lane && p.to <= a.from && a.to <= p.from)) lane++;
                placed.Add(new Arc { from = a.from, to = a.to, color = a.color, lane = lane });
            }
            return placed;
        }

        void DrawTimeline(List<AvmpHistoryEntry> entries)
        {
            var arcs = Arcs(entries);
            var lanes = arcs.Count == 0 ? 0 : arcs.Max(a => a.lane) + 1;
            var lineX = lanes > 0 ? 8f + (lanes - 1) * LaneWidth + ArcGap : 10f;
            var contentX = lineX + NodeSize;
            if (_nodeY.Length != entries.Count) _nodeY = new float[entries.Count];
            var shown = Enumerable.Range(0, entries.Count).Where(i => Shown(entries[i])).ToList();
            if (shown.Count == 0)
            {
                AvmpGui.Paragraph("この scene の履歴はありません。");
                return;
            }

            foreach (var i in Enumerable.Reverse(shown))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(contentX);
                    using (new EditorGUILayout.VerticalScope())
                    {
                        DrawEntry(entries, i, i == shown[shown.Count - 1]);
                    }
                }
                EditorGUILayout.Space(8);
            }

            if (Event.current.type != EventType.Repaint) return;
            var top = _nodeY[shown[shown.Count - 1]];
            var bottom = _nodeY[shown[0]];
            EditorGUI.DrawRect(new Rect(lineX - 1, top, 2, bottom - top), LineColor);
            foreach (var a in arcs) DrawArc(a, lineX);
            foreach (var i in shown)
            {
                var k = AvmpRollback.KindOf(entries[i]);
                var style = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, normal = { textColor = KindColor(k) }, hover = { textColor = KindColor(k) } };
                GUI.Label(new Rect(lineX - NodeSize / 2 - 2, _nodeY[i] - NodeSize / 2 - 2, NodeSize + 4, NodeSize + 4), KindGlyph(k), style);
            }
        }

        /// <summary>新しい件(上)から戻した先(下)への括弧。戻した先の端に矢印。</summary>
        void DrawArc(Arc a, float lineX)
        {
            var x = lineX - ArcGap - a.lane * LaneWidth;
            var end = lineX - NodeSize / 2 - 1;
            var y1 = _nodeY[a.from];
            var y2 = _nodeY[a.to];
            var c = new Color(a.color.r, a.color.g, a.color.b, 0.85f);
            EditorGUI.DrawRect(new Rect(x, y1 - 1, end - x, 2), c);
            EditorGUI.DrawRect(new Rect(x, y1 - 1, 2, y2 - y1 + 2), c);
            EditorGUI.DrawRect(new Rect(x, y2 - 1, end - x - 4, 2), c);
            for (var k = 0; k < 5; k++) EditorGUI.DrawRect(new Rect(end - 5 + k, y2 - 5 + k, 1, 10 - 2 * k), c);
        }

        /// <summary>latest: 見えている中で一番新しい件(絞り込み中は、その scene の今の状態)。</summary>
        void DrawEntry(List<AvmpHistoryEntry> entries, int i, bool latest)
        {
            var e = entries[i];
            var kind = AvmpRollback.KindOf(e);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(e.at, EditorStyles.boldLabel, GUILayout.ExpandWidth(false));
                var kindStyle = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = KindColor(kind) }, hover = { textColor = KindColor(kind) } };
                GUILayout.Label(KindLabel(kind), kindStyle, GUILayout.ExpandWidth(false));
                if (latest) GUILayout.Label("(現在の状態)", EditorStyles.label, GUILayout.ExpandWidth(false));
                GUILayout.FlexibleSpace();
            }
            if (Event.current.type == EventType.Repaint) _nodeY[i] = GUILayoutUtility.GetLastRect().center.y;

            DrawSceneLines(entries, i, kind);
            DrawChanges(e, i);
            DrawBackupsOf(i);
            if (!latest) DrawRollbackPanel(e, i);
        }

        void DrawSceneLines(List<AvmpHistoryEntry> entries, int i, AvmpHistoryKind kind)
        {
            var e = entries[i];
            if (kind == AvmpHistoryKind.Rollback)
            {
                var t = AvmpRollback.TargetIndex(family.history, i);
                if (t < 0 || e.scenes.Count == 0)
                {
                    EditorGUILayout.LabelField(e.summary, EditorStyles.wordWrappedLabel);
                    return;
                }
                foreach (var ops in Ops(e))
                {
                    EditorGUILayout.LabelField($"・{SceneName(ops.variantId)} を {Short(entries[t].at)} の状態に戻した", EditorStyles.wordWrappedLabel);
                }
                return;
            }
            if (kind == AvmpHistoryKind.Restore)
            {
                EditorGUILayout.LabelField("・" + e.summary, EditorStyles.wordWrappedLabel);
                return;
            }
            foreach (var ops in Ops(e)) EditorGUILayout.LabelField("・" + SceneName(ops.variantId), EditorStyles.wordWrappedLabel);
        }

        static bool HasChanges(AvmpSceneOps ops) =>
            ops.placed.Count > 0 || ops.removed.Count > 0 || ops.nonModuleAdded.Count > 0 || ops.nonModuleRemoved.Count > 0;

        void DrawChanges(AvmpHistoryEntry e, int i)
        {
            if (!Ops(e).Any(HasChanges)) return;
            var open = _openChanges.Contains(i);
            var now = EditorGUILayout.Foldout(open, "変更点", true);
            if (now != open)
            {
                if (now) _openChanges.Add(i);
                else _openChanges.Remove(i);
            }
            if (!now) return;
            using (new EditorGUI.IndentLevelScope())
            {
                foreach (var ops in Ops(e).Where(HasChanges)) DrawOps(ops);
            }
        }

        void DrawOps(AvmpSceneOps ops)
        {
            EditorGUILayout.LabelField(SceneName(ops.variantId), EditorStyles.miniBoldLabel);
            using (new EditorGUI.IndentLevelScope())
            {
                ModuleLine("+ 配置済み", ops.placed.Select(AvmpEditSceneGenerator.ModuleName), AddColor);
                ModuleLine("- 除去済み", ops.removed.Select(AvmpEditSceneGenerator.ModuleName), RemoveColor);
                foreach (var r in ops.removed.Where(r => r.hints.Count > 0))
                {
                    EditorGUILayout.LabelField($"{AvmpEditSceneGenerator.ModuleName(r)} のヒント: {string.Join(" / ", r.hints)}", EditorStyles.wordWrappedLabel);
                }
                if (ops.nonModuleAdded.Count > 0) EditorGUILayout.LabelField("Module ではない物(手動追加): " + string.Join(", ", ops.nonModuleAdded), EditorStyles.wordWrappedLabel);
                if (ops.nonModuleRemoved.Count > 0) EditorGUILayout.LabelField("Module ではない物(手動削除): " + string.Join(", ", ops.nonModuleRemoved), EditorStyles.wordWrappedLabel);
            }
        }

        static void ModuleLine(string title, IEnumerable<string> names, Color color)
        {
            var list = names.ToList();
            if (list.Count == 0) return;
            var style = new GUIStyle(EditorStyles.wordWrappedLabel) { normal = { textColor = color } };
            EditorGUILayout.LabelField($"{title}({list.Count}): {string.Join(", ", list)}", style);
        }

        // ======================= バックアップ =======================

        void DrawBackupsOf(int i)
        {
            foreach (var b in _backups.Where(b => AvmpRollback.EntryOf(family, b) == i && (string.IsNullOrEmpty(sceneFilter) || b.variantId == sceneFilter)))
            {
                var v = family.FindVariant(b.variantId);
                var name = v == null ? b.variantId : AvmpRollback.Label(v);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"└ バックアップ: {name}  {Path.GetFileName(b.zipPath)}", EditorStyles.wordWrappedLabel);
                    using (new EditorGUI.DisabledScope(v == null))
                    {
                        if (GUILayout.Button("戻す…", GUILayout.Width(60)))
                        {
                            RestoreBackup(b, name);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }

        void RestoreBackup(AvmpBackupInfo b, string name)
        {
            var choice = EditorUtility.DisplayDialogComplex("AVMP: バックアップに戻す",
                    $"「{name}」の編集用 scene を、{Path.GetFileName(b.zipPath)}({b.at})の内容で上書きします。\n\n" +
                    "・この scene の有効化設定も、バックアップしたときの設定に戻します(共通 Module は変更しません)。\n" +
                    "・今の scene の内容は消えてしまいます。\n\n" +
                    $"上書きする前に、今の scene をバックアップしますか？zip 圧縮で保存します。({AvmpRollback.BackupFolder(family)}/)",
                    "バックアップして実行", "キャンセル", "バックアップせず実行");
            if (choice == 1) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            _report = AvmpRollback.RestoreBackup(family, b, choice == 0);
            _backups = null;
            _reportTitle = $"バックアップ {Path.GetFileName(b.zipPath)} に戻しました";
            selected = -1;
            _scroll = Vector2.zero;
        }

        // ======================= この時点に戻す =======================

        void DrawRollbackPanel(AvmpHistoryEntry e, int i)
        {
            var open = selected == i;
            var now = EditorGUILayout.Foldout(open, "この時点に戻す…", true);
            if (now != open) selected = now ? i : -1;
            if (!now) return;

            var previews = AvmpRollback.Preview(family, i).Where(p => string.IsNullOrEmpty(sceneFilter) || p.variant.id == sceneFilter).ToList();
            if (_checksFor != i)
            {
                _checks.Clear();
                foreach (var p in previews) _checks[p.variant.id] = string.IsNullOrEmpty(p.problem) && !p.current;
                _checksFor = i;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                AvmpGui.Paragraph("チェックした scene を、この時点の状態に戻します。共通 Module の一覧は戻しません。");
                foreach (var p in previews) DrawPreview(p);

                var ids = previews.Where(p => string.IsNullOrEmpty(p.problem) && _checks.TryGetValue(p.variant.id, out var c) && c).Select(p => p.variant.id).ToList();
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(ids.Count == 0))
                    {
                        if (GUILayout.Button("選んだ scene を戻す…", GUILayout.Width(150), GUILayout.Height(24)))
                        {
                            Rollback(i, e, ids);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }

        void DrawPreview(AvmpRollbackPreview p)
        {
            var label = AvmpRollback.Label(p.variant);
            var ok = string.IsNullOrEmpty(p.problem);
            using (new EditorGUI.DisabledScope(!ok))
            {
                _checks.TryGetValue(p.variant.id, out var on);
                var text = label + (p.current ? "(今と同じ時点。手動の変更だけ戻ります)" : "");
                var now = EditorGUILayout.ToggleLeft(text, ok && on, EditorStyles.boldLabel);
                if (ok) _checks[p.variant.id] = now;
                on = ok && now;
                using (new EditorGUI.IndentLevelScope())
                {
                    if (!ok)
                    {
                        EditorGUILayout.LabelField(p.problem, EditorStyles.wordWrappedLabel);
                        return;
                    }
                    if (!on) return;
                    ModuleLine("+ 再配置", p.add.Select(m => m.name), AddColor);
                    ModuleLine("- 除去", p.remove.Select(m => m.name), RemoveColor);
                    ModuleLine("位置などの変更を戻す", p.restore.Select(m => m.name), GUI.skin.label.normal.textColor);
                    if (p.afterRegenerate.Count > 0)
                    {
                        EditorGUILayout.LabelField($"共通 Module が当時と違う為、次の再生成で変わります: {string.Join(" ", p.afterRegenerate)}", EditorStyles.wordWrappedLabel);
                    }
                }
            }
        }

        void Rollback(int index, AvmpHistoryEntry e, List<string> ids)
        {
            var names = string.Join("、", ids.Select(SceneName));
            var choice = EditorUtility.DisplayDialogComplex("AVMP: この時点に戻す",
                $"{names} を {e.at} の状態にロールバックします。\n\n" +
                "・scene 毎の有効化設定と、編集用 scene の Module のインスタンス(配置・除去・位置などの変更)を戻します。\n" +
                "・共通 Module の一覧は戻しません(他の scene にも効く為)。\n" +
                "・Module の中身(Prefab 本体・FX・Menu)と、Module ではない物は戻せません。\n" +
                "・戻すと履歴に 1 件追加します(この操作自体も後から戻せます)。\n\n" +
                $"戻す前に、今の scene をバックアップしますか？zip 圧縮で保存します。({AvmpRollback.BackupFolder(family)}/)",
                "バックアップして実行", "キャンセル", "バックアップせず実行");
            if (choice == 1) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                EditorUtility.DisplayProgressBar("AVMP", "ロールバックしています…", 0.5f);
                _report = AvmpRollback.Run(family, index, choice == 0, ids);
                _reportTitle = $"{names} を {e.at} の状態にロールバックしました";
                selected = -1;
                _checksFor = -1;
                _backups = null;
                _scroll = Vector2.zero;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        void DrawReport()
        {
            if (_report == null) return;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(_reportTitle, EditorStyles.boldLabel);
                    if (GUILayout.Button("×", GUILayout.Width(22))) _report = null;
                }
                if (_report == null) return;
                foreach (var err in _report.errors) AvmpGui.Error(err);
                foreach (var (scene, lines) in _report.scenes)
                {
                    EditorGUILayout.LabelField(scene, EditorStyles.boldLabel);
                    foreach (var l in lines) EditorGUILayout.LabelField(l, EditorStyles.wordWrappedLabel);
                }
            }
            EditorGUILayout.Space(4);
        }
    }
}
