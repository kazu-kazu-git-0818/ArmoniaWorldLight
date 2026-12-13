# Unityで開発する

このリポジトリには2つのUnityプロジェクトがあります。どちらも **Unity 2022.3.22f1、Windows x64** が対象です。[Windows版のZIP](https://github.com/kazu-kazu-git-0818/ArmoniaWorldLight/releases/latest) を使う場合は、このビルド作業を省略できます。

## Windows操作卓

1. リポジトリ全体を取得し、ルートにある **Build Studio.cmd** を実行します。Unity Hub標準パスと `C:\Program Files\Unity 2022.3.22f1\Editor` を検索します。別の場所にUnityがある場合は、下記のコマンドで実際のパスを指定します。
2. `QA/studio-build.txt` でビルド結果を確認し、**ArmoniaWorldLight.cmd** または **動画のキューを試す.cmd** を起動します。出力先は `Build/Studio` です。
3. 自動検証にはPython 3を使用します。まず `python Tools/CheckEncore.py Demo`、全項目は `python Tools/CheckEncore.py` です。プロファイルを分けてWindowsプレイヤーを実行し、`QA/Encore/Studio` に結果を保存します。配信・録画の検証にはFFmpegを用意してください。

```powershell
# リポジトリのルートで実行
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe'
& $unity -batchmode -quit -buildTarget Win64 -projectPath "$PWD\ConsoleUnity" -executeMethod StudioBuild.Run -logFile "$PWD\studio-build.log"
```

**映像を送出する場合** は [FFmpeg](https://ffmpeg.org/download.html) の `ffmpeg.exe` にPATHを通すか、起動前に `Build/Studio/ArmoniaWorldLight_Data/StreamingAssets/` に置きます。Unityでの動作確認時は `ConsoleUnity/Assets/StreamingAssets/` も使えます。配信環境と視聴URLは各自で設定します。

## VRChat会場

### 1　パッケージの復元

リポジトリのルートが会場プロジェクトです。最初に開く前にVCCまたはALCOMに既存プロジェクトとして追加し、[VPMマニフェスト](../Packages/vpm-manifest.json) に記載されたパッケージを復元します。見つからない場合は開発元のVPMリポジトリを追加してください。

| パッケージ | 使用バージョン |
| --- | --- |
| [VRChat SDK Worlds・Base](https://github.com/vrchat/packages) | 3.10.4 |
| VPM Resolver | 0.1.29 |
| [VR Stage Lighting](https://github.com/AcChosen/VR-Stage-Lighting) | 2.8.4 |
| [AudioLink](https://audiolink.dev/) | 3.1.2 |
| [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) | 3.0.0 |

次に **[iwaSync3 メディアプレイヤー](https://booth.pm/ja/items/2666275) v3.8.0**（ikuko / Hoshino Labs.）を用意します。開発元のパッケージを別の同一SDKバージョンの作業用プロジェクトに導入し、`Assets/HoshinoLabs` フォルダと `Assets/HoshinoLabs.meta` をメタファイルごと会場プロジェクトの `Assets` にコピーすると、初回読み込みから参照が揃います。既存の `Assets/HoshinoLabs/iwaSync3` と重複させないでください。[利用素材](../THIRD_PARTY.md) も参照してください。

### 2　3会場をローカルビルド

会場プロジェクトをUnityで閉じ、リポジトリ直下の **Build Worlds.cmd** を実行します。初回はパッケージのインポートに時間がかかります。ローカルで生成したUdonプログラムをシーンに再接続して保存するため、作業用コピーで実行してください。

1. 1回目のUnity起動でSDKのユーティリティスクリプトを取り込み、いったん終了します。初回にそのままエクスポートすると、生成直後のC#クラスが見つからずSDKが処理を中断することがあります。
2. 2回目の起動で `PrismVenueWorlds.BuildSweepWorlds` がUdonをコンパイルし、シーン検証とローカルビルドを実行します。非同期処理の終了後にUnityが自動で閉じます。
3. `Build/Worlds` に3会場の `.vrcw` が揃い、`QA/Worlds` の各 `*-sdk.txt` にPASSと出ていることを確認してください。

Unityの場所を指定する場合は、PowerShellで次のように実行します。

```powershell
$env:UNITY_EDITOR = 'C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe'
& '.\Build Worlds.cmd'
```

ログは `QA/world-import.log` と `QA/world-build.log` に保存されます。ビルドが中断した場合は `Library/VenueBuild/failed.txt` も確認してください。

### 3　会場の確認

- **Open ArmoniaWorldLight Unity.cmd** からExpoHall、WideHall、ClubLivehouseのいずれかを選ぶと、そのシーンを開けます。
- ローカルビルド後に **Play in VRChat.cmd** を実行し、Steam版VRChatで会場を選びます。SDKでのアップロード手続きは別です。
- 入口から客席後方へ進み、右のQUICK GOで **会場で操作 → イントロ → 歌 → サビ** の順に確認します。[会場の操作と配信](OPERATING.md) に主卓と外部卓の切り替え手順があります。
