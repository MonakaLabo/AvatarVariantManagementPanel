"""Build a .unitypackage from a UPM package folder without Unity.

A .unitypackage is a gzip tar with one folder per asset GUID containing
`asset` (file bytes, omitted for folders), `asset.meta` and `pathname`.
Usage: python3 build_unitypackage.py <package dir> <install path prefix> <output .unitypackage>
  e.g. Packages/com.foo  Packages/com.foo  dist/foo.unitypackage
"""
import io
import pathlib
import re
import sys
import tarfile

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)


def add_bytes(tar: tarfile.TarFile, name: str, data: bytes) -> None:
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mode = 0o644
    tar.addfile(info, io.BytesIO(data))


def main(src: str, prefix: str, out: str) -> None:
    root = pathlib.Path(src)
    out_path = pathlib.Path(out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    with tarfile.open(out_path, "w:gz") as tar:
        for meta in sorted(root.rglob("*.meta")):
            asset = meta.with_suffix("")
            if not asset.exists():
                continue
            m = GUID_RE.search(meta.read_text(encoding="utf-8"))
            if not m:
                raise SystemExit(f"no guid in {meta}")
            guid = m.group(1)
            rel = asset.relative_to(root).as_posix()
            add_bytes(tar, f"{guid}/pathname", f"{prefix}/{rel}".encode("utf-8"))
            add_bytes(tar, f"{guid}/asset.meta", meta.read_bytes())
            if asset.is_file():
                add_bytes(tar, f"{guid}/asset", asset.read_bytes())


if __name__ == "__main__":
    main(*sys.argv[1:4])
