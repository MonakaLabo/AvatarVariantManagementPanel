# 統合ウィザード

統合ウィザードは、既にscene毎に改変されているアバターをAVMPの管理に移行するための初期設定を対話形式で支援するツールです。各sceneのアバターを調べて、今の状態を再現できるModule群とsceneを提案し、適用します。

## そのまえに

AVMPが管理できるのは、図に示したような構造を持つ一連のsceneファイル群です。

![AVMPの支援対象ペルソナ図](images/persona.webp){.diagram}

要は、scene毎に別々の改変を入れて作業するような方法を取っている改変用Projectが対象である、ということです。あなたのProjectはこの様式ですか？この様式に準じていれば、概ね問題なくAVMPの管理に移行できます。

AVMPウィンドウの右上「統合…」をクリックしてください。

<a id="step1"></a>

## ステップ1：準備

統合の対象とするsceneと基準となるFXを追加し、スキャンを行います。

### 基準となるFXとは

改変済みのアバターから元のアバターに入っていたものを探索するための基準です。基準となるFXに入っているLayer(例として、表情やAFKモーションなど)は、アバター標準としてアバターにそのまま残します。逆に、基準となるFXに入っていないもの(改変時に作成した衣装の切替や、追加したギミックなど)は、Moduleとして登録します。全sceneに同一の内容が含まれるものは共通Moduleに、そうでないものは入っているsceneにのみ有効にする個別Moduleになります。

### 基準となるFXの選び方

アバターのパッケージ(Unityにimportしたフォルダ)に、衣装の切替を含まない改変向けのアバターに参照されるFX(`FX_kisekae`とか`FX_kaihen`のような名前であることが多いです)を選択してください。

> [!IMPORTANT]
> 衣装の切替を含むFXを選択すると、その衣装もアバター標準として登録されてしまい、scene毎の衣装の差分をModuleで管理しにくくなってしまいます。
> また、アバター標準のcontrollerを複製して改変したようなFXを選択しないようにしてください。その改変内容もアバター標準として登録されてしまいます。
>
> ![基準となるFXの選び方に関する注意点](images/baseFX.webp){.diagram}

ウィザードは、アバターのパッケージからFXを探索して、それを基準となるFXの候補として挙げます。各候補には、どのPrefabに紐付いているFXか、改変で使用中のPrefabに紐付いているものか(その場合、改変されたFXである可能性があります)、sceneのFXと一致するLayerの割合が表示されます。それらを基に、どのFXを使用するかを判断し選択してください。

基準となるFXを指定しなくても統合は進めることができます。この場合、元のアバターのPrefabのFXを基準にして統合が進行しますが、もしこのFXが改変済みのものとか衣装の切替を含むものだった場合、正しい判定ができません。
また、元のアバターのPrefabと紐付いているFXがsceneのアバターとも紐付いている場合、判定を中止します(そのFXが改変済みである可能性があるためです)。このFXが改変済みでないことが分かっている場合、ステップ2のスキャン結果の画面に表示されるボタンからこのFXを基準として再スキャンすることができます。

選択した基準となるFXはFamilyに保存されます。

<a id="step2"></a>

## ステップ2：結果の確認

AVMPが発見したギミックなどを表示します。

### 1つのModuleと見做す基準

Modular AvatarのComponentが付いているPrefabは、アバターの中のどこに置かれていても、Prefab毎に1つのModuleと見做します。この中にMA Merge Armatureを含む場合、これを衣装と見做して階層構造のModuleとします。衣装のPrefabの直下にある、メッシュを持つGameObject(Armatureを除く)を子Moduleとして提案します。子Moduleはステップ3で個別にチェックを外せます。

→[Module](Module.md)

アバターのFX, Menu, Parametersについて、同一名のParameterを共有している繋がりを辿り、それを1つのギミックとして判定し、Moduleとして扱います。
ただし、VRChat組み込みのParameter(`GestureLeft`のような、読み取り専用の変数)はこの判定に用いません。

![Parameterに基づくギミック判定](images/gimmickbasedparameters.webp){.diagram}

アバター直下にある、Prefab化されていないGameObjectにModular AvatarのComponentが含まれている場合、そのGameObjectを1つのModuleとして扱います。適用時に、このGameObjectを新しいPrefabとして保存します。

