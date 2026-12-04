# AVMP の画面の文 一覧(書き換え用)

パッケージの .cs から、日本語を含む文字列を全部抜き出したもの(コメントは除く)。2026-12-04、v0.9.0 時点。

## 書き方
- 各項目の `新:` の後ろに、書き換えた文を書く。空のままなら変えない。
- `{...}` は、そこに値(名前や数)が入る印。中身は変えずに、置く位置だけ動かしてよい。消したいときは相談して。
- `\n` は改行。`\"` は " のこと。
- 同じ文が何か所かにあるものは 1 つにまとめた(「ほか n か所」)。全部同じに置き換える。
- 1 つの文が `{...}` の中で別の短い文を使っていることがある(例: 「変更なし」)。その短い文も別の項目として出ている。
- 長い文が、いくつかの項目に分かれていることがある(コードの中で文をつないでいる所)。続きの項目と合わせて読んで。
- 「種類」は、どこに出る文かの目安(自動で判定したので、外れていることもある)。
- 画面に出ない文(判定に使う名前など)は除いた: メニューの「次へ」ページを見分けるための `次へ`。
- 英語だけの文(`+ Module`、`×` など)は入っていない。直したいものがあれば別に言って。


## Editor/Build/AvmpBuildMeasure.cs

### T0001  コンソールのログ  `Editor/Build/AvmpBuildMeasure.cs:47`
元: [AVMP] ビルド時の bit 数を記録できませんでした: {e.Message}
新: 

### T0002  コンソールのログ  `Editor/Build/AvmpBuildMeasure.cs:61`
元: [AVMP] {(string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName)}: 同期パラメータ {bits} bits(AVMP の数え {counted}、差 {(diff >= 0 ? "+" : "")}{diff})
新: 


## Editor/Build/AvmpMenuOrderer.cs

### T0004  メッセージ(検証・結果)  `Editor/Build/AvmpMenuOrderer.cs:45`
元: メニュー '{order.path}' が見つからないので、並べ替えません
新: 


## Editor/Build/AvmpPlugin.cs

### T0005  コンソールのログ  `Editor/Build/AvmpPlugin.cs:69`
元: [AVMP] Family またはバリアント '{binding.variantId}' が見つかりません: {avatarRoot.name}
新: 

### T0006  コンソールのログ  `Editor/Build/AvmpPlugin.cs:92`
元: [AVMP] '{go.name}' は入っていない Module のインスタンスなので、ビルドでは取り除きます(AVMP ウィンドウで再生成してください)
新: 

### T0007  コンソールのログ  `Editor/Build/AvmpPlugin.cs:118`
元: [AVMP] Module '{module.name}' の生成先 '{module.prefabParentPath}' が見つからないため、アバター直下に置きます
新: 

### T0008  コンソールのログ  `Editor/Build/AvmpPlugin.cs:143`
元: [AVMP] Module '{module.name}' の Menu Installer '{r.installerPath}' が見つかりません
新: 

### T0009  コンソールのログ  `Editor/Build/AvmpPlugin.cs:149`
元: [AVMP] Module '{module.name}' のメニュー階層 '{r.targetPath}' が見つからないため、ルートに入れます
新: 

### T0010  コンソールのログ  `Editor/Build/AvmpPlugin.cs:241`
元: [AVMP] Module '{module.name}' のメニュー階層 '{entry.targetPath}' が見つからないため、ルートに入れます
新: 

### T0011  コンソールのログ  `Editor/Build/AvmpPlugin.cs:252`
元: [AVMP] Module '{module.name}' の Slot '{entry.slotId}' が見つかりません
新: 


## Editor/EditScene/AvmpEditSceneCheck.cs

### T0012  ラベル・文  `Editor/EditScene/AvmpEditSceneCheck.cs:38`
元: {Label(v)}: 編集用 scene が見つかりません(消したか移動した可能性があります)。scene の詳細で scene を設定し直してください。
新: 

### T0013  ラベル・文  `Editor/EditScene/AvmpEditSceneCheck.cs:52`
元: {Label(v)}: Module の入れ外しが編集用 scene に反映されていません。「再生成…」で反映できます(アップロードは設定どおりになります)。
新: 

### T0014  その他(画面の文の一部)  `Editor/EditScene/AvmpEditSceneCheck.cs:65`
元: (削除済み){i.name}
新: 

### T0015  ラベル・文  `Editor/EditScene/AvmpEditSceneCheck.cs:67`
元: {Label(v)}: 入っていない Module のインスタンスが編集用 scene に残っています: {names}。アップロードでは取り除かれます。「再生成…」で取り除けます(変更は記録します)。
新: 

### T0016  ラベル・文  `Editor/EditScene/AvmpEditSceneCheck.cs:74`
元: {Label(v)}: {g.Key.name} のインスタンスが {g.Count()} 個あります。アップロードでは最初の 1 個だけを使い、残りは取り除きます。不要な方を消してください。
新: 

### T0017  ラベル・文  `Editor/EditScene/AvmpEditSceneCheck.cs:83`
元: {Label(v)}: 入っている Module が編集用 scene に置かれていません: {string.Join(", ", missing.Select(m => m.name))}。アップロードでは Prefab から置かれます。「再生成…」で置けます。
新: 


## Editor/EditScene/AvmpEditSceneGenerator.cs

### T0018  その他(画面の文の一部)  `Editor/EditScene/AvmpEditSceneGenerator.cs:59`
元: scene が設定されていません
新: 

### T0019  その他(画面の文の一部)  `Editor/EditScene/AvmpEditSceneGenerator.cs:65`
元: {p.destPath} が既にあります(別の scene と同じ名前です。どちらかの名前を変えてください)
新: 

### T0020  Undo の名前  `Editor/EditScene/AvmpEditSceneGenerator.cs:99`
元: AVMP: 編集用 scene を生成
新: 

### T0021  メッセージ(検証・結果)  `Editor/EditScene/AvmpEditSceneGenerator.cs:115`
元: {label}: {p.sourcePath} を {p.destPath} にコピーできませんでした
新: 

### T0022  メッセージ(検証・結果)  `Editor/EditScene/AvmpEditSceneGenerator.cs:132`
元: {label}: {p.destPath} にアバターが見つかりません
新: 

### T0023  文の一部(結果・説明)  `Editor/EditScene/AvmpEditSceneGenerator.cs:146`
元: {p.sourcePath} をコピーして作りました
新: 

### T0024  文の一部(結果・説明)  `Editor/EditScene/AvmpEditSceneGenerator.cs:228`
元: 置いた: 
新: 

### T0025  文の一部(結果・説明)  `Editor/EditScene/AvmpEditSceneGenerator.cs:229`
元: 取り除いた: 
新: 

### T0026  文の一部(結果・説明)  `Editor/EditScene/AvmpEditSceneGenerator.cs:230` (ほか 1 か所)
元: 変更なし
新: 

### T0027  その他(画面の文の一部)  `Editor/EditScene/AvmpEditSceneGenerator.cs:241`
元: {name}: {(changes.Count == 0 ? "変更なし" : string.Join(" ", changes))}
新: 

### T0028  履歴の要約  `Editor/EditScene/AvmpEditSceneGenerator.cs:246`
元: (削除済み){r.moduleName ?? r.objectName}
新: 


## Editor/EditScene/AvmpGenerateWindow.cs

### T0029  ステップの名前  `Editor/EditScene/AvmpGenerateWindow.cs:25`
元: 内容の確認
新: 

### T0030  ステップの名前  `Editor/EditScene/AvmpGenerateWindow.cs:25`
元: 結果
新: 

### T0031  ラベルとツールチップ  `Editor/EditScene/AvmpGenerateWindow.cs:36`
元: AVMP 編集用 scene
新: 

### T0032  注意書き(枠)  `Editor/EditScene/AvmpGenerateWindow.cs:59`
元: AVMP ウィンドウの「編集用 scene を生成」から開いてください。
新: 

### T0033  見出しと説明  `Editor/EditScene/AvmpGenerateWindow.cs:103`
元: ステップ 1 / 2  編集用 scene を生成
新: 

### T0034  見出しと説明  `Editor/EditScene/AvmpGenerateWindow.cs:103`
元: ステップ 1 / 2  再生成
新: 

### T0035  見出しと説明  `Editor/EditScene/AvmpGenerateWindow.cs:105`
元: scene をコピーして {AvmpEditSceneGenerator.Folder}/ に編集用 scene を作り、入っている Module の Prefab を置きます。以後は編集用 scene を開いて作業します(元の scene はそのまま残りますが、使いません)。
新: 

### T0036  見出しと説明  `Editor/EditScene/AvmpGenerateWindow.cs:106`
元: Module の入れ外しを、編集用 scene に反映します。入った Module は置き、外れた Module は取り除きます(位置などの変更は記録して、また入れたときに戻します)。ほかの物には触りません。
新: 

### T0037  注意書き(枠)  `Editor/EditScene/AvmpGenerateWindow.cs:111`
元: 実行すると、対象の scene を開いて反映し、保存します。開いている scene に保存していない変更があるときは、先に保存するか聞きます。\n記録は履歴に残り、あとから見たり戻したりできます。
新: 

### T0038  その他(画面の文の一部)  `Editor/EditScene/AvmpGenerateWindow.cs:139`
元: 新しく作る: {p.sourcePath} → {p.destPath}
新: 

### T0039  その他(画面の文の一部)  `Editor/EditScene/AvmpGenerateWindow.cs:139`
元: 再生成: {p.destPath}
新: 

### T0040  その他(画面の文の一部)  `Editor/EditScene/AvmpGenerateWindow.cs:140`
元: (変更なし)
新: 

### T0041  ラベル・文  `Editor/EditScene/AvmpGenerateWindow.cs:142`
元: 前回: {v.generatedAt}
新: 

### T0042  ラベル・文  `Editor/EditScene/AvmpGenerateWindow.cs:143`
元: + 置く
新: 

### T0043  ラベル・文  `Editor/EditScene/AvmpGenerateWindow.cs:144` (ほか 1 か所)
元: − 取り除く
新: 

### T0044  見出しと説明  `Editor/EditScene/AvmpGenerateWindow.cs:159`
元: ステップ 2 / 2  結果
新: 

### T0045  見出しと説明  `Editor/EditScene/AvmpGenerateWindow.cs:159`
元: 編集用 scene に反映して保存しました。AVMP ウィンドウの scene のカードから開けます。
新: 

### T0046  ラベル・文  `Editor/EditScene/AvmpGenerateWindow.cs:170`
元: 履歴に記録しました: {_report.entry.at}  {_report.entry.summary}
新: 

### T0047  ボタン  `Editor/EditScene/AvmpGenerateWindow.cs:182` (ほか 9 か所)
元: キャンセル
新: 

### T0048  ボタン  `Editor/EditScene/AvmpGenerateWindow.cs:186`
元: 実行({targets.Count} scene)
新: 

### T0049  ボタン  `Editor/EditScene/AvmpGenerateWindow.cs:193` (ほか 2 か所)
元: 閉じる
新: 

### T0050  その他(画面の文の一部)  `Editor/EditScene/AvmpGenerateWindow.cs:202`
元: 編集用 scene に反映しています…
新: 


## Editor/EditScene/AvmpHistoryWindow.cs

### T0051  ラベルとツールチップ  `Editor/EditScene/AvmpHistoryWindow.cs:34`
元: AVMP 履歴
新: 

### T0052  注意書き(枠)  `Editor/EditScene/AvmpHistoryWindow.cs:49`
元: AVMP ウィンドウの「履歴…」から開いてください。
新: 

### T0053  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:55`
元: {family.name} の履歴
新: 

