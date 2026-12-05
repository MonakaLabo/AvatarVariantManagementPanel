# Base(アバターの土台)

Base は、アバターの土台になる FX / Gesture / Action / Menu / Parameters です。
アバターのパッケージに最初から入っている、表情・ジェスチャー・AFK などの部分にあたります。
衣装の切替や追加したギミックは Base ではなく、Module で管理します。

Base は Family に 1 つで、詳細ウィンドウの「共通部分」で設定します。

## 2 つの使い方

「使い方」で、Base をビルドにどう使うかを選びます。

### Descriptor のまま(既定)

各 scene のアバターの VRC Avatar Descriptor に設定されている FX / Menu / Parameters を、そのまま使います。
共通部分に設定した FX / Gesture / Action / Menu / Parameters は、**ビルドには使用しません**。

それでも設定しておく意味はあります。

- **統合で使う**: 統合ウィザードは、Base の FX と Parameters を「アバター標準」の基準にします。
  この FX に入っている Layer(表情・AFK など)はアバターに残し、入っていないもの(衣装の切替・追加したギミック)を Module に切り出します。
  基準がないと、何をアバターに残すかを正しく判定できません。
- **一覧・検証に使う**: 何がアバター標準なのかを AVMP が知ることができます。

scene 毎に Descriptor の中身が少しずつ違っていても、そのまま動きます。今あるアバターをそのまま管理し始めるなら、こちらで十分です。

### Base で差し替える

ビルド時に、各 scene のアバターの Descriptor の参照を、共通部分に設定した FX / Gesture / Action / Menu / Parameters に差し替えます。

全 scene の土台を確実に揃えたいときに使います。たとえば、ある scene の Descriptor だけ古い FX を指したまま、という事故を防げます。
空欄の項目は差し替えず、Descriptor のものを使います。

## Base の Parameters を設定しないとき

Base の Parameters が未設定のときは、どちらの使い方でも、各 scene のアバターの Descriptor の Parameters を使用します。
「Base で差し替える」でも、Parameters だけは Descriptor のものになります。

どの Parameters が使われているかは、scene のカードの詳細の「scene 側の Parameter」で確認できます。

## Base の Parameters を設定したとき

共通部分に、Base の Parameters の一覧が出ます。
Synced Parameter の bit 数の集計(→ [Synced Parameter の bit 数](SyncedBits.md))にも使われます。
