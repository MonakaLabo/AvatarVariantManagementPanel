# AVMP - VRChat用アバター改変管理支援ツール

AVMP, Avatar Variant Management Panel は、同じアバターをベースとした複数の改変を、まとめて管理するUnity用のアバター改変支援ツールです。

sceneを複製しても、FXやMenu、Parametersは複製されません。同じファイルを使っているので、片方のアバターに合わせると、もう片方と一致しなくなります。
AVMPは、この「アバターの裏側」の管理をまとめて行います。

> [!NOTE]
> 本ツールは、開発とマニュアルの作成にAI(Claude)を利用しています。ご了承の上ご利用ください。

## できること

- **衣装やアクセサリーを「Module」というパーツに分けて管理**：全てのsceneで使うものは共通Module、そのsceneだけで使うものは個別Moduleとして扱います。
- **ビルド時に自動で合成**：FX, Menu, Parametersは、[NDMF](https://github.com/bdunderscore/ndmf)と[Modular Avatar](https://modular-avatar.nadena.dev/ja/)を利用してアップロードの時に合成します。元のファイルは書き換えません。
- **改変済みのProjectもそのまま移行**：統合ウィザードが各sceneを調べて、アセットを自動でModule化します。
- **履歴とロールバック**：変更は自動で記録されます。やり直したくなったら、履歴からロールバックできます。

## マニュアル

使い方は、マニュアルをご覧ください。

→[AVMP マニュアル](https://monakalabo.github.io/AvatarVariantManagementPanel/)

UnityのAVMPウィンドウの「?」ボタンからも、その画面の説明を開けます。

## 動作条件

- Unity 2022.3
- VRChat Avatars SDK 3.7.0以上
- NDMF 1.5.0以上
- Modular Avatar 1.10.0以上

## 導入

> [!IMPORTANT]
> AVMPを導入する前に、必ずProjectのバックアップを取ってください。

### VCC / ALCOM (推奨)

0. [Modular Avatar](https://modular-avatar.nadena.dev/ja/docs/intro)をProjectに追加してください。
1. [VPMのページ](https://monakalabo.github.io/Monaka/vpm/)にて、「Avatar Variant Management Panel」の「VCC / ALCOMに追加」をクリックします。若しくは、Packages → Add Repositoryに`https://monakalabo.github.io/vpm/index.json`を追加します。
2. 使いたいProjectのManage Project / 管理からAVMPを追加します。

### unitypackage

NDMFとModular Avatarを導入した上で、[Releases](https://github.com/MonakaLabo/AvatarVariantManagementPanel/releases)から`AVMP_x.y.z.unitypackage`をダウンロードし、Projectにimportします。VCC / ALCOMで導入したProjectには、importしないでください。

導入した後の設定は、マニュアルをご覧ください。

→[初回設定](https://monakalabo.github.io/AvatarVariantManagementPanel/Install.html#初回設定)

## 開発者向け

- 設計：[docs/Design.md](docs/Design.md)
- マニュアルの原稿：[docs/manual/](docs/manual/)(MkDocs Materialで組み、`main`にpushするとGitHub Pagesに公開されます)

### リリース手順

`package.json`のversionを上げてコミットし、同じ番号のタグ(`v0.1.0`など)をpushすると、GitHub Actionsがzip / unitypackageをReleaseに添付します。VPMリスティングは[MonakaLabo/vpm](https://github.com/MonakaLabo/vpm)が全パッケージのReleaseから生成します。

## ライセンス

[MIT License](LICENSE)