### T0054  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:56`
元: 生成・再生成・ロールバックの記録です。件を開くと中身が見られ、その時点に戻せます(入れ外しの設定と Module のインスタンス。Module の中身と、Module ではない物への手作業は戻しません)。
新: 

### T0055  注意書き(枠)  `Editor/EditScene/AvmpHistoryWindow.cs:62`
元: まだ履歴がありません。AVMP ウィンドウの「編集用 scene を生成…」で始まります。
新: 

### T0056  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:73`
元: 生成
新: 

### T0057  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:74`
元: 再生成
新: 

### T0058  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:75`
元: ロールバック
新: 

### T0059  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:85`
元: (今の状態)
新: 

### T0060  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:85`
元: {e.at}  {KindLabel(e.kind)}{(latest ? "(今の状態)" : "")}
新: 

### T0061  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:95`
元: この時点に戻すと
新: 

### T0062  ボタン  `Editor/EditScene/AvmpHistoryWindow.cs:103`
元: この時点に戻す…
新: 

### T0063  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:120`
元: + 置いた
新: 

### T0064  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:121`
元: − 取り除いた
新: 

### T0065  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:122`
元: 置いてあった Module
新: 

### T0066  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:125`
元: {AvmpEditSceneGenerator.ModuleName(r)} のヒント: {string.Join(" / ", r.hints)}
新: 

### T0067  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:127`
元: Module ではない物(増えた): 
新: 

### T0068  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:128`
元: Module ではない物(消えた): 
新: 

### T0069  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:143`
元: + 置き直す
新: 

### T0070  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:145`
元: 変更(位置など)を戻す
新: 

### T0071  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:159`
元: AVMP: この時点に戻す
新: 

### T0072  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:160`
元: {e.at} の状態に戻します。\n\n
新: 

### T0073  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:161`
元: ・入れ外しの設定と、編集用 scene の Module のインスタンス(置く・取り除く・位置などの変更)を戻します。\n
新: 

### T0074  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:162`
元: ・Module の中身(Prefab 本体・FX・メニュー)と、Module ではない物への手作業は戻しません。\n
新: 

### T0075  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:163`
元: ・戻すと履歴に 1 件増えます(この操作も後から戻せます)。\n\n
新: 

### T0076  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:164`
元: 戻す前に、今の scene を zip でバックアップしますか？({AvmpRollback.BackupFolder}/)
新: 

### T0077  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:165`
元: バックアップして戻す
新: 

### T0078  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:165`
元: バックアップせずに戻す
新: 

### T0079  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:170`
元: ロールバックしています…
新: 

### T0080  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:172`
元: {e.at} の状態に戻しました
新: 

### T0081  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:206`
元: バックアップ
新: 

### T0082  ラベル・文  `Editor/EditScene/AvmpHistoryWindow.cs:209`
元: まだありません(ロールバックのときに作れます)。
新: 

### T0083  ボタン  `Editor/EditScene/AvmpHistoryWindow.cs:221`
元: このバックアップに戻す…
新: 

### T0084  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:233`
元: AVMP: バックアップに戻す
新: 

### T0085  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:234`
元: 「{name}」の編集用 scene を、{Path.GetFileName(b.zipPath)}({b.at})の内容で上書きします。\n\n
新: 

### T0086  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:235`
元: ・この scene の入れ外しの設定も、バックアップしたときの設定に戻します(共通 Module は変えません)。\n
新: 

### T0087  ダイアログ  `Editor/EditScene/AvmpHistoryWindow.cs:236`
元: ・今の scene の内容は消えます。必要なら先に別のロールバックでバックアップしてください。
新: 

### T0088  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:237`
元: 上書きして戻す
新: 

### T0089  その他(画面の文の一部)  `Editor/EditScene/AvmpHistoryWindow.cs:240`
元: バックアップ {Path.GetFileName(b.zipPath)} に戻しました
新: 


## Editor/EditScene/AvmpInstanceRecorder.cs

### T0090  文の一部(結果・説明)  `Editor/EditScene/AvmpInstanceRecorder.cs:58`
元: アバターの外の物への参照: {mod.propertyPath} → {mod.objectReference.name}
新: 

### T0091  文の一部(結果・説明)  `Editor/EditScene/AvmpInstanceRecorder.cs:67`
元: 足した子オブジェクト: {PathFrom(instance.transform, added.instanceGameObject.transform)}
新: 

### T0092  文の一部(結果・説明)  `Editor/EditScene/AvmpInstanceRecorder.cs:73`
元: 足したコンポーネント: {c.GetType().Name}({Where(instance.transform, c.transform)})
新: 

### T0093  文の一部(結果・説明)  `Editor/EditScene/AvmpInstanceRecorder.cs:79`
元: 外したコンポーネント: {c.GetType().Name}({Where(sourceRoot, c.transform)})
新: 

### T0094  文の一部(結果・説明)  `Editor/EditScene/AvmpInstanceRecorder.cs:85`
元: 消した子オブジェクト: {Where(sourceRoot, go.transform)}
新: 

### T0095  メッセージ(検証・結果)  `Editor/EditScene/AvmpInstanceRecorder.cs:104` (ほか 1 か所)
元: (ルート)
新: 

### T0096  メッセージ(検証・結果)  `Editor/EditScene/AvmpInstanceRecorder.cs:104`
元: {(string.IsNullOrEmpty(c.targetPath) ? "(ルート)" : c.targetPath)} の {c.targetType}.{c.propertyPath}(Prefab に見つかりません)
新: 

### T0097  メッセージ(検証・結果)  `Editor/EditScene/AvmpInstanceRecorder.cs:113`
元: (アバターの外)
新: 

### T0098  メッセージ(検証・結果)  `Editor/EditScene/AvmpInstanceRecorder.cs:113`
元: {c.propertyPath} の参照先 {c.sceneReferencePath ?? "(アバターの外)"}(scene に見つかりません)
新: 

### T0099  ラベル・文  `Editor/EditScene/AvmpInstanceRecorder.cs:152` (ほか 4 か所)
元: ルート
新: 


## Editor/EditScene/AvmpOriginalSceneWarning.cs

### T0100  その他(画面の文の一部)  `Editor/EditScene/AvmpOriginalSceneWarning.cs:63`
元: 「{scene.name}」は AVMP で編集用 scene を作る前の scene です。ここでの変更は、編集用 scene にもアップロードにも入りません。編集用: {EditScenePath(v)}
新: 

### T0101  その他(画面の文の一部)  `Editor/EditScene/AvmpOriginalSceneWarning.cs:65` (ほか 1 か所)
元: (なし)
新: 

### T0102  ボタン  `Editor/EditScene/AvmpOriginalSceneWarning.cs:88` (ほか 1 か所)
元: 編集用を開く
新: 


## Editor/EditScene/AvmpRollback.cs

### T0103  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:67` (ほか 1 か所)
元: 編集用 scene が見つかりません
新: 

### T0104  その他(画面の文の一部)  `Editor/EditScene/AvmpRollback.cs:72`
元: この時点ではまだ生成していません(そのままにします)
新: 

### T0105  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:108`
元: 戻す先の履歴が見つかりません
新: 

### T0106  ラベル・文  `Editor/EditScene/AvmpRollback.cs:121`
元: バックアップ: {Label(p.variant)}
新: 

### T0107  ラベル・文  `Editor/EditScene/AvmpRollback.cs:125`
元: {Label(p.variant)}: バックアップできませんでした({e.Message})。戻すのをやめました。
新: 

### T0108  その他(画面の文の一部)  `Editor/EditScene/AvmpRollback.cs:131`
元: AVMP: ロールバック
新: 

### T0109  ラベル・文  `Editor/EditScene/AvmpRollback.cs:146`
元: {Label(v)}: {p.scenePath} にアバターが見つかりません
新: 

### T0110  履歴の要約  `Editor/EditScene/AvmpRollback.cs:161`
元: {source.at} の状態に戻した
新: 

### T0111  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:181`
元: {AvmpEditSceneGenerator.ModuleName(r)}: Module が削除されているので置けません
新: 

### T0112  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:194`
元: {inst.module.name}: 置き場所 {record.parentPath} が見つからないので、場所はそのままにしました。
新: 

### T0113  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:198`
元: {inst.module.name}: 戻せなかった変更 — {f}
新: 

### T0114  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:205`
元: {inst.module.name} のインスタンスが2つ以上あります({AvmpInstanceRecorder.PathFrom(root, inst.transform)})。片方を消してください。
新: 

### T0115  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:219`
元: {pair.Key.name}: Prefab がないので置けません
新: 

### T0116  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:332`
元: scene「{info.variantId}」が Family にありません
新: 

### T0117  ラベル・文  `Editor/EditScene/AvmpRollback.cs:338`
元: {Label(v)}: 戻す先の scene が分かりません
新: 

### T0118  メッセージ(検証・結果)  `Editor/EditScene/AvmpRollback.cs:348`
元: {Path.GetFileName(info.zipPath)} に scene が入っていません
新: 

### T0119  Undo の名前  `Editor/EditScene/AvmpRollback.cs:373`
元: AVMP: バックアップから戻す
新: 

### T0120  ラベル・文  `Editor/EditScene/AvmpRollback.cs:388`
元: {Label(v)}: 戻した scene にアバターが見つかりません
新: 

### T0121  ラベル・文  `Editor/EditScene/AvmpRollback.cs:402`
元: {Label(v)}: バックアップ {Path.GetFileName(info.zipPath)} から戻した
新: 

### T0122  ラベル・文  `Editor/EditScene/AvmpRollback.cs:408`
元: {Path.GetFileName(info.zipPath)} の内容に戻しました
新: 


## Editor/EditScene/AvmpSceneSync.cs

### T0123  Undo の名前  `Editor/EditScene/AvmpSceneSync.cs:68` (ほか 1 か所)
元: AVMP: scene に反映
新: 

### T0124  メッセージ(検証・結果)  `Editor/EditScene/AvmpSceneSync.cs:74`
元: {dup.module.name} のインスタンスが2つ以上あります({AvmpInstanceRecorder.PathFrom(avatar.transform, dup.transform)})。片方を消してください。
新: 

### T0125  メッセージ(検証・結果)  `Editor/EditScene/AvmpSceneSync.cs:121`
元: {m.name}: 置き場所 {path} が見つからないので、アバター直下に置きました。
新: 

### T0126  Undo の名前  `Editor/EditScene/AvmpSceneSync.cs:124`
元: AVMP: Module を置く
新: 

### T0127  メッセージ(検証・結果)  `Editor/EditScene/AvmpSceneSync.cs:134`
元: {m.name}: 戻せなかった変更 — {f}
新: 

### T0128  メッセージ(検証・結果)  `Editor/EditScene/AvmpSceneSync.cs:139`
元: {m.name}: 前に外したときは、次の変更もありました(自動では戻していません)\n  
新: 


## Editor/EditScene/AvmpSettingsSnapshotUtil.cs

### T0129  履歴の要約  `Editor/EditScene/AvmpSettingsSnapshotUtil.cs:27`
元: AVMP: 設定を戻す
新: 


## Editor/Inspector/AvatarFamilyEditor.cs

### T0130  ボタン  `Editor/Inspector/AvatarFamilyEditor.cs:13`
元: AVMP ウィンドウで開く
新: 

### T0131  ラベル・文  `Editor/Inspector/AvatarFamilyEditor.cs:28` (ほか 1 か所)
元: 推定
新: 

### T0132  ラベル・文  `Editor/Inspector/AvatarFamilyEditor.cs:28` (ほか 1 か所)
元: 最低
新: 

### T0133  その他(画面の文の一部)  `Editor/Inspector/AvatarFamilyEditor.cs:28`
元: {(string.IsNullOrEmpty(v.displayName) ? v.id : v.displayName)}: {(v.UncountedBits.HasValue ? "推定" : "最低")} {bits} / {AvmpValidator.MaxSyncedBits}
新: 

