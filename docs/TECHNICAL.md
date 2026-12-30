# 仕組み

## ファイル

| ファイル | 役割 |
|---|---|
| `かんたん準備.bat` | 入り口。`tool\main.ps1` を呼ぶ(CP932、CRLF) |
| `tool\main.ps1` | `Assist.cs` をその場でコンパイルして画面を開く |
| `tool\Assist.cs` | CD の判別、展開、照合、画面(Windows 付属の C# 5 で動く書き方) |
| `tool\files.txt` | 49ファイルの SHA-256 |
| `tool\launch.ps1` | 起動用。`起動.ps1` の名前でゲームのフォルダーに入る |

## CD の中身

データは InstallShield 3 の書庫で、2枚に分かれています。

| ファイル | 大きさ | 使い方 |
|---|---|---|
| CP1 の `_SETUP.1` | 680,931,226 | 47ファイルと、`voice.pak` の前半 |
| CP2 の `_SETUP.2` | 13,389,333 | `voice.pak` の続きと `yoshi.ani` |
| CP2 の `_SETUP.1` | 108,286,449 | 音声なし版。使わない |

- 書庫の先頭 255 バイトがヘッダーで、41 バイト目からの4バイトが目次の位置です。
- 圧縮は PKWARE DCL の Implode です。
- `voice.pak` の圧縮データは CP1 の末尾で切れ、CP2 の `_SETUP.2` の 255 バイト目から続きます。
  展開を止めたまま CD の入れ替えを待つので、作業用のコピーは作りません。
- `作成中` の付いたフォルダーに書き出し、全部そろってから正式な名前に変えます。失敗したら、作ったファイルを消します。

## BGM とドライブの文字

ゲームは、文字がいちばん若い CD ドライブの音楽トラックだけを鳴らします。
CP2 が別のドライブにあるとき、`launch.ps1` は `DefineDosDevice` で B:(使用中なら A:)を CP2 のドライブの別名にし、
ゲームが終わったら外します。管理者の権限は要りません。

## 画面を出さずに試す

```bat
powershell -NoProfile -ExecutionPolicy Bypass -File tool\main.ps1 -Out C:\Games\Test -Cp1 D:\ -Cp2 E:\
```

`-Cp1` と `-Cp2` には、CD ドライブか、中身をコピーしたフォルダーを指定します。
