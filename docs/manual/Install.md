# 導入

AVMPをProjectに導入し、実際に使用するまでの手順です。

## 動作条件

- Unity 2022.3
- VRChat Avatars SDK 3.7.0以上
- NDMF 1.5.0以上
- Modular Avatar 1.10.0以上

## インストール

### VCC/ALCOM (推奨)

1. VCC/ALCOMのPackages/Add Repositoryに`https://monakalabo.github.io/vpm/index.json`を追加します。
若しくは、下のボタンからも追加できます。(ここにボタンを配置)
2. 該当ProjectのManage Projectから AVMP を追加します。

依存パッケージは自動で追加されます。

### unitypackage

[Releases](https://github.com/MonakaLabo/AvatarVariantManagementPanel/releases)から`AVMP-x.y.z.unitypackage`をダウンロードし、該当Projectにimportします。
依存パッケージは手動で導入してください。

## 初回設定

### 1. Avatar Familyを作成する

ProjectウィンドウでCreate/AVMP/Avatar Familyを作成します。
1つのアバターの改変を纏める毎に1つのAvatar Familyが必要です。
作成したAvatar Familyをダブルクリックすると、AVMPウィンドウが開きます。

### 2. sceneを追加する

AVMPウィンドウ左下の欄にて、改変済みアバターが含まれるsceneを追加します。差分sceneを全て追加してください。
追加が完了したら、sceneのカード(左ペイン)をダブルクリックして詳細ウィンドウを開き、「AVMP Variantを付ける」をクリックしてください。
sceneのアバターにAVMP VariantのComponentが追加されます。確認してsceneを保存してください。

### 3. Moduleを用意する

- 既に改変済みのsceneを複数追加した場合: AVMPウィンドウ内のツールバー「統合…」をクリックし、統合ウィザードにて各sceneからModuleを作成します。
→[統合ウィザード](Integrate.md)
- 未改変のsceneを追加して、これから改変する場合: 「+ Module」でModuleを新規作成し、Prefab, Parameter, FX, Menuを設定します。

### 4. Moduleを適用する

左ペインで共通部分若しくはsceneを選択し、右ペインのライブラリから適用するModuleを選択します。
→[用語とメイン画面](Terms.md#右ペインmoduleカード)

### 5. 編集用sceneを生成する

左下の「編集用 scene を生成…」にて、適用しているModuleが配置された作業用のsceneを生成します。
このsceneをいつも通り操作することでアップロードするアバターを調整することができます。

### 6. アップロードする

VRChat SDKからアップロードします。ビルド時に、AVMPが自動でModuleを合成します。