### T0134  注意書き(枠)  `Editor/Inspector/AvatarFamilyEditor.cs:36` (ほか 1 か所)
元: 問題は見つかりませんでした。
新: 


## Editor/Inspector/AvmpVariantBindingEditor.cs

### T0135  注意書き(枠)  `Editor/Inspector/AvmpVariantBindingEditor.cs:22`
元: Family を指定し、バリアントを1つ以上作成してください。
新: 

### T0136  注意書き(枠)  `Editor/Inspector/AvmpVariantBindingEditor.cs:34`
元: バリアント '{idProp.stringValue}' が Family にありません。
新: 

### T0137  ラベル・文  `Editor/Inspector/AvmpVariantBindingEditor.cs:40`
元: {(variant.UncountedBits.HasValue ? "推定" : "最低")} {bits} / {Validation.AvmpValidator.MaxSyncedBits}
新: 

### T0138  その他(画面の文の一部)  `Editor/Inspector/AvmpVariantBindingEditor.cs:46` (ほか 3 か所)
元: 共通
新: 

### T0139  その他(画面の文の一部)  `Editor/Inspector/AvmpVariantBindingEditor.cs:46` (ほか 2 か所)
元: 個別
新: 


## Editor/Integrate/AvmpBaseFxFinder.cs

### T0140  文の一部(結果・説明)  `Editor/Integrate/AvmpBaseFxFinder.cs:37`
元: 素体 Prefab({string.Join(", ", prefabs.Take(3))})に付いている FX
新: 

### T0141  文の一部(結果・説明)  `Editor/Integrate/AvmpBaseFxFinder.cs:38`
元: scene の FX と一致するレイヤー {matchedLayers} / {totalLayers}
新: 

### T0142  文の一部(結果・説明)  `Editor/Integrate/AvmpBaseFxFinder.cs:39`
元: ⚠ {string.Join(", ", usedByScenes)} のアバターが直接使っている(改変済みの可能性が高い)
新: 

### T0143  文の一部(結果・説明)  `Editor/Integrate/AvmpBaseFxFinder.cs:40`
元: どの scene のアバターにも直接は付いていない
新: 

### T0144  その他(画面の文の一部)  `Editor/Integrate/AvmpBaseFxFinder.cs:95`
元: アバターの元になった素体の Prefab が見つかりませんでした(アバターが Prefab ではない可能性があります)。素体のパッケージに入っている FX を手で指定してください。
新: 

### T0145  その他(画面の文の一部)  `Editor/Integrate/AvmpBaseFxFinder.cs:139`
元: 素体のフォルダに FX が見つかりませんでした。素体のパッケージに入っている FX を手で指定してください。
新: 

### T0146  その他(画面の文の一部)  `Editor/Integrate/AvmpBaseFxFinder.cs:140`
元: はっきりおすすめできる FX はありませんでした。下の候補の説明を見て選んでください。
新: 


## Editor/Integrate/AvmpIntegrateWindow.cs

### T0147  ステップの名前  `Editor/Integrate/AvmpIntegrateWindow.cs:43`
元: 準備
新: 

### T0148  ステップの名前  `Editor/Integrate/AvmpIntegrateWindow.cs:43`
元: 結果の確認
新: 

### T0149  ステップの名前  `Editor/Integrate/AvmpIntegrateWindow.cs:43`
元: 移すものを選ぶ
新: 

### T0150  ステップの名前  `Editor/Integrate/AvmpIntegrateWindow.cs:43`
元: 適用
新: 

### T0151  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:47` (ほか 2 か所)
元: Base(素体標準)
新: 

### T0152  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:47`
元: 素体に最初から入っているもの。移さず、アバターの Descriptor に残します。
新: 

### T0153  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:48`
元: 全 scene に同じ中身があるもの。全 scene で使う共通 Module にします。
新: 

### T0154  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:49`
元: 一部共通
新: 

### T0155  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:49`
元: 2つ以上の scene に同じ中身があるもの。それらの scene で共有する Module にします。
新: 

### T0156  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:50`
元: 1つの scene にだけあるもの。その scene の Module にします。
新: 

### T0157  ラベルとツールチップ  `Editor/Integrate/AvmpIntegrateWindow.cs:56`
元: AVMP 統合
新: 

### T0158  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:73`
元: scene を調べています…
新: 

### T0159  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:98`
元: レポートをコピー
新: 

### T0160  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:98`
元: スキャン結果をテキストでコピーします(不具合の報告用)
新: 

### T0161  ラベルとツールチップ  `Editor/Integrate/AvmpIntegrateWindow.cs:101`
元: クリップボードにコピーしました
新: 

### T0162  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:108`
元: AVMP ウィンドウの「統合開始」から開いてください。
新: 

### T0163  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:165`
元: 戻る
新: 

### T0164  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:173`
元: スキャンして次へ
新: 

### T0165  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:181`
元: 次へ: 移すものを選ぶ
新: 

### T0166  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:186`
元: 次へ: 内容を確認
新: 

### T0167  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:192`
元: 適用する
新: 

### T0168  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:206`
元: ステップ 1 / 4  準備
新: 

### T0169  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:207`
元: scene ごとに改変してあるアバターを、AVMP の管理に移します。各 scene のアバターを調べて、全 scene で同じギミックは共通 Module に、
新: 

### T0170  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:208`
元: 一部の scene にだけあるギミックは scene ごとの Module にまとめます。\nまず、対象の scene と、比較の基準になる素体の FX を確認してください。
新: 

### T0171  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:210`
元: 対象の scene
新: 

### T0172  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:220`
元: scene を2つ以上追加してください(AVMP ウィンドウの左下「+ scene」)。
新: 

### T0173  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:224`
元: 素体の FX(Base Fx)
新: 

### T0174  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:226`
元: どこまでを「素体」としてアバターに残すかを決める基準です。この FX に入っているレイヤー(表情・耳・AFK など)は、どの scene でもアバターにそのまま残します。
新: 

### T0175  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:227`
元: 入っていないもの(衣装の切替や追加したギミック)は、Module に切り出して scene ごとに管理します。
新: 

### T0176  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:230`
元: 選び方: 素体のパッケージに、衣装の切替を含まない「改変ベース用」の FX(着せ替え用・Kisekae など)があれば、それを選んでください。
新: 

### T0177  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:231`
元: 衣装の切替まで入った「全部入り」の FX を選ぶと、衣装の切替も素体扱いになり、scene ごとの衣装の違いを Module で管理しにくくなります。
新: 

### T0178  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:232`
元: アバターに付けて改変した FX は選ばないでください。\n下の候補から「これを使う」で選べます。
新: 

### T0179  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:239`
元: スキャンでは何も変更しません。閉じている scene は一時的に開いて調べ、すぐ閉じます。
新: 

### T0180  Undo の名前  `Editor/Integrate/AvmpIntegrateWindow.cs:247`
元: AVMP: Base Fx を設定
新: 

### T0181  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:257`
元: 素体の FX を探しています…
新: 

### T0182  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:279`
元: 候補を探す
新: 

### T0183  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:279`
元: 探し直す
新: 

### T0184  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:280`
元: 各 scene のアバターの元になった素体 Prefab のフォルダから、FX を探します(何も変更しません)
新: 

### T0185  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:294`
元: おすすめ
新: 

### T0186  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:302`
元: 設定中
新: 

### T0187  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:302`
元: これを使う
新: 

### T0188  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:310`
元: ほか {_fxSearch.candidates.Count - 5} 個(当てはまりが低いもの)
新: 

### T0189  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:314`
元: 空のままでも進めますが、その場合は素体の元 Prefab の FX を基準にしようとします。それが改変済みだったり、衣装の切替まで入った版だったりすると、うまく見分けられません。
新: 

### T0190  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:322`
元: ステップ 2 / 4  結果の確認
新: 

### T0191  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:323`
元: 各 scene のアバターから見つけたギミックを、行き先ごとにまとめました。ここではまだ何も変更しません。
新: 

### T0192  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:324`
元: 「確認が必要なもの」があれば目を通してから、「次へ」を押してください。
新: 

### T0193  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:329`
元: {s.variantLabel}: {s.error}(この scene は対象外になります)
新: 

### T0194  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:336`
元: まとめ
新: 

### T0195  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:338`
元: ● 共通 Module にするもの: {common} 個 — 全 scene で使います\n
新: 

### T0196  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:339`
元: ● scene ごとの Module にするもの: {perScene} 個 — 使う scene にだけ付けます\n
新: 

### T0197  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:340`
元: ● そのまま残すもの(Base): {keep} 個 — 素体に最初から入っているので、アバターに残します\n
新: 

### T0198  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:341`
元: ● 移せないもの: {blocked} 個 — 今のまま scene に残ります\n
新: 

### T0199  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:342`
元: ● 対象外(衣装 Prefab、VRCFury など): 触らずに scene に残します
新: 

### T0200  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:349`
元: 確認が必要なもの({attention.Count})
新: 

### T0201  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:350`
元: ▶ を押すと中身と詳しい理由が出ます。
新: 

### T0202  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:360`
元: すべての候補
新: 

### T0203  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:374`
元: 表の見方
新: 

### T0204  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:377`
元: 右の列: scene ごとの有無(✔ = その scene にある、— = ない)\n
新: 

### T0205  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:378`
元: [Prefab]: MA 対応の Prefab / [シーン内MA]: Prefab になっていない MA のギミック / 印なし: アバターの FX・メニュー・パラメータにあったもの\n
新: 

### T0206  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:379`
元: ⚠ 同名で中身違いあり: 同じ名前で中身が違うものが別にあります。別々の Module になります\n
新: 

### T0207  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:380`
元: ⚠ 一部の scene で削除済み: 素体に最初からあるが、一部の scene で消してあるもの。共通 Module にして、消してある scene では外します\n
新: 

### T0208  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:381`
元: ✖ 移せません: そのままでは Module にできないもの。scene に残ります
新: 

### T0209  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:402` (ほか 1 か所)
元: 移せません: 
新: 

### T0210  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:405`
元: 素体に最初からありますが、{string.Join(", ", Missing(c).Select(s => s.variantLabel))} では消してあります。共通 Module にして、その scene では外します。
新: 

### T0211  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:408`
元: 同じ名前で中身が違うものがあります({string.Join(" / ", others.Select(o => string.Join(",", o.members.Keys.Select(Label))))})。別々の Module になります。
新: 

### T0212  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:415`
元: 対象外として検出したもの(scene に残します)
新: 

### T0213  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:430`
元: ステップ 3 / 4  移すものを選ぶ
新: 

### T0214  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:431`
元: チェックを付けたものを Module に移します。最初は移せるものすべてにチェックが付いているので、迷ったらそのままで構いません。
新: 

### T0215  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:432`
元: チェックを外したものは、今のまま scene に残ります。(Base はアバターに残るので、ここには出ません)
新: 

### T0216  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:437`
元: {selected.Count} / {movable.Count} 個を選択中
新: 

### T0217  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:439`
元: すべて選ぶ
新: 

### T0218  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:440`
元: すべて外す
新: 

### T0219  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:447`
元: 共通 Module にするもの({common.Count})— 全 scene で使います
新: 

### T0220  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:455`
元: scene ごとの Module にするもの({perScene.Count})— ✔ の scene にだけ付けます
新: 

### T0221  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:463`
元: 移せないもの({blocked.Count})— 今のまま scene に残ります
新: 

### T0222  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:478`
元: ステップ 4 / 4  適用
新: 

### T0223  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:479`
元: 次の内容で適用します。よければ「適用する」を押してください。
新: 

### T0224  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:484`
元: スキャンし直す
新: 

