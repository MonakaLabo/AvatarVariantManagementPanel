# 統合ウィザード

統合ウィザードは、**すでに scene 毎に改変してあるアバター**を、AVMP の管理に移行するための入口です。
各 scene のアバターを調べて、今の状態をそのまま再現できる Module の構成を提案し、適用します。

ウィザードの画面にも説明を置いているので、このページは「もう少し詳しく知りたい」ときのためのものです。

## 始める前に

- AVMP ウィンドウに、移行したい scene を 2 つ以上追加しておきます。
- 右側のツールバーの「統合…」を押すと、ウィザードが開きます。
- 統合を適用しても、元の FX・Menu・Parameters のアセットは書き換えません。scene も自動では保存しません。
  念のため、プロジェクトのバックアップを取っておくと安心です。

<a id="step1"></a>

## ステップ 1: 準備

対象の scene と、**Base FX** を確認して、スキャンします。スキャンでは何も変更しません。

### Base FX とは

どこまでを「アバター標準」としてアバターに残すか、の基準です。

- Base FX に入っている Layer(表情・AFK など)は、全 scene でアバターにそのまま残します。
- 入っていないもの(衣装の切替や、追加したギミック)は、Module に切り出して scene 毎に管理します。

### Base FX の選び方

アバターのパッケージに、衣装の切替を含まない**改変ベース用の FX**(`FX_Kisekae` などの名前が多いです)があれば、それを選んでください。

- 衣装の切替まで入った FX を選ぶと、衣装の切替もアバター標準扱いになります。scene 毎の衣装の違いを Module で管理しにくくなります。
- アバターに付けて改変した FX は選ばないでください。改変で足したギミックまでアバター標準扱いになります。

ウィザードは、アバターの元になった Prefab のフォルダから FX を探して、候補を並べます。
各候補には、アバターの Prefab に付いているか、scene のアバターが直接使っていないか(使っていれば改変済みの可能性が高い)、scene の FX と一致する Layer の割合が出ます。

Base FX を空欄のままでも進められます。その場合は元のアバターの Prefab の FX を基準にしようとしますが、それが改変済みだったり衣装の切替入りだったりすると、正しく判定できません。
元の Prefab の FX を scene のアバターがそのまま使っている場合は、判定をしません。その FX が改変されていないと分かっているなら、結果の画面のボタンで Base FX に設定して再スキャンできます。

選んだ Base FX は Family の Base に保存されます(→ [Base](Base.md))。

<a id="step2"></a>

## ステップ 2: 結果の確認

見つけたギミックを、移行先毎にまとめて表示します。まだ何も変更しません。

### 何を 1 つのギミックとみなすか

- **アバターの FX・Menu・Parameters にあるもの**: 「Parameter ↔ それを使う FX の Layer ↔ それを操作する Menu の項目」のつながりをたどり、つながったものを 1 つのギミックにします。
  VRChat の組み込みの Parameter(`GestureLeft` など)はつながりに使いません(表情の Layer が全部 1 つにまとまってしまうため)。
- **[Prefab]**: Modular Avatar 対応の Prefab は、Prefab 単位で 1 つ。Merge Armature を含む Prefab は衣装とみなして対象外です。
- **[シーン内MA]**: Prefab になっていない MA のギミックは、アバター直下の GameObject 単位で 1 つ。

同じギミックかどうかは、名前ではなく**中身**で判断します。
Parameter の名前・型、Layer の構造(State・遷移・条件)、animation が動かす対象と値、Menu の項目が同じなら、animation のファイルが別でも同じギミックです。
逆に、同じ名前でも動かす対象が違えば別のギミックです(例: scene A の `top` は上着、scene B の `top` はシャツ)。

### 分類

| 分類 | 条件 | 移行先 |
|---|---|---|
| そのまま残すもの(Base) | Base FX に同じ Layer がある | アバターに残す |
| 共通 Module | 全 scene に同じ中身がある | 全 scene 共通の Module |
| 複数の scene で共有 | 2 つ以上の scene に同じ中身がある | その scene 間で共有する Module |
| scene 専用 | 1 つの scene にだけある | その scene 専用の Module |
| 移行できないもの | 下記 | scene に残す |
| 対象外 | 衣装の Prefab、VRCFury、衣装やアバターに付いた MA の Component | 触らずに scene に残す |

