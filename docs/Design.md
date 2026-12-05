# AVMP (Avatar Variant Management Panel) 設計書

状態: ドラフト v0.1(2026-12-02)

## 0. 結論

- **「共通」と「個別」をアセット(ScriptableObject)で定義し、シーンのアバターには「どのバリアントか」を指す1コンポーネントだけを置く**。ビルド時(NDMF)に、それを Modular Avatar(以下MA)のコンポーネントへ展開して合成する。
- 管理の単位は **Module(モジュール)**。「パラメータ + FX等のレイヤー + メニュー項目 + 付随アセット」を1つに束ねたもの。表情・ジェスチャー等の標準機能も、共通ギミックも、衣装トグルも全部 Module。
- メニューは **Menu Slot(差し込み口)** という名前付きの受け口を共通側で定義し、Module は「どのSlotに入るか」だけを書く。外部ギミックのインストール先メニューもSlotとして登録する。
- 共通Moduleを直すと、全バリアントのシーンを開かなくても次のビルドから反映される。これがこのツールの核。
- MAを置き換えるのではなく、**MAの上に「バリアント横断の管理・可視化・検証」を足すツール**と位置付ける。合成処理そのものはMAに任せる。

## 1. 解決したい課題

同じアバターを衣装違いで複数シーン(またはシーン内に複数体)持つと、次の問題が起きる。

| 課題 | 現状 | このツールで |
| --- | --- | --- |
| 共通ギミックの更新 | 全シーンのFX・パラメータ・メニューを手で直す | 共通Moduleを1か所直せば全バリアントに反映 |
| 何がどこに入っているか分からない | 各シーンを開いて確認 | Module × バリアントのマトリクスで一覧 |
| パラメータの衝突・同期ビット超過 | アップロード時に気付く | ウィンドウ上で常時検証(256bit予算をバリアント毎に表示) |
| メニューの配置ずれ | バリアント毎にメニュー階層が微妙に違う | Slotで固定。メニューのプレビューをバリアント毎に表示 |
| FXのcontroller/animation が散らばる | コピーが量産される | Module単位のフォルダに集約 |

## 2. 基本方針

1. **非破壊**: 元のシーン・アセットは書き換えない。合成はNDMFのビルド時(アップロード時・Play時)に、アバターの複製に対して行う。
2. **MA依存**: 生成物は `MA Merge Animator` / `MA Parameters` / `MA Menu Installer` などのMAコンポーネント。パラメータ名の衝突回避、Write Defaults合わせ、メニュー統合などはMAの実績ある処理を使う。
3. **アセット中心**: 定義の実体はアセット(`.asset`)。シーンに依存しないので、バリアント間・プロジェクト間で使い回せる。
4. **既存資産を壊さない移行**: 既存アバターのFX・メニューから Module を切り出すウィザードを用意する(後述)。

## 3. 用語とデータモデル

```
AvatarFamily (asset) ─┬─ Base             … 素体アバター標準のFX/Menu/Params(表情・ジェスチャー等)
                      ├─ MenuSlots[]      … メニューの差し込み口(Root, Gimmicks, Outfit, …)
                      ├─ CommonModules[]  … 全バリアントに入るModule
                      └─ Variants[]       … 衣装ごとの定義
                             ├─ id / displayName
                             ├─ Modules[]            … このバリアントだけに入るModule
                             ├─ ExcludedCommon[]     … 共通Moduleのうち外すもの(例外指定)
                             └─ ParameterOverrides[] … 既定値・Saved等の上書き

AvatarModule (asset)  ─┬─ Parameters[]   … name / type / default / saved / synced
                       ├─ Layers[]       … 対象Playable(FX/Gesture/Action/Additive)+ AnimatorController
                       ├─ MenuEntries[]  … 入れ先Slot + メニュー(VRCExpressionsMenu)
                       └─ Prefab (任意)  … ビルド時にアバター直下へ生成するPrefab(MAコンポーネント入りの外部ギミック等)

シーン側: アバタールートに [AVMP Variant] コンポーネント(Family + VariantId を指すだけ)
```

### 3.1 AvatarFamily

「同じ素体アバター」1体につき1つ。輝夜とルルネのように素体が同じでもアバター(ベース)が別なら、Familyは別にする想定。ただし Module は Family をまたいで共有できる。

- **Base**: 素体アバター購入時の FX / Gesture / Action / Expression Menu / Expression Parameters。
  - 動作モード `BaseMode`:
    - `UseDescriptor`(既定): アバターのDescriptorに設定済みのものをそのまま使う。Familyはそれを「Base」と見なして一覧表示・検証に使うだけ。
    - `OverrideDescriptor`: ビルド時にDescriptorの参照をFamilyのBaseで差し替える。全バリアントのBaseを確実に揃えたいとき用。
