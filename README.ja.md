# CMP

**Code-review's Music Player**

<p><a href="../../"><img src="docs/showcase/media/readme/lang/en-off.svg" height="32" alt="English"></a><a href="README.ko.md"><img src="docs/showcase/media/readme/lang/ko-off.svg" height="32" alt="한국어"></a><a href="README.ja.md"><img src="docs/showcase/media/readme/lang/ja-on.svg" height="32" alt="日本語"></a></p>

アルバムアートの色に染まる、ガラスのような Windows 用音楽プレーヤーです。パソコンにある音楽ファイルを再生し、WASAPI 排他モードに対応しています。

![曲が変わるたびに、ウィンドウとスペクトラムの色がアルバムアートに合わせて変わる様子](docs/showcase/media/readme/demo.webp)

**[ダウンロード](../../releases/latest)** · [機能](#機能) · [ショートカット](#ショートカット) · [ソースからビルド](#ソースからビルド)

## インストール

Windows 11 と Windows 10(64ビット)で使えます。Windows 10 では、ウィンドウの角が丸くならず四角く表示されます。

1. [リリース](../../releases/latest)から `CMP-Setup-バージョン.exe` をダウンロードして実行します。
2. 音楽ファイルやフォルダーをウィンドウにドロップします。

必要なものはすべて含まれているので、インターネット接続も管理者権限もなしでインストールできます。アップデートするときは新しいセットアップファイルを実行するだけで、設定と再生リストはそのまま残ります。

> [!NOTE]
> セットアップファイルにはコード署名がないため、Windows SmartScreen の警告が表示されることがあります。「詳細情報」を押してから「実行」を選ぶとインストールできます。
>
> スマート アプリ コントロールがオンのときは、インストールできないことがあります。スマート アプリ コントロールには、特定のアプリだけを許可する方法がありません。

## 機能

<p><img src="docs/showcase/media/readme/clear.webp" width="100%" alt="夜空と山の風景がガラス越しにそのまま透けて見えるプレーヤー"><br><b>澄んだガラス</b><br>「背景をぼかす」をオフにすると、後ろの画面がそのまま透けて見えます。</p>

<table>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/glass.webp" width="100%" alt="ガラスの透明度と色を変える様子"><br><b>好みに合わせられるガラス</b><br>透明度、暗さ、色、縁の光沢、背景のぼかしを、その場で見ながら選べます。</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/swipe.webp" width="100%" alt="アルバムアートをドラッグして曲を切り替える様子"><br><b>アルバムアートをドラッグして次の曲へ</b><br>左にドラッグすると次の曲、右にドラッグすると前の曲です。</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/lyrics.webp" width="100%" alt="アルバムアートの横に歌詞が開く様子"><br><b>アルバムアートの横に歌詞</b><br>ファイルに入っている歌詞を表示します。曲の長さに合わせて自動で送ることもできます。</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/lights.webp" width="100%" alt="スペクトラムと2つの小さなランプが音に合わせて動く様子"><br><b>音に合わせて動く光</b><br>スペクトラムは 25Hz の低い音から表示し、小さなランプは左と右で別々に点滅します。</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/mini.webp" width="100%" alt="ミニウィンドウを高くするとスペクトラムが現れる様子"><br><b>場所を取らないミニウィンドウ</b><br>ボタンひとつで小さくなります。少し高くするとスペクトラムも表示されます。</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/search.webp" width="100%" alt="文字を入力すると再生リストが絞り込まれる様子"><br><b>入力するそばから検索</b><br>文字を入力すると、リストがすぐに絞り込まれます。</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/add.webp" width="100%" alt="音楽ファイルを再生リストの曲の間にドロップする様子"><br><b>好きな位置に追加</b><br>ファイルやフォルダーを、入れたい位置にドロップします。</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/reorder.webp" width="100%" alt="選んだ複数の曲をまとめて移動する様子"><br><b>複数の曲をまとめて</b><br>選んで順番を変えたり、リストから削除したりできます。音楽ファイルは削除されません。</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/playlists.webp" width="100%" alt="再生リストに名前を付けて保存し、別の再生リストを読み込む様子"><br><b>再生リストの保存と読み込み</b><br>今の再生リストに名前を付けて保存し、聴きたいときに読み込めます。</td>
<td width="50%" valign="top"><img src="docs/showcase/media/readme/next.webp" width="100%" alt="曲を右クリックして「次に再生」を選ぶ様子"><br><b>次に再生</b><br>曲を右クリックして「次に再生」を選ぶと、今の曲の次に再生します。</td>
</tr>
</table>

- **対応する再生形式:** MP3、FLAC、M4A、AAC、WAV、WMA、OGG、Opus
- **対応言語:** 日本語、英語、韓国語(映像は韓国語で表示したものです)
- **WASAPI 排他モード:** Windows のミキサーを通さず、出力デバイスで直接再生します。
- **メディアキー:** グローバルメディアキーに対応しています。

<details>
<summary><b>もっと詳しい機能を見る</b></summary>

**外観**
- ガラスはアルバムアートで最も目立つ色に染まります。用意された4種類のガラスの色と7種類のスペクトラムの色から選ぶこともできます。
- ウィンドウをドラッグしている間は背景のぼかしを、最小化している間は描画を休み、GPU の負荷を抑えます。
- 通常のウィンドウとミニウィンドウは、それぞれの位置とサイズを別々に記憶します。
- ミニウィンドウでも、ボタンを押すと再生リストが開きます。
- 再生画面で、今の曲の形式と音質を確認できます。
- 性能の低いパソコンでは、スペクトラムの「最高品質」と再生リストのアルバムアート表示をオフにして負荷を減らせます。

**再生**
- シャッフル、全曲リピート、1曲リピートに対応しています。シャッフル中に前の曲へ戻ると、聴いた順にさかのぼります。
- 再生や一時停止、曲の切り替えのときに、音が徐々に変わります。設定でオフにできます。
- 歌詞の文字サイズは小、中、大から選べます。「自動スクロール」の途中で手でスクロールすると、その位置から続きます。
- Windows で音声の出力先を変えると、新しい出力先で再生を続けます。
- 設定で出力デバイスを選ぶこともできます。
- WASAPI 排他モードは設定でオンにします。再生中は、同じデバイスを使うほかのアプリの音が出ません。デバイスが対応していない形式の曲は共有モードで再生します。

**再生リスト**
- 境界線をドラッグして幅を調整できます。かなり狭くすると、簡潔な表示に切り替わります。
- 曲が変わると、その曲が中央に来ます。マウスがリストの上にある間は動きません。
- 再生リストの上のボタンから、ファイルを選んで追加したり、アーティスト順、曲名順、アルバム順、ファイル名順に並べ替えたりできます。アルバム順ではアーティストごとにアルバムがまとまり、アルバム内は収録順に並びます。
- ファイルが見つからない曲があると、再生リストから削除するかどうかを確認します。

**エクスプローラーから開く**
- 既定のアプリにすると、エクスプローラーで開いた曲が、すでに開いているプレーヤーで再生されます。
- 既定のアプリでなくても、音楽ファイルを右クリックして「CMP で再生」を選べます。複数の曲でも使えます。Windows 11 の新しいメニューでは「その他のオプションを確認」の中にあります。

**バックアップとアップデート**
- 設定と再生リストを1つのファイルにエクスポートし、そのファイルから元に戻せます。音楽ファイルは含まれません。
- 新しいバージョンが出ると、設定ボタンに点が表示されます。自動でダウンロードやインストールはしません。

**起動**
- Windows の起動時に CMP を自動で起動できます。設定の「プログラム」画面でオンにします。

**言語**
- 最初は Windows の言語に合わせ、設定の「プログラム」画面で変更できます。Windows がそれ以外の言語のときは英語で表示されます。

</details>

## ショートカット

以下は既定値です。`Del` 以外は設定で変更できます。

| キー | 動作 |
| --- | --- |
| `Space` | 再生、一時停止 |
| `←` `→` | 前の曲、次の曲 |
| `,` `.` | 5秒戻る、5秒進む |
| `↑` `↓` | 音量を上げる、下げる |
| `M` | ミュート |
| `Enter` | 選んだ曲を再生 |
| `S` `D` | シャッフルをオン、オフ |
| `R` | リピートの切り替え |
| `L` | 歌詞の表示、非表示 |
| `Del` | 選んだ曲をリストから削除 |

## ソースからビルド

.NET SDK 10 以降が必要です。

```powershell
dotnet build src/MusicPlayer/MusicPlayer.csproj -p:Platform=x64
```

セットアップファイルを作るには [Inno Setup 6](https://jrsoftware.org/isinfo.php) も必要です。できたファイルは `artifacts/setup` に保存され、作るたびにバージョンの末尾の数字が1つ上がります。末尾は99までで、1.0.99の次は1.1.0です。

```powershell
powershell -ExecutionPolicy Bypass -File tools/build-setup.ps1
```

C# と WinUI 3 で作りました。コードは `src/MusicPlayer` にあります。

## ライセンス

CMP には次のオープンソースソフトウェアが含まれています。

| 名前 | 用途 | ライセンス |
| --- | --- | --- |
| [TagLib#](https://github.com/mono/taglib-sharp) | 曲の情報、アルバムアート、歌詞の読み取り | LGPL 2.1 |
| [NAudio](https://github.com/naudio/NAudio) | 音声の再生 | MIT |
| [NVorbis](https://github.com/NVorbis/NVorbis) | OGG Vorbis のデコード | MIT |
| [Concentus](https://github.com/lostromb/concentus) | Opus のデコード | BSD 3-Clause |
| [Pretendard](https://github.com/orioncactus/pretendard) | 画面のフォント | SIL OFL 1.1 |
| [.NET ランタイム](https://github.com/dotnet/runtime)、[C#/WinRT](https://github.com/microsoft/CsWinRT) | プログラムの実行 | MIT |
| [WebView2 SDK](https://aka.ms/webview) | WinUI 3 に付属 | BSD 3-Clause |

画面は、Microsoft の使用条件に従う Windows App SDK(WinUI 3)で作りました。著作権表示とライセンスの全文は [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) にあります。

このリポジトリのコードのライセンスはまだ決めていません。

画像に出てくる曲名とアルバムアートの権利はそれぞれの権利者に帰属し、プレーヤーに音楽は含まれていません。歌詞画面の文章は紹介用のサンプルです。

## 追伸

CMP は、自分のパソコンで使っていた音楽プレーヤーを完全に置き換えるために作りました。これを読んでいただいている今も、私のパソコンで曲を流している可能性が高いです。ですから、バグが出たときに最初に被害に遭うのも、たぶん私です。

一人の好みに合わせて作ったので、使っていて「なぜこれがここに？」と思うことがあるかもしれません。たいていは深い意味があるわけではなく、私の手が先にそこへ伸びただけです。

使いにくいところやご要望があれば、[Issue](../../issues) で教えてください。すべてに応えるとはお約束できませんが、直せるかどうか真剣に考えます。好みも、ときには説得されるものですから。
