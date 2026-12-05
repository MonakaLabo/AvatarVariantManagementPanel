# データの中身

Avatar Family と Module のアセットを Inspector で開くと見える、各項目の説明です。
普段は AVMP ウィンドウから操作するので、ここを直接触る必要はほとんどありません。
「この値は何？」と思ったときや、困ったときの調査用のページです。

各項目の「誰が書くか」は次の意味です。

- **ウィンドウ**: AVMP ウィンドウ(や統合ウィザード)で設定します。Inspector で直接変えても構いませんが、ウィンドウからの方が安全です。
- **自動**: AVMP が自動で書きます。手で変えないでください。

Inspector に出る項目名は、Unity が英語の変数名から作った名前です(例: `Known Blueprint Id`)。

## Avatar Family

アバター 1 体分の全体の設定です。

### Base(アバター標準)

| 項目 | 誰が書くか | 説明 |
|---|---|---|
| Base Mode | ウィンドウ | 「Descriptor のまま」か「Base で差し替える」か。詳しくは [Base](Base.md) |
| Base Fx / Base Gesture / Base Action / Base Menu / Base Parameters | ウィンドウ | アバターの土台の FX などです。統合ウィザードは Base Fx を「アバター標準」の基準にします |

### Menu

| 項目 | 誰が書くか | 説明 |
|---|---|---|
| Menu Slots | ウィンドウ | Module の Menu の配置先にする Menu に付けた名前(Slot)。詳しくは [Menu の配置と並び順](Menu.md) |
| Menu Orders | ウィンドウ | Menu 毎の並び順。同じ Menu に複数の Module が入るときの順番と、別の Menu から移動してくる項目を持ちます |

### Modules

| 項目 | 誰が書くか | 説明 |
|---|---|---|
| Modules | ウィンドウ | この Family の Module の一覧(ライブラリ)。どの scene にも適用されていない Module もここに残ります |
| Common Modules | ウィンドウ | 共通部分の Module。全 scene に適用されます(scene 毎に除外できます) |
| Variants | ウィンドウ | scene の一覧。中身は下の「scene(Variants の 1 つ)」を見てください |

### 編集用 scene

| 項目 | 誰が書くか | 説明 |
|---|---|---|
| History | 自動 | 生成・再生成・ロールバック・復元の履歴のアセット。詳しくは [編集用 scene と履歴](EditScene.md) |

## scene(Variants の 1 つ)

| 項目 | 誰が書くか | 説明 |
|---|---|---|
| Id | 自動 | 内部 ID。scene の AVMP Variant Component はこの ID で scene を指すので、作成後は変更しないでください |
| Display Name | ウィンドウ | カードに出る名前 |
| Modules | ウィンドウ | この scene にだけ適用する Module(個別の Module) |
| Excluded Common | ウィンドウ | 共通 Module のうち、この scene では除外するもの |
| Parameter Overrides | ウィンドウ | この scene だけ変えている Parameter の値(既定値・Saved・Synced)。Synced を変えると、自分以外から見た挙動が他の scene と変わります |
| Scene Hint | 自動 | ウィンドウから scene を開くための参照。編集用 scene を生成した後は、編集用 scene を指します |
| Known Blueprint Id | 自動 | 最後に確認した、この scene のアバターの Blueprint ID。scene 同士で同じ ID になっていないかの確認に使います。詳しくは [Blueprint ID](BlueprintId.md) |
| Blueprint Checked At | 自動 | Blueprint ID を最後に確認した日時。空欄なら未確認 |
| Scene Descriptor Parameters | 自動 | scene のアバターの Expression Parameters。scene を開いたときに読み込み、Synced Parameter の bit 数の集計に使います |
| Scene Parameters | 自動 | scene のアバターに直接配置した MA Component(Module ではない物)が追加する Parameter。これも bit 数の集計に使います |
| Scene Parameters Read At | 自動 | 上の 2 つを最後に読み込んだ日時。空欄なら未確認 |
| Last Build Bits | 自動 | 前回のビルド(アップロード / Build & Test)で、最終的に Synced Parameter が使用した bit 数。-1 ならまだビルドしていません |
| Last Build Counted Bits | 自動 | そのときの AVMP の自動集計。Last Build Bits との差は、VRCFury など AVMP が集計できない物が追加した分です。詳しくは [Synced Parameter の bit 数](SyncedBits.md) |
| Last Build At | 自動 | 前回のビルドの日時 |
| Last Build Menus | 自動 | 前回のビルドで出来上がった Menu(並べ替える前)の、各階層の項目名。VRCFury などが追加した項目を、並び順の画面に出すために使います |
| Original Scene | 自動 | 編集用 scene を生成する前から使っていた scene。生成後は使いません。空欄ならまだ生成していません |
| Generated At | 自動 | 編集用 scene を最後に生成・再生成した日時。空欄ならまだ生成していません |
| Removed Records | 自動 | 編集用 scene から除去した Module の、除去する前の状態(位置や Prefab の変更)。もう一度適用したときに、この状態に戻して配置します。Module 毎に最新の 1 件だけ持ちます |

