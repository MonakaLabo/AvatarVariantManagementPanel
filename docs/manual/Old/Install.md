# 導入

AVMP をプロジェクトに入れて、使い始めるまでの手順です。
AVMP で何ができるかは [はじめに](GettingStarted.md) にあります。

## 必要なもの

- Unity 2022.3
- VRChat Avatars SDK 3.7.0 以上
- NDMF 1.5.0 以上
- Modular Avatar 1.10.0 以上

## インストール

### ALCOM / VCC(おすすめ)

1. ALCOM / VCC の Packages → Add Repository に `https://monakalabo.github.io/vpm/index.json` を追加します。
2. プロジェクトの Manage Project から **AVMP** を追加します。

依存パッケージ(VRChat Avatars SDK / NDMF / Modular Avatar)は自動で入ります。

### unitypackage

[Releases](https://github.com/MonakaLabo/AvatarVariantManagementPanel/releases) から `AVMP-x.y.z.unitypackage` をダウンロードしてインポートします。
NDMF と Modular Avatar は別に導入してください。

## 最初の設定

### 1. Avatar Family を作る

Project ウィンドウで Create → MonakaLabo → AVMP → **Avatar Family** を作ります。
同じアバター(同じアバターのパッケージ)の改変 1 まとまりにつき、1 つ作ります。

作った Family をダブルクリックすると(または Tools → MonakaLabo → AVMP → Panel)、AVMP ウィンドウが開きます。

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

