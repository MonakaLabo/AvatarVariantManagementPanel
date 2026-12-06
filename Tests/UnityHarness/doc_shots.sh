#!/bin/bash
# マニュアルの画像を撮り直す。usage: doc_shots.sh <Unity プロジェクトのフォルダ>
# Unity を開いたまま実行する。見本の Family(Assets/AvmpDocSample/)を作り直して、
# doc_shots.txt の画像を撮り、docs/manual/images/ に置く。
set -e
P="$1"; R="$(cd "$(dirname "$0")/../.." && pwd)"; H="$R/Tests/UnityHarness"
[ -d "$P/Assets" ] || { echo "Unity プロジェクトを指定してください"; exit 1; }
mkdir -p "$P/Assets/AvmpTest/Editor" "$P/Assets/AvmpTest/Refresher"
cp "$H"/Editor/*.cs "$H"/Editor/*.asmdef "$P/Assets/AvmpTest/Editor/"
cp "$H"/Refresher/*.cs "$H"/Refresher/*.asmdef "$P/Assets/AvmpTest/Refresher/"

wait_for() { for i in $(seq 1 150); do grep -q DONE "$1" 2>/dev/null && return 0; sleep 2; done; echo "時間切れ: $1"; exit 1; }

rm -f "$P/Temp/avmp_compile.txt"; touch "$P/Temp/avmp_refresh"
wait_for "$P/Temp/avmp_compile.txt"
grep -q ERROR "$P/Temp/avmp_compile.txt" && { cat "$P/Temp/avmp_compile.txt"; exit 1; }
sleep 3

rm -f "$P/Temp/avmp_docsample.txt"; touch "$P/Temp/avmp_docsample"
wait_for "$P/Temp/avmp_docsample.txt"
head -1 "$P/Temp/avmp_docsample.txt"
grep -q '^OK' "$P/Temp/avmp_docsample.txt" || exit 1

rm -f "$P/Temp/avmp_shots/log.txt"
{ echo "Assets/AvmpDocSample/DocSample.asset"; grep -v '^#' "$H/doc_shots.txt" | grep -v '^\s*$'; } > "$P/Temp/avmp_shot"
wait_for "$P/Temp/avmp_shots/log.txt"
grep -q EXCEPTION "$P/Temp/avmp_shots/log.txt" && { cat "$P/Temp/avmp_shots/log.txt"; exit 1; }

mkdir -p "$R/docs/manual/images"
cp "$P"/Temp/avmp_shots/*.png "$R/docs/manual/images/"
ls "$P"/Temp/avmp_shots/*.png | xargs -n1 basename | sed 's/^/撮影: /'
