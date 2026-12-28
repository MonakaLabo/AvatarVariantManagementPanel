# 用語とメイン画面

AVMPにおける用語と、AVMPウィンドウの見方・使い方です。

## 用語

### Family

同じアバターをベースにして作った改変をひと纏めにして呼ぶまとまりのことです。各Projectに1つが目安です。Avatar Familyアセットとして存在し、AVMPはこれを読み込んで動作します。
1つのFamilyに、複数のModuleとそれらを参照する複数のsceneが入ります。

### scene

これまでの改変におけるsceneと同じです。AVMPでは、同じアバターの衣装差分のような改変をsceneと呼んで区別します。各sceneのアバタールートにはAVMP VariantというComponentを追加し、どのFamilyのどのsceneなのかを表します。

### Module

ギミックや装飾品1つひとつの単位です。Module単体にPrefab, Parameter, FX, Menuが含まれます(Moduleの特性によってPrefab欠損やMenu欠損が発生する場合があります)。既存のAnimator Controllerやanimationをそのまま追加することでアセットをModule化することができます。

ビルド時にAVMPが自動でModular AvatarのComponentに変換し、アバターに合成します。

### ライブラリ

Familyが持っているModule一覧のことです。AVMPウィンドウでは右ペインにあたり、共通Moduleとscene別Moduleを要素として含みます。

### 共通部分・共通Module

共通部分とは、全てのsceneで有効になる「基準となるFX」とModule群です。

→[基準となるFX](Base.md)

共通Moduleはデフォルトで全てのsceneで有効になります。特定のsceneで無効化や位置調整をすることができます。他のsceneの共通部分に手を加えないまま、特定のsceneだけを変更することができます。

### scene別Module

ライブラリのModuleのうち、共通ModuleではないModule群のことです。scene毎に有効にすることができ、これを個別Moduleと呼びます。

### 有効・無効 (Module)

sceneにModuleを付け外しすることです。共通Moduleは全てのscene(新規作成したものを含む)にデフォルトで有効です。個別で無効にすることもできます。

AVMPウィンドウのライブラリでは、共通Moduleで有効なものは橙色で、scene別Moduleで有効なものは青色で表示されます。

### 編集用scene

AVMPが`Assets/AVMPscenes/`に生成する、手動作業用のsceneファイルです。
sceneに対して有効なModuleのPrefabが配置された状態になっているので、sceneを普段の改変作業と同じ感覚で操作できます。

> [!IMPORTANT]
> これまでの改変作業で使用していたsceneはそのまま残りますが、以降は使用しません。

## メイン画面の見方

AVMPウィンドウのメイン画面は左右の2ペインに分かれています。
左ペインにはsceneのカードが、右ペインにはModuleのカードが(共通・scene別を分離して)並んでいます。

### 左ペイン：sceneカード

- bit数：Synced Parameterのbit数です。最低xxbitsや推定xxbitsのように表示します。256bitsを超過すると検証でエラーを表示します。

    →[Synced Parameterのbit数](SyncedBits.md)

    ここで「うち個別」は、そのsceneの個別Moduleと、sceneに直接配置したものなどによるbit数です。

- Blueprint ID：1回以上アップロード済みのアバターに割り当てられるBlueprint IDです。他のsceneのBlueprint IDと重複している場合、赤く表示されます。Blueprint IDが重複しているアバターは同一アバターと見做され、最新のアップロードで上書きされます。

- 編集用scene：最終生成日を表示します。未生成の場合は「編集用scene: 未生成」と表示されます。sceneの状態とModuleの有効化設定が食い違っている場合は表示します。

![sceneカード](images/card_scene.webp)

### 右ペイン：Moduleカード

- prefab：そのModuleの本体となるPrefabです。編集用scene生成時にAVMPが自動で追加します。

> [!NOTE]
> アバターにデフォルトで搭載されている衣装の出し入れや表情セットの変更などはPrefabとしては扱われず、Prefab欠損Moduleとなります。
> 手動でPrefab欠損Moduleを作成するのは、主にメニューを追加する場合や既存物のanimationなどを追加する場合です。

- parameter：そのModuleが占有するbit数です。Syncedの値がsceneカードのbit数に加算されます。
- menu：そのModuleがMenuを生成するとき、そのMenuが配置される親Menuの場所です。メニューの最上位層に生成されるときはルートと、メニューが生成されないときはunavailableと表示されます。
- FX：そのModuleがcontroller FXに生成するLayerの数です。
- 参照先一覧：そのModuleを参照しているsceneです。括弧で表示されている数字はその総数、▶をクリックするとその一覧が表示されます。

![Moduleカード](images/card_module.webp)