### T0225  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:490`
元: Module を {chosen.Count} 個作ります(共通 {chosen.Count(IsCommonLike)} 個、scene ごと {chosen.Count(c => !IsCommonLike(c))} 個)。\n
新: 

### T0226  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:491`
元: 作成先: {familyDir}/Integrated_<日時>/
新: 

### T0227  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:494`
元: scene ごとの変更
新: 

### T0228  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrateWindow.cs:505`
元: FX のレイヤー {layers} 個
新: 

### T0229  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrateWindow.cs:506`
元: パラメータ {prms} 個
新: 

### T0230  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrateWindow.cs:507`
元: メニュー項目 {menus} 個
新: 

### T0231  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrateWindow.cs:508`
元: オブジェクト {objects} 個
新: 

### T0232  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:511`
元: (閉じているので開いて変更します)
新: 

### T0233  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:511`
元: {s.variantLabel}{(closed ? "(閉じているので開いて変更します)" : "")}\n
新: 

### T0234  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:512`
元: ・付ける Module: {uses.Count} 個(共通 {uses.Count(IsCommonLike)} 個、この scene 用 {uses.Count(c => !IsCommonLike(c))} 個)\n
新: 

### T0235  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:513` (ほか 2 か所)
元: なし
新: 

### T0236  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:513`
元: ・アバターから取り除くもの: {(removed.Count > 0 ? string.Join("、", removed) : "なし")}(Module から元どおりに生成されます)\n
新: 

### T0237  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:514`
元: ・AVMP Variant を付けます
新: 

### T0238  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:520`
元: ・元の FX・メニュー・パラメータは書き換えません。取り除いたコピーを作って差し替えます。\n
新: 

### T0239  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:521`
元: ・scene は保存しません。適用後に確認してから保存してください。\n
新: 

### T0240  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:522`
元: ・Undo(Ctrl+Z)1回で元に戻せます。作ったアセットはフォルダに残るので、不要なら削除してください。
新: 

### T0241  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:530`
元: 適用しています…
新: 

### T0242  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:549`
元: 完了
新: 

### T0243  見出しと説明  `Editor/Integrate/AvmpIntegrateWindow.cs:549`
元: 適用しました。次のことを確認してください。
新: 

### T0244  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:554`
元: 次にやること
新: 

### T0245  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:556`
元: 1. 各 scene を開いて確認し、保存する(まだ保存されていません)\n
新: 

### T0246  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:557`
元: 2. AVMP ウィンドウで、作られた Module と scene への割り当てを確認する\n
新: 

### T0247  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:558`
元: 3. Play モードやアップロード前のテストで、各ギミックが元どおり動くか確認する\n
新: 

### T0248  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:559`
元: 元に戻すときは Undo(Ctrl+Z)を1回。そのあと作られたフォルダを削除してください。
新: 

### T0249  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:563`
元: 作ったフォルダを表示
新: 

### T0250  ボタン  `Editor/Integrate/AvmpIntegrateWindow.cs:567`
元: AVMP ウィンドウで確認
新: 

### T0251  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:597` (ほか 1 か所)
元: 移す
新: 

### T0252  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:605`
元: [シーン内MA] 
新: 

### T0253  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:607`
元:   ⚠ 同名で中身違いあり
新: 

### T0254  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:607`
元:   ⚠ 一部の scene で削除済み
新: 

### T0255  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:608`
元:   ✖ 移せません
新: 

### T0256  ラベルとツールチップ  `Editor/Integrate/AvmpIntegrateWindow.cs:616`
元: Module に移す
新: 

### T0257  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:644`
元: アバター直下のオブジェクト: {rep.prefabInstancePath}
新: 

### T0258  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:651`
元: (オーバーライドあり)
新: 

### T0259  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:656`
元: ・アニメーター内のみ
新: 

### T0260  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:656`
元: ・非同期
新: 

### T0261  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:656`
元: Parameter: {p.name}({p.type.ToString().ToLower()}{(p.animatorOnly ? "・アニメーター内のみ" : p.synced ? "" : "・非同期")})
新: 

### T0262  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:669`
元: {string.Join(", ", Missing(c).Select(s => s.variantLabel))} では FX から削除されています。
新: 

### T0263  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:670`
元: Base は scene ごとに外せないため、共通 Module にして、これらの scene では外します。
新: 

### T0264  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:677`
元: {string.Join(", ", other.members.Keys.Select(Label))} の「{other.name}」との違い:\n・
新: 

### T0265  注意書き(枠)  `Editor/Integrate/AvmpIntegrateWindow.cs:677`
元: \n・
新: 

### T0266  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:692`
元:   ← scene によって
新: 

### T0267  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:692`
元:  既定値
新: 

### T0268  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrateWindow.cs:692`
元:  が違う(scene ごとの上書きにします): 
新: 

### T0269  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:693`
元: (非Saved)
新: 

### T0270  ラベル・文  `Editor/Integrate/AvmpIntegrateWindow.cs:693`
元: {Label(x.Key)}={x.p.defaultValue.ToString("0.##", CultureInfo.InvariantCulture)}{(x.p.saved ? "" : "(非Saved)")}
新: 


## Editor/Integrate/AvmpIntegrationApplier.cs

### T0271  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationApplier.cs:44`
元: Base は Descriptor に残します
新: 

### T0272  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:75`
元: 移す候補が選ばれていません。
新: 

### T0273  Undo の名前  `Editor/Integrate/AvmpIntegrationApplier.cs:81` (ほか 4 か所)
元: AVMP: 統合の適用
新: 

### T0274  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:100`
元: 何も変更していません。スキャンし直してください。
新: 

### T0275  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:119`
元: Module を {report.modules.Count} 個作りました({report.folder}/Modules)。
新: 

### T0276  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:129`
元: 閉じていた scene を開いて変更しました(未保存): {string.Join(", ", report.openedScenes.Select(Path.GetFileNameWithoutExtension))}
新: 

### T0277  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:131`
元: scene は保存していません。確認してから保存してください。Undo で元に戻せます(作ったアセットはフォルダに残ります)。
新: 

### T0278  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:140`
元: {label}: アバターが見つかりません。
新: 

### T0279  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:151`
元: {label}: スキャン後に FX が変わっています。
新: 

### T0280  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:155`
元: {label}: スキャン後に FX のレイヤー「{bad.name}」の位置が変わっています。
新: 

### T0281  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:157`
元: {label}: スキャン後にメニュー「{badMenu.path}」が変わっています。
新: 

### T0282  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:161`
元: {label}: スキャン後に「{g.prefabInstancePath}」が見つからなくなっています。
新: 

### T0283  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationApplier.cs:187`
元: 統合で作成({string.Join(", ", c.members.Keys)})
新: 

### T0284  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:312`
元: FX をコピーできませんでした: {src.name}
新: 

### T0285  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationApplier.cs:448`
元: FX のレイヤー {layers.Count} 個
新: 

### T0286  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationApplier.cs:453`
元: パラメータ {parameters.Count} 個
新: 

### T0287  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationApplier.cs:458`
元: メニュー項目 {menuItems.Count} 個
新: 

### T0288  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationApplier.cs:476`
元: オブジェクト {objects.Count} 個
新: 

### T0289  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:486`
元: ・
新: 

### T0290  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:486`
元:  を Module に移しました。
新: 

### T0291  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:486`
元: 移したものはありません。
新: 

### T0292  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:486`
元: AVMP Variant を付けました。
新: 

### T0293  メッセージ(検証・結果)  `Editor/Integrate/AvmpIntegrationApplier.cs:487`
元: scene に残る MA Menu Installer {retargeted} 個の入れ先を、コピーしたメニューに付け替えました。
新: 


## Editor/Integrate/AvmpIntegrationScanner.cs

### T0294  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationScanner.cs:44` (ほか 1 か所)
元: シーンが設定されていません。
新: 

### T0295  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationScanner.cs:59`
元: シーンを開けませんでした: {e.Message}
新: 

### T0296  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationScanner.cs:98` (ほか 1 か所)
元: シーンにアバター(VRC Avatar Descriptor)が見つかりません。
新: 

### T0297  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationScanner.cs:99`
元: アバターが {avatars.Length} 体あります。対象のアバターに AVMP Variant を付けてください。
新: 

### T0298  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationScanner.cs:190`
元: (名前なし)
新: 

### T0299  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:317`
元: Base(素体標準)は Family の Base FX「{baseFx.name}」を基準に判定しました。
新: 

### T0300  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:324`
元: 素体の元 Prefab の FX が見つからないため、Base の判定をしていません。Family の Base FX に、素体に付属する未改変の FX を設定すると判定できます。
新: 

### T0301  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:329`
元: scene によって素体の元 Prefab の FX が違う({string.Join(", ", originals.Select(o => o.name))})ため、Base の判定をしていません。Family の Base FX を設定してください。
新: 

### T0302  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:335`
元: {string.Join(", ", users)} のアバターが、素体の元 Prefab の FX「{originals[0].name}」をそのまま使っています。改変で書き換わっている可能性があるため、Base の判定をしていません。素体に付属する未改変の FX を Family の Base FX に設定すると判定できます。
新: 

### T0303  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:340`
元: Base(素体標準)は、素体の元 Prefab の FX「{baseFx.name}」を基準に判定しました。
新: 

### T0304  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:364`
元: 衣装 Prefab(対象外・シーンに残す): {go.name}
新: 

### T0305  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:541`
元: 素体などの Prefab の一部なので、Prefab として保存できません
新: 

### T0306  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:546`
元: 別の Prefab の中に入っています
新: 

### T0307  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationScanner.cs:551` (ほか 1 か所)
元: {P(r.from.transform)} の {r.from.GetType().Name} → {P(r.to)}
新: 

### T0308  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:557`
元: シーン内の別オブジェクトと直接参照し合っているため、Prefab にすると参照が切れます: 
新: 

### T0309  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:558`
元:  ほか{all.Count - 3}件
新: 

### T0310  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:580`
元: FX のレイヤー番号を指定する Animator Layer Control があります({string.Join(", ", found.Distinct())})。適用するとレイヤー番号がずれるので、適用後に動作を確認してください。
新: 

### T0311  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:592`
元: VRCFury のコンポーネント {vrcFury.Length} 個(対象外)
新: 

### T0312  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:599`
元: 衣装・素体に付いた MA コンポーネント(対象外・シーンに残す): {string.Join(", ", kinds)}
新: 

### T0313  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:613`
元: 使われていないパラメータ(FX・メニュー・Contact/PhysBone から参照なし。候補から除外): {string.Join(", ", unused)}
新: 

### T0314  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:676`
元: 種類が違う({ga.kind} / {gb.kind})
新: 

### T0315  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:680`
元: パラメータ {n} がこちらにだけある
新: 

### T0316  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:681`
元: パラメータ {n} が相手にだけある
新: 

### T0317  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:684`
元: パラメータ {n} の型が違う({pa[n].type} / {pb[n].type})
新: 

### T0318  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:685`
元: パラメータ {n} が片方では Expression Parameters に無い
新: 

### T0319  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:690`
元: レイヤー {n} がこちらにだけある
新: 

### T0320  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:691`
元: レイヤー {n} が相手にだけある
新: 

### T0321  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:698`
元: レイヤー {n} の animation が動かす対象が違う(こちら: {Short(onlyA)} / 相手: {Short(onlyB)})
新: 

### T0322  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:702`
元: レイヤー {n} の中身(State・遷移・animation の値)が違う
新: 

### T0323  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:708`
元: メニュー項目 {n} がこちらにだけある
新: 

### T0324  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:709`
元: メニュー項目 {n} が相手にだけある
新: 

### T0325  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:712`
元: メニュー項目 {n} の設定が違う
新: 

### T0326  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:714`
元: Prefab アセットが違う
新: 