- **MenuSlots**: 後述(3.4)。
- **CommonModules**: 全バリアントに入る Module のリスト(並び順 = レイヤー合成順)。
- **Variants**: バリアントのリスト。

### 3.2 AvatarModule

「1ギミック」の単位。中身は全部ふつうのアセットへの参照なので、既存のcontrollerやanimationをそのまま入れられる。

| 項目 | 内容 |
| --- | --- |
| Parameters | 名前・型(Bool/Int/Float)・既定値・Saved・Synced。ここが **真の定義元**。MA Parameters に変換される |
| Layers | `(PlayableLayer, AnimatorController)` の組。MA Merge Animator に変換。`matchAvatarWriteDefaults` は既定ON |
| MenuEntries | `(SlotId, VRCExpressionsMenu)` の組。MA Menu Installer に変換(installTarget = Slotのメニュー) |
| Prefab | 任意。ビルド時にアバター直下へInstantiate。既存の外部ギミック(MA対応Prefab)をModuleとして扱うための口 |
| Tags | 「標準」「共通ギミック」「衣装」など。ウィンドウでの絞り込み用 |

Moduleアセットとその付随アセットは、1フォルダにまとめる規約にする(例: `Assets/MyAvatars/Lulune/Modules/Bottle/`)。

### 3.3 Variant

- `id`(英数字、内部用。変更しない)/ `displayName`(表示用)
- `Modules`: 個別Module(衣装トグル、衣装固有ギミックなど)
- `ExcludedCommon`: 「この衣装だけ帽子ギミックを外す」等の例外。これがあることで「共通に入れたいが一部だけ外したい」を共通側を汚さず表現できる
- `ParameterOverrides`: パラメータ名 → 既定値/Saved の上書き(例: この衣装ではHoodieを既定ON)
- `SceneHint`(任意): このバリアントを置いているシーンへの参照。ウィンドウから「シーンを開く」ためだけに使う

### 3.4 Menu Slot

メニュー構造の固定点。

- `id`(例: `root`, `gimmicks`, `outfit`)と、実体の `VRCExpressionsMenu` アセットを持つ。
- Slot自身も入れ子にできる(`outfit` は `root` の中にサブメニューとして入る、など)。
- **外部ギミックのインストール先として指定しているメニュー**もSlotとして登録する。外部ギミック側のMA Menu Installerがそのメニューを指していれば、ツールの管理下に自然に乗る。
- Moduleは「Slot ID」を指すので、メニューアセットの差し替えや階層変更をしてもModule側は直さなくてよい。
- 8項目制限(VRChatのメニュー1階層の上限)を超える場合は検証で警告し、MAの自動「次へ」分割に任せるか、Slotを分けるよう促す。

### 3.5 AVMP Variant(シーン側コンポーネント)

アバタールート(VRC Avatar Descriptor と同じGameObject)に1つだけ付ける。

- `family`: AvatarFamily
- `variantId`: どのバリアントか(ドロップダウンで選択)

これ以外の情報はシーンに持たない(v0.9 の編集用 scene では、置いた Module のインスタンスに目印 `AVMP Module Instance` が付く。3.6)。衣装メッシュそのもの(服のGameObject、MA Merge Armature 等)は従来通りシーンに置く。このツールが管理するのは **パラメータ・メニュー・アニメーター・付随アセット** で、見た目の着せ替え作業そのものは対象外とする(既存のMAワークフローを尊重)。

### 3.6 編集用 scene と履歴(v0.9)

- `AVMP Module Instance`(IEditorOnly): 編集用 scene に置いた Module の Prefab インスタンスのルートに付く目印。`module` だけを持つ。AVMP はこれで「Module のインスタンス」と「それ以外」を見分ける。
- Variant: `originalScene`(生成前の scene。`sceneHint` は生成後、編集用 scene を指す)、`generatedAt`(最後に生成・再生成・ロールバックした日時)、`removedRecords`(取り除いた Module の変更の記録。また入れたときに戻す)。
- Family: `history`(`AvmpHistory` アセット、`Assets/AVMPscenes/{Family 名}_History.asset`)。1 件 = 1 回の生成・再生成・ロールバック。日時、要約、その後の入れ外しの設定の写し、scene ごとの操作(置いた・取り除いた Module、操作の後の全インスタンスの状態、Module ではない物の名前の増減)。
- インスタンスの状態 = Prefab のオーバーライド(PropertyModification)の写し。参照先は Module のアセット(名前ではない)なので、後から名前を変えても同じ Module を指す。scene の中の物への参照は、アバタールートからのパスで持つ。足した子・コンポーネントなど記録で戻せない物は、名前をヒントとして残す。
- scene ファイルの丸ごとのコピーはしない(重いため)。計画と経緯は [EditScene_Plan.md](EditScene_Plan.md)。

