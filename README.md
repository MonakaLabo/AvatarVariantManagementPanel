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

## 使い方(v0.7)

1. Project ウィンドウで Create → AVMP → **Avatar Family** を作成し、ダブルクリック(または Tools → AVMP → Panel)で AVMP ウィンドウを開く
2. 「sceneの追加・共通Moduleの編集」タブ
   - scene(衣装ごとのシーン)を追加し、「付ける」でシーンのアバターに **AVMP Variant** を付けて保存
   - 共通 Module を作成し、Parameter / Menu / Layer / Prefab タブで中身を編集(全 scene に適用)
   - Menu タブでは Menu Slot(メニューの差し込み口)も編集できる(今までの Family のインスペクターでも可)
   - 「Blueprint ID をまとめて確認」で、各 scene のアバターの Blueprint ID を読む(scene を複製して ID が重複していないかの確認)
3. 「管理画面」タブ
   - 中央の scene カードで、個別 Module・共通除外・値の上書きの件数、同期 bit 数(256 超で赤)、Blueprint ID(重複で赤)を確認
   - scene カードを右クリックすると、その scene の上書きの一括解除、Blueprint ID の確認、Blueprint ID を外す(新しいアバターとしてアップロードし直す)ができる
   - scene を選ぶと、左ペインでその scene だけの値(Default / Saved / Sync)を上書きできる。上書きしたセルはオレンジ、右クリックで解除。見出しのチェックで共通 Module を除外
   - 右ペインで、その scene の個別 Module のパラメータを編集・新規作成。複数の scene で使っている Module は、既定でその scene だけの値を編集する(「定義を編集」をオンにすると全 scene に影響する定義値を編集)
   - Prefab タブでは、Module ごとにビルド時に生成する Prefab・生成名・置き場所(例: `Armature/Hips`)を設定する
   - Menu タブでは、Module のメニューを入れる先(Slot、またはサブメニューの名前のパス)を設定する。scene を選ぶと、その scene のメニュー構成と各階層の項目数(8 個超で赤)が出る
   - Layer タブでは、Module が合成する Animator Controller を設定し、中のレイヤーと animation を確認する。選んだ scene が開いていれば、animation が動かすオブジェクトがアバターにあるか確認する(無ければ ⚠)
4. 既存の改変から移行するときは、scene を2つ以上追加して **統合開始** を押す。統合ウィンドウは「準備 → 結果の確認 → 移すものを選ぶ → 適用」の順に案内する。各 scene のアバターを調べ、同じ中身のギミック(パラメータ・FXレイヤー・メニュー項目のまとまり、MA 対応 Prefab)を照合して、Base / 共通 / 一部共通 / 個別 に分類した提案を表示する。
   - **Base Fx** は、どこまでを「素体」としてアバターに残すかの基準。Base Fx にあるレイヤー(表情・耳など)はアバターに残り、ないもの(衣装の切替や追加したギミック)は Module になる。素体のパッケージに衣装の切替を含まない改変ベース用の FX(着せ替え用・Kisekae など)があればそれを選ぶ。ウィザードの準備ステップで候補を自動で探して勧める。
   - 移す候補にチェックを付けて **適用** を押すと、Module を作って Family に登録し、各 scene のアバターから取り除く。元の FX・メニュー・パラメータは書き換えず、取り除いたコピーに差し替える。作ったアセットは Family のフォルダの `Integrated_<日時>/` に入る。
   - scene は保存しないので、確認してから保存する。Undo 1回で元に戻せる。
   - シーン内の別オブジェクトと直接参照し合っているギミック(PhysBone のボーン指定など)は、Prefab にすると参照が切れるので移せない(シーンに残る)。
5. Play またはアップロードで合成される(Base は、今は Family のインスペクターで設定)
## リリース手順(開発者向け)

`package.json` の version を上げてコミットし、同じ番号のタグ(`v0.1.0` など)を push すると、GitHub Actions が zip / unitypackage を Release に添付します。VPM リスティングは [MonakaLabo/vpm](https://github.com/MonakaLabo/vpm) が全パッケージの Release から生成します。

## ライセンス

MIT
