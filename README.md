# Exiled Exchange 2 日本語化パッチ

[Exiled Exchange 2（EE2）](https://github.com/Kvan7/Exiled-Exchange-2) の価格チェック一覧で、通貨名と括弧内の換算通貨を日本語にする非公式の Windows 用ツールです。価格や検索条件、換算処理はそのままです。

**[Windows 版 ZIP をダウンロード](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases/latest/download/EE2-JP-Windows.zip)**　[更新履歴と SHA-256](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases)

| 価格欄の元の表示 | 通常表示 | 短縮表示 |
| --- | --- | --- |
| 1 TRANSMUTE (0.3 EX) | 1 変成のオーブ (0.3 高貴) | 1 変成 (0.3 高貴) |
| 1 AUG (0.3 EX) | 1 増強のオーブ (0.3 高貴) | 1 増強 (0.3 高貴) |
| 1 REGAL (1 EX) | 1 王者のオーブ (1 高貴) | 1 王者 (1 高貴) |

![起動画面の例。適用状態、EE2 のバージョン、起動状態、バックアップの有無、通貨名の表示例を確認できます。](docs/ready.png)

## 使い方

Windows の標準の場所にインストールした EE2 と .NET Framework 4.8 が必要です。Node.js の追加インストールは不要です。ポータブル版や独自のインストール先には対応していません。

1. 上のリンクから `EE2-JP-Windows.zip` をダウンロードし、フォルダーごと展開します。
2. `EE2-JP.exe` を開きます。起動時は状態を確認するだけです。
3. EE2 が起動中ならタスクトレイから終了し、ツールで「再確認」を押します。
4. 「日本語化を適用」を選び、確認画面で「適用する」を押します。
5. 完了後はいつものショートカットから EE2 を起動します。毎回ツールを開く必要はありません。

> [!IMPORTANT]
> 適用時は EE2 の `resources/app.asar` をバックアップしてから、内部の `index.html` に価格欄の表示処理を追加します。EE2 の exe や設定は変更しません。配布する `EE2-JP.exe` は未署名です。警告が出た場合は実行を中止し、配布元とファイルを確認してください。

## 更新と復元

EE2 の更新が終わったらツールを開き、表示を確認してください。

| 表示 | 次の操作 |
| --- | --- |
| 未適用 | 「日本語化を適用」から新しい版に適用します。 |
| 適用済み | そのまま使えます。 |
| 再適用できます | 「変更を再適用」で辞書などの変更を反映できます。 |
| 日本語化ツールのアップデートが必要です | 適用を停止します。[最新版](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/releases/latest)を確認してください。 |

元の表示に戻すには EE2 を終了し、「再確認」→「元に戻す」を選びます。復元は対象ファイルとバックアップが一致するときに限ります。`%LOCALAPPDATA%\EE2-JP-Backups` 内の `.asar.bak` と `.json` は両方保管してください。

<details>
<summary>未対応のバージョンを検出したときの画面例</summary>

![互換性を確認できない場合の更新案内と診断情報のコピーボタン](docs/update.png)

</details>

## 表示名の変更

短縮表示にするには `labels.json` の `"compact": false` を `"compact": true` に変更して保存します。「再確認」を押し、プレビューを確認して再適用してください。個別の通貨名を設定する方法は[使い方](使い方.txt)をご覧ください。辞書にない通貨は元の表示を維持します。

## 動作確認と不具合報告

EE2 v1.0.104 の作業用コピーで適用、再適用、復元を確認しました。構成を変えたテスト用ファイルで未対応時の停止も確認しています。ゲーム内での動作と今後のすべてのバージョンとの互換性は未確認です。

最新版でも適用できない場合や、適用後も通貨名が英語のままの場合は、[Issues](https://github.com/CoonyaFram/Exiled-Exchange-2_JP-Patch/issues/new?template=compatibility.md) からご報告ください。「診断情報をコピー」で取得した内容は、個人情報やローカルのパスを確認してから貼り付けてください。診断情報は自動送信されません。

## 開発とライセンス

[ビルドとテストの手順](docs/development.md) ／ [MIT License](LICENSE)

EE2 本体やゲームの辞書データは同梱していません。通貨の正式名称は適用先の EE2 から読み込みます。本ツールは EE2 開発者および Grinding Gear Games の公式製品ではありません。