## 4. ビルド処理(NDMF)

```
Resolving フェーズ(MAより前: BeforePlugin("nadena.dev.modular-avatar"))
  1. AVMP Variant を探す。無ければ何もしない
  2. Family から「有効なModule一覧」を確定
       = Base + CommonModules − ExcludedCommon + Variant.Modules
  3. BaseMode=OverrideDescriptor なら Descriptor の参照を差し替え
  4. Moduleごとに、アバター直下へ子GameObject「AVMP_<moduleName>」を生成し、
       - MA Parameters(ParameterOverrides を適用済み)
       - MA Merge Animator(Layersの数だけ)
       - MA Menu Installer(MenuEntriesの数だけ、installTarget = Slotのメニュー)
       - Prefab があれば Instantiate
     を付ける
  5. AVMP Variant コンポーネントを削除
↓
(以降は MA が通常どおり合成)
↓
Optimizing フェーズ(MAの後)
  6. 最終的な Expression Parameters を検査し、同期ビット超過・型不一致をビルドエラーとして報告(NDMF Error Report)
  7. メニューの並び(v0.9): 並べる前のメニューを scene に記録し、Family の menuOrders どおりに並べ替える・移す(VRCFury の後)
```

ポイント:
- 生成するのはMAコンポーネントだけなので、MAのバージョンアップの恩恵をそのまま受けられる。
- Module の並び順 = 生成順 = FXレイヤーの合成順。Base → Common → Variant の順に積む(後ろほど上位のレイヤー)。
- Play Mode でもNDMFが走るので、エディタ上での動作確認もそのまま可能。
- v0.9: メニューの並び。同じメニューに複数の Module が項目を入れるとき、並びを Family で 1 つ持つ(`menuOrders`)。項目は Module か名前(Module ではない項目)で、ほかのメニューから移すこともできる(VRCFury の SPS をルートから Gimicks へ、など)。8 個を超えるときはページに分け直す。詳しくは [MenuOrder_Plan.md](MenuOrder_Plan.md)。
- v0.9: アバターに Module のインスタンス(`AVMP Module Instance`)があれば、手順 4 で Prefab を Instantiate せず、そのインスタンスを使う(目印は消す)。インスタンスがない Module は今まで通り Prefab から生成する(生成していない scene でも動くように)。入っていない Module・消した Module・重複したインスタンスは、取り除いて警告する。

## 5. エディタUI

### 5.1 AVMP ウィンドウ(メイン画面、v0.8)

`Tools > MonakaLabo > AVMP > Panel`。Familyアセットをダブルクリックでも開く。v0.7 までの「管理画面」「sceneの追加・共通Moduleの編集」タブと Parameter / Menu / Layer / Prefab タブは v0.8 でなくし、カード型の2ペインにした(計画と経緯は [ModuleCardUI_Plan.md](ModuleCardUI_Plan.md))。

```
┌ Family: [Salt]
├────────────┬──────────────────────────────────
│ [共通部分]   │ [検索] [並び] [絞り込み] [解除]   [+ Module▼] [統合…]
│ ────────── │ ▼共通 Module(n)  ─────────────
│ [scene 1]   │ [Module][Module][Module] …
│ [scene 2]   │ ▼scene 別 Module(x/y) ────────
│ + scene    │ [Module][Module] …
└ 検証: エラー 0 / 警告 0
```

