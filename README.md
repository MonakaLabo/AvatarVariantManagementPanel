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

## 使い方(v0.2)

1. Project ウィンドウで Create → AVMP → **Avatar Family** を作成し、ダブルクリック(または Tools → AVMP → Panel)で AVMP ウィンドウを開く
2. 「sceneの追加・共通Moduleの編集」タブ
   - scene(衣装ごとのシーン)を追加し、「付ける」でシーンのアバターに **AVMP Variant** を付けて保存
   - 共通 Module を作成し、パラメータを編集(全 scene に適用)。Menu / Layer / Prefab は暫定でアセットの項目をそのまま編集
3. 「管理画面」タブ
   - 中央の scene カードで、共通除外の件数・個別 Module の件数・同期 bit 数(256 超で赤)を確認
   - scene を選ぶと、左ペインでその scene だけの値(Default / Saved / Sync)を上書きできる。上書きしたセルはオレンジ、右クリックで解除。見出しのチェックで共通 Module を除外
   - 右ペインで、その scene の個別 Module のパラメータを編集・新規作成
4. 既存の改変から移行するときは、scene を2つ以上追加して **統合開始** を押す。各 scene のアバターを調べ、同じ中身のギミック(パラメータ・FXレイヤー・メニュー項目のまとまり、MA 対応 Prefab)を照合して、Base / 共通 / 一部共通 / 個別 に分類した提案を表示する(今は表示のみ。適用は v0.5 予定)
5. Play またはアップロードで合成される(Menu Slot や Base は、今は Family のインスペクターで設定)
## リリース手順(開発者向け)

`package.json` の version を上げてコミットし、同じ番号のタグ(`v0.1.0` など)を push すると、GitHub Actions が zip / unitypackage を Release に添付します。VPM リスティングは [MonakaLabo/vpm](https://github.com/MonakaLabo/vpm) が全パッケージの Release から生成します。

## ライセンス

MIT