### T0327  文の一部(結果・説明)  `Editor/Integrate/AvmpIntegrationScanner.cs:715`
元: 細部が違う(詳細はレポートを参照)
新: 

### T0328  その他(画面の文の一部)  `Editor/Integrate/AvmpIntegrationScanner.cs:720`
元:  ほか{paths.Count - 3}件
新: 


## Editor/Integrate/AvmpScanReport.cs

### T0329  その他(画面の文の一部)  `Editor/Integrate/AvmpScanReport.cs:14`
元: # AVMP 統合スキャン レポート
新: 

### T0330  その他(画面の文の一部)  `Editor/Integrate/AvmpScanReport.cs:27`
元:   avatar: {s.avatarName} / FX: {Asset(s.sceneFx)} / 元 Prefab の FX: {Asset(s.originalFx)} / 元 Prefab のパラメータ: {Asset(s.originalParams)}
新: 

### T0331  その他(画面の文の一部)  `Editor/Integrate/AvmpScanReport.cs:32`
元: ## 候補
新: 

### T0332  その他(画面の文の一部)  `Editor/Integrate/AvmpScanReport.cs:38`
元:   移せない: 
新: 


## Editor/Validation/AvmpValidator.cs

### T0333  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:136`
元: {string.Join(", ", g.Select(Label))} のアバターが同じ Blueprint ID({g.Key})です。このままアップロードすると、後からアップロードした衣装で上書きされます。
新: 

### T0334  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:137`
元: 片方の scene で Blueprint ID を外して(scene カードの右クリック →「Blueprint ID を外す」)、新しいアバターとしてアップロードしてください。
新: 

### T0335  ラベル・文  `Editor/Validation/AvmpValidator.cs:141`
元: {Label(v)}: Blueprint ID が未設定です(初めてアップロードしたときに発行されます)。
新: 

### T0336  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:152`
元: {m.name}: 存在しない Slot '{e.slotId}' を指しています
新: 

### T0337  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:163`
元: Slot '{slot.id}' の項目数が最大 {count} 個になります(1階層 {MaxMenuControls} 個まで)
新: 

### T0338  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:181`
元: パラメータ '{g.Key}' の型が Module 間で異なります({where})
新: 

### T0339  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:185`
元: パラメータ '{g.Key}' の既定値/Saved/Synced が Module 間で異なります({where})
新: 

### T0340  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:194`
元: バリアント '{variant.displayName}' の id が空です
新: 

### T0341  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:200`
元: {variant.id}: 同期パラメータが {bits}/{MaxSyncedBits} bit で上限を超えています
新: 

### T0342  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:205`
元: {variant.id}: 同期パラメータが推定 {EstimateSyncedBits(bits, variant)}/{MaxSyncedBits} bit で上限を超えそうです(AVMP の数え {bits} + 前回のビルドで VRCFury などが足した {variant.UncountedBits.Value})
新: 

### T0343  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:210`
元: {variant.id}: '{m.name}' は共通 Module ではないため除外指定は無効です
新: 

### T0344  メッセージ(検証・結果)  `Editor/Validation/AvmpValidator.cs:216`
元: {variant.id}: 上書き対象のパラメータ '{o.name}' がどの Module にもありません
新: 


## Editor/Windows/AvmpBlueprint.cs

### T0345  ラベル・文  `Editor/Windows/AvmpBlueprint.cs:102`
元: {Label(v)}(scene 未設定)
新: 

### T0346  ラベル・文  `Editor/Windows/AvmpBlueprint.cs:123`
元: {Label(v)}(アバターが見つかりません)
新: 

### T0347  その他(画面の文の一部)  `Editor/Windows/AvmpBlueprint.cs:135`
元: 全 scene の Blueprint ID を確認しました。
新: 

### T0348  その他(画面の文の一部)  `Editor/Windows/AvmpBlueprint.cs:135`
元: 確認できなかった scene: 
新: 

### T0349  その他(画面の文の一部)  `Editor/Windows/AvmpBlueprint.cs:142`
元: scene が設定されていません。
新: 

### T0350  ラベル・文  `Editor/Windows/AvmpBlueprint.cs:146`
元: {Label(v)}: アバターが見つかりません。
新: 

### T0351  ラベル・文  `Editor/Windows/AvmpBlueprint.cs:147`
元: {Label(v)}: Pipeline Manager が見つかりません。
新: 

### T0352  ラベル・文  `Editor/Windows/AvmpBlueprint.cs:149`
元: {Label(v)} の Blueprint ID を外しました。scene を保存してからアップロードすると、新しいアバターとして登録されます。
新: 


## Editor/Windows/AvmpEdit.cs

### T0353  Undo の名前  `Editor/Windows/AvmpEdit.cs:47`
元: AVMP: scene の値を変更
新: 

### T0354  Undo の名前  `Editor/Windows/AvmpEdit.cs:79`
元: AVMP: 上書きを解除
新: 

### T0355  Undo の名前  `Editor/Windows/AvmpEdit.cs:94`
元: AVMP: 上書きをすべて解除
新: 

### T0356  Undo の名前  `Editor/Windows/AvmpEdit.cs:105`
元: AVMP: Prefab を編集
新: 

### T0357  Undo の名前  `Editor/Windows/AvmpEdit.cs:116`
元: AVMP: メニューを追加
新: 

### T0358  Undo の名前  `Editor/Windows/AvmpEdit.cs:129`
元: AVMP: メニューを編集
新: 

### T0359  Undo の名前  `Editor/Windows/AvmpEdit.cs:138`
元: AVMP: メニューを外す
新: 

### T0360  Undo の名前  `Editor/Windows/AvmpEdit.cs:145`
元: AVMP: Menu Slot を追加
新: 

### T0361  Undo の名前  `Editor/Windows/AvmpEdit.cs:161`
元: AVMP: Menu Slot を編集
新: 

### T0362  Undo の名前  `Editor/Windows/AvmpEdit.cs:171`
元: AVMP: Menu Slot を外す
新: 

### T0363  Undo の名前  `Editor/Windows/AvmpEdit.cs:186`
元: AVMP: レイヤーを追加
新: 

### T0364  Undo の名前  `Editor/Windows/AvmpEdit.cs:196`
元: AVMP: レイヤーを編集
新: 

### T0365  Undo の名前  `Editor/Windows/AvmpEdit.cs:205`
元: AVMP: レイヤーを外す
新: 

### T0366  Undo の名前  `Editor/Windows/AvmpEdit.cs:220`
元: AVMP: 共通 Module を除外
新: 

### T0367  Undo の名前  `Editor/Windows/AvmpEdit.cs:220`
元: AVMP: 除外を解除
新: 

### T0368  Undo の名前  `Editor/Windows/AvmpEdit.cs:239`
元: AVMP: scene を追加
新: 

### T0369  Undo の名前  `Editor/Windows/AvmpEdit.cs:249`
元: AVMP: scene を削除
新: 

### T0370  その他(画面の文の一部)  `Editor/Windows/AvmpEdit.cs:266`
元: キャンセルしました。
新: 

### T0371  その他(画面の文の一部)  `Editor/Windows/AvmpEdit.cs:274`
元: アバターが {avatars.Length} 体あります。付けたいアバターに AVMP Variant を手で追加してください。
新: 

### T0372  Undo の名前  `Editor/Windows/AvmpEdit.cs:280`
元: AVMP: AVMP Variant を設定
新: 

### T0373  その他(画面の文の一部)  `Editor/Windows/AvmpEdit.cs:285`
元: {target.name} に AVMP Variant を付けました。シーンを保存してください。
新: 

### T0374  Undo の名前  `Editor/Windows/AvmpEdit.cs:300`
元: AVMP: Module を作成
新: 

### T0375  その他(画面の文の一部)  `Editor/Windows/AvmpEdit.cs:309`
元: 名前が空です。
新: 

### T0376  その他(画面の文の一部)  `Editor/Windows/AvmpEdit.cs:311`
元: Module がアセットとして保存されていません。
新: 

### T0377  Undo の名前  `Editor/Windows/AvmpEdit.cs:314`
元: AVMP: Module の名前を変更
新: 

### T0378  その他(画面の文の一部)  `Editor/Windows/AvmpEdit.cs:320`
元: 名前を変えられませんでした: 
新: 

### T0379  Undo の名前  `Editor/Windows/AvmpEdit.cs:325`
元: AVMP: Module の説明を変更
新: 

### T0380  Undo の名前  `Editor/Windows/AvmpEdit.cs:334`
元: AVMP: Base を変更
新: 

### T0381  Undo の名前  `Editor/Windows/AvmpEdit.cs:359`
元: AVMP: Module をライブラリに追加
新: 

### T0382  Undo の名前  `Editor/Windows/AvmpEdit.cs:367`
元: AVMP: Module をライブラリから外す
新: 

### T0383  Undo の名前  `Editor/Windows/AvmpEdit.cs:410`
元: AVMP: 共通 Module を追加
新: 

### T0384  Undo の名前  `Editor/Windows/AvmpEdit.cs:417`
元: AVMP: 共通 Module を外す
新: 

### T0385  Undo の名前  `Editor/Windows/AvmpEdit.cs:426`
元: AVMP: 個別 Module を追加
新: 

### T0386  Undo の名前  `Editor/Windows/AvmpEdit.cs:433`
元: AVMP: 個別 Module を外す
新: 


## Editor/Windows/AvmpMenuLayer.cs

### T0387  ラベル・文  `Editor/Windows/AvmpMenuLayer.cs:41` (ほか 1 か所)
元: Slot: {e.slotId}(見つかりません)
新: 

### T0388  その他(画面の文の一部)  `Editor/Windows/AvmpMenuLayer.cs:43` (ほか 1 か所)
元: メニュー: ルート
新: 

### T0389  その他(画面の文の一部)  `Editor/Windows/AvmpMenuLayer.cs:43`
元: メニュー: {e.targetPath}
新: 

### T0390  その他(画面の文の一部)  `Editor/Windows/AvmpMenuLayer.cs:91`
元: メニュー: {path}(見つからないのでルートに入る)
新: 

### T0391  その他(画面の文の一部)  `Editor/Windows/AvmpMenuLayer.cs:91`
元: メニュー: {path}
新: 


## Editor/Windows/AvmpMenuOrderModel.cs

### T0392  ラベル・文  `Editor/Windows/AvmpMenuOrderModel.cs:20`
元: {itemName}({AvmpMenuOrderModel.PathLabel(fromPath)} から移す)
新: 

### T0393  Undo の名前  `Editor/Windows/AvmpMenuOrderModel.cs:156` (ほか 1 か所)
元: AVMP: メニューの並びを変える
新: 

### T0394  Undo の名前  `Editor/Windows/AvmpMenuOrderModel.cs:184`
元: AVMP: メニューの項目を移す
新: 

### T0395  Undo の名前  `Editor/Windows/AvmpMenuOrderModel.cs:196`
元: AVMP: メニューの項目を移すのをやめる
新: 

### T0396  Undo の名前  `Editor/Windows/AvmpMenuOrderModel.cs:204`
元: AVMP: メニューの並びを消す
新: 


## Editor/Windows/AvmpWindow.Cards.cs

### T0397  選択肢  `Editor/Windows/AvmpWindow.Cards.cs:32`
元: 並び: 登録順
新: 

### T0398  選択肢  `Editor/Windows/AvmpWindow.Cards.cs:32`
元: 並び: 名前
新: 

### T0399  選択肢  `Editor/Windows/AvmpWindow.Cards.cs:32`
元: 並び: bits
新: 

### T0400  選択肢  `Editor/Windows/AvmpWindow.Cards.cs:32`
元: 並び: 参照数
新: 

