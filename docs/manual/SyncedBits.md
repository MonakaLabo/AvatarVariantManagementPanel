# Synced Parameterのbit数

Synced Parameterとは、他の人にも状態が同期されるParameterのことです。

VRChatでは、1つのアバターで使えるSynced Parameterの合計が256bitsまでと決まっています。Synced Parameterのbit数が256bitsを超過するアバターはアップロードすることができません。

ギミックによっては、これを多く消費するものもあり、改変量が増えると、気付かないうちにこの上限に近付いていることがあります。AVMPはscene毎にこのbit数を集計し、sceneカードと詳細ウィンドウに表示します。

## 集計するもの

以下のもののSynced Parameterを、scene毎に集計します。

- そのsceneで有効なModuleのParameter(PrefabのModular Avatarが追加するものを含む)
- アバターのDescriptorに設定されているParameters(「Baseで差し替える」の場合はBaseのParameters)
- アバターに直接配置したModular AvatarのComponentが追加するParameter

下の2つは、sceneを開いたときにAVMPが読み込みます。いつ読み込んだものかは、詳細ウィンドウの「scene側のParameter」で確認できます。

## 最低値と推定値

bit数は「最低xxbits」または「推定xxbits」のように表示します。VRCFuryなど、Modular Avatar以外のシステムを利用して追加されるParameterに関しては、ビルド前に集計することができないためです。

### 最低値

AVMPが集計できた分のみのbit数です。一度もビルドしていないsceneではこちらが表示されます。実際のbit数はこれ以上になる可能性があります。

### 推定値

アップロードやBuild&Testで一度ビルドすると、AVMPはそのときの実際のbit数を記録します。以降は、集計できなかった分を足した値を表示します。

> [!NOTE]
> 例えば、前回のビルドで実際のbit数が180bits、AVMPの集計が160bitsだったとします。集計できなかった分は20bitsです。その後Moduleを追加してAVMPの集計が170bitsになると、推定値は190bitsになります。

Modular Avatar以外のシステムを利用したギミックを追加・変更すると、推定値は実際とずれてしまいます。もう一度ビルドすると正しい値に戻ります。

## うち個別

そのsceneのbit数のうち、共通Module以外が占めるbit数です。個別Moduleの他に、アバターに直接配置したものや、Descriptorに設定されているParametersもここに含まれます。

同じFamilyのsceneの間でbit数が違うとき、どこで差が付いているかを調べる目安になります。

## 上限を超えそうなとき

検証は、以下の場合に表示します。

- 推定値が256bitsを超えた：警告
- AVMPが集計できた分だけで256bitsを超えた：エラー

bit数を減らすには、次のような方法があります。

- 使っていないModuleを無効にする。
    ModuleカードのParameterの欄に、そのModuleが占有するbit数が表示されています。
- 他の人に見える必要のないParameterのSyncedを外す。
    1つのsceneだけで外したい場合は、sceneの詳細ウィンドウの「このsceneでの値」で上書きできます。
- どれか1つだけを表示する衣装の切替を「排他グループ」にまとめる。

    →[衣装メニューウィザード](Menu.md#outfit-menu)

> [!WARNING]
> Syncedを外したParameterは、他の人から見えなくなります。自分の画面では切り替わっているのに、他の人からは元の衣装のまま、ということが起きるので注意してください。
