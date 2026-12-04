"""画面の文の書き換えツール用のデータ(data.js)を作る。

使い方: python Tools/UITextEditor/build_data.py
  - Packages/com.monakalabo.avmp の .cs から日本語の文字列を全部拾う(コメントは除く)
  - ID は docs/UIText_Rewrite.md の T0001… をそのまま使う(元の文で突き合わせる)
  - コードの中で + でつないでいる文は、1 つの「文」(G0001…)にまとめる
  - どこに出る文かの説明、前後のコード、中で使う短い文、を付ける
"""
import io
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
PKG = os.path.join(REPO, "Packages", "com.monakalabo.avmp")
MD = os.path.join(REPO, "docs", "UIText_Rewrite.md")
OUT = os.path.join(HERE, "data.js")

JP = re.compile(r"[぀-ヿ㐀-鿿＀-￯]")
EXCLUDE_TEXT = {"次へ"}  # 画面に出ない(メニューの「次へ」ページの判定用)


# ------------------------------------------------------------------ C# の文字列を拾う
def scan(src):
    """(start, end, kind, content, inner) を返す。start/end は引用符を含む範囲。inner = ほかの文字列の {…} の中"""
    out = []
    n = len(src)

    def read_string(i, interp, verbatim, inner):
        buf, depth = [], 0
        while i < n:
            c = src[i]
            if depth == 0:
                if verbatim and c == '"':
                    if i + 1 < n and src[i + 1] == '"':
                        buf.append('""'); i += 2; continue
                    return i + 1, "".join(buf)
                if not verbatim:
                    if c == "\\":
                        buf.append(src[i:i + 2]); i += 2; continue
                    if c == '"':
                        return i + 1, "".join(buf)
                if interp and c == "{":
                    if i + 1 < n and src[i + 1] == "{":
                        buf.append("{{"); i += 2; continue
                    depth = 1; buf.append(c); i += 1; continue
                buf.append(c); i += 1
            else:
                if c == '"' or (c in "$@" and i + 1 < n and src[i + 1] in '"$@'):
                    j, k = i, ""
                    while src[j] in "$@":
                        k += src[j]; j += 1
                    ni, inner_text = read_string(j + 1, "$" in k, "@" in k, True)
                    out.append((i, ni, k, inner_text, True))
                    buf.append(src[i:ni]); i = ni; continue
                if c == "'":
                    m = re.match(r"'(\\.|[^'\\])'", src[i:i + 4])
                    if m:
                        buf.append(m.group(0)); i += len(m.group(0)); continue
                if c == "{": depth += 1
                elif c == "}": depth -= 1
                buf.append(c); i += 1
        return i, "".join(buf)

    i = 0
    while i < n:
        c = src[i]
        if src.startswith("//", i):
            j = src.find("\n", i); i = n if j < 0 else j; continue
        if src.startswith("/*", i):
            j = src.find("*/", i); i = n if j < 0 else j + 2; continue
        if c == "'":
            m = re.match(r"'(\\.|[^'\\])'", src[i:i + 4])
            if m:
                i += len(m.group(0)); continue
        if c == '"' or (c in "$@" and i + 1 < n and src[i + 1] in '"$@'):
            j, k = i, ""
            while src[j] in "$@":
                k += src[j]; j += 1
            if src[j] != '"':
                i += 1; continue
            ni, content = read_string(j + 1, "$" in k, "@" in k, False)
            out.append((i, ni, k, content, False))
            i = ni; continue
        i += 1
    return sorted(out)


