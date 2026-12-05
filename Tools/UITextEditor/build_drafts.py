"""drafts_src.tsv(下書き)を検査して drafts.js にする。
検査: ID がある / {...} の中身と数が元と同じ / \\n の数が元と同じ / 元と同じ文ではない。
"""
import json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, "data.js"), encoding="utf-8").read()
data = json.loads(src[src.index("{"):src.rstrip().rstrip(";").rindex("}") + 1])
units = {u["id"]: u for u in data["units"]}


def holes(t):
    # {...} を入れ子込みで取り出す
    out, depth, start = [], 0, -1
    for i, ch in enumerate(t):
        if ch == "{":
            if depth == 0: start = i
            depth += 1
        elif ch == "}" and depth:
            depth -= 1
            if depth == 0: out.append(t[start:i + 1])
    return sorted(out)


drafts, problems = {}, []
for n, line in enumerate(open(os.path.join(HERE, "drafts_src.tsv"), encoding="utf-8").read().split("\n"), 1):
    if not line.strip() or line.startswith("#"): continue
    if "\t" not in line:
        problems.append(f"{n}: タブがない"); continue
    id_, text = line.split("\t", 1)
    u = units.get(id_)
    if not u:
        problems.append(f"{n}: {id_} が無い"); continue
    if holes(text) != holes(u["text"]):
        problems.append(f"{id_}: {{...}} が違う\n  元 {holes(u['text'])}\n  下 {holes(text)}")
    if text.count("\\n") != u["text"].count("\\n"):
        problems.append(f"{id_}: \\n の数が違う")
    if text == u["text"]: continue
    drafts[id_] = text

open(os.path.join(HERE, "drafts.js"), "w", encoding="utf-8").write(
    "// build_drafts.py で作成(元: drafts_src.tsv)\nwindow.UITEXT_DRAFTS = " + json.dumps(drafts, ensure_ascii=False, indent=0) + ";\n")
print(f"下書き {len(drafts)} 件")
for p in problems: print("!", p)
sys.exit(1 if problems else 0)
