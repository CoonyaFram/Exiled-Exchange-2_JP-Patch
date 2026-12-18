# Exiled Exchange 2 日本語化パッチ

[Exiled Exchange 2（EE2）](https://github.com/Kvan7/Exiled-Exchange-2) の価格チェックで、`TRANSMUTE` や `AUG` と表示される通貨名を日本語にする非公式の Windows 用ツールです。正式名称を確認したいときは **通常表示**、一覧で価格を見比べたいときは **短縮表示** を選べます。

**[Windows 版をダウンロード](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases/latest/download/EE2-JP-Windows.zip)**　[更新履歴](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases)　[不具合を報告](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/issues/new?template=compatibility.md)

| 元の価格欄 | 通常表示 | 短縮表示 |
| --- | --- | --- |
| 1 TRANSMUTE (0.3 EX) | 1 変成のオーブ (0.3 高貴) | 1 変成 (0.3 高貴) |
| 1 AUG (0.3 EX) | 1 増強のオーブ (0.3 高貴) | 1 増強 (0.3 高貴) |
| 1 REGAL (1 EX) | 1 王者のオーブ (1 高貴) | 1 王者 (1 高貴) |

括弧内の換算通貨はどちらの形式でも短く表示します。価格の計算や検索条件は変わりません。

![短縮表示を選んだ画面。価格欄の表示例で「変成」「増強」「王者」を確認できます。](docs/compact.png)

## 初めて使うとき

Windows の標準の場所にインストールした EE2 と .NET Framework 4.8 が必要です。ポータブル版や独自のインストール先には対応していません。

1. タスクトレイから EE2 を終了します。
2. `EE2-JP-Windows.zip` をすべて展開し、フォルダー内の `EE2-JP.exe` を開きます。
3. 「[通常表示](docs/ready.png)」か「[短縮表示](docs/compact.png)」を選び、下に並ぶ表示例を確認します。
4. 「日本語化を適用」→「適用する」の順に押します。
5. 完了したら、いつものショートカットから EE2 を起動します。

ツールを開いたり、表示形式を選んだりするだけでは EE2 は変わりません。適用後は毎回ツールを起動する必要もありません。

## あとから表示を変える

EE2 を終了してツールを開くと、適用中の表示形式が選ばれています。もう一方を選び、「変更を再適用」→「適用する」を押してください。元に戻す操作を挟まずに切り替えられます。

![短縮表示から通常表示への変更を選んだ画面。適用中の形式と反映前の表示例を確認できます。](docs/change.png)

<details>
<summary>通貨ごとに好きな呼び方を設定する</summary>

`labels.json` の `names` は通常表示、`short` は短縮表示と括弧内の換算通貨に使います。たとえば `short` の `"transmute": "変成"` を `"transmute": "変成玉"` に変更し、UTF-8 で保存します。ツールで「再確認」を押し、表示例を確認してから再適用してください。

短縮名がない通貨は通常の日本語名を使い、対応する日本語名もない場合は元の表示を残します。`compact` はパッチが未適用のときの初期値です。画面上で選択しても辞書ファイルは書き換えません。

</details>

## EE2 を更新したとき

更新が完了してからツールを開きます。開いたままなら「再確認」を押してください。

- **未適用** の場合は表示形式を選び、もう一度適用します。
- **適用済み** の場合はそのまま使えます。
- **[日本語化ツールのアップデートが必要です](docs/update.png)** と表示された場合は、[最新版](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases/latest)を確認してください。未対応の構成では適用を停止します。

最新版でも解決しない場合は [Issues](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/issues/new?template=compatibility.md) に症状をお知らせください。診断情報を添える際は、個人名やフォルダー名を伏せてください。

## 元の表示に戻す

EE2 を終了し、ツールで「元に戻す」を選びます。確認画面でもう一度「元に戻す」を押すと、適用前のファイルを復元します。

適用時には `resources/app.asar` をバックアップしてから、中の `index.html` に通貨名の表示処理を追加します。EE2 の exe や設定は変更しません。復元には `%LOCALAPPDATA%\EE2-JP-Backups` の `.asar.bak` と `.json` の両方が必要です。別のバージョンのバックアップは使用できません。

---

EE2 本体とゲームデータは含まれていません。通貨の正式名称はインストール済みの EE2 から読み取ります。配布する `EE2-JP.exe` は未署名です。警告が出た場合は実行を中止し、配布元とファイルを確認してください。

[使い方](使い方.txt)　[ビルドとテスト](docs/development.md)　[MIT License](LICENSE)