# ------------------------------------------------------------------ どこに出る文か
WINDOWS = {
    "Editor/Windows/AvmpWindow.cs": "AVMP ウィンドウ(詳細ウィンドウの中身・共通の部品)",
    "Editor/Windows/AvmpWindow.Cards.cs": "AVMP ウィンドウのメイン画面(カード)",
    "Editor/Windows/AvmpWindow.Detail.cs": "詳細ウィンドウ(カードをダブルクリック)",
    "Editor/Windows/AvmpWindow.MenuOrder.cs": "詳細ウィンドウの「メニューの並び」",
    "Editor/Windows/AvmpModuleInfo.cs": "Module のカード・詳細の表示",
    "Editor/Windows/AvmpMenuLayer.cs": "詳細ウィンドウのメニュー構成・FX の表示",
    "Editor/Windows/AvmpMenuOrderModel.cs": "詳細ウィンドウの「メニューの並び」",
    "Editor/Windows/AvmpBlueprint.cs": "Blueprint ID の表示・確認",
    "Editor/Windows/AvmpEdit.cs": "編集したとき(Undo の名前・確認ダイアログ)",
    "Editor/Integrate/AvmpIntegrateWindow.cs": "統合ウィザード",
    "Editor/Integrate/AvmpIntegrationScanner.cs": "統合ウィザードの「結果の確認」",
    "Editor/Integrate/AvmpIntegrationApplier.cs": "統合ウィザードの「適用」の結果",
    "Editor/Integrate/AvmpBaseFxFinder.cs": "統合ウィザードの「準備」(素体の FX 探し)",
    "Editor/Integrate/AvmpScanReport.cs": "統合の診断用テキスト(コピーして報告するもの)",
    "Editor/EditScene/AvmpGenerateWindow.cs": "編集用 scene の生成ウィザード",
    "Editor/EditScene/AvmpEditSceneGenerator.cs": "生成ウィザードの内容・結果",
    "Editor/EditScene/AvmpSceneSync.cs": "生成ウィザードの結果",
    "Editor/EditScene/AvmpInstanceRecorder.cs": "生成・ロールバックの結果",
    "Editor/EditScene/AvmpHistoryWindow.cs": "履歴ウィンドウ",
    "Editor/EditScene/AvmpRollback.cs": "履歴ウィンドウ(ロールバック・復元の結果)",
    "Editor/EditScene/AvmpEditSceneCheck.cs": "検証の結果(カード・詳細の警告)",
    "Editor/EditScene/AvmpOriginalSceneWarning.cs": "元の scene を開いたときの警告(Scene ビューの上)",
    "Editor/EditScene/AvmpSettingsSnapshotUtil.cs": "履歴の要約",
    "Editor/Inspector/AvatarFamilyEditor.cs": "Family アセットのインスペクター",
    "Editor/Inspector/AvmpVariantBindingEditor.cs": "AVMP Variant のインスペクター",
    "Editor/Validation/AvmpValidator.cs": "検証の結果(カード・詳細・インスペクターの警告)",
    "Editor/Build/AvmpPlugin.cs": "ビルドのとき(コンソール・NDMF のエラー表示)",
    "Editor/Build/AvmpBuildMeasure.cs": "ビルドのとき(コンソール)",
    "Editor/Build/AvmpMenuOrderer.cs": "ビルドのとき(コンソール)",
}

KINDS = [
    (r"DisplayDialog", "ダイアログ", "dialog"),
    (r"Debug\.Log|\"\[AVMP\]", "コンソールのログ", "log"),
    (r"Undo\.|RecordObject|RegisterCreated|SetCurrentGroupName", "Undo の名前(編集 > 元に戻す に出る)", "undo"),
    (r"\[Tooltip\(", "インスペクターのツールチップ", "tooltip"),
    (r"\[Header\(|\[InspectorName\(", "インスペクターの見出し", "header"),
    (r"HelpBox", "注意書き(枠つき)", "helpbox"),
    (r"SectionHeader\(", "折りたたみの見出しとツールチップ", "header"),
    (r"Section\(|Heading\(", "見出しと、その下の説明", "header"),
    (r"StepTitles", "ウィザードのステップの名前", "header"),
    (r"Labels\s*=|options\s*=|Popup", "選択肢", "label"),
    (r"AddItem|AddDisabledItem|MenuItem\(", "右クリックなどのメニューの項目", "menu"),
    (r"Button", "ボタン(とツールチップ)", "button"),
    (r"tooltip", "ツールチップ(カーソルを乗せると出る)", "tooltip"),
    (r"GUIContent", "ラベルとツールチップ", "label"),
    (r"Toggle|Foldout|LabelField|ObjectField|Label\(|Text\(|ModuleLine\(", "ラベル・文", "label"),
    (r"summary", "履歴の要約", "label"),
    (r"errors\.Add|warnings\.Add|messages\.Add|issues\.Add|Issue\(|new AvmpIssue|throw|failed\.Add|report\.", "メッセージ(検証・結果)", "message"),
    (r"titleContent|GetWindow", "ウィンドウのタイトル", "header"),
    (r"\.Add\(|lines\.|parts\.", "文の一部(結果・説明)", "message"),
]