### T0401  選択肢  `Editor/Windows/AvmpWindow.Cards.cs:32`
元: 並び: 入っている順
新: 

### T0402  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:109` (ほか 2 か所)
元: 共通部分
新: 

### T0403  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:135`
元: Blueprint ID: 未確認
新: 

### T0404  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:136`
元: Blueprint ID: 未設定
新: 

### T0405  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:137`
元: ⚠ 重複: 
新: 

### T0406  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:138`
元: 右クリック →「Blueprint ID を確認」
新: 

### T0407  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:143`
元: 編集用 scene: まだ生成していません
新: 

### T0408  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:143`
元: 左下の「編集用 scene を生成…」で作ります
新: 

### T0409  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:144`
元: ⟳ 再生成が必要です
新: 

### T0410  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:144`
元: Module の入れ外しを変えたので、編集用 scene に反映してください(左下の「再生成…」)
新: 

### T0411  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:145`
元: 編集用 scene: {v.generatedAt}
新: 

### T0412  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:145`
元: 編集用 scene を最後に生成・再生成した日時
新: 

### T0413  注意書き(枠)  `Editor/Windows/AvmpWindow.Cards.cs:162`
元: scene がありません。下の欄に scene ファイルを入れて追加してください。
新: 

### T0414  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:175`
元: 編集用 scene を生成…({notYet})
新: 

### T0415  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:175`
元: scene をコピーして編集用 scene を作り、入っている Module を置きます(確認してから実行)
新: 

### T0416  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:176`
元: 再生成…({_needsRegenerate.Count})
新: 

### T0417  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:176`
元: Module の入れ外しを、編集用 scene に反映します(確認してから実行)
新: 

### T0418  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:177`
元: 再生成…
新: 

### T0419  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:177`
元: 編集用 scene は設定どおりです(押すと内容を確認できます)
新: 

### T0420  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:187` (ほか 1 か所)
元: 履歴…
新: 

### T0421  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:187`
元: 生成・再生成の記録を見て、ある時点に戻す
新: 

### T0422  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:202`
元: scene ファイルを入れると、この Family に追加します
新: 

### T0423  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:207`
元: scene「{_newScene.name}」はもう入っています。
新: 

### T0424  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:214`
元: scene「{Label(v)}」を追加しました。カードをダブルクリックし、「AVMP Variant を付ける」でシーンのアバターに付けてください。
新: 

### T0425  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:252`
元: 推定 
新: 

### T0426  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:252`
元: 最低 
新: 

### T0427  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:254`
元: (うち個別 {individual.Value})
新: 

### T0428  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:258`
元: (個別 {individual.Value})
新: 

### T0429  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:265`
元: 同期するパラメータのビット数。256 を超えるとアップロードできません。
新: 

### T0430  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:270`
元: \n推定 = AVMP が数えた {bits} + 前回のビルドで数えきれなかった {uncounted.Value:+0;-0;0}(VRCFury などが足した分)。
新: 

### T0431  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:271`
元: \n前回のビルド({v.lastBuildAt}): 実際 {v.lastBuildBits} bits、そのときの AVMP の数え {v.lastBuildCountedBits}。
新: 

### T0432  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:272`
元: \n最低 = AVMP が数えた分。VRCFury などがビルドで足すパラメータは入っていません。
新: 

### T0433  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:273`
元: \n一度ビルド(アップロード / Build & Test)すると、数えきれなかった分を覚えて「推定」になります。
新: 

### T0434  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:275`
元: \nうち、この scene だけの分(個別 Module と scene に直接置いたもの): {individual.Value} bits
新: 

### T0435  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:283`
元: Base: 各 scene の Descriptor のまま
新: 

### T0436  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:285`
元: Base: 未設定
新: 

### T0437  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:305`
元: 共通部分に入れる Module(全 scene に入ります)
新: 

### T0438  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:305`
元: 「{SceneName(target)}」に入れる Module
新: 

### T0439  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:307`
元: クリックで 入れる(オレンジ)/ 入れない(灰色)を切り替え。ダブルクリックで詳細。
新: 

### T0440  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:308`
元: オレンジ = 共通部分から入る / 青 = この scene だけに入れる / 灰色 = 入れない。クリックで切り替え、ダブルクリックで詳細。
新: 

### T0441  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:320`
元: ※ 並びは、左のカードをクリックし直す(または別のカードを選んで戻る)と更新されます。
新: 

### T0442  注意書き(枠)  `Editor/Windows/AvmpWindow.Cards.cs:326`
元: Module がありません。「+ Module」で作るか、既存のプロジェクトなら「統合…」で作れます。
新: 

### T0443  注意書き(枠)  `Editor/Windows/AvmpWindow.Cards.cs:330`
元: 条件に合う Module はありません。
新: 

### T0444  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:338`
元: 共通 Module({commons.Count})
新: 

### T0445  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:339`
元: 共通 Module({commons.Count(i => AvmpEdit.IsIncluded(family, target, i.module))}/{commons.Count})
新: 

### T0446  見出しと説明  `Editor/Windows/AvmpWindow.Cards.cs:340`
元: 共通部分に入っている Module。全 scene に入ります(scene ごとに除外できます)
新: 

### T0447  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:347`
元: scene 別 Module({others.Count})
新: 

### T0448  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:348`
元: scene 別 Module({others.Count(i => AvmpEdit.IsIncluded(family, target, i.module))}/{others.Count})
新: 

### T0449  見出しと説明  `Editor/Windows/AvmpWindow.Cards.cs:349`
元: 共通部分に入っていない Module。scene ごとに入れます
新: 

### T0450  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:394`
元: その Module はもう入っています。
新: 

### T0451  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:395`
元: Module {string.Join(", ", added)} を追加しました(灰色 = まだどこにも入っていません。カードをクリックで入れます)。
新: 

### T0452  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:446`
元: 絞り込み ●
新: 

### T0453  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:446`
元: 絞り込み
新: 

### T0454  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:449` (ほか 2 か所)
元: 解除
新: 

### T0455  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:449`
元: 検索と絞り込みをやめて、すべて表示
新: 

### T0456  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:456`
元: 新しく作るか、既存の Module アセットを追加します(Module アセットをここへドラッグしても追加できます)
新: 

### T0457  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:459`
元: 新しく作る(共通部分に入れる)
新: 

### T0458  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:459`
元: 新しく作る(「{SceneName(target)}」に入れる)
新: 

### T0459  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:465`
元: 既存の Module アセットを追加…
新: 

### T0460  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:474`
元: 統合…
新: 

### T0461  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:475`
元: 統合には scene が2つ以上必要です
新: 

### T0462  ボタン  `Editor/Windows/AvmpWindow.Cards.cs:476`
元: scene ごとに改変済みのアバターから Module を作ります(手順に沿って進めます)
新: 

### T0463  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:488`
元: 表示/すべて
新: 

### T0464  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:489`
元: 表示/入っているものだけ
新: 

### T0465  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:490`
元: 表示/入っていないものだけ
新: 

### T0466  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:491`
元: 中身/Prefab がある
新: 

### T0467  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:492`
元: 中身/Menu がある
新: 

### T0468  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:493`
元: 中身/FX がある
新: 

### T0469  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:495`
元: タグ/(指定しない)
新: 

### T0470  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:496`
元: タグ/
新: 

### T0471  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:496`
元: ／
新: 

### T0472  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:497`
元: タグ/(タグの付いた Module はありません。詳細で付けられます)
新: 

### T0473  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:499`
元: すべて解除
新: 

### T0474  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:564`
元: 除外
新: 

### T0475  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:569`
元: 同じ名前の Module がほかにもあります
新: 

### T0476  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:570`
元: 全 scene に入る共通の Module。外すとこの scene だけ除外します
新: 

### T0477  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:570`
元: 共通の Module を、この scene だけ除外しています。クリックで戻します
新: 

### T0478  ツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:574`
元: Prefab なし
新: 

### T0479  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Cards.cs:579`
元: メニューを入れる先(親メニュー)
新: 

### T0480  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Cards.cs:587`
元: 参照先一覧({info.references.Count})
新: 

### T0481  ラベル・文  `Editor/Windows/AvmpWindow.Cards.cs:597`
元: (どの scene にも入っていません)
新: 

### T0482  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:632`
元: 詳細を開く
新: 

### T0483  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:633`
元: Project で表示
新: 

### T0484  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:634`
元: Prefab を Project で表示
新: 

### T0485  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.Cards.cs:636`
元: Family から外す(アセットは残す)…
新: 

### T0486  ダイアログ  `Editor/Windows/AvmpWindow.Cards.cs:638`
元: 「{m.name}」を Family から外しますか？\n共通部分とすべての scene からも外れます。Module のアセットは残ります(Undo で戻せます)。
新: 

### T0487  ダイアログ  `Editor/Windows/AvmpWindow.Cards.cs:638` (ほか 4 か所)
元: 外す
新: 


## Editor/Windows/AvmpWindow.Detail.cs

### T0488  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:97`
元: Family が見つかりません。
新: 

### T0489  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:98`
元: この Module は削除されました。
新: 

### T0490  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:99`
元: この scene は Family から外されました。
新: 

### T0491  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:100`
元: 表示するものがありません。
新: 

### T0492  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:160`
元: 名前
新: 

### T0493  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:163`
元: 変更
新: 

### T0494  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:166`
元: 名前を「{m.name}」に変えました。
新: 

### T0495  注意書き(枠)  `Editor/Windows/AvmpWindow.Detail.cs:172`
元: 同じ名前の Module がほかにもあります。見分けられる名前にするのがおすすめです(例: Costume1-Jacket)。
新: 

### T0496  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:176`
元: 説明
新: 

### T0497  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:179`
元: タグ
新: 

### T0498  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:179`
元: カンマ区切り(例: 衣装, 上着)。検索・絞り込みに使います
新: 

### T0499  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:186`
元: 共通部分(全 scene)
新: 

### T0500  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:188`
元: 、除外: {string.Join(", ", excluded)}
新: 

### T0501  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:188`
元: 入っている scene: {(info.references.Count == 0 ? "なし" : string.Join(", ", info.references.Select(SceneName)))}({where}{(excluded.Length > 0 ? $"、除外: {string.Join(", ", excluded)}" : "")})
新: 

### T0502  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:190`
元: ここでの変更は、この Module を使うすべての scene に適用されます。scene ごとの値は、一覧で scene のカードをダブルクリックして変えます。
新: 

### T0503  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:192`
元: ビルド時にアバターへ生成する GameObject(MA 対応の外部ギミックなど)。
新: 

### T0504  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:196`
元: Prefab 内の Menu Installer の入れ先(scene ごとのメニューから名前で探します)
新: 

### T0505  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:199`
元: {(string.IsNullOrEmpty(r.installerPath) ? "(ルート)" : r.installerPath)} → {(string.IsNullOrEmpty(r.targetPath) ? "ルート" : r.targetPath)}
新: 

### T0506  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:215`
元: Prefab 内の MA が足すパラメータ {fromPrefab.Count} 個(synced {synced} 個。読み取り専用。変えるときは Prefab 側で)
新: 

### T0507  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:232`
元: アバターに合成する Animator Controller。{SceneName(SelectedVariant)} を開いていると、animation が動かすオブジェクトがあるか確認します。
新: 

### T0508  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:232`
元: アバターに合成する Animator Controller。一覧で scene のカードを選んでから開くと、その scene で animation が動かすオブジェクトがあるか確認します。
新: 

### T0509  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:235`
元: Module のメニューを入れる先。
新: 

### T0510  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:244`
元: 全 scene に入る部分です。Parameters: {_commonBits} / {AvmpValidator.MaxSyncedBits} bits、共通の Module {family.commonModules.Count(m => m != null)} 個。
新: 

