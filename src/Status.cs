using System;

namespace Ee2JP {
    internal sealed class Status {
        public string Title, Hint, Advice, Color, Icon;
        public Status(string title, string hint, string color, string icon, string advice = null) {
            Title=title; Hint=hint; Color=color; Icon=icon; Advice=advice;
        }
        const string Mint="#72E1B0", Blue="#99C6FF", Amber="#F4C783", Rose="#FFAC97";
        const string Tick="M3,11 L8,16 19,5";
        const string Line="M3,10 L18,10";
        const string Alert="M10,3 L10,12 M10,16 L10,17";
        const string Reload="M18,8 A8,8 0 1 0 17,15 M18,2 L18,8 12,8";

        public static string Phase(Report r) {
            return r.patch=="on" ? "適用済み" : r.patch=="off" ? "未適用" : "未確認";
        }
        public static string Backup(Report r) {
            if (r.backup=="verified") return "保存済み";
            if (r.backup=="none") return "未作成";
            if (r.backup=="invalid") return "要確認";
            return "未確認";
        }
        public static string Running(Report r) {
            return r.running == true ? "起動中" : r.running == false ? "停止中" : "未確認";
        }
        static Status Problem(Report r, string title, string detail, string advice, bool warning=false) {
            string phase = r.patch=="on" || r.patch=="off" ? "パッチは" + Phase(r) + "です。" : "";
            return new Status(title, phase + detail,warning ? Amber : Rose,Alert,advice);
        }
        public static Status Describe(Report r) {
            if (r.kind=="ready" || r.kind=="current" || r.kind=="outdated") {
                if (r.running == null)
                    return Problem(r,"起動状態を確認できません","ファイルの書き換えを停止しています。","EE2 を終了してから「再確認」を押してください。");
                if (r.running == true)
                    return new Status(Phase(r) + "　·　EE2 が起動中です",
                        "変更するには、タスクトレイから EE2 を終了して「再確認」を押してください。",Amber,Alert);
                if (r.Downgrade)
                    return new Status("適用中のパッチの方が新しいです",
                        "このツールで再適用すると、古いバージョンに戻ります。",Amber,Alert);
                if (r.kind=="outdated" && !r.SameVersion)
                    return new Status("日本語化の更新があります",
                        "「変更を再適用」で、選択した表示形式とフォントに更新できます。",Amber,Reload);
                if (r.SelectionChanged)
                    return new Status("表示の変更はまだ反映されていません",
                        "適用中　"+(r.activeCompact==true ? "短縮表示" : "通常表示")+" / "+r.AppliedFontCaption,Amber,Reload);
                if (r.kind=="outdated")
                    return new Status("同じバージョンで変更があります","「変更を再適用」で、同梱パッチと辞書の変更を反映できます。",Amber,Reload);
                if (r.SaveOnly)
                    return new Status("日本語化は適用済みです",
                        "次回用の設定が未保存です。保存先を確認して「設定を保存」を押してください。",Amber,Alert);
                if (r.kind=="current")
                    return new Status(r.lastOperation=="applied" ? "日本語化を適用しました" : "日本語化は適用済みです",
                        r.lastOperation=="current" ? "次回用のフォントと表示形式を保存しました。" :
                        r.portable ? "展開先の「Exiled Exchange 2 (Portable)」ショートカットから起動してください。" :
                        r.DisplayMode+"を適用中です。いつものショートカットから EE2 を起動できます。",Mint,Tick);
                return new Status(r.lastOperation=="restored" ? "元の状態に戻しました" : "日本語化は未適用です",
                    r.remembered && !r.Chosen ? "前回の設定を読み込みました。適用前にプレビューを確認してください。" :
                    r.backup=="verified" ? "このバージョンのバックアップを確認しました。再び適用できます。" :
                    "適用時に元のファイルを自動でバックアップします。",Blue,Line);
            }
            switch (r.kind) {
                case "portable":
                    return new Status("ポータブル版が見つかりました",
                        "日本語化に使う本体を、配布ファイルと同じ場所に展開します。",Blue,Line,
                        "配布ファイル　"+System.IO.Path.GetFileName(r.portableFile)+
                        "\n「ポータブル版を展開」で展開先を確認できます。");
                case "collision":
                    return Problem(r,"展開先を確認してください","同名のフォルダーやファイルは上書きしません。",
                        "展開済みの本体フォルダーを直接選ぶか、ポータブル版の exe を別の場所に置いてください。",true);
                case "extract":
                    return Problem(r,"ポータブル版を展開できません","配布ファイルは変更していません。",
                        "空き容量と書き込み権限を確認してください。Windows の tar で展開できない場合は、展開済みの本体を選べます。",true);
                case "folder":
                    return Problem(r,"対象フォルダーを確認してください","選んだ場所で本体を確認できません。",
                        "Exiled Exchange 2.exe と resources があるフォルダー、または公式ポータブル版の exe があるフォルダーを選んでください。",true);
                case "update":
                    return Problem(r,"日本語化ツールのアップデートが必要です",
                        "このバージョンの EE2 には対応していません。",
                        "対応版の日本語化ツールを入手してください。更新を依頼する際は、下のボタンで診断情報をコピーできます。",true);
                case "missing":
                    return Problem(r,"本体が見つかりません","Windows の登録先と標準の場所を確認しました。",
                        "「フォルダーを選択」から、Exiled Exchange 2 本体または公式ポータブル版の exe があるフォルダーを選んでください。",true);
                case "labels":
                    return Problem(r,"通貨名の設定を確認してください","labels.json を読み取れませんでした。",
                        "ファイルの書式を修正するか、ZIP 内の labels.json に戻してください。保存後に「再確認」を押します。");
                case "backup":
                    return Problem(r,"バックアップを確認できません","保存ファイルまたは適用記録に問題があります。",
                        "「詳細を表示」で原因を確認してください。別のバージョンのバックアップを上書きしないでください。");
                case "running": case "locked": case "process":
                    return Problem(r,"EE2 の終了を確認してください","ファイルを安全に更新できませんでした。",
                        "タスクトレイの EE2 を終了してください。更新中であれば完了を待って「再確認」を押してください。",true);
                case "permission":
                    return Problem(r,"アクセスできません","ファイルを読み書きする権限がありません。",
                        "対象のフォルダーとアクセス権を確認し、「再確認」を押してください。");
                case "space": case "memory":
                    return Problem(r,"空き容量が不足しています",r.kind=="space"?"バックアップと一時ファイルに空き領域が必要です。":"処理に必要なメモリを確保できません。",
                        r.kind=="space"?"ディスクに十分な空き容量を確保し、「再確認」を押してください。":"不要なアプリを終了し、「再確認」を押してください。");
                case "changed": case "other":
                    return Problem(r,"状態の再確認が必要です","更新や別の操作が行われています。",
                        "別の処理が終わったら「再確認」を押し、表示されたバージョンを確認してください。",true);
                case "damaged": case "after":
                    return Problem(r,"ファイルの検証に失敗しました","EE2 のデータを検証できませんでした。",
                        "バックアップを保管し、「詳細を表示」でエラーを確認してください。EE2 の修復が必要な場合があります。");
                case "tool":
                    return Problem(r,"ツールのファイルを確認してください","同じ版のファイルがそろっていません。",
                        "ZIP を新しいフォルダーにすべて展開し、その中の EE2-JP.exe を開いてください。");
                default:
                    return Problem(r,"処理を完了できませんでした","「詳細を表示」でエラーを確認できます。",
                        "EE2 の終了後も解決しない場合は、日本語化ツールのアップデートが必要な可能性があります。診断情報を添えて更新を依頼してください。");
            }
        }
    }
}
