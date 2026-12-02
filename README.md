# AVMP — Avatar Variant Management Panel

同じVRChatアバターの「衣装違い」改変を、**共通 / 個別** のパラメータ・メニュー・FXレイヤーに分けて一元管理するツールです。
定義はアセットにまとめ、ビルド時に [NDMF](https://github.com/bdunderscore/ndmf) + [Modular Avatar](https://modular-avatar.nadena.dev/) で非破壊に合成します。

> 開発中(v0.1)。設計は [docs/Design.md](docs/Design.md) を参照。

## 仕組み

- **Module**: 1ギミック分の「パラメータ + アニメーターレイヤー + メニュー + 付随Prefab」の束
- **Avatar Family**: 素体1体分の定義。Base(素体標準)、Menu Slot(メニューの差し込み口)、共通Module、バリアント(衣装)一覧を持つ
- **AVMP Variant**: シーンのアバターに付けるコンポーネント。「どの Family のどのバリアントか」だけを指す

共通Moduleを直せば、全バリアントのシーンを開かずに次のビルドから反映されます。

## 導入

### ALCOM / VCC(推奨)

1. ALCOM / VCC の Packages → Add Repository に `https://monakalabo.github.io/vpm/index.json` を追加
2. プロジェクトの Manage Project から **AVMP** を追加

依存パッケージ(VRChat Avatars SDK / NDMF / Modular Avatar)は自動で入ります。

### unitypackage

[Releases](https://github.com/MonakaLabo/AvatarVariantManagementPanel/releases) から `AVMP-x.y.z.unitypackage` をダウンロードしてインポートします。NDMF と Modular Avatar は別途導入が必要です。

## 使い方(v0.1)

1. Project ウィンドウで Create → AVMP → **Avatar Family** を作成
2. Menu Slot を登録(例: `root` = ルートメニュー、`outfit` = 衣装トグル用サブメニュー)
3. Create → AVMP → **Module** を作り、パラメータ・FX controller・メニューを登録
4. Family の Common Modules / 各 Variant の Modules に追加
5. 各シーンのアバタールートに **AVMP Variant** を付け、Family とバリアントを選択
6. Play またはアップロードで合成される。Family のインスペクターで同期ビット数と検証結果を確認できる

## リリース手順(開発者向け)

`package.json` の version を上げてコミットし、同じ番号のタグ(`v0.1.0` など)を push すると、GitHub Actions が zip / unitypackage を Release に添付します。VPM リスティングは [MonakaLabo/vpm](https://github.com/MonakaLabo/vpm) が全パッケージの Release から生成します。

## ライセンス

MIT