- **左ペイン**: 一番上に「共通部分」のカード(同期 bit 数、Base の要約)、水平線の下に scene のカード(scene 名、同期 bit 数と「うち個別」、Blueprint ID。256 超・ID 重複は赤)。クリックで選ぶ。左下の「+ scene」に scene ファイルを入れると追加する。
- 左下(v0.9): 「編集用 scene を生成…(n) / 再生成…(n) / 再生成…」と「履歴…」(5.4)。scene のカードの 4 行目に「編集用 scene: まだ生成していません / ⟳ 再生成が必要です / 生成日時」。
- scene カードの右クリック(v0.6 から): 「編集用 scene を開く」「履歴…」(v0.9、生成済みのとき) / 「この scene の値の上書きをすべて解除」(確認あり、Undo 可) / 「Blueprint ID を確認(全 scene)」 / 「Blueprint ID を外す…」(SDK の Detach と同じ。確認あり、scene は保存しない)。
- **同期 bit 数の目安**(v0.9): scene の bit 数は「最低」か「推定」で出す。AVMP は VRCFury などがビルドで足すパラメータを数えられないため、ビルド(アップロード / Build & Test)の最後(VRChat SDK の前処理、callbackOrder 100000。NDMF・MA・VRCFury の後)に Expression Parameters の実際の bit 数を読み、scene ごとに `lastBuildBits`(実際)と `lastBuildCountedBits`(そのときの AVMP の数え)を記録する。記録がなければ「最低 = AVMP の数え」、あれば「推定 = AVMP の数え + (実際 − そのときの数え)」。検証は、数えが 256 超ならエラー、推定が 256 超なら警告。編集用 scene に置いた Module のインスタンスの中の MA は、scene 側のパラメータとして数えない(Module の側で数えるので二重になる)。
- **右ペイン**: Family の Module(ライブラリ `AvatarFamily.modules`)をカードで並べる。カードには prefab / parameters(bits) / menu(入る先の親メニュー。無ければ unavailable) / FX(レイヤー数) / 参照先一覧。左で選んだカードに入れる / 入れないをクリックで切り替える。
  - 色: オレンジ = 共通部分に入っている、青 = その scene だけに入れる、灰色 = 入れない。scene を選んでいるとき、共通の Module には「共通」、その scene で除外したものには「除外」の印を出す。
  - クリックの意味: 共通部分を選択中 → `commonModules`、scene を選択中で共通の Module → `excludedCommon`、それ以外 → `variant.modules`。Undo 可。
  - 入れ外ししても、カードはその場に残り色だけ変わる(ダブルクリックできるように)。見出し(共通 / scene 別)や「入っている順」「入っているものだけ」の並びは、左のカードをクリックし直すか、別のカードを選んで戻ったときに新しい状態にする(2026-12-04)。
  - 「共通 Module」「scene 別 Module」の見出しで折りたためる。
  - ツールバー(v0.8): 検索(名前・説明・タグ。空白区切りはすべてを含むもの)、並べ替え(登録順 / 名前 / bits / 参照数 / 入っている順)、絞り込み(入っている / いない、Prefab・Menu・FX あり、タグ)。「+ Module」は新規作成(選択中のカードに入れて詳細を開く)か既存の Module アセットの追加(右ペインへのドラッグでも可)。「統合…」は 5.3。
- **詳細ウィンドウ**: カードをダブルクリックすると別ウィンドウで開く。詳細ウィンドウはいつも1つで、別のカードを開くと中身を書き換える。Esc で閉じる。
  - Module: 名前(アセット名を変える)・説明・タグ、Prefab と生成名・置き場所、Prefab 内の Menu Installer の入れ先、パラメータ(定義値。Prefab 内の MA が足すものは読み取り専用で表示)、FX(controller、Playable Layer の種類・WD 合わせ、レイヤーと animation の一覧。選択中の scene が開いていれば animation のパスを確認して無ければ ⚠)、メニュー(Slot、またはサブメニュー名のパス。▼でアバターのメニューから選べる)。変更は使っている全 scene に適用。
  - 共通部分: Base(Descriptor のまま / Base で差し替える、FX・Gesture・Action・Menu・Parameters)、Base の Parameters、Menu Slot の一覧(表示名・メニュー・親 Slot。外すと子 Slot は1つ上の親に付け替え、使っている Module があれば確認)。
  - scene: 表示名・scene、元の scene と「編集用 scene を開く」(v0.9、生成済みのとき)、AVMP Variant を付ける、Family から外す、Blueprint ID、**その scene だけの値**(入っている Module のパラメータの Default / Saved / Sync を上書き。上書きしたセルはオレンジ、右クリックで解除。Sync の上書きは警告)、scene 側のパラメータ、メニュー構成(Slot の親子順、もとからある項目数 + 各 Module が入れる項目、8 超で赤)。
- 上書きできるのは Default / Saved / Sync。Type と Name は不可(Module の controller・メニューと食い違うため)。除外は Module 単位(パラメータだけ外すとレイヤー・メニューが壊れるため)。

#### Blueprint ID(v0.6)

- scene を複製して衣装を作ると Pipeline Manager の Blueprint ID も複製され、アップロードで別の衣装を上書きしてしまう。決定事項3(衣装ごとに別の Blueprint ID)を守るため、各バリアントに「最後に確認した Blueprint ID」(`knownBlueprintId`)と確認日時を記録する。
- 開いている scene はウィンドウ表示中に2秒おきに読み直す(scene は開かない)。閉じている scene は「Blueprint ID をまとめて確認」で一時的に開いて読み、すぐ閉じる。
- 検証: 同じ ID のバリアントがあれば警告、確認済みで未設定なら情報。

### 5.2 Module インスペクター

- Moduleアセットを直接選んだときの簡易表示。「AVMPウィンドウで開く」ボタンと、使用中のscene一覧。
- controller内で使われているのにModuleに未定義のパラメータを検出し「追加」ボタン(ウィンドウ側にも同じ機能)。

### 5.3 統合(既存の改変からの移行)

