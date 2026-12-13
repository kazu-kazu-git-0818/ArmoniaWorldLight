# 利用素材・外部依存

## Windows版とソースに含む素材

| 素材 | 用途 | 同梱のライセンス |
| --- | --- | --- |
| VR Stage Lighting | 卓の3Dプレビューのモデル、シェーダーなど | [MIT](ThirdParty/VRSL-MIT.txt) |
| AudioLink | プレビューのシェーダーなど | [MIT](ThirdParty/AudioLink-MIT.txt) |
| Noto Sans JP | 日本語表示 | [SIL Open Font License](ThirdParty/NotoSansJP-OFL.txt) |

Windows版の表記ファイルは `Build/Studio/ThirdParty` にも収録しています。上記は各素材に適用されるライセンスです。

## 会場プロジェクトに別途導入するもの

- **iwaSync3 メディアプレイヤー v3.8.0** — ikuko / Hoshino Labs.　[配布ページ](https://booth.pm/ja/items/2666275) ・ [作者の利用規約](https://github.com/hoshinolabs-vrchat/iwaSync3-Public/blob/main/LICENSE.pdf)。受信、再生同期、エラー復帰にVideoCoreを使います。ワールドに組み込んで配布する際は作者名と配布ページを案内してください。
- [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) — RED_SIM。会場スクリーンの面光源に使用します。
- VRChat SDK、VPM Resolver、VR Stage Lighting、AudioLinkはプロジェクトのVPMマニフェストにバージョンを記録しています。各パッケージの配布条件とライセンスを確認してください。

## 映像

配信・録画にはユーザーが用意した [FFmpeg](https://ffmpeg.org/download.html) を使用します。公開版のZIPおよびソースにはFFmpegの実行ファイルを含めていません。紹介動画の公開版は無音です。
