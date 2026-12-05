# はじめに

AVMP(Avatar Variant Management Panel)は、同じアバターから作った衣装違いなどの改変を、まとめて管理するツールです。

## AVMP でできること

衣装違いの改変を scene 毎に作っていると、こんなことが起きがちです。

- 全衣装に入れているギミックを直したいのに、scene を 1 つずつ開いて同じ作業をすることになる
- scene 毎に Parameter や Menu が少しずつずれていって、どれが正しいのか分からなくなる
- scene を複製したら Blueprint ID まで同じになっていて、別の衣装を上書きしてしまう

AVMP では、ギミックを **Module** という単位にまとめて、「全 scene に入れるもの(共通)」と「その scene だけに入れるもの(個別)」に分けて管理します。
共通の Module を直せば、全 scene に次のビルドから反映されます。

合成はビルド時に Modular Avatar(NDMF)で行うので、元の FX や Menu のアセットは書き換えません(非破壊)。

言葉の意味は [用語とメイン画面](Terms.md) にまとめています。

## 必要なもの

- Unity 2022.3
- VRChat Avatars SDK 3.7.0 以上
- NDMF 1.5.0 以上
- Modular Avatar 1.10.0 以上

導入方法は、公開時にここに書きます。

## 最初の設定

### 1. Avatar Family を作る

Project ウィンドウで Create → AVMP → **Avatar Family** を作ります。
同じアバター(同じアバターのパッケージ)の改変 1 まとまりにつき、1 つ作ります。

作った Family をダブルクリックすると(または Tools → AVMP → Panel)、AVMP ウィンドウが開きます。

### 2. scene を追加する

AVMP ウィンドウの左下の欄に、改変した scene のファイルを入れて追加します。衣装の数だけ追加します。

追加したら、scene のカードをダブルクリックして詳細ウィンドウを開き、「AVMP Variant を付ける」を押します。
scene のアバターに AVMP Variant の Component が付きます。scene を保存してください。

### 3. Module を用意する

ここからは、今の状態で 2 通りに分かれます。

- **すでに scene 毎に改変してある**(ほとんどの人はこちら): 右側のツールバーの「統合…」を押して、統合ウィザードで今の改変から Module を作ります。
  → [統合ウィザード](Integrate.md)
- **これから改変する**: 「+ Module」で Module を作り、Prefab・Parameter・FX・Menu を設定します。

### 4. Module を適用する

左で共通部分か scene を選び、右の Module のカードをクリックして適用・不適用を切り替えます。
カードの色の意味は [用語とメイン画面](Terms.md#右のカードの色) にあります。

### 5. 編集用 scene を作る(おすすめ)

左下の「編集用 scene を生成…」で、適用している Module の Prefab が配置された作業用の scene を作れます。
scene に見えている物が、そのままアップロードされる物になるので、確認しやすくなります。
→ [編集用 scene と履歴](EditScene.md)

### 6. アップロードする

いつも通り VRChat SDK からアップロードします(編集用 scene を作ったなら、編集用 scene を開いて)。
ビルド時に、AVMP が Module を合成します。Play モード(Gesture Manager など)でも同じように合成されます。

## 困ったとき

AVMP ウィンドウの下に、検証の結果(エラー・警告)が出ます。設定のずれや、bit 数の超過、Blueprint ID の重複などを知らせます。