右ペインのツールバーの **統合…** ボタン(v0.7 までは「sceneの追加」タブの **統合開始**)。複数のsceneを追加した状態で押すと、各sceneのアバターを調べ、共通部分を Module として切り出す。v0.4 で第1段階(スキャンと提案、読み取りのみ)、v0.5 で第2段階(適用)。

**スキャン(読み取りのみ)**
- 各sceneを(開いていなければ追加で)開き、アバターの Descriptor の FX / Expression Parameters / Expression Menu と、シーン内の MA 対応 Prefab を調べる。シーンは変更・保存しない。
- **ギミック単位にまとめる**: 「パラメータ ↔ それを使う FX レイヤー ↔ それを操作するメニュー項目」のつながりを辿り、連結したものを1候補にする。
  - レイヤーとパラメータのつながり: 遷移条件、BlendTree のパラメータ、State の Speed/Time 等のパラメータ、Parameter Driver
  - VRChat 組み込みパラメータ(`GestureLeft` 等)はつながりに使わない(表情系のレイヤーが全部1つになるのを防ぐ)
- MA 対応 Prefab(Merge Animator / Parameters / Menu Installer / Menu Item を含むもの)は、Prefab 単位で1候補。Merge Armature を含む Prefab は衣装とみなして対象外(シーンに残す)。
- Prefab 化されていない MA ギミックは、アバター直下の子オブジェクト単位で1候補(「シーン内MA」)。MA Menu Item / Menu Installer が操作するパラメータもその候補に含める。
- 衣装・素体に付いた MA コンポーネント(Shape Changer・Object Toggle 等)と VRCFury は「検出したが対象外」として表示する。
- パラメータだけで、FX レイヤー・メニュー・Contact/PhysBone のどこからも使われていないものは「使われていないパラメータ」として注記し、候補にしない(改変でレイヤーを消したあとの残りなど)。

**比較(指紋)**
- 候補の同一性は名前ではなく中身で判定する。指紋 = パラメータ(名前・型)+ レイヤー構造(State・遷移・条件)+ animation の中身(動かすオブジェクトのパス・プロパティ・キー値)+ メニュー項目。
- animation ファイルが別アセットでも、中身が同じなら同一。逆に同名のパラメータでも、動かす対象が違えば別物(例: scene A の `top` は上着、scene B の `top` はシャツ)。
- Prefab 候補は Prefab アセットが同じなら同一(オーバーライドがある場合は注記)。

**分類**

| 判定 | 条件 | 移行先 |
| --- | --- | --- |
| Base | 基準の FX に同じレイヤーがある(基準は Family 全体で1つ。下記) | Base |
| 共通 | 全 scene に同じ中身がある | 共通 Module |
| 一部共通 | 2つ以上の scene に同じ中身がある | 個別 Module(複数 scene で共有) |
| 個別 | 1つの scene にだけある | 個別 Module |
| 衝突(注記) | 同名だが中身が違う | 中身ごとに別の個別 Module |

- Base の基準: Family の Base FX が設定されていればそれ。無ければ、全 scene の素体の元 Prefab の FX が1つに定まり、かつどの scene もそれを直接使っていない(=書き換えられていない)場合に限りそれを使う。それ以外は Base 判定をせず、Base FX の設定を促す注記を出す。
- 衝突している候補には、相手との違い(パラメータの有無・型、レイヤーの有無、animation が動かす対象の差、メニュー項目の差)を表示する。
- 「レポートをコピー」でスキャン結果をテキストにできる(不具合報告・診断用)。

- 目的: 統合開始は、すでに複数 scene にまたがって改変しているプロジェクトを、途中から AVMP の管理に移すための入口。各 scene の現状をそのまま再現できる Module 構成を提案する。
- Base のレイヤーが一部の scene で消されている場合(例: Salt の aftersex では Kemono_Tail が削除済み)、Base は scene ごとに外せないので、その項目は Base ではなく共通 Module に移し、消している scene ではその共通 Module を除外する(適用時に扱う)。

**画面の流れ**(一覧を一度に見せず、手順に分ける)
1. 準備: 対象の scene と Base Fx を確認・設定して、スキャン。Base Fx は候補を自動で探して勧める(各 scene のアバターの元になった素体 Prefab のフォルダから FX を集め、素体 Prefab に付いているか・どの scene にも直接付いていないか・scene の FX と一致するレイヤーの割合で並べる)。
2. 結果の確認: 行き先ごとの件数のまとめ、確認が必要なもの(同名で中身違い・一部 scene で削除済みの Base・移せないもの)を先に見せる。全候補の一覧は折りたたみ。
3. 移すものを選ぶ: 共通 Module にするもの / scene ごとの Module にするもの / 移せないもの、に分けてチェックボックスで選ぶ。
4. 適用: scene ごとに付ける Module の数と取り除くものを見せてから実行。
5. 完了: 次にやること(scene の保存、AVMP ウィンドウでの確認、動作確認、元に戻す方法)を表示。

