# Synced Parameter の bit 数

VRChat のアバターは、同期する Parameter(Synced Parameter)の合計が **256 bit** までと決まっています。
超えるとアップロードできません。
AVMP は scene 毎にこの bit 数を集計して、カードと詳細ウィンドウに出します。

## 何を数えているか

scene 毎に、次のものの Synced Parameter を、同じ名前は 1 回だけ数えます。

- その scene に適用されている Module の Parameter(Module の定義と、Module の Prefab の中の MA が追加するもの)
- Base、または scene のアバターの Descriptor の Expression Parameters
- scene のアバターに直接配置した MA のコンポーネントが追加する Parameter

最後の 2 つは scene を開いたときに読み込みます(詳細ウィンドウの「scene 側の Parameter」)。

## 「最低」と「推定」

AVMP が数えられない Parameter があります。代表的なのは、VRCFury がビルド時に追加する Parameter です。
そのため、表示は 2 種類あります。

### 最低

AVMP が自動で集計した分だけです。VRCFury などがビルド時に追加する分は入っていません。
実際の bit 数は、これ以上になります。

### 推定

一度ビルド(アップロード、または Build & Test)すると、AVMP はそのときの実際の bit 数を記録します。
実際の bit 数と AVMP の集計との差を「集計できなかった分」として覚え、次からは次のように表示します。

```
推定 = AVMP の自動集計 + 前回のビルドで集計できなかった分
```

たとえば前回のビルドで、実際が 180 bits、AVMP の集計が 160 bits なら、集計できなかった分は +20 です。
その後 Module を足して AVMP の集計が 170 bits になったら、推定は 190 bits です。

VRCFury の設定を大きく変えたときは、推定がずれます。もう一度ビルドすると直ります。

## 「うち個別」

scene の bit 数のうち、共通部分(Base と共通 Module)以外が足している分です。
その scene だけの Module と、scene に直接配置したものが入ります。
同じ Family の scene 同士で bit 数が違うとき、どこで差が出ているかの目安になります。

## 超えそうなとき

- 推定が 256 を超えると、検証で警告が出ます。
- 最低の時点で 256 を超えると、エラーになります。
- 減らすには、使っていない Module を不適用にするか、Parameter を Bool にまとめる、同期しなくてよいものを非同期にする、などがあります。
  scene 毎に Sync を変えたいときは、詳細ウィンドウの「この scene での値」で上書きできます(自分以外から見た挙動が変わるので注意してください)。
