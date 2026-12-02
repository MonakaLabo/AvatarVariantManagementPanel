"""Build the VPM listing (index.json) from every GitHub release of this repository.

Each release must carry `package.json` and `<package id>-<version>.zip` assets.
Usage: python3 build_listing.py <output dir>   (needs GH_TOKEN and the gh CLI)
"""
import hashlib
import json
import os
import pathlib
import subprocess
import sys
import tempfile

REPO = os.environ.get("GITHUB_REPOSITORY", "MonakaLabo/AvatarVariantManagementPanel")
OWNER, NAME = REPO.split("/")
PKG_ID = os.environ.get("PKG_ID", "com.monakalabo.avatar-variant-composer")
LISTING_URL = f"https://{OWNER.lower()}.github.io/{NAME}/index.json"


def gh(*args: str) -> str:
    return subprocess.run(["gh", *args], check=True, capture_output=True, text=True).stdout


def main(out_dir: str) -> None:
    releases = json.loads(gh("release", "list", "--repo", REPO, "--limit", "200", "--json", "tagName,isDraft,isPrerelease"))
    versions = {}
    for rel in releases:
        if rel["isDraft"]:
            continue
        tag = rel["tagName"]
        with tempfile.TemporaryDirectory() as tmp:
            try:
                gh("release", "download", tag, "--repo", REPO, "--dir", tmp, "--pattern", "package.json", "--pattern", "*.zip")
            except subprocess.CalledProcessError as e:
                print(f"skip {tag}: {e.stderr.strip()}")
                continue
            manifest_path = pathlib.Path(tmp) / "package.json"
            zips = list(pathlib.Path(tmp).glob("*.zip"))
            if not manifest_path.exists() or not zips:
                print(f"skip {tag}: assets missing")
                continue
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            zip_path = zips[0]
            manifest["url"] = f"https://github.com/{REPO}/releases/download/{tag}/{zip_path.name}"
            manifest["zipSHA256"] = hashlib.sha256(zip_path.read_bytes()).hexdigest()
            versions[manifest["version"]] = manifest
            print(f"added {manifest['version']}")

    listing = {
        "name": "MonakaLabo",
        "id": os.environ.get("LISTING_ID", "com.monakalabo.vpm.avatar-variant-composer"),
        "url": LISTING_URL,
        "author": OWNER,
        "packages": {PKG_ID: {"versions": versions}},
    }
    out = pathlib.Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    (out / "index.json").write_text(json.dumps(listing, indent=2, ensure_ascii=False), encoding="utf-8")
    (out / "index.html").write_text(
        "<!doctype html><meta charset=utf-8><title>MonakaLabo VPM</title>"
        f"<p>VPM listing: <a href=\"index.json\">{LISTING_URL}</a></p>"
        f"<p>Add it in ALCOM / VCC: Packages &rarr; Add Repository.</p>",
        encoding="utf-8",
    )


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "site")
