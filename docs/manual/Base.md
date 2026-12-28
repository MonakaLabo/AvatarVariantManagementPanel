# 基準となるFX

基準となるFXとは、アバターのパッケージに最初から入っている、改変前のFXのことです。表情やAFKモーションなど、どのsceneでも変わらず使うものがここに含まれます。衣装の切替や追加したギミックはここには含めず、Moduleで管理します。

Familyに1つだけ設定します。AVMPウィンドウ左ペインの「共通部分」をダブルクリックして開く詳細ウィンドウの「Base」で確認・変更できます。

> [!NOTE]
> 詳細ウィンドウのBaseには、FXの他にGesture, Action, Menu, Parametersの欄もあります。このページでは、これらをまとめてBaseと呼びます。

## 何に使うのか

AVMPは、基準となるFXを「アバター標準」を見分けるための物差しとして使います。

統合ウィザードは、基準となるFXに入っているLayerをアバターに残し、入っていないものをModuleに切り出します。この基準が間違っていると、衣装の切替がアバター標準として扱われてしまうようなことが起きます。

→[基準となるFXの選び方](Integrate.md#step1)

## 使い方の選択

Baseの「使い方」で、Baseをビルド時にどう扱うかを選択します。

### Descriptorのまま(デフォルト)

各sceneのアバターのVRC Avatar Descriptorに設定されているFX, Menu, Parametersをそのまま使用します。Baseに設定したものは統合時の判定などに使うだけで、ビルドには使用しません。

scene毎にDescriptorの内容が少しずつ違っていても、そのまま動作します。特別な事情がなければこちらで構いません。

### Baseで差し替える

ビルド時に、各sceneのアバターのDescriptorを、Baseに設定したFX, Gesture, Action, Menu, Parametersに差し替えます。空欄の項目は差し替えず、Descriptorのものを使用します。

全sceneの土台を確実に揃えたいときに使います。例えば、1つのsceneだけDescriptorが古いFXを参照したままになっていた、のような事故を防ぐことができます。

> [!WARNING]
> scene毎に違うFXやMenuを使っている場合、それらは全てBaseのものに置き換わります。統合ウィザードで移行したProjectでは、scene毎にFX, Menu, Parametersのコピーを作成しているため、「Descriptorのまま」で使用してください。

## アバターから読み込む

FX以外の項目は、手動で1つずつ設定する必要はありません。「アバターから読み込む」に元のアバターのPrefabを入れると、そのアバターのDescriptorからGesture, Action, Menu, Parametersを読み込みます。sceneを開いているときは、元のアバターのPrefabをAVMPが探して提案することもあります。

ただし、FXに関しては自動で読み込みません。元のアバターのPrefabのFXが、改変向けのFXであるとは限らないためです。FXは手動で設定してください。

## BaseのParameters

BaseのParametersを設定すると、その一覧が詳細ウィンドウに表示されます。

未設定の場合は、どちらの使い方を選んでいても、各sceneのアバターのDescriptorのParametersを使用します。どのParametersを使用しているかは、sceneカードをダブルクリックして開く詳細ウィンドウの「scene側のParameter」で確認できます。

→[Synced Parameterのbit数](SyncedBits.md)
