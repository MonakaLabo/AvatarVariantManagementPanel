# Module カード型 UI への作り替え計画(v0.8 案)

## 結論
- メイン画面を「左: 共通部分 + scene のカード / 右: Module のカード一覧」の2ペインにする。
- 左でカードを選び、右で Module のカードをクリックして入れる / 外すを切り替える。
- データ(Family / Module / Variant)はほぼ今のまま使える。足すのは「Family に属する Module の一覧(ライブラリ)」だけ。
- 今の Parameter / Menu / Layer / Prefab タブは、メイン画面からなくす。中身は各カードの詳細画面に移す。

## 決まったこと(2026-12-04)
- ユーザーはコアな VRC Expression Parameters / Menu / FX を直接さわらない。共通部分としてツールに指定し、差分はすべて Module で持つ(text.md)。
- Module = GameObject(Prefab)+ FX レイヤー(+必要なら Parameters / Menu)を横につないだまとまり。名前と説明を付けられる。
- 左ペイン
  - 一番上に「共通部分」のカード。その下に水平線を引き、scene のカードを並べる。
  - 共通部分のカードも scene のカードと同じ扱い(選ぶと右ペインの青が変わる)。
- 右ペイン: Module のカード。選んでいるカードに入っている = 青、入っていない = いつもの灰色。
- Module のカードをダブルクリックすると詳細設定の画面が開く。名前もそこで変える。
- 右ペインで検索・ソート・フィルターができる。

## 画面

### 左ペイン
| カード | 表示する内容 |
|---|---|
| 共通部分(常に一番上) | 「共通部分」、Parameters: xx / 256 bits、Base の FX / Menu / Parameters の名前 |
| ── 水平線 ── | |
| scene | scene 名(ファイル名と同じ)、Parameters: xx / 256 bits(うち個別 xx bits)、Blueprint ID |

- bits が 256 を超えたら赤字。
- 「個別」は、その scene だけが使う Module の bits。
- カードのダブルクリック
  - 共通部分: Base の設定、メニュー構造、Slot の編集(今の Menu タブの中身)。
  - scene: パラメータの上書き、Blueprint ID、その scene のメニュー構成の確認。

### 右ペイン(Module のカード)
| 項目 | 内容 |
|---|---|
| 名前 | Module 名 |
| prefab | 参照している Prefab(なければ空) |
| parameters | xx bits(synced xx bits) |
| menu | 入る先の親メニューの名前。メニューがなければ「unavailable」 |
| FX | x Layers |
| ▼参照先一覧(折りたためる) | この Module を使っている scene の数と一覧 |

- 共通部分に入っている Module には「共通」の印を付ける。
- 上部にツールバー
  - 検索: 名前・説明・タグ
  - ソート: 名前 / bits / 参照数 / 青を先に
  - フィルター: すべて / 青だけ / 灰色だけ、Prefab あり / Menu あり / FX あり、タグ
- 「+ 新しい Module」ボタンと、統合ウィザードを開くボタンもここに置く。

### Module の詳細画面
- 別のウィンドウで開く(2026-12-04 変更)。詳細ウィンドウは常に1つだけで、別のカードを開くと、開いているウィンドウの表示をそれに書き換える。Esc で閉じる。
- 内容: 名前、説明、タグ、Prefab と生成先、Parameters の表、FX レイヤー、メニュー項目、Menu Installer の入れ先(menuRetargets)。
- 今の各タブの、Module ごとの描画処理(DrawDefinitionRows / DrawLayerEntries / DrawMenuEntries / DrawPrefabFields)を流用する。

## クリックの意味(今のデータとの対応)
| 左で選んでいるカード | Module の種類 | クリックで変わるもの |
|---|---|---|
| 共通部分 | どれでも | `family.commonModules` に入れる / 外す |
| scene | 共通の Module | `variant.excludedCommon` に入れる / 外す(青 ⇔ 灰色) |
| scene | それ以外 | `variant.modules` に入れる / 外す |

- 青 = `family.ResolveModules(variant)` に含まれる(共通部分を選んでいるときは `commonModules` に含まれる)。
- ダブルクリックは、1回目のクリックで切り替わった状態を元に戻してから詳細を開く(誤って入れ外ししないように)。
- 入れ外しは Undo できる。
- 入れ外ししても、カードはその場に残り色だけ変わる(ダブルクリックできるように)。見出し(共通 / scene 別)や「入っている順」「入っているものだけ」の並びは、左のカードをクリックし直すか、別のカードを選んで戻ったときに新しい状態にする(2026-12-04)。

## データの変更
- `AvatarFamily.modules`(ライブラリ)を追加する。どの scene にも入っていない Module も灰色のカードとして残すため。
  - 古い Family を開いたときは、`commonModules` とすべての `variant.modules` の和集合で自動的に埋める。
  - 統合で作った Module も、ここに登録する。
- Module の名前は、今のままアセット名を使う。重複していたらカードに警告を出す(禁止はしない)。
- 説明(`description`)とタグ(`tags`)は今のフィールドを使う。

## 進め方
1. データとロジック: ライブラリ、入れ外しの関数(AvmpEdit)、bits の集計、テスト。 ✅
2. メイン画面: 2ペイン、左のカード、右のカード一覧(折り返して並べる)、青 / 灰色の切り替え。 ✅
3. 詳細画面: Module、共通部分、scene。 ✅
4. 検索・ソート・フィルター。 ✅
5. 古いタブを削除し、ドキュメントとバージョンを更新する(0.8.0)。✅ scene の追加(左下の「+ scene」)と既存 Module の追加(「+ Module」のメニュー、ドラッグ)は新しい画面に移した。
6. accAVMP の Salt(Module 27個)で使い勝手を確認する。✅(2026-12-04)
   - 確認したこと: 720×400 / 1100×640 / 1600×900 での表示、すべての詳細画面(Module 27個 × 共通・各 scene、共通部分、scene)を描いてエラーなし。1回の描画は 5〜30 ms 程度(最初の1回だけ約 260 ms)。
   - 直したこと:
     - scene で外した共通の Module は、灰色だけでは共通と分からないので、印を「除外」にした。
     - Module の詳細で、Prefab 内の MA が足すパラメータが多いと FX・Menu が下に押し出されるので、9 個以上ならたたんで個数だけ出す。
     - 共通部分の詳細で「Descriptor のまま」のとき、Base の欄がビルドに使われないこと(統合の基準には使う)を書いた。
   - 手で触っての確認(クリック・ダブルクリック・ドラッグ・「+ Module」のメニュー)はまだ。

## まだ決めていないこと
- Module のカードに、サムネイル(Prefab のプレビュー)を出すか。
- 動かせないギミック(scene に残すもの)を、scene のカードでどう見せるか。
- 新しい Module を作る操作(GameObject をドラッグして作るなど)の詳細。
