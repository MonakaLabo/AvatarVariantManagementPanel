using System;
using System.Collections.Generic;
using System.Linq;
using MonakaLabo.AVMP.Editor.Build;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MonakaLabo.AVMP.Editor.Windows
{
    /// <summary>
    /// 詳細ウィンドウの「メニューの並び」。メニュー全体を 1 本のツリーで出し、ドラッグで並べ替え・別の Menu へ移動する。
    /// 共通部分の詳細では全部、scene の詳細ではその scene に入っているものだけを出す。並びは Family で 1 つ。
    /// </summary>
    public partial class AvmpWindow
    {
        static readonly Color OtherItemColor = new Color(0.6f, 0.6f, 0.6f);

        [SerializeField] TreeViewState _menuTreeState;
        AvmpMenuTreeView _menuTree;
        AvmpVariant _menuTreeFor;
        bool _menuTreeCommon;
        double _menuTreeAt = -1;
        bool _menuTreeStale = true;

        void DrawMenuOrders(AvmpVariant v)
        {
            // 仕組み(並びは Family で 1 つ・scene では抜き出し・Module ではない項目)は docs/manual/Menu.md に書く
            Section("Menu の並び",
                "項目をドラッグして、並び順(時計回り)と入れる Menu を変更します。右クリックで Sub Menu を追加できます。項目に画像をドラッグするか、右クリックの「アイコンを設定…」で、アイコンを付けられます。",
                "ビルド時に適用するので、再生成は不要です。", AvmpManual.Menu);
            // 衣装メニューウィザードから来たときは、ここまでスクロールする
            if (scrollToMenuOrder && Event.current.type == EventType.Repaint)
            {
                scrollToMenuOrder = false;
                _scrollDetail.y = Mathf.Max(0, GUILayoutUtility.GetLastRect().y - 40);
                _menuTree?.ExpandRoot();
                Repaint();
            }

            if (_menuTreeState == null) _menuTreeState = new TreeViewState();
            if (_menuTree == null) _menuTree = new AvmpMenuTreeView(_menuTreeState, () => { _menuTreeStale = true; Repaint(); });

            // 作り直すのは、初回・対象が変わったとき・変更したとき・1 秒おき(Layout のときだけ。Module の Prefab を調べるので重い)
            // ドラッグ中・名前の変更中は作り直さない(切れる)
            var target = _menuTreeFor != v || _menuTreeCommon != (v == null) || _menuTreeAt < 0;
            var busy = GUIUtility.hotControl != 0 || _menuTree.Busy;
            if (Event.current.type == EventType.Layout && !busy && (target || _menuTreeStale || EditorApplication.timeSinceStartup - _menuTreeAt > 1.0))
            {
                _menuTreeAt = EditorApplication.timeSinceStartup;
                _menuTreeStale = false;
                _menuTreeFor = v;
                _menuTreeCommon = v == null;
                _menuTree.family = family;
                _menuTree.variant = v;
                _menuTree.rootNode = AvmpMenuOrderModel.Tree(family, v);
                _menuTree.originalIcons = AvmpMenuOrderModel.OriginalIcons(family, v);
                _menuTree.Reload();
                // 初めはルートだけ開く(Sub Menu は必要な物だけ開いてもらう)
                if (target && _menuTreeState.expandedIDs.Count == 0) _menuTree.ExpandRoot();
                _menuTree.RenamePending();
            }
            if (_menuTree.rootNode == null) return;

            var rect = GUILayoutUtility.GetRect(0, 100000, _menuTree.totalHeight + 2, _menuTree.totalHeight + 2);
            _menuTree.OnGUI(rect);
            _menuTree.HandleIconPicker();
        }

        /// <summary>メニューのツリー(TreeView)。行の中身と操作は AvmpMenuOrderModel に任せる。</summary>
        class AvmpMenuTreeView : TreeView
        {
            const string DragKey = "AvmpMenuNode";
            public AvatarFamily family;
            public AvmpVariant variant;
            public AvmpMenuNode rootNode;
            /// <summary>項目にもとから付いているアイコン(AvmpMenuContent.IconKey → アイコン)。</summary>
            public Dictionary<string, Texture2D> originalIcons;
            readonly Dictionary<int, AvmpMenuNode> _nodes = new Dictionary<int, AvmpMenuNode>();
            readonly Action _changed;
            bool _renaming;
            /// <summary>作り直した後で名前の変更を始める Sub Menu(親の階層, 名前)。</summary>
            (string path, string name)? _pendingRename;

            public AvmpMenuTreeView(TreeViewState state, Action changed) : base(state)
            {
                _changed = changed;
                // 行頭にアイコン(なければ、画像をドラッグして付けられる空欄)を出すので、2 行分の高さにする
                rowHeight = EditorGUIUtility.singleLineHeight * 2 + 4;
                customFoldoutYOffset = (rowHeight - EditorGUIUtility.singleLineHeight) / 2 - 6;
                showBorder = true;
            }

            double _dragAt = -10;

            /// <summary>名前の変更中か、ドラッグ中(作り直すと切れる)。</summary>
            public void ExpandRoot()
            {
                if (rootItem.hasChildren) SetExpanded(rootItem.children[0].id, true);
            }

            public bool Busy => _renaming || EditorApplication.timeSinceStartup - _dragAt < 0.5;

            static string Key(AvmpMenuOrderRow r) =>
                r.module != null ? "m:" + r.module.GetInstanceID() : (r.newSubMenu ? "n:" : r.moveFrom ? "f:" : "o:") + r.itemName;

            protected override TreeViewItem BuildRoot()
            {
                _nodes.Clear();
                var hidden = new TreeViewItem { id = 0, depth = -1, displayName = "" };
                if (rootNode != null) hidden.AddChild(Make(rootNode, 0));
                else hidden.children = new List<TreeViewItem>();
                return hidden;
            }

            TreeViewItem Make(AvmpMenuNode node, int depth)
            {
                // id は階層と行から作る(作り直しても開閉の状態が残るように)
                var id = (node.row == null ? "menu:" + node.menuPath : "row:" + node.path + "|" + Key(node.row)).GetHashCode();
                while (id == 0 || _nodes.ContainsKey(id)) id++;
                _nodes[id] = node;
                var item = new TreeViewItem { id = id, depth = depth, displayName = Name(node) };
                foreach (var c in node.children) item.AddChild(Make(c, depth + 1));
                return item;
            }

            static string Name(AvmpMenuNode n)
            {
                if (n.row == null) return "ルート";
                var r = n.row;
                return AvmpMenuOrderModel.Plain(r.names.Count > 0 ? string.Join(", ", r.names) : r.module != null ? r.module.name : r.itemName);
            }

            AvmpMenuNode Node(int id) => _nodes.TryGetValue(id, out var n) ? n : null;

            protected override void RowGUI(RowGUIArgs args)
            {
                var n = Node(args.item.id);
                if (n == null)
                {
                    base.RowGUI(args);
                    return;
                }
                var rect = args.rowRect;
                var x = rect.x + GetContentIndent(args.item);
                // 8 個目から「次へ」のページ
                if (n.pageBreak && Event.current.type == EventType.Repaint)
                {
                    var line = new Color(1f, 0.55f, 0.3f, 0.9f);
                    EditorGUI.DrawRect(new Rect(x, rect.y, rect.xMax - x, 1), line);
                }
                if (n.row != null)
                {
                    var r = n.row;
                    var color = r.module == null ? OtherItemColor : r.isCommon ? FromCommonBorder : IncludedBorder;
                    if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(new Rect(x, rect.y + 2, 4, rect.height - 4), color);
                    x += 8;
                }
                // 行頭のアイコン。なければ、画像をドラッグして付けられる空欄
                if (n.row != null)
                {
                    var iconName = AvmpMenuOrderModel.IconName(n.row);
                    var icon = iconName != null ? AvmpMenuOrderModel.Icon(family, n.path, iconName) : null;
                    var original = icon == null ? AvmpMenuOrderModel.OriginalIcon(originalIcons, n.path, n.row) : null;
                    var box = new Rect(x, rect.y + 2, rect.height - 4, rect.height - 4);
                    if (icon != null) GUI.DrawTexture(box, icon, ScaleMode.ScaleToFit);
                    else if (original != null) GUI.DrawTexture(box, original, ScaleMode.ScaleToFit);
                    else if (iconName != null && Event.current.type == EventType.Repaint)
                    {
                        var frame = new Color(0.5f, 0.5f, 0.5f, 0.5f);
                        EditorGUI.DrawRect(new Rect(box.x, box.y, box.width, 1), frame);
                        EditorGUI.DrawRect(new Rect(box.x, box.yMax - 1, box.width, 1), frame);
                        EditorGUI.DrawRect(new Rect(box.x, box.y, 1, box.height), frame);
                        EditorGUI.DrawRect(new Rect(box.xMax - 1, box.y, 1, box.height), frame);
                    }
                    if (iconName != null)
                        GUI.Label(box, new GUIContent("", icon != null ? "アイコン(右クリックで変更・外す)"
                            : original != null ? "もとのアイコン(画像をドラッグすると差し替えられます)" : "画像をドラッグするとアイコンを付けられます"));
                    x = box.xMax + 6;
                }
                if (args.isRenaming) return;
                // 文字は行の真ん中に
                rect = new Rect(rect.x, rect.y + (rect.height - EditorGUIUtility.singleLineHeight) / 2, rect.width, EditorGUIUtility.singleLineHeight);

                var label = args.item.displayName;
                var note = "";
                if (n.menuPath != null) note = $"{n.itemCount} 項目" + (n.itemCount > AvmpMenuContent.MaxControls ? "。8 個目から「次へ」" : "");
                if (n.row != null && n.row.moveFrom) note = $"{AvmpMenuOrderModel.PathLabel(n.row.fromPath)} から移動" + (note.Length > 0 ? "・" + note : "");
                if (n.row != null && n.row.newSubMenu) note = "新しい Sub Menu" + (note.Length > 0 ? "・" + note : "");
                if (n.pageBreak) note = "ここから「次へ」" + (note.Length > 0 ? "・" + note : "");

                var r2 = n.row;
                var kind = r2 == null ? "" : r2.module == null ? (r2.moveFrom ? "移行" : r2.newSubMenu ? "新しい Sub Menu(ダブルクリックで名前を変更)" : "Module ではない") : r2.isCommon ? "共通" : "scene";
                var tip = r2 == null ? "" : AvmpMenuOrderModel.Plain(r2.Label) + (r2.module != null ? " — Module: " + r2.module.name : "") + "\n" + kind;
                var style = n.menuPath != null ? EditorStyles.boldLabel : EditorStyles.label;
                var size = style.CalcSize(new GUIContent(label));
                var labelRect = new Rect(x, rect.y, Mathf.Min(size.x, rect.xMax - x), rect.height);
                EditorGUI.LabelField(labelRect, new GUIContent(label, tip), style);
                if (note.Length > 0)
                {
                    var noteRect = new Rect(labelRect.xMax + 6, rect.y, Mathf.Max(0, rect.xMax - labelRect.xMax - 6), rect.height);
                    EditorGUI.LabelField(noteRect, note, EditorStyles.miniLabel);
                }
            }

            protected override Rect GetRenameRect(Rect rowRect, int row, TreeViewItem item)
            {
                var x = rowRect.x + GetContentIndent(item) + 8 + rowRect.height + 2;
                var h = EditorGUIUtility.singleLineHeight;
                return new Rect(x, rowRect.y + (rowRect.height - h) / 2, Mathf.Max(120, rowRect.xMax - x - 4), h);
            }

            // ===================== 名前の変更 =====================

            protected override bool CanRename(TreeViewItem item) => Node(item.id)?.row?.newSubMenu == true;

            protected override void DoubleClickedItem(int id)
            {
                var item = FindItem(id, rootItem);
                if (item != null && CanRename(item)) StartRename(item);
            }

            void StartRename(TreeViewItem item)
            {
                _renaming = BeginRename(item);
            }

            protected override void RenameEnded(RenameEndedArgs args)
            {
                _renaming = false;
                var n = Node(args.itemID);
                if (!args.acceptedRename || n?.row == null || args.newName == args.originalName) return;
                var name = args.newName?.Trim();
                var error = AvmpMenuOrderModel.SubMenuNameError(family, variant, n.path, name);
                if (error != null)
                {
                    EditorUtility.DisplayDialog("AVMP", $"名前を「{name}」に変更できません。\n{error}", "OK");
                    return;
                }
                AvmpMenuOrderModel.RenameSubMenu(family, variant, n.path, n.row.itemName, name);
                _changed();
            }

            /// <summary>追加した Sub Menu の名前の変更を始める(作り直した後に呼ぶ)。</summary>
            public void RenamePending()
            {
                if (_pendingRename == null) return;
                var (path, name) = _pendingRename.Value;
                _pendingRename = null;
                var id = _nodes.FirstOrDefault(kv => kv.Value.row != null && kv.Value.row.newSubMenu && kv.Value.path == path && kv.Value.row.itemName == name).Key;
                var item = id != 0 ? FindItem(id, rootItem) : null;
                if (item == null) return;
                SetSelection(new[] { id }, TreeViewSelectionOptions.RevealAndFrame);
                // 描き終わってから始める(まだ行の位置が決まっていない)
                EditorApplication.delayCall += () => StartRename(item);
            }

            // ===================== 右クリック =====================

            protected override void ContextClickedItem(int id)
            {
                var n = Node(id);
                if (n == null) return;
                var menu = new GenericMenu();
                if (n.menuPath != null)
                {
                    menu.AddItem(new GUIContent("この中に Sub Menu を追加"), false, () =>
                    {
                        var name = AvmpMenuOrderModel.AddSubMenu(family, variant, n.menuPath);
                        if (name != null)
                        {
                            SetExpanded(id, true);
                            _pendingRename = (n.menuPath, name);
                        }
                        _changed();
                    });
                }
                if (n.row != null && n.row.newSubMenu)
                {
                    var item = FindItem(id, rootItem);
                    menu.AddItem(new GUIContent("名前を変更"), false, () => StartRename(item));
                    menu.AddItem(new GUIContent("この Sub Menu を削除"), false, () =>
                    {
                        AvmpMenuOrderModel.RemoveSubMenu(family, n.path, n.row.itemName);
                        _changed();
                    });
                }
                if (n.row != null && n.row.moveFrom)
                {
                    menu.AddItem(new GUIContent($"移動を取り消す({AvmpMenuOrderModel.PathLabel(n.row.fromPath)} に戻す)"), false, () =>
                    {
                        AvmpMenuOrderModel.RemoveMove(family, n.path, n.row.itemName);
                        _changed();
                    });
                }
                var iconName = AvmpMenuOrderModel.IconName(n.row);
                if (iconName != null)
                {
                    if (menu.GetItemCount() > 0) menu.AddSeparator("");
                    var current = AvmpMenuOrderModel.Icon(family, n.path, iconName);
                    menu.AddItem(new GUIContent("アイコンを設定…"), false, () =>
                    {
                        _iconTarget = (n.path ?? "", iconName);
                        _iconPickerId = IconPickerId;
                        EditorGUIUtility.ShowObjectPicker<Texture2D>(current, false, "", _iconPickerId);
                    });
                    if (current != null)
                    {
                        menu.AddItem(new GUIContent("アイコンを外す"), false, () =>
                        {
                            AvmpMenuOrderModel.SetIcon(family, n.path, iconName, null);
                            _changed();
                        });
                    }
                }
                if (n.menuPath != null && AvmpMenuOrderModel.Find(family, n.menuPath) != null)
                {
                    if (menu.GetItemCount() > 0) menu.AddSeparator("");
                    menu.AddItem(new GUIContent("この Menu の並びを元に戻す(移動・追加した Sub Menu も元に戻す)"), false, () =>
                    {
                        AvmpMenuOrderModel.Clear(family, n.menuPath);
                        _changed();
                    });
                }
                if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("この項目にできる操作はありません"));
                menu.ShowAsContext();
                Event.current?.Use();
            }

            // ===================== アイコン =====================

            (string path, string name)? _iconTarget;
            int _iconPickerId;
            const int IconPickerId = 0x41564d50;

            /// <summary>「アイコンを設定…」で開いたピッカーで選んだ画像を付ける(ウィンドウの OnGUI から呼ぶ)。</summary>
            public void HandleIconPicker()
            {
                if (_iconTarget == null || Event.current.type != EventType.ExecuteCommand) return;
                if (EditorGUIUtility.GetObjectPickerControlID() != _iconPickerId) return;
                if (Event.current.commandName != "ObjectSelectorUpdated" && Event.current.commandName != "ObjectSelectorClosed") return;
                var picked = EditorGUIUtility.GetObjectPickerObject() as Texture2D;
                var (path, name) = _iconTarget.Value;
                if (picked != AvmpMenuOrderModel.Icon(family, path, name))
                {
                    AvmpMenuOrderModel.SetIcon(family, path, name, picked);
                    _changed();
                }
                if (Event.current.commandName == "ObjectSelectorClosed") _iconTarget = null;
            }

            /// <summary>Project から画像を行にドラッグすると、その項目のアイコンにする。</summary>
            DragAndDropVisualMode HandleIconDrop(DragAndDropArgs args)
            {
                var texture = DragAndDrop.objectReferences.OfType<Texture2D>().FirstOrDefault();
                if (texture == null || args.dragAndDropPosition != DragAndDropPosition.UponItem || args.parentItem == null) return DragAndDropVisualMode.None;
                var target = Node(args.parentItem.id);
                var name = AvmpMenuOrderModel.IconName(target?.row);
                if (name == null) return DragAndDropVisualMode.Rejected;
                if (args.performDrop)
                {
                    AvmpMenuOrderModel.SetIcon(family, target.path, name, texture);
                    _changed();
                }
                return DragAndDropVisualMode.Link;
            }

            // ===================== ドラッグ =====================

            protected override bool CanMultiSelect(TreeViewItem item) => false;

            protected override bool CanStartDrag(CanStartDragArgs args) => Node(args.draggedItem.id)?.row != null;

            protected override void SetupDragAndDrop(SetupDragAndDropArgs args)
            {
                var n = Node(args.draggedItemIDs.FirstOrDefault());
                if (n == null) return;
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.SetGenericData(DragKey, n);
                DragAndDrop.objectReferences = new Object[0];
                DragAndDrop.StartDrag(Name(n));
            }

            protected override DragAndDropVisualMode HandleDragAndDrop(DragAndDropArgs args)
            {
                var n = DragAndDrop.GetGenericData(DragKey) as AvmpMenuNode;
                if (n == null) return HandleIconDrop(args);
                _dragAt = EditorApplication.timeSinceStartup;
                AvmpMenuNode target;
                int insertAt;
                switch (args.dragAndDropPosition)
                {
                    case DragAndDropPosition.UponItem:
                        target = args.parentItem != null ? Node(args.parentItem.id) : null;
                        insertAt = -1;
                        break;
                    case DragAndDropPosition.BetweenItems:
                        target = args.parentItem != null && args.parentItem.depth >= 0 ? Node(args.parentItem.id) : null;
                        insertAt = args.insertAtIndex;
                        break;
                    default:
                        return DragAndDropVisualMode.None;
                }
                if (target?.menuPath == null) return DragAndDropVisualMode.None;
                if (AvmpMenuOrderModel.DropError(family, variant, n, target.menuPath) != null) return DragAndDropVisualMode.Rejected;
                if (args.performDrop)
                {
                    DragAndDrop.SetGenericData(DragKey, null);
                    _dragAt = -10;
                    AvmpMenuOrderModel.Drop(family, variant, n, target.menuPath, insertAt);
                    SetExpanded(args.parentItem.id, true);
                    _changed();
                }
                return DragAndDropVisualMode.Move;
            }
        }
    }
}
