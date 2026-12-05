"""
左のページ一覧と右の目次を、狭めの画面(960px 以上)でも常に出す。

Material は 1220px(76.25em)未満で左のページ一覧を「≡」の中に畳む。設定では変えられないので、
組んだ後の CSS と JS の、その境目を 960px(60em。右の目次が消える境目と同じ)に書き換える。
Material の版を上げたときは、書き換えが効いているか確かめること(効いていなければ組むのを止める)。
"""
import glob
import os

CSS_REPLACE = [("76.234375em", "59.984375em"), ("76.25em", "60em")]
JS_REPLACE = [("(min-width: 76.25em)", "(min-width: 60em)")]


def _rewrite(pattern, pairs, site_dir):
    files = glob.glob(os.path.join(site_dir, pattern))
    if not files:
        raise RuntimeError(f"sidebars.py: {pattern} が見つかりません(Material の版が変わった？)")
    for path in files:
        with open(path, encoding="utf-8") as f:
            text = f.read()
        for old, new in pairs:
            if old not in text:
                raise RuntimeError(f"sidebars.py: {os.path.basename(path)} に {old} がありません(Material の版が変わった？)")
            text = text.replace(old, new)
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)


def on_post_build(config, **kwargs):
    site = config["site_dir"]
    _rewrite("assets/stylesheets/main.*.min.css", CSS_REPLACE, site)
    _rewrite("assets/javascripts/bundle.*.min.js", JS_REPLACE, site)
