# 内部のデータ構造など

Avatar FamilyやModuleのアセットをInspectorで開いたときに表示される、各項目の説明です。

普段の操作は全てAVMPウィンドウから行えます。各項目の意味を確認したいときや、不具合の原因を調べるときに参照してください。

## 表の見方

「区分」の列は、その値がどのように書き込まれるのかを表しています。

- 手動：AVMPウィンドウや統合ウィザードなどで設定した内容です。Inspectorから変更することもできますが、AVMPウィンドウから変更することをおすすめします。
- 自動：AVMPが自動で書き込みます。手動で変更しないでください。

## Avatar Family

### Base

| 項目 | 区分 | 説明 |
|---|---|---|
|Base Mode|手動|Baseの使い方(Use Descriptorが「Descriptorのまま」、Override Descriptorが「Baseで差し替える」にあたる)|
|基準となるFX|手動|アバター標準を見分ける基準にするFX|
|Base Gesture / Action / Menu / Parameters|手動|FX以外の、アバターの土台になるもの|

→[基準となるFX](Base.md)

### Menu

| 項目 | 区分 | 説明 |
|---|---|---|
|Menu Slots|手動|Moduleの配置先として登録したMenu|
|Menu Orders|手動|Menu毎の並び順(別のMenuから移した項目や、追加したSub Menuも含む)|
|Menu Icons|手動|Menuの並びで項目に設定したアイコン|

→[Menuの配置と並び順](Menu.md)

### Module・scene

| 項目 | 区分 | 説明 |
|---|---|---|
|Modules|手動|ライブラリにあるModuleの一覧(どのsceneでも有効でないModuleも含む)|
|Common Modules|手動|共通Moduleの一覧|
|Variants|手動|sceneの一覧|
|History|自動|編集用sceneの履歴を保存しているアセット|

## scene

FamilyのVariantsに入っている、1つひとつのsceneの内容です。

### 設定

| 項目 | 区分 | 説明 |
|---|---|---|
|Id|自動|sceneを見分けるための内部のID(アバターに付けたAVMP Variantが参照しているため変更不可)|
|Display Name|手動|AVMPの中での表示名|
|Modules|手動|そのsceneの個別Module|
|Excluded Common|手動|そのsceneで無効にしている共通Module|
|Parameter Overrides|手動|そのsceneだけで上書きしているParameterの値(Default, Saved, Synced)|
|Scene Hint|手動|AVMPウィンドウから開くsceneファイル(編集用sceneを生成した後は、編集用sceneに変わる)|

### Blueprint ID

| 項目 | 区分 | 説明 |
|---|---|---|
|Known Blueprint Id|自動|最後に確認したBlueprint ID|
|Blueprint Checked At|自動|Blueprint IDを確認した日時(空欄の場合は未確認)|

→[Blueprint ID](BlueprintId.md)

### bit数の集計

| 項目 | 区分 | 説明 |
|---|---|---|
|Scene Descriptor Parameters|自動|アバターのDescriptorに設定されているParameters|
|Scene Parameters|自動|アバターに直接配置したModular AvatarのComponentが追加するParameter|
|Scene Parameters Read At|自動|上の2つを読み込んだ日時(空欄の場合は未確認)|
|Last Build Bits|自動|前回のビルドで実際に使用したbit数(-1の場合は未ビルド)|
|Last Build Counted Bits|自動|前回のビルドのときにAVMPが集計できたbit数|
|Last Build At|自動|前回のビルドの日時|

→[Synced Parameterのbit数](SyncedBits.md)

### 前回のビルドのMenu

| 項目 | 区分 | 説明 |
|---|---|---|
|Last Build Menus|自動|前回のビルドで出来上がったMenuの項目名(VRCFuryなどが追加した項目を、Menuの並びに表示するために使用)|
|Last Build Scene Menus|自動|前回のビルドを始めた時点の、アバターのMenuの項目名(既に削除した項目がMenuの並びに残らないようにするために使用)|

### 編集用scene

| 項目 | 区分 | 説明 |
|---|---|---|
|Original Scene|自動|編集用sceneを生成する前に使っていたscene(空欄の場合は未生成)|
|Generated At|自動|編集用sceneを最後に(再)生成した日時|
|Removed Records|自動|編集用sceneから除去したModuleの、除去する前の状態(もう一度有効にしたときに、この状態に戻す)|

→[編集用sceneと履歴](EditScene.md)

## Module

### 基本

