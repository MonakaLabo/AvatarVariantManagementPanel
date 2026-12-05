"""
マニュアルの囲み(AVMP 本体の AvmpGui.Callout と同じ見た目)。

md には GitHub と同じ書き方で書く(GitHub で md を見ても囲みになる):

    > [!WARNING]
    > 本文

題を変えたいときは、種類の後ろに書く(GitHub では普通の引用になる):

    > [!CAUTION] エラー
    > 本文

組むときに Material の admonition(!!! avmp-warning "注意")に変える。見た目は docs/manual/assets/avmp.css。

もう 1 つ: GitHub と同じく、文のすぐ下の箇条書きも箇条書きにする(MkDocs は前に空行が要る為、空行を補う)。
"""
import re

KINDS = {
    "NOTE": ("avmp-note", "補足"),
    "TIP": ("avmp-tip", "ヒント"),
    "IMPORTANT": ("avmp-important", "重要"),
    "WARNING": ("avmp-warning", "注意"),
    "CAUTION": ("avmp-caution", "警告"),
}

START = re.compile(r"^>\s*\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\][ \t]*(.*)$")
FENCE = re.compile(r"^\s*(```|~~~)")
LIST = re.compile(r"^\s*([-*+]|\d+[.)])\s")
TABLE = re.compile(r"^\s*\|")


def blank_before_lists(lines):
    """文の行のすぐ下に箇条書きが来たら、間に空行を入れる(コードの中は触らない)。"""
    out = []
    in_code = False
    for line in lines:
        if FENCE.match(line):
            in_code = not in_code
        if not in_code and LIST.match(line) and out:
            prev = out[-1]
            if prev.strip() and not LIST.match(prev) and not prev.startswith((" ", "	")) and not TABLE.match(prev):
                out.append("")
        out.append(line)
    return out


def on_page_markdown(markdown, **kwargs):
    out = []
    lines = blank_before_lists(markdown.split("\n"))
    i = 0
    in_code = False
    while i < len(lines):
        line = lines[i]
        if FENCE.match(line):
            in_code = not in_code
        m = None if in_code else START.match(line)
        if not m:
            out.append(line)
            i += 1
            continue
        cls, default_title = KINDS[m.group(1)]
        title = m.group(2).strip() or default_title
        body = []
        i += 1
        while i < len(lines) and lines[i].startswith(">"):
            body.append(re.sub(r"^> ?", "", lines[i]))
            i += 1
        body = blank_before_lists(body)
        if out and out[-1].strip():
            out.append("")
        out.append(f'!!! {cls} "{title.replace(chr(34), "&quot;")}"')
        out.append("")
        out.extend(("    " + b) if b.strip() else "" for b in body)
        out.append("")
    return "\n".join(out)
