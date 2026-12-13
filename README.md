# ArmoniaWorldLight

VRChatのライブ会場で、曲の展開に合わせて照明を切り替えるためのWindows操作卓とUnityの会場プロジェクトです。ムービング、ウォッシュ、バー、平面レーザーの計116灯を個別に仕込み、ひとつのキューで呼び出せます。

**[Windows x64版をダウンロード](https://github.com/kazu-kazu-git-0818/ArmoniaWorldLight/releases/latest/download/ArmoniaWorldLight-Windows-x64.zip)**　·　[紹介動画をダウンロード（1080p60・無音・67.5秒）](https://github.com/kazu-kazu-git-0818/ArmoniaWorldLight/releases/latest/download/ArmoniaWorldLight-Showcase-1080p60.mp4)　·　[リリースとSHA-256](https://github.com/kazu-kazu-git-0818/ArmoniaWorldLight/releases/latest)

![Windows操作卓でキュー03を再生し、6灯のムービングをシアンの扇状に配置した様子](docs/images/playback.jpg)

## まずは6灯の扇を再生

1. 上のWindows版ZIPをすべて展開し、**動画のキューを試す.cmd** を開きます。デモにはUnityやVRChat、配信環境は不要です。
2. 「動画デモ」と表示されたら、黄緑の **GO 03** を押します。128 BPMの展示ホールで、ムービング01〜06がシアンの扇に開きます。
3. 続けて **GO** を押すと、01 → 02 → 03と場面が巡ります。通常の操作卓は **ArmoniaWorldLight.cmd** から起動します。デモと本番は保存先が分かれています。

## 自分の曲を仕込む

| やりたいこと | 操作 |
| --- | --- |
| 本番の出力を保ったまま編集 | **灯体を仕込む → BLIND** で灯体を選択。複数の灯種を同じ下書きに追加 |
| 歌からサビへの変化を揃える | **次の小節** を選び、サビの直前に **GO**。テンポ変更は **SET** で確定 |
| よく使う演出を手元に置く | **下書きを記録 → キー割当** からA・Bの実行キーに割り当て |
| 会場だけで進行 | 客席後方の **QUICK GO → 会場で操作** からイントロ、歌、サビを選択 |
| Windowsから会場へ送る | **映像配信** で照明信号を映像に重畳。会場主卓の **配信・URL** でiwaSync3に接続 |

**[操作ガイド](docs/OPERATING.md)**　·　[Unityの導入・ビルド](docs/BUILD.md)　·　[同梱素材と外部依存](THIRD_PARTY.md)

## 3つの会場

[ExpoHall](Assets/PrismLive/Scenes/ExpoHall.unity) は展示ホール、[WideHall](Assets/PrismLive/Scenes/WideHall.unity) は横長のステージ、[ClubLivehouse](Assets/PrismLive/Scenes/ClubLivehouse.unity) は距離の近いライブハウスです。いずれも後方の主卓とQUICK GOから操作できます。

![ExpoHallの客席後方から見た舞台と2台の操作卓](docs/images/venue.png)

## 開発用ファイル

- リポジトリ直下がVRChat会場用のUnityプロジェクトです。**初回に開く前に** [必要なパッケージ](docs/BUILD.md)を復元してください。
- [ConsoleUnity](ConsoleUnity) は独立したWindows操作卓のUnityプロジェクトです。両方ともUnity 2022.3.22f1を使用します。
- [Presets](Presets) に場面、配色、フォーカス、実行キーの設定例があります。
- 映像の配信と録画には別途FFmpegを用意してください。公開版には楽曲や個人の配信設定を含めていません。