| 項目 | 区分 | 説明 |
|---|---|---|
|Description / Tags|手動|説明とタグ(検索や絞り込みに使用)|
|Parameters|手動|追加するParameter(ビルド時にMA Parametersになる)|
|Layers|手動|合成するAnimator Controllerと、その合成先(ビルド時にMA Merge Animatorになる)|
|Menu Entries|手動|追加するMenuと、その配置先(ビルド時にMA Menu Installerになる)|
|Hide While Editing|手動|「編集中は隠す」の設定|

### Prefab

| 項目 | 区分 | 説明 |
|---|---|---|
|Prefab|手動|アバターに配置するPrefab|
|Prefab Object Name|手動|配置するときの名前(空欄の場合はPrefabの名前になる)|
|Prefab Parent Path|手動|配置する場所(空欄の場合はアバター直下になる)|
|Menu Retargets|自動|Prefabの中のMA Menu Installerの配置先(統合ウィザードが設定)|
|Avatar References|自動|Prefabの中から、アバター側のGameObjectなどを参照している箇所(別のsceneに配置したときに、同じ場所にあるものへ繋ぎ直す)|

FXのanimationは、動かす対象をGameObjectの名前と場所で探します。Prefab Object NameとPrefab Parent Pathは、元のsceneと同じ名前・場所に配置して、animationが動かなくなるのを防ぐためのものです。

### 子Module

| 項目 | 区分 | 説明 |
|---|---|---|
|Parent|自動|親のModule(空欄の場合は子Moduleではない)|
|Part Path|自動|親のPrefabの中での、対象のGameObjectの場所|
|Avatar Parts|自動|アバター本体の部分をまとめる親のModuleかどうか|
|Avatar Prefab|手動|アバター本体の部分をまとめる場合の、元のアバターのPrefab(参照のみで、配置はしない)|

→[子Module](Module.md#child)

### 状態のModule

アバター本体のBlendshapeやMaterialを全てのsceneに反映したときに作られる、特別な子Moduleです。GameObjectを非表示にするのではなく、値を書き込みます。無効にすると、Prefabの値に戻します。

| 項目 | 区分 | 説明 |
|---|---|---|
|State Only|自動|状態のModuleかどうか|
|Blend Shapes|手動|書き込むBlendshapeの値|
|Materials|手動|書き込むMaterial|

### 出し入れのトグル

| 項目 | 区分 | 説明 |
|---|---|---|
|Toggles|手動|衣装メニューウィザードで作ったトグル|
|Toggle Pack Mode|手動|排他グループの同期の方法(Bitsが「bit数を最小にする」、Intが「同期を安定させる」にあたる)|

→[衣装メニューウィザード](Menu.md#outfit-menu)

## 履歴

履歴のアセットの内容です。全てAVMPが自動で書き込みます。履歴を確認するときは、ここではなく履歴ウィンドウを使ってください。

### 履歴の1件

| 項目 | 説明 |
|---|---|
|At|日時|
|Kind|操作の種類(Generateが生成、Regenerateが再生成、Rollbackがロールバック、Restoreが復元)|
|Target At / Target Index|ロールバックや復元で、どの履歴に戻したのか|
|Summary|操作の要約|
|Settings|操作した後の、Moduleの有効化設定|
|Scenes|scene毎の操作の内容|

### scene毎の操作

| 項目 | 説明 |
|---|---|
|Variant Id / Scene Path|対象のscene|
|Placed / Removed|配置したModuleと、除去したModule|
|Instances|操作した後に、sceneに配置されていた全てのModuleの状態|
|Parts Hidden / Parts Shown|この操作で非表示にした子Moduleと、表示に戻した子Module|
|Hidden Parts|操作した後に、非表示になっていた全ての子Module|
|Non Module Paths|操作した後に、アバターにあったModuleではないGameObject|
|Non Module Added / Removed|前回の操作から追加・削除された、ModuleではないGameObject(ロールバックでは戻せないため、履歴ウィンドウで「ヒント」として表示)|

### 配置したModuleの状態

| 項目 | 説明 |
|---|---|
|Module / Module Name|対象のModuleと、記録したときの名前|
|Object Name / Parent Path / Sibling Index|GameObjectの名前、場所、並び順|
|Changes|sceneで加えた変更(位置やMaterialなど、Prefabからの変更点を1つずつ記録)|
|Hints|元に戻せない変更(手動で追加したGameObjectやComponentなど)の説明|
|Recorded At|記録した日時|