ギミックについては、変数名のみではなくFX内のanimation対象のGameObjectなども判定材料に含めています。

### 分類

| 分類 | 条件 | 移行先 |
|---|---|---|
|そのまま残すもの|基準となるFXに同一Layerがある|アバター標準とする|
|共通Module|全sceneに同一の内容が含まれる|全scene共通のModuleとする|
|複数のsceneで共有|2つ以上のsceneに同一の内容が含まれる|それらのscene間で共有するModuleとする|
|scene専用|1つのsceneにのみ存在する|そのsceneの個別Moduleとする|
|移行できないもの|後述|sceneにそのまま残す|
|対象外|VRCFuryなど、Modular Avatar以外のツールのComponent|sceneにそのまま残す|

### 確認が必要なもの

- 内容の違う同名のModule：同名で内容の違うPrefabまたはGameObjectがあります。これらはそれぞれ別のModuleとして扱われます。その差分(Parameterの有無・変数型、Layerの有無、animationの対象、Menuの項目)が表示されます。
- 一部のsceneで削除済み：基準となるFXにあるLayerが、一部のsceneで削除されています。基準となるFXの内容はscene毎に無効化できないため、これを共通Moduleにして、削除されていたsceneでは無効化します。
- 移行不可：Moduleにできません。理由が表示されます。
    - Prefab化されていないGameObjectが、scene内の別のGameObjectと依存関係にあります(PhysBoneのColliderを指定している、Constraintの対象である、Skinned Meshのボーンであるなど)。新しいPrefabにすると参照が切れてしまうため、Moduleにできません。Prefabのインスタンスはsceneにそのまま残すので、この理由では移行不可になりません。
    - GameObjectがアバターのPrefabの一部になっています。Unityでは、別のPrefabの一部を新しいPrefabとして保存できないため、Moduleにできません。
    - Prefabが別のPrefabの中に入れ子になっています。

使われていない(FX, Menu, Contact/PhysBoneのいずれからも参照されていない)Parameterは、候補から除外して別途表示します。改変でLayerを削除した後にParameterを削除し忘れていた、などが考えられます。

<a id="step3"></a>

## ステップ3：移行するものを選択

Moduleの候補が一覧で表示されます。チェックボックスにチェックが入っているものをModuleにします。初期状態では移行できるもの全てにチェックが付いているので、特別な事情がなければそのまま次に進んでしまって構いません。

ここでチェックを外したもの(グレーアウトしてチェックが付けられないものを含む)は、sceneにそのまま残ります。

<a id="step4"></a>

## ステップ4：適用

### 作られるもの

- `Modules/`：Moduleの実体
    - アバターのFX, Menu, Parameterによるもの：元のFXのコピーからそのギミックのLayer以外を削除したもの、移したMenuの項目のコピー、Parameterの内容が含まれます。
    - Prefabによるもの：Prefabそのものを流用します。sceneでOverrideした内容は、sceneにそのまま残ります。
    - GameObjectによるもの：それ自体をPrefab化して保存します。
- `Scenes/{scene名}/`：上記で移動したものを除去したFX, Expression Parameters/Menuのコピーです。

### sceneの変更

- アバターのDescriptorのFX, Parameters, Menuを上記のコピーに差し替えます。
- 移行したPrefabやGameObjectは除去せず、Moduleとしてsceneに残します。
- アバタールートにAVMP Variant(管理用Component)を付けます。
- scene毎にDefault, Saved, Syncedの違うParameterは、そのsceneの元の値や設定で上書きします。

### 元と同じ動作を保つために

- Prefabは、元の場所に同名で生成します。
- Menuも同様に、元の場所に同名で生成します。

    →[Menuの配置と並び順](Menu.md)

- Write Defaultsには触れません(元の状態を維持します)。

<a id="done"></a>

## 完了

0. 変更されたsceneの内容を確認し、保存してください。適用しただけでは保存されません。
1. 編集用sceneを生成…でModuleが配置されたsceneを生成してください。

    →[編集用sceneと履歴](EditScene.md)

2. AVMPウィンドウのsceneカードを右クリックして表示されるメニューから各sceneを開き、内容を確認してください。
3. その際、有効化したModuleが生成されているか確認してください。
4. PlayモードやVRChat SDKのBuild&Testなどで、各アセットが元の通りに動作しているか確認してください。