### T0511  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:247`
元: アバターの土台になる FX / Menu / Parameters。「Descriptor のまま」なら各 scene のアバターの設定をそのまま使い、「Base で差し替える」ならビルド時にここで指定したものに差し替えます。
新: 

### T0512  選択肢  `Editor/Windows/AvmpWindow.Detail.cs:255`
元: 使い方
新: 

### T0513  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:256`
元: Descriptor のまま
新: 

### T0514  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:256`
元: Base で差し替える
新: 

### T0515  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:266`
元: 「Descriptor のまま」では、上の FX / Gesture / Action / Menu / Parameters はビルドに使いません。統合では、FX と Parameters を素体の基準(アバターに残すもの)として使います。
新: 

### T0516  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:269`
元: Base の Parameters
新: 

### T0517  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:273`
元: 未設定です。各 scene のアバターの Descriptor の Parameters を使います(scene のカードの詳細で確認できます)。
新: 

### T0518  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:274`
元: 未設定です。「Base で差し替える」でも、Parameters は各 scene の Descriptor のものを使います。
新: 

### T0519  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:295`
元: Parameters: 推定 {AvmpValidator.EstimateSyncedBits(bits.total, v)} / {AvmpValidator.MaxSyncedBits} bits(AVMP の数え {bits.total} + 前回のビルドで数えきれなかった {uncounted.Value:+0;-0;0}。うち個別 {bits.individual})
新: 

### T0520  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:296`
元: Parameters: 最低 {bits.total} / {AvmpValidator.MaxSyncedBits} bits(VRCFury などがビルドで足す分は、一度ビルドするまで分かりません。うち個別 {bits.individual})
新: 

### T0521  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:298`
元: 前回のビルド({v.lastBuildAt}): 実際 {v.lastBuildBits} bits
新: 

### T0522  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:304`
元: 表示名
新: 