SECTION_RE = re.compile(r'(?:Section|Heading|SectionHeader\(ref [^,]+,)\s*\(?\s*\$?"([^"]+)"')
METHOD_RE = re.compile(r"^\s{8}(?:(?:public|private|internal|protected|static|override|readonly)\s+)*[\w<>\[\],\s\.\(\)]+?\s+(\w+)\s*\([^;]*$")


def kind_of(lines, line_no):
    for back in range(0, 4):
        k = line_no - 1 - back
        if k < 0: break
        t = lines[k]
        if back > 0 and re.search(r";\s*$|\{\s*$|\}\s*$", t): break
        for pat, name, cls in KINDS:
            if re.search(pat, t):
                return name, cls
    return "画面の文の一部", "label"


def where_of(rel, lines, line_no):
    section, method = None, None
    for k in range(line_no - 1, max(-1, line_no - 160), -1):
        t = lines[k]
        if section is None:
            m = SECTION_RE.search(t)
            if m and k < line_no - 1:
                section = m.group(1)
        m = METHOD_RE.match(t)
        if m and m.group(1) not in ("if", "for", "foreach", "while", "using", "switch", "catch", "lock"):
            method = m.group(1)
            break
    parts = [WINDOWS.get(rel, rel)]
    if section:
        parts.append(f"「{re.sub(r'{[^}]*}', '…', section)}」のあたり")
    return " › ".join(parts), method


# ------------------------------------------------------------------ md の ID
def md_ids():
    s = io.open(MD, encoding="utf-8").read()
    ids = []
    cur = None
    for line in s.split("\n"):
        m = re.match(r"^### (T\d{4})\s", line)
        if m:
            cur = m.group(1); continue
        if cur and line.startswith("元: "):
            ids.append((cur, line[3:])); cur = None
    return ids


