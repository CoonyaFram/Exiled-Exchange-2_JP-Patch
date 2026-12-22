# ビルドとテスト

## Windows 版をビルドする

リポジトリのルートで次のコマンドを実行します。Windows の .NET Framework 4.8 に付属する C# コンパイラと WPF を使用します。

```powershell
.\src\Build.cmd
```

ルートに `EE2-JP.exe` ができます。利用するときは同じ場所に `lib` と `labels.json` を置きます。

## 回帰テスト

テストの実行には Node.js 22 または 24 を使用します。Windows では .NET Framework の C# コンパイラも使い、適用先の保存と自動検出、フォルダー選択から適用確認までの画面遷移を検証します。

```powershell
node --test ./tests/patch.test.cjs
```

テストは架空のパッケージを使用します。通常表示と短縮表示のプレビュー、交換レート表と参考価格の短縮名、再適用、復元、バージョン変更、未対応の画面構成、処理中のファイル変更、バックアップ破損、辞書の入力を検証します。ファイルを使うテストは `dist` 内の一時フォルダーで実行します。

## 配布版の作成

1. `lib/release.json` の `version` と `published`（日本時間の公開日、YYYY-MM-DD）、`src/Window.cs` のアセンブリバージョン、説明書の表記を更新します。公開日は ZIP と実行ファイル、パッチに共通の値です。
2. `docs/releases/vX.Y.Z.md` にリリースノートを用意します。ZIP への直接リンクは `https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases/download/vX.Y.Z/EE2-JP-Windows-vX.Y.Z.zip` の両方の `vX.Y.Z` をリリースタグに置き換えます。
3. テストを実行し、PowerShell 7 で下記のように対象バージョンの ZIP を検証します。

```powershell
$tag = 'v5.8.0'  # ビルドするバージョンに合わせて変更
./scripts/package.ps1 -Tag $tag
Get-FileHash -Algorithm SHA256 -LiteralPath "./dist/EE2-JP-Windows-$tag.zip"
```

配布ファイル名はタグから自動で決まります。`dist` に `EE2-JP-Windows-vX.Y.Z.zip` と `EE2-JP-Windows-vX.Y.Z.zip.sha256` が作成されます。公開済みの v5.3.0 以前のファイル名は従来どおりです。

v5.4.0 から、適用した版と公開日を `index.html` の表示処理直前にコメントで記録します。適用記録とバックアップを照合してから画面に渡します。v5.2.0～v5.3.1 は表示関数の改行を LF に統一し、辞書と表示形式を除いた関数本体の SHA-256 で判定します。ファイルの更新日時は版の判定に使いません。

公開するコミットに `vX.Y.Z` 形式のタグを付けて GitHub にプッシュすると、[Windows release](../.github/workflows/release.yml) がテストとビルドを実行します。タグとアセンブリのバージョンが一致し、ZIP の全ファイルを照合できた場合に ZIP と SHA-256 を GitHub Releases に公開します。通常のブランチへのプッシュでは公開されません。

既存のタグにリリースが作成されなかった場合は、`main` の `.github/release-tag` をそのタグ名に更新してプッシュする方法もあります。このファイルを変更した場合に限り、`main` から指定のタグを取り出して公開処理を開始します。すでに公開された配布物は上書きしません。

配布物は GitHub Actions 上でビルドされます。ビルド日時などが異なるローカル版とハッシュが一致するとは限りません。ダウンロードした ZIP は同じリリースの `.sha256` と照合してください。
