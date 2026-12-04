# メニューの並び順(v0.10 案)

## 結論
- 同じメニュー(例: Gimicks)に複数の Module が項目を入れるとき、その並び順を AVMP で決められるようにする。
- 並べる単位は **Module**(1 つの Module が入れる項目はまとめて動く)。Module ではない項目(メニューのアセットにもとからある項目、scene に直接置いた MA、VRCFury が足す項目)も、名前で並べられるようにする。
- 並び順は **ビルドの最後**(NDMF・Modular Avatar・VRCFury がすべて終わった後)に、出来上がったメニューを並べ替えて当てる。どのツールが足した項目でも並べられる。

## きっかけ(2026-12-04)
- Snz の編集用 scene を別アバターとしてアップロードし、いつものアバターと比べた。サイズ・ポリゴン・PhysBone などはすべて一致したが、Gimicks の並びだけが違った。
  - いつもの: ♂♀ / PIXEL PULSE / NadeSystem / type_N / RKS / RKSActivator / クイック足固定 / MMD
  - AVMP: MMD-mode / type-N / PIXEL PULSE / ♂♀ / クイック足固定 / RealKissSystem / RKSActivator / NadeSystem
- 原因: MA の Menu Installer は、ヒエラルキーの順に項目を入れる。編集用 scene では Module のインスタンスの位置・順番が元の scene と違い、AVMP がビルドで足す Menu Installer はアバター直下の最後に並ぶ。MMD は scene に直接置いた MA なので先頭に来る。

## 今のメニューの入り方
| 入り方 | 例 | 並びを決めるもの |
| --- | --- | --- |
| Module のメニュー(Slot / 階層の名前) | AVMP がビルドで足す MA Menu Installer | アバター直下の `AVMP_<Module>` の順(共通 → scene) |
| Module の Prefab の中の MA Menu Installer | VenusAndMars、RealKissSystem など(入れ先は AVMP が付け替える) | インスタンスのヒエラルキーの位置 |
| scene に直接置いた MA | MMD-mode | ヒエラルキーの位置 |
| メニューのアセットにもとからある項目 | Gimicks のアセットの controls | 一番前 |
| VRCFury | Toggle の menu path など | VRCFury の処理の順(MA の後) |

ヒエラルキーを動かして順番を作るのは、ボーンのパスやアニメーションのパスを壊すので避ける。

## 仕組み

### データ
- Family に `menuOrders`(メニューごとの並び)を持つ。
  - 対象のメニュー: Slot の id、または階層の名前(例: `Gimicks`。ルートは空)。今の Module のメニューの指定と同じ書き方。
  - 並び: 項目のリスト。1 項目は **Module(アセットの参照)** か、Module ではない項目の **名前**(例: `MMD-mode`)。
- 並びは Family で 1 つ(案 A。下の「決めること 1」)。scene では、その scene に入っているものだけを、この順で出す。

### どの項目がどの Module のものか
- Module ごとに、そのメニューに入れる項目の名前を調べる(Module のメニューのアセットの controls、Prefab の中の MA Menu Installer が入れるメニュー / MA Menu Item)。カードの「menu」欄で既に入れ先を調べているので、それを広げる。
- Module ではない項目は、scene を開いたときに読む(メニューのアセットの項目、scene に直接置いた MA の項目)。VRCFury が足す項目は、ビルドの最後に出来上がったメニューを読んで覚える(bit 数の実測と同じ)。

### ビルドで当てる
- ビルドの最後(VRChat SDK の前処理、bit 数の実測と同じ所)で、対象のメニューを出来上がったメニューの中から階層の名前で探し、項目を並べ替える。
  - 並びにある物は、その順(Module の項目はまとめて、Module の中の順はそのまま)。
  - 並びにない物(新しく足した項目など)は、今の位置の近くに残す(並びにある物の後ろにまとめる)。
  - 8 個を超えて MA が「次へ」のページに分けている場合: ページをつないでから並べ、同じ形に分け直す(作りながら確かめる)。
