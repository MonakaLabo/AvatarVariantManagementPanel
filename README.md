# AVMP — Avatar Variant Management Panel

同じ VRChat アバターの「衣装違い」改変を、**共通 / 個別** の Parameter・Menu・FX の Layer に分けて一元管理するツールです。
定義はアセットにまとめ、ビルド時に [NDMF](https://github.com/bdunderscore/ndmf) + [Modular Avatar](https://modular-avatar.nadena.dev/) で非破壊に合成します。

> 開発中(v0.9)。

## マニュアル

使い方と仕組みは、マニュアルにまとめています。

**https://monakalabo.github.io/AvatarVariantManagementPanel/**

- [はじめに](https://monakalabo.github.io/AvatarVariantManagementPanel/GettingStarted.html) — AVMP の概要、できること
- [導入](https://monakalabo.github.io/AvatarVariantManagementPanel/Install.html) — 必要なもの、インストール、最初の設定
- [統合ウィザード](https://monakalabo.github.io/AvatarVariantManagementPanel/Integrate.html) — 今の改変から Module を作る
- [編集用 scene と履歴](https://monakalabo.github.io/AvatarVariantManagementPanel/EditScene.html) — 生成・再生成、ロールバック、バックアップ

Unity の AVMP ウィンドウの「?」ボタンからも、その画面の説明を開けます。

## 仕組み

- **Module**: 1 ギミック分の「Parameter + Animator の Layer + Menu + 付随 Prefab」の束
- **Avatar Family**: アバター 1 体分(同じアバターのパッケージの改変 1 まとまり)の定義。Base(アバター標準)、Menu Slot(Menu の差し込み口)、共通 Module、scene の一覧を持つ
- **AVMP Variant**: scene のアバターに付ける Component。「どの Family のどの scene か」だけを指す

共通 Module を直せば、全 scene を開かなくても、次のビルドから反映されます。

v0.9 から、各 scene をコピーした **編集用 scene**(`Assets/AVMPscenes/`)に、入っている Module の Prefab を置くようになりました。scene に見えている物が、そのままアップロードされる物になります。Parameter / Menu / FX の合成は今まで通りビルド時に行います。

## 導入

### ALCOM / VCC(推奨)

1. ALCOM / VCC の Packages → Add Repository に `https://monakalabo.github.io/vpm/index.json` を追加
2. プロジェクトの Manage Project から **AVMP** を追加

依存パッケージ(VRChat Avatars SDK / NDMF / Modular Avatar)は自動で入ります。

### unitypackage

[Releases](https://github.com/MonakaLabo/AvatarVariantManagementPanel/releases) から `AVMP-x.y.z.unitypackage` をダウンロードしてインポートします。NDMF と Modular Avatar は別途導入が必要です。

入れた後の設定は、マニュアルの [導入](https://monakalabo.github.io/AvatarVariantManagementPanel/Install.html#最初の設定) を見てください。

## 開発者向け

- 設計: [docs/Design.md](docs/Design.md)
- マニュアルの原稿: [docs/manual/](docs/manual/)(MkDocs Material で組み、`main` に push すると GitHub Pages に公開されます)

### リリース手順

`package.json` の version を上げてコミットし、同じ番号のタグ(`v0.1.0` など)を push すると、GitHub Actions が zip / unitypackage を Release に添付します。VPM リスティングは [MonakaLabo/vpm](https://github.com/MonakaLabo/vpm) が全パッケージの Release から生成します。

## ライセンス

MIT
