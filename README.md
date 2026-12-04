# AVMP — Avatar Variant Management Panel

同じVRChatアバターの「衣装違い」改変を、**共通 / 個別** のパラメータ・メニュー・FXレイヤーに分けて一元管理するツールです。
定義はアセットにまとめ、ビルド時に [NDMF](https://github.com/bdunderscore/ndmf) + [Modular Avatar](https://modular-avatar.nadena.dev/) で非破壊に合成します。

> 開発中(v0.9)。設計は [docs/Design.md](docs/Design.md) を参照。

## 仕組み

- **Module**: 1ギミック分の「パラメータ + アニメーターレイヤー + メニュー + 付随Prefab」の束
- **Avatar Family**: 素体1体分の定義。Base(素体標準)、Menu Slot(メニューの差し込み口)、共通Module、バリアント(衣装)一覧を持つ
- **AVMP Variant**: シーンのアバターに付けるコンポーネント。「どの Family のどのバリアントか」だけを指す

共通Moduleを直せば、全バリアントのシーンを開かずに次のビルドから反映されます。

v0.9 から、各 scene をコピーした **編集用 scene**(`Assets/AVMPscenes/`)に、入っている Module の Prefab を置くようになりました。scene に見えている物が、そのままアップロードされる物になります。Parameter / Menu / FX の合成は今まで通りビルド時に行います。

## 導入

### ALCOM / VCC(推奨)

1. ALCOM / VCC の Packages → Add Repository に `https://monakalabo.github.io/vpm/index.json` を追加
2. プロジェクトの Manage Project から **AVMP** を追加

依存パッケージ(VRChat Avatars SDK / NDMF / Modular Avatar)は自動で入ります。

### unitypackage

[Releases](https://github.com/MonakaLabo/AvatarVariantManagementPanel/releases) から `AVMP-x.y.z.unitypackage` をダウンロードしてインポートします。NDMF と Modular Avatar は別途導入が必要です。

## 使い方(v0.9)

1. Project ウィンドウで Create → AVMP → **Avatar Family** を作成し、ダブルクリック(または Tools → AVMP → Panel)で AVMP ウィンドウを開く
2. 左ペイン: 一番上に「**共通部分**」のカード、水平線の下に scene のカード
   - 左下の「+ scene」に scene ファイルを入れて追加する。scene のカードをダブルクリックし、「AVMP Variant を付ける」でシーンのアバターに付けて保存
   - カードには同期 bit 数(256 超で赤。scene は「うち個別」も)と Blueprint ID(重複で赤)が出る
   - scene の bit 数は目安。まだビルドしていなければ「最低」(AVMP が数えた分。VRCFury などがビルドで足す分は入らない)。一度ビルド(アップロード / Build & Test)すると実際の bit 数を記録し、数えきれなかった分を足して「推定」になる
   - scene のカードを右クリックすると、編集用 scene を開く、履歴、上書きの一括解除、Blueprint ID の確認、Blueprint ID を外す(新しいアバターとしてアップロードし直す)ができる
3. 右ペイン: **Module** のカード(Prefab・パラメータ・FX レイヤー・メニューのまとまり)
   - 左で選んだカードに入れる Module を、クリックで切り替える。オレンジ = 共通部分から入る、青 = その scene だけに入れる、灰色 = 入れない
   - 「共通 Module」「scene 別 Module」の見出しで折りたためる
   - 上のツールバーで検索(名前・説明・タグ)、並べ替え(名前 / bits / 参照数 / 入っている順)、絞り込み(入っている / いない、Prefab・Menu・FX あり、タグ)
   - 「+ Module」で新しく作る、または既存の Module アセットを追加(右ペインへのドラッグでも可)
4. カードをダブルクリックすると、詳細ウィンドウが開く(いつも1つだけ。別のカードを開くと中身が切り替わる。Esc で閉じる)
   - **Module**: 名前・説明・タグ、Prefab(生成名・置き場所)、パラメータ、FX レイヤー(選んだ scene が開いていれば animation のパスを確認)、メニューの入れ先。全 scene に適用
   - **共通部分**: Base(Descriptor のまま / Base で差し替える)、Menu Slot(メニューの差し込み口)
   - **scene**: 表示名・scene、Blueprint ID、その scene だけの値(Default / Saved / Sync の上書き。オレンジ、右クリックで解除)、scene 側のパラメータ、メニュー構成(各階層の項目数。8 個超で赤)
   - **メニューの並び**(共通部分・scene の詳細の下): 同じメニューに複数の Module が入るとき、≡ をドラッグして順番を決める(Family で 1 つ。ビルドで当てるので再生成は要らない)。「+ 移す…」で、ほかのメニューの項目(VRCFury の SPS など)をこのメニューに移せる。Module ではない項目と移す候補は、scene が開いていれば出る(VRCFury が足す項目は、一度ビルド(Build & Test など)すると出てくる)
5. 既存の改変から移行するときは、scene を2つ以上追加して右ペインの **統合…** を押す。統合ウィンドウは「準備 → 結果の確認 → 移すものを選ぶ → 適用」の順に案内する。各 scene のアバターを調べ、同じ中身のギミック(パラメータ・FXレイヤー・メニュー項目のまとまり、MA 対応 Prefab)を照合して、Base / 共通 / 一部共通 / 個別 に分類した提案を表示する。
   - **Base Fx** は、どこまでを「素体」としてアバターに残すかの基準。Base Fx にあるレイヤー(表情・耳など)はアバターに残り、ないもの(衣装の切替や追加したギミック)は Module になる。素体のパッケージに衣装の切替を含まない改変ベース用の FX(着せ替え用・Kisekae など)があればそれを選ぶ。ウィザードの準備ステップで候補を自動で探して勧める。
   - 移す候補にチェックを付けて **適用** を押すと、Module を作って Family に登録し、各 scene のアバターから取り除く。元の FX・メニュー・パラメータは書き換えず、取り除いたコピーに差し替える。作ったアセットは Family のフォルダの `Integrated_<日時>/` に入る。
   - scene は保存しないので、確認してから保存する。Undo 1回で元に戻せる。
   - シーン内の別オブジェクトと直接参照し合っているギミック(PhysBone のボーン指定など)は、Prefab にすると参照が切れるので移せない(シーンに残る)。
6. 左下の **編集用 scene を生成…** で、各 scene を `Assets/AVMPscenes/` にコピーし、入っている Module の Prefab を置く(確認 → 結果のウィザード)。以後は編集用 scene を開いて作業する(元の scene は残るが使わない。開くと警告が出る)
   - Module の入れ外しを変えたら **再生成…**。作り直さず差分だけを反映する: 入った Module は置き、外れた Module は取り除く(位置・マテリアルなどの変更は記録して、また入れたときに戻す)。Module ではない物には触らない
   - 再生成が必要な scene のカードには「⟳ 再生成が必要です」が出る。検証も、残った・重複した・足りないインスタンスを警告する
   - 置いた Module は手で動かしてよい(Prefab のオーバーライドとして scene に残る)。Prefab 本体の変更は自動で反映されるので、再生成は不要
7. **履歴…** で、生成・再生成・ロールバックの記録を時系列で見られる。件を開くと中身と「この時点に戻すと」が出て、**この時点に戻す…** で入れ外しの設定と Module のインスタンス(置く・取り除く・位置などの変更)を戻せる
   - 戻す前に、今の scene を zip でバックアップするか聞く(`Assets/AVMPscenes/backup/{scene 名}_rollback_{日時}.zip`)。バックアップは履歴ウィンドウの下から戻せる
   - 戻さないもの: Module の中身(Prefab 本体・FX・メニュー。全 scene で共有のため)、Module ではない物への手作業(名前の増減をヒントとして残す)
8. Play またはアップロードで合成される(編集用 scene を開いてアップロードする)

## リリース手順(開発者向け)

`package.json` の version を上げてコミットし、同じ番号のタグ(`v0.1.0` など)を push すると、GitHub Actions が zip / unitypackage を Release に添付します。VPM リスティングは [MonakaLabo/vpm](https://github.com/MonakaLabo/vpm) が全パッケージの Release から生成します。

## ライセンス

MIT