- Play モード(Gesture Manager など)でも同じ順に見えるよう、NDMF の最後(MA の後)でも同じ並べ替えをする(VRCFury の項目はそこではまだない)。

### 画面
- 共通部分の詳細・scene の詳細の「メニュー構成」に、メニューごとの並びを出し、≡ をドラッグして並べ替える。
  - 色: オレンジ = 共通の Module、青 = その scene の Module、灰色 = Module ではない項目。各行に、その Module が入れる項目の名前を小さく出す。
  - scene の詳細では、その scene に入っているものだけを出す。動かすと Family の並び(1 つ)の中で動く。
  - Undo 可。並べ替えは再生成不要(ビルドで当てるため)。
- 並びを決めていないメニューは今まで通り(ヒエラルキーの順)。「元の scene の順で並べる」ボタンで、元の scene(または前回のビルド)の並びを読み込んで初期値にできる。

## 決まったこと(2026-12-04)
- 並びは Family で 1 つ(案 A)。
- ページ分け(8 個超)の並べ替えも最初の版に入れる。
- Module ではない項目(MMD-mode、VRCFury の項目など)も並べる(名前で覚える)。
- ほかのメニューの項目を AVMP で移せるようにする(例: VRCFury の SPS をルートから Gimicks へ)。

## 作ったもの(2026-12-04)
- データ: `AvatarFamily.menuOrders`(`AvmpMenuOrder` = 階層 + 項目のリスト。項目は Module か、名前。`moveFrom` + `fromPath` なら別のメニューから移す)。scene ごとに `lastBuildMenus`(前回のビルドで見えたメニュー、ルートから 2 階層まで)。
- 当てる所: NDMF の Optimizing(MA と VRCFury の後。VRCFury のメインの処理は callbackOrder -10000 で、Optimizing より先に終わる)。SDK の前処理ではなくここにしたのは、NDMF のアセット保存(`AssetSaver`)が使えるため。ユーザーのメニューのアセットは複製してから書き換える。
- 並べる前のメニューを `lastBuildMenus` に記録する。画面の「Module ではない項目」と「+ 移す…」の候補は、これと、開いている scene のメニュー(Descriptor のメニュー + scene に直接置いた MA Menu Installer。Module のインスタンスの中は除く)から出す。scene が開いていればビルドしなくても出る。VRCFury の項目だけは一度ビルドが要る。
- ページ分け: ページ(MA の「More」、VRCFury の「Next」)をつないでから並べ、7 個 + 「次へ」で分け直す。「次へ」の名前とアイコンは元のものを使う。
- 画面: 共通部分・scene の詳細の「メニューの並び」。≡ をドラッグして動かす、「+ 移す…」、「並びを消す」、移した行の ×。Undo 可。
- 「元の scene の順で並べる」ボタンは作っていない(初めて動かした時点の順がそのまま並びになる)。

## 決めること(当初)
1. 並びの持ち方
   - A(推し): Family で 1 つ。scene はその中の自分の分だけを見る。共通で決めた順に、scene の Module を差し込む形になる。scene ごとに順番が食い違わない。
   - B: scene ごとに別々の並び(共通の項目も scene ごとに動かせる)。自由だが、scene が増えると揃えるのが大変。
2. Module ではない項目(MMD-mode、VRCFury の項目など)も並べるか
   - 推し: 並べる(名前で覚える)。並べないと、それらは Module の前か後ろに固まる。
3. ページ分け(8 個超)のあるメニューの並べ替えを、最初の版に入れるか。

## 進め方(案)
1. データ(`menuOrders`)と、Module → 項目の名前の対応。テスト。
2. ビルドの最後の並べ替え(SDK の前処理と NDMF の最後)。テスト。
3. 画面(共通部分・scene の詳細)。「元の scene の順で並べる」。
4. Salt で、いつものアバターと同じ順になるか確かめる(Gimicks)。
5. ドキュメント。