## Module

ギミック 1 つ分(Parameter + Layer + Menu + Prefab)の束です。

| 項目 | 誰が書くか | 説明 |
|---|---|---|
| Description / Tags | ウィンドウ | 説明とタグ。検索・絞り込みに使います |
| Parameters | ウィンドウ | この Module の Parameter。ビルド時に MA Parameters になります |
| Layers | ウィンドウ | 合成する Animator Controller と、入れる Playable Layer(FX など)。ビルド時に MA Merge Animator になります |
| Menu Entries | ウィンドウ | 入れる Menu と配置先。Slot Id(Slot)か、Target Path(アバターの Menu の階層を Sub Menu の名前で指定)のどちらかで指定します |
| Prefab | ウィンドウ | ビルド時にアバターへ生成する Prefab(MA 対応の外部ギミックなど)。任意 |
| Prefab Object Name | ウィンドウ | Prefab を生成するときの名前。空欄なら Prefab の名前。FX の animation は GameObject の名前(パス)で対象を探すので、元の名前のまま生成するために使います |
| Prefab Parent Path | ウィンドウ | Prefab を生成する親(アバターのルートからのパス)。空欄ならアバター直下 |
| Menu Retargets | 自動 | Prefab の中の MA Menu Installer の配置先(Menu 名のパス)。統合ウィザードが設定します。scene 毎に Menu のアセットが違っても(コピーして改変していても)、ビルド時にそのアバターの Menu から同じ場所を探して付け替えます |

## 編集用 scene の記録(History の中身)

履歴のアセットの中身です。全て自動で書かれます。履歴ウィンドウから見る方が分かりやすいです。

### 履歴の 1 件

| 項目 | 説明 |
|---|---|
| At | 日時 |
| Kind | 生成 / 再生成 / ロールバック / 復元 |
| Target At / Target Index | ロールバック・復元で戻した先の件の日時と番号。履歴ウィンドウの括弧に使います |
| Summary | 要約(scene 名: + 配置した物 - 除去した物) |
| Settings | 操作の後の、適・不適用の設定。ロールバックでは、選んだ scene の分だけこの設定に戻します(共通 Module の一覧は戻しません) |
| Scenes | scene 毎の操作(下) |

### scene 毎の操作

| 項目 | 説明 |
|---|---|
| Scene Path | 編集用 scene のパス |
| Placed | 配置した Module |
| Removed | 除去した Module(除去する前の状態) |
| Instances | 操作の後に scene にあった、全ての Module のインスタンスの状態(手動で動かした位置などを保存) |
| Non Module Paths | 操作の後に、アバターにあった Module ではない物(アバターのルートからのパス)。次の操作のときに前回と比べて、手動で追加・削除した物を見つけるのに使います |
| Non Module Added / Non Module Removed | 前回から追加・削除された、Module ではない物。AVMP は戻せないので、手動で作業するときのヒントとして履歴ウィンドウに出します |

### Module のインスタンスの状態

| 項目 | 説明 |
|---|---|
| Module / Module Name | Module と、記録したときの Module の名前。表示には Module の今の名前を使い、Module が削除されているときだけ記録した名前を使います |
| Object Name / Parent Path / Sibling Index | インスタンスの GameObject 名、親のパス(空欄ならアバター直下)、同じ親の中での順番 |
| Changes | インスタンスに加えた変更(Prefab のオーバーライド 1 行ずつ)。Prefab の作りが変わって対象が見つからなくなったときのために、Prefab のルートからのパスと型も持ちます。scene の中の物を参照している場合は、アバターのルートからのパスを持ち、戻すときにそのパスで探します |
| Hints | 記録では戻せない変更(追加した子 GameObject・Component など)の説明。手動で作業するときに思い出すための手がかりです |
