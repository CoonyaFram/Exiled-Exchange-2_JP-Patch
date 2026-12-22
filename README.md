# Exiled Exchange 2 日本語化パッチ

[Exiled Exchange 2](https://github.com/Kvan7/Exiled-Exchange-2) の価格チェックに表示される通貨名を日本語にする、Windows 用の非公式パッチです。価格や検索条件は変わりません。

**[ダウンロード](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases/latest)**　[使い方](#使い方)　[更新と復元](#更新と復元)

## 適用前と適用後

<p align="center">
  <img src="docs/prices-before.png" width="376" alt="適用前の検索価格は 1 TRANSMUTE (0.3 EX)、一括取引の見出しは EXALT / 一括">
  <img src="docs/prices-full.png" width="376" alt="適用後は Yu Gothic UI Semibold で 1 変成 (0.3 高貴) や 2 高貴なオーブ、一括取引の見出しは 高貴 / 一括 と表示">
</p>

<details>
<summary>通常表示（初期設定）と短縮表示を見比べる</summary>

通常表示では「高貴なオーブ」、短縮表示では「高貴」と表示します。換算額のない検索価格、一括取引の所持分・1スタック分の換算額、通貨フィルターに反映されます。

換算額付きの検索価格は、どちらの設定でも `1 変成 (0.3 高貴)` のように両方の通貨名を短く表示します。

<p align="center">
  <img src="docs/prices-full.png" width="376" alt="通常表示の検索価格は 2 高貴なオーブ、所持分は 19 高貴なオーブ">
  <img src="docs/prices-short.png" width="376" alt="短縮表示の検索価格は 2 高貴、所持分は 19 高貴">
</p>

</details>

<details>
<summary>日本語フォントを選ぶ</summary>

初期設定の **Yu Gothic UI Semibold** と4種類の明朝体から選べます。各ボタンの文字で書体と太さを見比べられます。数字の書体は変わりません。

![初期設定のプレビュー。左に元の英語、右に Yu Gothic UI Semibold で日本語の価格を表示](docs/font-preview.png)

[価格一覧で5種類の書体を見比べる](docs/fonts.png)

</details>

## 使い方

Windows 版の Exiled Exchange 2 と .NET Framework 4.8 が必要です。

1. [最新版の「Assets」](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases/latest) から `EE2-JP-Windows-` で始まる ZIP をダウンロードし、すべて展開します。
2. タスクトレイから Exiled Exchange 2 を終了し、`EE2-JP.exe` を開きます。
3. [対象フォルダーとプレビュー](docs/ready.png)を確認し、**「日本語化を適用」→「適用する」** を押します。初期設定は「Yu Gothic UI Semibold」と「通常表示」です。

**インストール版**は、Windows の登録先と標準の場所から自動検出します。別の場所を使う場合は「フォルダーを選択」で `Exiled Exchange 2.exe` があるフォルダーを指定します。適用後はいつものショートカットで起動できます。

**ポータブル版**は、手順 3 の前に「フォルダーを選択」で[公式配布](https://github.com/Kvan7/Exiled-Exchange-2/releases)の `Exiled-Exchange-2-<バージョン>.exe` があるフォルダーを指定し、[「ポータブル版を展開」](docs/portable.png)→「展開する」を押します。適用後は**展開先の「Exiled Exchange 2 (Portable)」**から起動してください。元の配布ファイルは変更されません。

> `EE2-JP.exe` は未署名です。警告が出た場合は実行を中止し、配布元とファイルを確認してください。

## 更新と復元

Exiled Exchange 2 を終了してから操作してください。手動で指定した場合は、ツールを開くたびに同じフォルダーを選び直します。

- **Exiled Exchange 2 の更新後**　`EE2-JP.exe` を開き、「未適用」なら[前回の設定](docs/remembered.png)を確認して再度適用します。[アップデートを求められた場合](docs/update.png)は、最新版のパッチを確認してください。
- **ポータブル版の更新**　新しい配布ファイルをダウンロードし、同じ手順で新しいバージョンを展開して適用します。
- **表示の変更**　[フォントや表示形式を選び直し](docs/change.png)、「変更を再適用」→「適用する」を押します。
- **パッチの更新**　新しい ZIP を別のフォルダーに展開し、`EE2-JP.exe` で[更新先](docs/upgrade.png)を確認して再適用します。適用中のフォントと表示形式を引き継ぎます。
- **パッチの解除**　ツールと確認画面でそれぞれ「元に戻す」を押します。

v5.6.0 以降では、適用に成功するとフォントと表示形式を `%LOCALAPPDATA%\EE2-JP-Backups\display.json` に保存します。本体の更新でパッチが外れても、次回はこの設定が選ばれます。

適用時に `resources/app.asar` をバックアップし、通貨名の表示処理を追加します。Exiled Exchange 2 の実行ファイルや設定は変わりません。復元には同じ保存先の `.asar.bak` と `patch-*.json` が必要です。

---

[詳しい使い方](使い方.txt)　[更新履歴](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases)　[不具合報告](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/issues/new?template=compatibility.md)　[開発](docs/development.md)　[MIT](LICENSE)