**適用(第2段階、方針 A)**

提案画面で、移す候補にチェックを付けて「適用」を押す。

- 選べるもの:
  - Base(全 scene にある): 移さない。Descriptor に残る(選択不可)。
  - Base(一部の scene で削除済み): 共通 Module にし、削除済みの scene では除外する。既定で選択。
  - 共通 / 一部共通 / 個別: 既定で選択。
  - 移せないもの(選択不可、理由を表示):
    - シーン内の別オブジェクトとの直接参照があるギミック。PhysBone のコライダー指定、Constraint、Skinned Mesh のボーンなど、Prefab にすると切れる参照。MA の参照(パス)は切れないので対象外。
    - 素体 Prefab の一部になっているオブジェクト(Prefab として保存できない)。
- 作るもの: `<Family のフォルダ>/Integrated_<日時>/` にまとめる。
  - `Modules/`: Module アセットと、その中身。
    - Descriptor 由来: FX(元の FX のコピーから、そのギミックのレイヤーだけ残したもの)、メニュー(移した項目のコピー)、パラメータ定義。
    - MA Prefab 由来: Prefab アセットをそのまま使う。オーバーライドがあれば Prefab Variant として保存する。
    - シーン内 MA 由来: オブジェクトを Prefab として保存する。
  - `Scenes/<scene>/`: 移した分を取り除いた FX・Expression Parameters・メニューのコピー。メニューは変更があった階層だけコピーする。
- 元の FX・メニュー・パラメータ(素体付属のものも含む)は書き換えない。
- Family への登録:
  - 共通: commonModules に入れる。
  - 一部共通・個別: 該当 scene の modules に入れる。
  - scene ごとに既定値・Saved・同期が違うパラメータは、その scene の上書きにする。
- scene の変更:
  - Descriptor の FX・パラメータ・メニューを、取り除いたコピーに差し替える。
  - 移した Prefab・オブジェクトをシーンから外す。
  - AVMP Variant を付ける。
- 閉じている scene は開いて変更し、開いたままにする。保存は利用者が確認して行う。
- すべて1回の Undo で戻せる。作ったアセットは残るので、不要ならフォルダごと消す。
- ビルド時の再現:
  - Prefab は元と同じ親(`prefabParentPath`)の下に、元と同じ名前(`prefabObjectName`)で生成する。FX のアニメーションのパスが変わらないようにするため。
  - Descriptor 由来のメニューは、元と同じ階層(`AvmpMenuEntry.targetPath`、例 `texture`)へ入れる。メニュー名のパスを、ビルド時に Descriptor のメニューから辿って解決する。そのため、scene ごとにメニューのコピーが違っても共通 Module が使える。
  - Write Defaults は元のまま(`matchAvatarWriteDefaults = false`)。
- 制約: Module の FX は Descriptor の FX の後ろに合成されるので、レイヤーの順序が元と変わることがある。Module 同士は元のレイヤー順に並べる。

### 5.4 編集用 scene と履歴(v0.9)

- **生成・再生成のウィザード**(内容の確認 → 結果): scene ごとにチェックと「+ 置く / − 取り除く」の一覧。確認の画面では scene を開かず、前回の記録と今の設定の違いを出す。実行すると、保存していない scene を確認してから、対象の scene を開いて反映・保存し、こちらで開いた scene は閉じる。
  - 初回: 元の scene を `Assets/AVMPscenes/{scene 名}.unity` にコピーし、Module を置き、Family の scene をコピーした方に切り替える(同じ名前の scene が既にあれば生成しない)。Blueprint ID は引き継ぐ。
  - 再生成(差分の反映): 入っているのにインスタンスがない Module → 置く(記録があれば変更を戻し、ヒントを見せる)。入っていない Module のインスタンス → 変更を記録して取り除く。Module ではない物には触らない。1 回の Undo で戻せる。