### T0523  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:304`
元: AVMP の中での名前(id: 
新: 

### T0524  Undo の名前  `Editor/Windows/AvmpWindow.Detail.cs:308`
元: AVMP: scene を編集
新: 

### T0525  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:319`
元: 元の scene
新: 

### T0526  ラベルとツールチップ  `Editor/Windows/AvmpWindow.Detail.cs:319`
元: 編集用 scene を作る前の scene(もう使いません)
新: 

### T0527  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:323` (ほか 1 か所)
元: 編集用 scene を開く
新: 

### T0528  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:328`
元: AVMP Variant を付ける
新: 

### T0529  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:328`
元: シーンを開き、アバターに AVMP Variant を付ける(保存はしない)
新: 

### T0530  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:329`
元: Family から外す…
新: 

### T0531  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:329`
元: scene 自体は削除しません
新: 

### T0532  ダイアログ  `Editor/Windows/AvmpWindow.Detail.cs:330`
元: scene「{Label(v)}」を Family から外しますか？(シーン自体は削除しません。Undo で戻せます)
新: 

### T0533  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:338`
元: 未確認
新: 

### T0534  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.Detail.cs:339`
元: 未設定(初回アップロードで発行)
新: 

### T0535  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:341`
元: 確認: {v.blueprintCheckedAt}
新: 

### T0536  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:344`
元: 確認(全 scene)
新: 

### T0537  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:345`
元: 外す…
新: 

### T0538  ダイアログ  `Editor/Windows/AvmpWindow.Detail.cs:346` (ほか 1 か所)
元: AVMP: Blueprint ID を外す
新: 

### T0539  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:347`
元: 「{Label(v)}」のアバターの Blueprint ID を外します(VRChat SDK の Detach と同じ)。次にアップロードすると、新しいアバターとして登録されます。scene は保存しないので、確認してから保存してください。
新: 

### T0540  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:353`
元: この scene での値
新: 

### T0541  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:353`
元: Module の定義値を、この scene だけ変えます(上書き)。変えた値はオレンジで表示されます。
新: 

### T0542  ボタン  `Editor/Windows/AvmpWindow.Detail.cs:354`
元: この scene の上書きをすべて解除({v.parameterOverrides.Count}件)
新: 

### T0543  ダイアログ  `Editor/Windows/AvmpWindow.Detail.cs:355`
元: 「{Label(v)}」の値の上書きをすべて解除しますか？(Undo で戻せます)
新: 

### T0544  注意書き(枠)  `Editor/Windows/AvmpWindow.Detail.cs:362`
元: Sync を上書き中: {string.Join(", ", syncChanged)}\n他の人から見た挙動が、ほかの scene と変わります。
新: 

### T0545  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:367`
元: [共通] 
新: 

### T0546  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:371`
元: scene 側のパラメータ
新: 

### T0547  見出しと説明  `Editor/Windows/AvmpWindow.Detail.cs:371`
元: scene のアバターに直接あるもの(Module ではないもの)。bits の集計に使います。scene を開くと自動で読み直します。
新: 

### T0548  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:372`
元: Descriptor の Parameters: {(v.sceneDescriptorParameters != null ? v.sceneDescriptorParameters.name : "-")}
新: 

### T0549  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:373`
元: (未確認)
新: 

### T0550  ラベル・文  `Editor/Windows/AvmpWindow.Detail.cs:373`
元: (確認: {v.sceneParametersReadAt})
新: 


## Editor/Windows/AvmpWindow.MenuOrder.cs

### T0551  見出しと説明  `Editor/Windows/AvmpWindow.MenuOrder.cs:27`
元: メニューの並び
新: 

### T0552  見出しと説明  `Editor/Windows/AvmpWindow.MenuOrder.cs:28`
元: 同じメニューに入る Module の順番です。左の ≡ をドラッグして動かします。並びは Family で 1 つで、scene ではその scene に入っているものだけを出します。
新: 

### T0553  見出しと説明  `Editor/Windows/AvmpWindow.MenuOrder.cs:29`
元: ビルドのときに当てるので、再生成は要りません。Module ではない項目は、scene が開いていれば出ます(VRCFury が足すものは、一度ビルドすると出てきます)。
新: 

### T0554  ラベル・文  `Editor/Windows/AvmpWindow.MenuOrder.cs:43`
元: 並べるメニューはありません(複数の Module が入るメニューがない)。
新: 

### T0555  ラベル・文  `Editor/Windows/AvmpWindow.MenuOrder.cs:56`
元: 。8 個を超えるので「次へ」でページに分かれます
新: 

### T0556  ラベル・文  `Editor/Windows/AvmpWindow.MenuOrder.cs:56`
元: {AvmpMenuOrderModel.PathLabel(path)}  ({items} 項目{(items > 8 ? "。8 個を超えるので「次へ」でページに分かれます" : "")})
新: 

### T0557  ボタン  `Editor/Windows/AvmpWindow.MenuOrder.cs:58`
元: + 移す…
新: 

### T0558  ボタン  `Editor/Windows/AvmpWindow.MenuOrder.cs:58`
元: ほかのメニューにある項目(開いている scene と、前回のビルドで見えたもの)を、このメニューに移します
新: 

### T0559  ボタン  `Editor/Windows/AvmpWindow.MenuOrder.cs:64`
元: 並びを消す
新: 

### T0560  ボタン  `Editor/Windows/AvmpWindow.MenuOrder.cs:64`
元: ヒエラルキーの順(並べ替えない)に戻します。移す項目も消えます
新: 

### T0561  ラベル・文  `Editor/Windows/AvmpWindow.MenuOrder.cs:72`
元: まだ並びを決めていません(ヒエラルキーの順)。動かすと、この順で決まります。
新: 

### T0562  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.MenuOrder.cs:107`
元: Module ではない
新: 

### T0563  ボタン  `Editor/Windows/AvmpWindow.MenuOrder.cs:112`
元: 移すのをやめる
新: 

### T0564  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.MenuOrder.cs:126`
元: 移せる項目がありません(scene を開くか、一度ビルドすると出てきます)
新: 


## Editor/Windows/AvmpWindow.cs

### T0565  注意書き(枠)  `Editor/Windows/AvmpWindow.cs:116`
元: Avatar Family を指定してください(Project で Create → AVMP → Avatar Family)。
新: 

### T0566  ラベル・文  `Editor/Windows/AvmpWindow.cs:158`
元:    Family の Base Parameters が未設定です(bit 数には含まれません)。
新: 

### T0567  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.cs:190`
元: この scene の値の上書きをすべて解除({count}件)
新: 

### T0568  ダイアログ  `Editor/Windows/AvmpWindow.cs:192`
元: 「{Label(v)}」の値の上書き {count} 件をすべて解除し、Module の定義値に戻しますか？(Undo で戻せます)
新: 

### T0569  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.cs:198`
元: この scene の値の上書きをすべて解除
新: 

### T0570  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.cs:200`
元: Blueprint ID を確認(全 scene)
新: 

### T0571  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.cs:201`
元: Blueprint ID を外す…
新: 

### T0572  ラベル・文  `Editor/Windows/AvmpWindow.cs:204`
元: 「{Label(v)}」のアバターの Blueprint ID を外します(VRChat SDK の Detach と同じ)。\n\n
新: 

### T0573  ラベル・文  `Editor/Windows/AvmpWindow.cs:205`
元: ・次にアップロードすると、新しいアバターとして登録されます。VRChat 上の今のアバターは残ります。\n
新: 

### T0574  ラベル・文  `Editor/Windows/AvmpWindow.cs:206`
元: ・scene を複製して衣装を作り、ID が重複しているときに使います。\n
新: 

### T0575  ラベル・文  `Editor/Windows/AvmpWindow.cs:207`
元: ・scene は保存しないので、確認してから保存してください。
新: 

### T0576  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:225`
元: ビルド時にアバターへ生成する Prefab(空なら生成しない)
新: 

### T0577  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:228`
元: 生成名
新: 

### T0578  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:229`
元: 生成するオブジェクトの名前(空なら Prefab の名前)。FX のアニメーションが参照するパスを保つために使います
新: 

### T0579  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:230`
元: 置き場所
新: 

### T0580  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:231`
元: 生成する親のパス(アバタールートから。例: Armature/Hips)。空ならアバター直下
新: 

### T0581  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.cs:237`
元: アバター直下
新: 

### T0582  ラベル・文  `Editor/Windows/AvmpWindow.cs:238`
元: → ビルド時に {at} へ「{shown}」として生成
新: 

### T0583  選択肢  `Editor/Windows/AvmpWindow.cs:289`
元: メニューの階層を指定
新: 

### T0584  選択肢  `Editor/Windows/AvmpWindow.cs:306`
元: 入れる先
新: 

### T0585  選択肢  `Editor/Windows/AvmpWindow.cs:306`
元: Slot(名前を付けた差し込み口)か、メニューの階層
新: 

### T0586  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:321`
元: メニュー
新: 

### T0587  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:321`
元: 入れるメニュー(中の項目がそのまま入ります)
新: 

### T0588  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:329`
元: 階層
新: 

### T0589  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:330`
元: サブメニューの名前を / で区切って指定(例: 衣装/上着)。空ならルート。scene ごとにメニューのコピーが違っても、名前で同じ場所に入ります
新: 

### T0590  ボタン  `Editor/Windows/AvmpWindow.cs:332`
元: アバターのメニューから選ぶ
新: 

### T0591  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.cs:341`
元: (scene を選んで開くか、Family の Base Menu を設定すると候補が出ます)
新: 

### T0592  ラベル・文  `Editor/Windows/AvmpWindow.cs:349`
元: メニュー未設定
新: 

### T0593  ラベル・文  `Editor/Windows/AvmpWindow.cs:349`
元: 項目 {items.Length}: {string.Join(", ", items)}
新: 

### T0594  ボタン  `Editor/Windows/AvmpWindow.cs:353`
元: + メニュー
新: 

### T0595  ラベル・文  `Editor/Windows/AvmpWindow.cs:360`
元: {Label(v)} のメニュー構成(共通 + 個別)
新: 

### T0596  ラベル・文  `Editor/Windows/AvmpWindow.cs:364`
元: アバターのメニューが分からないので、階層指定の項目数は数えられません(scene を開くか、Family の Base Menu を設定してください)。
新: 

### T0597  ラベル・文  `Editor/Windows/AvmpWindow.cs:367`
元:    (メニューに入る項目はありません)
新: 

### T0598  ラベル・文  `Editor/Windows/AvmpWindow.cs:373`
元:  1階層 8 個まで
新: 

### T0599  ラベル・文  `Editor/Windows/AvmpWindow.cs:374`
元: {new string(' ', d.depth * 4 + 4)}もとからある項目 {d.baseCount}
新: 

### T0600  ラベル・文  `Editor/Windows/AvmpWindow.cs:386`
元: Menu Slot(メニューの差し込み口)
新: 

### T0601  ラベル・文  `Editor/Windows/AvmpWindow.cs:387`
元: Module のメニューを入れる先のメニューに名前を付けておくものです(衣装・ギミックなど)。メニューの階層を名前で指定する方法もあります。
新: 

### T0602  ラベル・文  `Editor/Windows/AvmpWindow.cs:397`
元: (親なし)
新: 

### T0603  ラベル・文  `Editor/Windows/AvmpWindow.cs:397`
元: 親: 
新: 

### T0604  ラベル・文  `Editor/Windows/AvmpWindow.cs:404`
元: Slot「{AvmpMenuLayer.SlotLabel(s)}」は {string.Join(", ", users.Select(u => u.name))} が使っています。外すと、それらのメニューは入らなくなります(検証でエラーになります)。外しますか？(Undo で戻せます)
新: 

### T0605  ラベル・文  `Editor/Windows/AvmpWindow.cs:412`
元:    id: {s.id}   項目 {(s.menu != null ? s.menu.controls.Count : 0)} 個 / 使っている Module {used} 個
新: 

### T0606  ラベル・文  `Editor/Windows/AvmpWindow.cs:417`
元: Slot を追加
新: 

### T0607  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:448`
元: Write Defaults をアバターに合わせる
新: 

### T0608  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:448`
元: MA Merge Animator の設定。統合で作った Module はオフ(元の設定のまま)
新: 

### T0609  ラベル・文  `Editor/Windows/AvmpWindow.cs:453`
元: controller 未設定
新: 

### T0610  履歴の要約  `Editor/Windows/AvmpWindow.cs:468`
元: {layers.Count} レイヤー / {layers.SelectMany(x => x.clips).Distinct().Count()} animation
新: 

### T0611  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.cs:469`
元: 開くと、レイヤーと animation の一覧が出ます
新: 

### T0612  履歴の要約  `Editor/Windows/AvmpWindow.cs:470`
元:  / パス OK
新: 

### T0613  履歴の要約  `Editor/Windows/AvmpWindow.cs:470`
元:  / ⚠ パス不明 {missing.Count}
新: 

### T0614  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.cs:471`
元: 。scene を開くと、animation が動かすオブジェクトがアバターにあるか確認します
新: 

### T0615  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.cs:472`
元: animation {missing.Count} 個に、アバターに無いオブジェクトのパスがあります(開いて確認)
新: 

### T0616  ラベル・文  `Editor/Windows/AvmpWindow.cs:494`
元: animation なし
新: 

### T0617  ラベル・文  `Editor/Windows/AvmpWindow.cs:494`
元: {name}  ({(clips.Count == 0 ? "animation なし" : $"animation {clips.Count}")})
新: 

### T0618  その他(画面の文の一部)  `Editor/Windows/AvmpWindow.cs:502`
元:  ほか {paths.Count - 3} 個
新: 

### T0619  ラベルとツールチップ  `Editor/Windows/AvmpWindow.cs:503`
元: ⚠ {clip.name}: 見つからない {shown}
新: 

### T0620  ボタン  `Editor/Windows/AvmpWindow.cs:512`
元: + レイヤー
新: 

### T0621  右クリックなどのメニュー  `Editor/Windows/AvmpWindow.cs:590` (ほか 1 か所)
元: 上書きを解除
新: 

### T0622  Undo の名前  `Editor/Windows/AvmpWindow.cs:621`
元: AVMP: Parameter を編集
新: 

### T0623  Undo の名前  `Editor/Windows/AvmpWindow.cs:642`
元: AVMP: Parameter を追加
新: 

### T0624  ボタン  `Editor/Windows/AvmpWindow.cs:711`
元: 検証: エラー {errors} / 警告 {warnings}
新: 


## Runtime/Data/AvatarFamily.cs

### T0625  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:13`
元: 内部ID(英数字)。作成後は変更しない
新: 

### T0626  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:18`
元: 共通Moduleのうち、このバリアントでは外すもの
新: 

### T0627  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:22`
元: 任意。ウィンドウから開くためのシーン参照(SceneAsset は Editor 専用なので Object で持つ)
新: 

### T0628  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:25`
元: 最後に確認した、この scene のアバターの Blueprint ID(重複チェック用。AVMP が自動で更新する)
新: 

### T0629  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:27`
元: Blueprint ID を最後に確認した日時(空なら未確認)
新: 

### T0630  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:30`
元: scene のアバターの Expression Parameters(同期ビット数の集計用。scene を開いたときに AVMP が自動で更新する)
新: 

### T0631  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:32`
元: scene のアバターに直接置いた MA コンポーネントが足すパラメータ(同期ビット数の集計用。AVMP が自動で更新する)
新: 

### T0632  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:34`
元: scene のパラメータを最後に読んだ日時(空なら未確認)
新: 

### T0633  インスペクターの見出し  `Runtime/Data/AvatarFamily.cs:37`
元: ビルド時の実測
新: 

### T0634  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:38`
元: 前回のビルド(アップロード / Build & Test)で、最終的に同期パラメータが使った bit 数。-1 ならまだビルドしていない
新: 

### T0635  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:40`
元: そのとき AVMP が数えていた bit 数(差は VRCFury など、AVMP が数えられない物が足した分)
新: 

### T0636  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:42`
元: 前回のビルドの日時
新: 

### T0637  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:45`
元: 前回のビルドで出来上がったメニュー(並べ替える前)の、各階層の項目名
新: 

### T0638  インスペクターの見出し  `Runtime/Data/AvatarFamily.cs:51` (ほか 1 か所)
元: 編集用 scene
新: 

### T0639  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:52`
元: AVMP で生成する前から使っていた scene(生成後は使わない。開いたら警告する)。空ならまだ生成していない
新: 

### T0640  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:54`
元: 編集用 scene を最後に生成・再生成した日時(空ならまだ生成していない)
新: 

### T0641  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:56`
元: 編集用 scene から取り除いた Module の、取り除く前の状態(また入れたときに戻す)。Module ごとに最新の 1 件
新: 

### T0642  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:94`
元: メニューごとの並び順(同じメニューに複数の Module が入るときの順番)
新: 

### T0643  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:98`
元: この Family の Module の一覧(ライブラリ)。どの scene にも入っていない Module もここに残る
新: 

### T0644  インスペクターのツールチップ  `Runtime/Data/AvatarFamily.cs:104`
元: 編集用 scene の生成・再生成の履歴
新: 


## Runtime/Data/AvatarModule.cs

### T0645  インスペクターのツールチップ  `Runtime/Data/AvatarModule.cs:20`
元: 任意。ビルド時にアバター直下へ生成する Prefab(MA対応の外部ギミックなど)
新: 

### T0646  インスペクターのツールチップ  `Runtime/Data/AvatarModule.cs:23`
元: 任意。Prefab を生成するときの名前(空なら Prefab の名前)。FX のアニメーションが参照するパスを保つために使う
新: 

### T0647  インスペクターのツールチップ  `Runtime/Data/AvatarModule.cs:26`
元: 任意。Prefab を生成する親(アバタールートからのパス。空ならアバター直下)
新: 

### T0648  インスペクターのツールチップ  `Runtime/Data/AvatarModule.cs:29`
元: Prefab 内の MA Menu Installer の入れ先(メニュー名のパス)。統合で自動的に設定される。ビルド時にアバターのメニューから探して付け替える
新: 


## Runtime/Data/AvmpEditScene.cs

### T0649  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:15`
元: target の、Prefab のルートからのパス(空ならルート)
新: 

### T0650  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:17`
元: target の型の名前(GameObject なら GameObject)
新: 

### T0651  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:22`
元: 参照先が scene の中の物(アセットに保存できない)のとき、そのアバタールートからのパス。戻すときにこのパスで探す
新: 

### T0652  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:24`
元: sceneReferencePath の参照先の型の名前(GameObject なら GameObject)
新: 

### T0653  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:36`
元: 記録したときの Module の名前。表示は module(アセットの参照)から今の名前を出し、Module を消していたときだけこれを使う
新: 

### T0654  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:38`
元: インスタンスのオブジェクト名
新: 

### T0655  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:40`
元: インスタンスの親の、アバタールートからのパス(空ならアバター直下)
新: 

### T0656  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:42`
元: 兄弟の中での順番
新: 

### T0657  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:45`
元: 記録では戻せない変更(足した子オブジェクト・コンポーネントなど)の説明。思い出す手がかり
新: 

### T0658  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:83`
元: 編集用 scene のパス
新: 

### T0659  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:85`
元: 置いた Module
新: 

### T0660  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:87`
元: 取り除いた Module(取り除く前の状態)
新: 

### T0661  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:89`
元: 操作の後に scene にあった、すべての Module のインスタンスの状態(手で動かした位置なども戻せるように)
新: 

### T0662  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:91`
元: 操作の後に、アバターにあった Module ではない物(アバタールートからのパス)。次の回との違いをヒントにする
新: 

### T0663  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:93`
元: 前の回から増えた、Module ではない物(ヒント。戻さない)
新: 

### T0664  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:95`
元: 前の回から消えた、Module ではない物(ヒント。戻さない)
新: 

### T0665  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:103`
元: 日時(yyyy-MM-dd HH:mm:ss)
新: 

### T0666  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:106`
元: 要約(例: Snz: +Hood −Socks)
新: 

### T0667  インスペクターのツールチップ  `Runtime/Data/AvmpEditScene.cs:108`
元: 操作の後の、入れ外しの設定
新: 


## Runtime/Data/AvmpTypes.cs

### T0668  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:43`
元: 差し込む Slot。空なら targetPath で指定した階層に入れる
新: 

### T0669  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:45`
元: slotId が空のとき: アバターのメニューの階層をメニュー名で指定(例: texture/sub)。空ならルート
新: 

### T0670  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:57`
元: Menu Installer が付いているオブジェクトの、Prefab のルートからのパス(空ならルート)
新: 

### T0671  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:59`
元: 同じオブジェクトに Menu Installer が複数あるときの番号
新: 

### T0672  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:61`
元: 入れ先のメニューの階層(サブメニューの名前を / で区切る。空ならルート)
新: 

### T0673  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:73`
元: Module ではない項目の名前(module が空のとき)
新: 

### T0674  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:75`
元: 別のメニューから移してくる項目か
新: 

### T0675  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:77`
元: moveFrom のとき、もとのメニューの階層(サブメニューの名前を / で区切る。空ならルート)
新: 

### T0676  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:85`
元: 並べるメニューの階層(サブメニューの名前を / で区切る。空ならルート)
新: 

### T0677  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:105`
元: このSlotが入っている親Slot(空ならルート扱い)
新: 

### T0678  インスペクターのツールチップ  `Runtime/Data/AvmpTypes.cs:118`
元: 共通パラメータをこのバリアントだけローカル専用にする等。他人から見た挙動が変わる
新: 