### 確認が必要なもの

- **⚠ 同名で中身違いあり**: 同じ名前で中身が違うものがあります。別々の Module になります。どこが違うか(Parameter の有無・型、Layer の有無、animation が動かす対象、Menu の項目)が表示されます。
- **⚠ 一部の scene で削除済み**: アバターに最初からある(Base の)ものを、一部の scene で削除しているものです。Base は scene 毎に不適用にできないので、共通 Module にして、削除してある scene では除外します。
- **✖ 移行できません**: そのままでは Module にできないもの。理由が表示されます。
  - scene の中の別の GameObject を直接参照しているもの(PhysBone のコライダー指定、Constraint、Skinned Mesh のボーンなど)。Prefab にすると参照が切れます。MA の参照(パス)は切れないので問題ありません。
  - アバターの Prefab の一部になっている GameObject(Prefab として保存できない)。

使われていない Parameter(FX・Menu・Contact / PhysBone のどこからも参照されていないもの)は、候補から除外して注記します。改変で Layer を消した後の残りなどです。

「レポートをコピー」で、スキャン結果をテキストにできます。うまく判定されないときの報告に使ってください。

<a id="step3"></a>

## ステップ 3: 移行するものを選択

チェックを付けたものを Module に移行します。最初は移行できるもの全てにチェックが付いているので、特別な事情がなければそのままで構いません。
チェックを外したものは、今のまま scene に残ります。

<a id="step4"></a>

## ステップ 4: 適用

scene 毎に、適用する Module の数と、アバターから除去するものを確認してから実行します。

### 作られるもの

Family のフォルダの `Integrated_<日時>/` にまとめて作ります。

- `Modules/`: Module のアセットと中身
  - アバターの FX・Menu・Parameters 由来: 元の FX のコピーからそのギミックの Layer だけを残したもの、移した Menu の項目のコピー、Parameter の定義
  - [Prefab] 由来: Prefab のアセットをそのまま使います。scene でオーバーライドしていれば Prefab Variant として保存します
  - [シーン内MA] 由来: GameObject を Prefab として保存します
- `Scenes/<scene>/`: 移した分を除去した FX・Expression Parameters・Menu のコピー

### scene の変更

- アバターの Descriptor の FX・Parameters・Menu を、除去したコピーに差し替えます。元のアセットは書き換えません。
- 移した Prefab・GameObject を scene から除去します。
- アバターに AVMP Variant を付けます。
- scene 毎に既定値・Saved・Sync が違う Parameter は、その scene の値の上書きにします。
- 閉じている scene は開いて変更し、開いたままにします。

### 元の動きを保つために

- Prefab は、元と同じ親の下に、元と同じ名前で生成します。FX の animation のパスが変わらないようにするためです。
- Menu は、元と同じ階層に名前で配置します(→ [Menu の配置と並び順](Menu.md))。scene 毎に Menu のアセットがコピーされていても共通の Module が使えます。
- Write Defaults は元のままにします。

ただし、Module の FX は Descriptor の FX の後ろに合成されるので、Layer の順番が元と変わることがあります。
FX の Layer 番号を指定する Animator Layer Control がある場合は、結果の画面で注意が出ます。適用後に動作を確認してください。

<a id="done"></a>

## 完了したら

1. 各 scene を開いて確認し、**保存**します(まだ保存されていません)。
2. AVMP ウィンドウで、作成された Module と、scene への適用を確認します。
3. Play モード(Gesture Manager など)や Build & Test で、各ギミックが元通り動くか確認します。

### 元に戻すには

保存する前なら、Undo(Ctrl+Z)1 回で全て元に戻せます。
作成したアセットはフォルダに残るので、不要なら `Integrated_<日時>/` のフォルダごと削除してください。

## 次に

移行が済んだら、編集用 scene を作ると、scene に見えている物とアップロードされる物が揃います。
→ [編集用 scene と履歴](EditScene.md)