- **元の scene の警告**: 元の scene を開くと、Scene ビュー上部と AVMP ウィンドウに「ここでの変更は編集用 scene にもアップロードにも入りません」と「編集用を開く」ボタンを出す。
- **履歴のウィンドウ**: 縦の時系列(新しい順)。点 1 つが操作 1 回(生成・ロールバックは ●、再生成は ■、復元は ◆。色も種類毎)で、変わった scene の名前を並べる。ロールバック・復元は左の括弧で戻した先の点と結ぶ(`targetAt`。古い記録は要約の日時から探す。括弧が重なれば左の列にずらす)。「変更点」を開くと置いた・取り除いた Module、ヒント、Module ではない物の増減。バックアップは取ったときの操作の点の下に出す。「表示する scene」で全て / 1 つの scene に絞り込める(その scene が入った件だけ。括弧の先は、その時点のその scene の状態を作った件)。
- **ロールバック**: 「この時点に戻す…」で scene をチェックボックスで選び、選んだ scene だけ戻す。その時点の scene の全インスタンスの記録を目標にした差分(無い物は記録の状態で置き、その時点に無かった物は記録してから取り除き、ある物は変更を記録どおりに置き換える)と、scene 毎の入れ外しの設定(個別の Module・除外した共通 Module・Parameter の値)の復元。共通 Module の一覧は他の scene に効くので戻さない(当時と違えば、再生成で変わる Module を知らせる)。その時点でまだ生成していなかった scene は選べない。ロールバックも履歴に 1 件残る(1 回の操作で 1 件)。
  - 戻す前に「バックアップして戻す / バックアップせずに戻す / キャンセル」。バックアップは scene ごとの zip(`backup/{scene 名}_rollback_{yyyyMMdd-HHmm}.zip`。scene と avmp_backup.json(Family・scene・履歴の何件目の時点か))。
  - バックアップの「戻す…」(復元): scene を上書きし、その scene の入れ外しの設定もバックアップした時点に戻す(共通 Module は他の scene に関わるので変えない)。履歴に種類「復元」で 1 件残す(古い記録ではロールバックとして残っているので、要約の「から復元した」で見分ける)。
  - 戻さないもの: Module の中身(Prefab 本体・FX・メニュー)、Module ではない物への手作業。

## 6. 検証ルール

| レベル | ルール |
| --- | --- |
| Error | 同期パラメータの合計が256bitを超える(バリアント毎) |
| Error | 同名パラメータが別Moduleで別の型で定義されている |
| Error | Module が存在しない Slot ID を指している |
| Warning | 同期パラメータの推定(前回のビルドで数えきれなかった分を足したもの)が256bitを超える(v0.9) |
| Warning | 同名パラメータが別Moduleで既定値/Savedが食い違う(どちらを採るか明示を促す) |
| Warning | controller内で使われているパラメータがModule(とVRChat組み込みパラメータ)に無い |
| Warning | メニュー1階層の項目数が8を超える |
| Warning | Module内のレイヤーでWrite Defaultsが混在している |
| Warning | 2つのバリアントのシーンが同じ Blueprint ID を指している / 未設定 |
| Warning | アニメーションが参照するパス(例: `Outfit/Hoodie`)が、そのバリアントのシーンのアバターに存在しない(共通Moduleが特定衣装にしかないオブジェクトを触っている、などの検出) |
| Error | 生成済みの scene の編集用 scene が見つからない(v0.9) |
| Warning | 編集用 scene が閉じているとき: 前回の記録と設定が食い違う(再生成が必要)(v0.9) |
| Warning | 編集用 scene が開いているとき: 入っていない Module のインスタンスが残っている / 同じ Module のインスタンスが2つ以上 / 入っている Module が置かれていない(v0.9。アップロードは設定どおりに揃うので警告どまり) |
| Info | どのバリアントにも使われていないModule |

VRChat組み込みパラメータ(`GestureLeft`, `IsLocal`, `Viseme` など)は内蔵リストで除外する。

## 7. ユーザー側のフォルダ構成(推奨)

```
Assets/MyAvatars/Lulune/
  Lulune.family.asset          … AvatarFamily
  Base/                        … 素体標準のFX・メニュー・パラメータ(購入時のコピー)
  Menus/                       … Slot用のメニューアセット(Root, Gimmicks, Outfit…)
  Modules/
    Common/
      Cigarette/  Cigarette.module.asset, FX_Cigarette.controller, *.anim, Menu_Cigarette.asset
      Bottle/     …
    Outfits/
      Salt/       Salt.module.asset, FX_SaltToggle.controller, …
      Hoodie/     …
  Scenes/
    Lulune_Salt.unity          … AVMP Variant(variantId = salt)
    Lulune_Hoodie.unity        … AVMP Variant(variantId = hoodie)
```

## 8. パッケージ構成と配布

```
Packages/com.monakalabo.avmp/
  package.json
  Runtime/
    AvmpVariantBinding.cs … AVMP Variant コンポーネント(IEditorOnly)
    Data/                … AvatarFamily, AvatarModule, 各種定義型(ScriptableObject)
  Editor/
    Build/       … NDMF プラグイン(AvmpPlugin)
    Validation/  … 検証(AvmpValidator)
    Inspector/   … インスペクター(Family Window ができるまでの暫定UIを兼ねる)
    Windows/     … AVMP ウィンドウ、詳細ウィンドウ
    Integrate/   … 統合(既存の改変からの移行)
    EditScene/   … 編集用 scene の生成・差分の反映・検証、履歴とロールバック(v0.9)
```

