using System;

namespace Ee2JP {
    internal sealed class Status {
        public string Title, Hint, Advice, Color, Icon;
        public Status(string title, string hint, string color, string icon, string advice = null) {
            Title=title; Hint=hint; Color=color; Icon=icon; Advice=advice;
        }
        const string Mint="#72E1B0", Blue="#99C6FF", Amber="#F4C783", Rose="#FFAC97";
        const string Tick="M3,11 L8,16 19,5";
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
        static Status Problem(string title,string advice,bool warning=false) {
            return new Status(title,"",warning ? Amber : Rose,Alert,advice);
        }
        public static Status Describe(Report r) {
            if (r.HasPreview) {
                if (r.running == null)
                    return Problem("起動状態が不明です","本体を終了して「再確認」を押してください。");
                if (r.running == true)
                    return new Status("本体が起動中です","タスクトレイから終了し、「再確認」を押してください。",Amber,Alert);
                if (r.Downgrade)
                    return new Status("適用中のパッチの方が新しいです","再適用すると旧版に戻ります。",Amber,Alert);
                if (r.kind=="outdated" && !r.SameVersion)
                    return new Status("パッチの更新があります","「変更を再適用」で更新できます。",Amber,Reload);
                if (r.SelectionChanged)
                    return new Status("表示設定を変更中","適用中　"+
                        (r.activeCompact==true ? "短縮表示" : "通常表示")+" / "+r.AppliedFontCaption,Amber,Reload);
                if (r.kind=="outdated")
                    return new Status("パッチまたは辞書に変更があります","「変更を再適用」で反映できます。",Amber,Reload);
                if (r.SaveOnly)
                    return new Status("日本語化済み","次回用の表示設定が未保存です。",Amber,Alert);
                if (r.kind=="current")
                    return new Status(r.lastOperation=="applied" ? "適用しました" : "日本語化済み",
                        r.lastOperation=="current" ? "表示設定を保存しました。" : "いつものショートカットで起動できます。",Mint,Tick);
                return new Status(r.lastOperation=="restored" ? "元に戻しました" : "日本語化できます",
                    r.remembered && !r.Chosen ? "前回の表示設定を読み込みました。" :
                    r.backup=="verified" ? "バックアップを確認しました。" : "適用時に自動でバックアップします。",Blue,Tick);
            }
            switch (r.kind) {
                case "update":
                    return Problem("ツールの更新が必要です","この本体バージョンに対応した日本語化ツールを入手してください。",true);
                case "labels":
                    return Problem("辞書を読み込めません","labels.json の書式を確認するか、ZIP 内のファイルに戻してください。");
                case "backup":
                    return Problem("バックアップを確認できません","上書きせずに「詳細」で原因を確認してください。");
                case "running": case "locked": case "process":
                    return Problem("本体を終了してください","本体の終了や更新が済んだら「再確認」を押してください。",true);
                case "permission":
                    return Problem("アクセスできません","対象フォルダーの読み書き権限を確認してください。");
                case "space":
                    return Problem("ディスク容量が不足しています","空き容量を確保して「再確認」を押してください。");
                case "memory":
                    return Problem("メモリが不足しています","不要なアプリを終了して「再確認」を押してください。");
                case "changed": case "other":
                    return Problem("再確認が必要です","ほかの操作が終わったら「再確認」を押してください。",true);
                case "damaged": case "after":
                    return Problem("ファイルの検証に失敗しました","バックアップを保管し、「詳細」で原因を確認してください。");
                case "tool":
                    return Problem("ツールの構成が不正です","ZIP を新しいフォルダーにすべて展開し、EE2-JP.exe を開いてください。");
                default:
                    return Problem("処理を完了できません","「詳細」を確認してください。ツールの更新が必要な場合があります。");
            }
        }
    }
}
