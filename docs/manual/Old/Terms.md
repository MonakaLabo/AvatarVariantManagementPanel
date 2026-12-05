# 用語とメイン画面

AVMP で使う言葉と、AVMP ウィンドウ(メイン画面)の見方です。

## 用語

### Family

同じアバター(同じアバターのパッケージ)から作った改変をまとめる単位です。Avatar Family アセットとして作ります。
Project で Create → MonakaLabo → AVMP → Avatar Family。
1 つの Family に、複数の scene と Module が入ります。

### scene

Family に登録した、アバターの改変 1 つ分です。衣装違いなど、アップロードするアバター 1 体にあたります。
scene のアバターには AVMP Variant のコンポーネントを付けて、どの Family のどの scene かを示します。

### Module

ギミック 1 つ分の単位です。Parameter・FX の Layer・Menu・Prefab をまとめて持ちます。
既存の Animator Controller や animation をそのまま入れられます。
ビルド時に、AVMP が Modular Avatar のコンポーネントに変換してアバターに合成します。

### 共通部分 と 共通 Module

共通部分は、全 scene に適用される部分です。Base(→ [Base](Base.md))と、共通 Module からなります。
共通 Module は標準で全 scene に適用されます。特定の scene だけ外したいときは、その scene で「除外」できます。
共通部分を汚さずに「この衣装だけ外す」ができます。

### scene 別 Module

共通部分に入っていない Module です。scene 毎に、使う scene にだけ適用します。

### 適用 / 不適用 / 除外

- **適用**: その scene のアバターに、Module を入れること
- **不適用**: 入れないこと
- **除外**: 共通 Module を、特定の scene だけ不適用にすること

適用・不適用を変えても、scene のファイルはすぐには変わりません。ビルド時に、設定通りに Module が合成されます。
編集用 scene を使っている場合は、「再生成…」で scene にも反映します。

### 編集用 scene

AVMP が `Assets/AVMPscenes/` に作る、作業用の scene のコピーです。
適用されている Module の Prefab が配置された状態になるので、scene の見た目を設定通りに揃えられます。
元の scene はそのまま残りますが、以後は使用しません。

## メイン画面の見方

左に共通部分と scene のカード、右に Module のカードが並びます。
左で選んだもの(共通部分か、ある scene)に対して、右の Module を適用・不適用します。

### 左のカード

- **bit 数**: Synced Parameter の bit 数です。「最低」「推定」の意味は [Synced Parameter の bit 数](SyncedBits.md) を見てください。
  「うち個別」は、その scene だけで足している分です。
- **Blueprint ID**: 前回確認したときの Blueprint ID。他の scene と重複していると赤く表示されます。
- **編集用 scene**: 編集用 scene の状態。Module の適用・不適用を変えて、まだ反映していないときは知らせます。

### 右のカードの色

scene を選んでいるとき:

| 色 | 意味 |
|---|---|
| 橙 | 共通部分から適用されている Module |
| 青 | この scene だけに適用している Module |
| 灰色 | 不適用の Module |

共通 Module のカードには「共通」、この scene で除外しているものには「除外」の印が付きます。

カードをクリックすると適用・不適用を切り替え、ダブルクリックで詳細ウィンドウを開きます。
共通部分を選んでいるときは、クリックで共通部分に入れる・外すを切り替えます。

### 右のカードの見出し

- **共通 Module(適用中 / 全体)**: 共通部分に入っている Module
- **scene 別 Module(適用中 / 全体)**: 共通部分に入っていない Module

見出しをクリックすると折りたためます。