データ定義(ScriptableObject)は、シーン上のコンポーネントから参照されるため Runtime アセンブリに置く(Editor アセンブリの型はコンポーネントから参照できない)。

- MA Merge Animator は `pathMode = Absolute`(アバタールート基準)で生成する。Module のアニメーションはアバタールートからのパスで作る規約。
- 生成するMAコンポーネントは1オブジェクトに1つ(`AVMP_<Module>/Layer_FX_xxx`, `AVMP_<Module>/Menu_outfit_xxx` のように子を分ける)。

- 依存(`vpmDependencies`): `com.vrchat.avatars`, `nadena.dev.ndmf`, `nadena.dev.modular-avatar`
- 配布: GitHub Actions でタグ push → Release(zip + package.json)→ VPMリスティング(index.json)を生成。lilToonExMain と同じ方式。
- 導入: ALCOM/VCC に リポジトリURL を追加 → パッケージ追加(推奨)。Release の unitypackage も併記する。

### 8.1 配布

- 本リポジトリは開発中Private、配布開始時にPublicへ切り替える(Privateのままだと、Releaseのzipを ALCOM/VCC がダウンロードできないため)。
- VPMリスティングは MonakaLabo 共通のもの(`MonakaLabo/vpm`、ID `com.monakalabo.listing`)に集約する。各パッケージのリポジトリは Release(zip + package.json)を作るだけで、index.json は共通リスティング側が全パッケージのReleaseから生成する。利用者は URL 1つで MonakaLabo の全パッケージを追加できる。

## 9. スコープ外(v1)

- 衣装メッシュの着せ替え自体(MA Merge Armature 等で従来通り行う)
- VRCFury 専用の連携(VRCFury入りPrefabを Module の Prefab として入れることはできる)
- 複数バリアントの一括アップロード(将来検討)

## 10. ロードマップ

| 版 | 内容 |
| --- | --- |
| v0.1 ✅ | データモデル、AVMP Variant、NDMFプラグイン(MAコンポーネント生成)、最小のインスペクター |
| v0.2 ✅ | AVMP ウィンドウ: 管理画面の Parameter タブ(3ペイン、sceneごとの上書き編集)、sceneの追加 |
| v0.3 ✅ | 共通Moduleの編集タブ(Menu / Layer の専用UIは v0.7) |
| v0.4 ✅ | 統合 第1段階: スキャンと提案画面(読み取りのみ) |
| v0.5 ✅ | 統合 第2段階: 適用(Module作成、シーンの片付け) |
| v0.6 ✅ | Prefab タブ(管理画面・編集タブ)、共有 Module の scene ごとの上書き、上書きの一括解除、Blueprint ID の表示・重複警告・Detach |
| v0.7 ✅ | Menu タブ(差し込み先の編集、scene ごとのメニュー構成、Menu Slot の編集)、Layer タブ(controller の編集、レイヤー・animation 一覧、パス確認) |
| v0.8 ✅ | カード型のメイン画面(共通部分・scene のカードと Module のカード、詳細ウィンドウ、検索・並べ替え・絞り込み)。Module のライブラリ。旧タブを削除 |
| v0.9 ✅ | 編集用 scene(`Assets/AVMPscenes/`)の生成と再生成(差分の反映、外した Module の変更の記録と復元)、ビルドで置いたインスタンスを使う、元の scene の警告、検証、履歴とロールバック(zip バックアップ)、同期 bit 数の最低 / 推定、メニューの並び |
| 次 | GameObject から Module を作る、Release/VPM公開 |

## 11. 決定事項(2026-12-02)

1. 名称は **Avatar Variant Management Panel(AVMP)**。パッケージID `com.monakalabo.avmp`、リポジトリ `MonakaLabo/AvatarVariantManagementPanel`
2. Modular Avatar を必須依存とする
3. **バリアント(衣装)ごとに別の Blueprint ID** でアップロードする。帰結:
   - Saved パラメータの値はバリアント間で引き継がれない(衣装ごとに独立)。各衣装の初期状態は既定値で決まるので、`ParameterOverrides` で衣装ごとの既定値を指定できることが重要になる
   - パラメータ名はバリアント間で揃っていなくても動作上は問題ない。ただし共通Moduleのパラメータ名は全衣装で同一になるので、OSCツール等の外部連携は共通Moduleに寄せると扱いやすい
   - Family ウィンドウでは、各バリアントのシーン上の Blueprint ID(Pipeline Manager)を表示し、未設定や重複(2つの衣装が同じIDを指している)を検証で警告する
4. 配布時に本リポジトリを Public にする。リスティングは共通リスティング(8.1)