def main():
    occ = []  # 1 つの出現
    files = {}
    for dp, _, fs in os.walk(PKG):
        for f in sorted(fs):
            if not f.endswith(".cs"): continue
            path = os.path.join(dp, f)
            rel = os.path.relpath(path, PKG).replace("\\", "/")
            src = io.open(path, encoding="utf-8-sig").read().replace("\r\n", "\n")
            lines = src.split("\n")
            files[rel] = lines
            for (s, e, k, content, inner) in scan(src):
                if not JP.search(content): continue
                occ.append({"file": rel, "start": s, "end": e, "kind": k, "text": content, "inner": inner,
                            "line": src.count("\n", 0, s) + 1, "src": src})

    # ID(md と突き合わせる)
    ids_by_text = {}
    for tid, text in md_ids():
        ids_by_text.setdefault(text, []).append(tid)
    text_to_id = {t: v[0] for t, v in ids_by_text.items()}
    missing = [o for o in occ if o["text"] not in text_to_id and o["text"] not in EXCLUDE_TEXT]
    if missing:
        print("md にない文があります(md を作り直してください):", len(missing))
        for o in missing[:10]: print(" ", o["file"], o["line"], o["text"][:60])
    for o in occ:
        o["id"] = text_to_id.get(o["text"])

    # 外側の文字列(中で使う短い文の親)
    for o in occ:
        if o["inner"]:
            parents = [p for p in occ if p is not o and p["file"] == o["file"] and p["start"] < o["start"] and o["end"] <= p["end"]]
            o["parent"] = max(parents, key=lambda p: p["start"])["id"] if parents else None

    # + でつないでいる文をまとめる
    tops = [o for o in occ if not o["inner"] and o["id"]]
    groups = []
    cur = []
    for o in tops:
        if cur and cur[-1]["file"] == o["file"]:
            between = o["src"][cur[-1]["end"]:o["start"]]
            between = re.sub(r"//[^\n]*", "", between)
            if re.fullmatch(r"[\s+]*", between) and "+" in between:
                cur.append(o); continue
        if cur: groups.append(cur)
        cur = [o]
    if cur: groups.append(cur)

    # 単位(画面で 1 つずつ書くもの)。同じ文の組み合わせは 1 つにまとめる
    units = {}
    order = []
    for g in groups:
        key = tuple(o["id"] for o in g)
        if key not in units:
            first = g[0]
            lines = files[first["file"]]
            kind, cls = kind_of(lines, first["line"])
            where, method = where_of(first["file"], lines, first["line"])
            lo, hi = max(0, first["line"] - 4), min(len(lines), g[-1]["line"] + 3)
            uid = key[0] if len(key) == 1 else "G" + key[0][1:]
            units[key] = {
                "id": uid, "pieces": list(key),
                "text": "".join(o["text"] for o in g),
                "file": first["file"], "line": first["line"],
                "kind": kind, "cls": cls, "where": where, "method": method,
                "code": {"from": lo + 1, "lines": lines[lo:hi], "mark": [o["line"] for o in g]},
                "at": [], "inner": [],
            }
            order.append(key)
        units[key]["at"].append(f"{g[0]['file']}:{g[0]['line']}")

    # 中で使う短い文(親の単位に付ける。単独の項目としても出す)
    inner_items = {}
    for o in occ:
        if o["inner"] and o["id"]:
            inner_items.setdefault(o["id"], {"id": o["id"], "text": o["text"], "parents": set(), "at": []})
            if o.get("parent"): inner_items[o["id"]]["parents"].add(o["parent"])
            inner_items[o["id"]]["at"].append(f"{o['file']}:{o['line']}")
    for key in order:
        u = units[key]
        for it in inner_items.values():
            if it["parents"] & set(u["pieces"]):
                u["inner"].append(it["id"])
    # 中だけで使われている短い文は、単独の単位にもする(書き換えられるように)
    top_ids = {pid for key in order for pid in key}
    for iid, it in inner_items.items():
        if iid in top_ids: continue
        o = next(x for x in occ if x["id"] == iid)
        lines = files[o["file"]]
        kind, cls = kind_of(lines, o["line"])
        where, method = where_of(o["file"], lines, o["line"])
        lo, hi = max(0, o["line"] - 4), min(len(lines), o["line"] + 3)
        key = (iid,)
        units[key] = {"id": iid, "pieces": [iid], "text": it["text"], "file": o["file"], "line": o["line"],
                      "kind": "文の中で使う短い文(" + kind + ")", "cls": cls, "where": where, "method": method,
                      "code": {"from": lo + 1, "lines": lines[lo:hi], "mark": [o["line"]]},
                      "at": it["at"], "inner": [], "usedIn": sorted(it["parents"] - {None})}
        order.append(key)

    result = [units[k] for k in sorted(order, key=lambda k: (units[k]["file"], units[k]["line"]))]
    data = {"generated": __import__("datetime").datetime.now().strftime("%Y-%m-%d %H:%M"), "units": result}
    js = "window.UITEXT_DATA = " + json.dumps(data, ensure_ascii=False) + ";\n"
    io.open(OUT, "w", encoding="utf-8", newline="\n").write(js)
    pieces = sum(len(u["pieces"]) for u in result)
    print(f"units {len(result)} (pieces {pieces}, groups {sum(1 for u in result if len(u['pieces']) > 1)}) -> {OUT}")


main()
