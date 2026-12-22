using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Ee2JP {
    internal sealed class PatchRelease {
        public string version { get; set; }
        public string published { get; set; }
        public string DateText { get { return published.Replace('-', '/')+" 公開"; } }
        public override string ToString() { return "v"+version+"（"+DateText+"）"; }

        public static readonly PatchRelease Included = Load();
        static PatchRelease Load() {
            var assembly=typeof(PatchRelease).Assembly;
            using(var reader=new StreamReader(assembly.GetManifestResourceStream("release.json"))) {
                return new JavaScriptSerializer().Deserialize<PatchRelease>(reader.ReadToEnd());
            }
        }
        public static bool Matches(PatchRelease other) {
            return other!=null && other.version==Included.version && other.published==Included.published;
        }
    }

    internal sealed class PriceFont {
        public readonly string Id, Name, Style, Family;
        public readonly int Weight;
        PriceFont(string id,string name,string style,string family,int weight) {
            Id=id; Name=name; Style=style; Family=family; Weight=weight;
        }
        public string Caption { get { return Id=="ms-pmincho" ? Name : Name+" "+Style; } }
        public static readonly PriceFont[] Choices = {
            new PriceFont("yu-gothic-ui","Yu Gothic UI","Semibold","Yu Gothic UI",600),
            new PriceFont("yu-demibold","游明朝","Demibold","Yu Mincho",600),
            new PriceFont("yu-regular","游明朝","Regular","Yu Mincho",400),
            new PriceFont("biz-udp","BIZ UDP明朝","Medium","BIZ UDPMincho",500),
            new PriceFont("ms-pmincho","ＭＳ Ｐ明朝","Regular","MS PMincho",400)
        };
        public static PriceFont Find(string id) {
            return Array.Find(Choices, item => item.Id==id) ?? Choices[0];
        }
    }

    internal sealed class Report {
        public string kind { get; set; }
        public string phase { get; set; }
        public string version { get; set; }
        public PatchRelease activeRelease { get; set; }
        public PatchRelease targetRelease { get; set; }
        public string root { get; set; }
        public string portableFile, portableDigest;
        public bool portable;
        public bool CanExtract { get { return kind=="portable" && portableFile!=null && portableDigest!=null; } }
        public string patch { get; set; }
        public string backup { get; set; }
        public string backupPath { get; set; }
        public string hash { get; set; }
        public string reason { get; set; }
        public string[] preview { get; set; }
        public string[] shortPreview { get; set; }
        public string priceTypeface { get; set; }
        public string labelsHash { get; set; }
        public bool compact { get; set; }
        public bool? activeCompact { get; set; }
        public string font { get; set; }
        public string activeFont { get; set; }
        public bool remembered { get; set; }
        public bool? displaySaved { get; set; }
        public PriceFont SelectedFont { get { return PriceFont.Find(font); } }
        public string AppliedFontCaption { get { return activeFont=="original" ? "書体指定なし（旧版）" : PriceFont.Find(activeFont).Caption; } }
        public bool Chosen;
        public bool HasPreview { get {
            return (kind=="ready" || kind=="current" || kind=="outdated") &&
                preview!=null && preview.Length==3 && shortPreview!=null && shortPreview.Length==3 &&
                Regex.IsMatch(labelsHash ?? "", "^[0-9a-f]{64}$");
        }}
        public bool ModeChanged { get { return activeCompact.HasValue && activeCompact.Value!=compact; }}
        public bool FontChanged { get { return patch=="on" && activeFont!=SelectedFont.Id; }}
        public bool SelectionChanged { get { return ModeChanged || FontChanged; }}
        public bool SaveOnly { get { return kind=="current" && !SelectionChanged && displaySaved==false; }}
        public string Selection { get { return DisplayMode+" / "+SelectedFont.Caption; }}
        public bool SameVersion { get { return activeRelease!=null && activeRelease.version==PatchRelease.Included.version; }}
        public bool Downgrade { get {
            Version active;
            return activeRelease!=null && Version.TryParse(activeRelease.version,out active) &&
                active > new Version(PatchRelease.Included.version);
        }}
        public string AppliedPatch { get {
            if (activeRelease!=null) return "v"+activeRelease.version;
            if (patch=="off") return "未適用";
            if (patch=="on" && backup=="verified") return "旧版（版不明）";
            return "未確認";
        }}
        public string AppliedInfo { get { return activeRelease==null ? AppliedPatch : activeRelease.ToString(); }}
        public string TargetLabel { get {
            if (!HasPreview) return "同梱パッチ";
            if (Downgrade) return "適用先（旧版）";
            if (kind=="outdated" && !SameVersion) return "更新先のパッチ";
            return patch=="off" ? "適用するパッチ" : "同梱パッチ";
        }}
        public string DisplayMode { get { return compact ? "短縮表示" : "通常表示"; }}
        public string unit { get; set; }
        public bool? running { get; set; }
        public string lastOperation { get; set; }
        public bool CanApply { get {
            return running == false && HasPreview &&
                (kind == "ready" || kind == "outdated" || SaveOnly || (kind == "current" && SelectionChanged)) &&
                Regex.IsMatch(hash ?? "", "^[0-9a-f]{64}$");
        }}
        public bool CanRestore { get {
            return running == false && patch == "on" && backup == "verified" &&
                Regex.IsMatch(hash ?? "", "^[0-9a-f]{64}$") &&
                (kind == "current" || kind == "outdated" || kind == "labels" || kind == "update");
        }}
    }

    internal sealed class Engine {
        readonly string tool, local;
        readonly string[] roots;
        const string Exe = Installations.Exe;

        public Engine() : this(AppDomain.CurrentDomain.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), null) {}
        internal Engine(string toolDir, string localDir, string[] candidates) {
            tool = Path.GetFullPath(toolDir);
            local = Path.GetFullPath(localDir);
            roots = candidates;
        }

        // Read Electron's published fuse metadata. Unknown configurations are never changed.
        static bool Compatible(string file) {
            const string key = "dL7pKGdnNz796PbbjQWNKmHXBZaB9tsX";
            using (var input = File.OpenRead(file)) {
                var buffer = new byte[32768]; string tail = ""; int n;
                while ((n = input.Read(buffer,0,buffer.Length)) > 0) {
                    string chunk = tail + Encoding.ASCII.GetString(buffer,0,n);
                    int at = chunk.IndexOf(key, StringComparison.Ordinal);
                    int k = at + key.Length;
                    if (at >= 0 && k+7 <= chunk.Length)
                        return chunk[k] == 1 && chunk[k+1] >= 5 && chunk[k+2] == '1' && chunk[k+6] == '0';
                    tail = chunk.Substring(Math.Max(0, chunk.Length-64));
                }
                return false;
            }
        }

        static bool? Running() {
            try {
                Process[] apps = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe));
                foreach (var app in apps) app.Dispose();
                return apps.Length != 0;
            } catch { return null; }
        }
        static Report Error(Report r, string code, string message) {
            r.kind = code; r.reason = message; return r;
        }

        Report Execute(string mode, Report previous, string selected) {
            var r = new Report {phase="start", kind="unknown"};
            try {
                r.root=selected==null ? Installations.Detect(local,roots) : Installations.LocalFolder(selected);
                if (r.root==null) return Error(r, selected==null?"missing":"folder",
                    selected==null?"登録先と標準の場所に本体がありません。":"選択したフォルダーを開けません。");
                r.running = Running();
                if (mode=="check" && selected!=null && !File.Exists(Path.Combine(r.root,Exe))) {
                    var file=Portable.Find(r.root);
                    if (file==null) return Error(r,"folder","本体または公式ポータブル版の exe がありません。");
                    r.root=Portable.Destination(file);
                    r.version=FileVersionInfo.GetVersionInfo(file).FileVersion;
                    if (!Directory.Exists(r.root) && !File.Exists(r.root)) {
                        r.portableFile=file;
                        using(var input=File.OpenRead(file)) r.portableDigest=Portable.Digest(input);
                        r.kind="portable";
                        return r;
                    }
                    if (Installations.LocalFolder(r.root)==null || !File.Exists(Path.Combine(r.root,Portable.Shortcut)))
                        return Error(r,"collision","展開先に別のファイルまたはフォルダーがあります。");
                }
                var exe=Path.Combine(r.root,Exe);
                r.portable=File.Exists(Path.Combine(r.root,Portable.Shortcut));
                string version=Installations.Validate(r.root);
                if (r.version!=null && version!=r.version)
                    return Error(r,"collision","展開先のバージョンが一致しません。");
                r.version=version;
                foreach (var f in new[] {"bridge.cjs","direct.cjs","archive.cjs","localize.cjs","display.cjs","release.json"})
                    if (!File.Exists(Path.Combine(tool,"lib",f)))
                        return Error(r,"tool","同梱ファイルがありません。 " + f);
                var manifest=File.ReadAllText(Path.Combine(tool,"lib","release.json"));
                if (!PatchRelease.Matches(new JavaScriptSerializer().Deserialize<PatchRelease>(manifest)))
                    return Error(r,"tool","実行ファイルと同梱パッチのバージョンが異なります。");
                if (mode != "check") {
                    if (previous == null || !String.Equals(previous.root,r.root,StringComparison.OrdinalIgnoreCase) ||
                        !((mode=="apply" && previous.CanApply) || (mode=="restore" && previous.CanRestore)))
                        return Error(r,"changed","操作前の状態が変わりました。");
                    if (r.running != false) return Error(r,r.running==true?"running":"process","EE2 の終了を確認してください。");
                }
                if (!Compatible(exe))
                    return Error(r,"update","この EE2 の実行環境またはパッケージ形式には対応していません。");

                var bridge = Path.Combine(tool,"lib","bridge.cjs");
                string args = "\"" + bridge + "\" " + mode + (mode == "check" ? "" : " " + previous.hash);
                if (mode=="apply")
                    args += (previous.compact ? " compact " : " full ") + previous.labelsHash + " " + previous.SelectedFont.Id;
                var start = new ProcessStartInfo(exe,args) {
                    WorkingDirectory = tool, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                start.EnvironmentVariables["EE2JP_EXE"] = exe;
                start.EnvironmentVariables["EE2JP_ROOT"] = r.root;
                start.EnvironmentVariables["LOCALAPPDATA"] = local;
                start.EnvironmentVariables["ELECTRON_RUN_AS_NODE"] = "1";
                start.EnvironmentVariables["ELECTRON_NO_ASAR"] = "1";
                using (var p = Process.Start(start)) {
                    Task<string> output = p.StandardOutput.ReadToEndAsync();
                    Task<string> errors = p.StandardError.ReadToEndAsync();
                    p.WaitForExit();
                    string stdout = output.Result.Trim(), stderr = errors.Result.Trim();
                    if (p.ExitCode != 0 || stdout.Length==0)
                        return Error(r,"runtime","EE2 内蔵の実行環境から応答がありません。 " + stderr);
                    var result = new JavaScriptSerializer().Deserialize<Report>(stdout);
                    if (result == null || String.IsNullOrEmpty(result.kind))
                        return Error(r,"runtime","処理結果を読み取れませんでした。");
                    if (result.HasPreview && !PatchRelease.Matches(result.targetRelease))
                        return Error(r,"tool","実行ファイルと表示処理のバージョンが異なります。");
                    result.root = r.root;
                    result.portable = r.portable;
                    if (String.IsNullOrEmpty(result.version)) result.version = r.version;
                    result.running = Running();
                    return result;
                }
            } catch (InvalidDataException e) { return Error(r,"folder",e.Message); }
              catch (UnauthorizedAccessException e) { return Error(r,"permission",e.Message); }
              catch (IOException e) { return Error(r,"locked",e.Message); }
              catch (Exception e) { return Error(r,"runtime",e.Message); }
        }

        public Report Run(string mode, Report previous, string selected) {
            using (var mutex = new Mutex(false, @"Local\EE2-JP-PricePatch-5")) {
                bool owner;
                try { owner = mutex.WaitOne(0); } catch (AbandonedMutexException) { owner = true; }
                if (!owner) return Error(new Report(),"other","別の画面で処理中です。");
                try {
                    if (mode=="extract") {
                        if (previous==null || !previous.CanExtract || selected==null ||
                            !Installations.Same(Path.GetDirectoryName(previous.portableFile),Installations.LocalFolder(selected)))
                            return Error(new Report(),"changed","展開するフォルダーを確認してください。");
                        try {
                            Portable.Extract(previous);
                        } catch (Exception e) {
                            var failed=new Report {root=selected,version=previous.version};
                            return Error(failed,e is UnauthorizedAccessException ? "permission" : "extract",e.Message);
                        }
                        return Execute("check",null,previous.root);
                    }
                    var r = Execute(mode,previous,selected);
                    if (mode == "check") {
                        if (previous!=null && previous.Chosen && previous.hash==r.hash && previous.root==r.root && r.HasPreview) {
                            r.compact=previous.compact;
                            r.font=previous.SelectedFont.Id;
                            r.Chosen=true;
                        }
                        return r;
                    }
                    // Always read the on-disk state again. Never claim success based on a button click.
                    if (r.root==null || previous==null || !Installations.Same(r.root,previous.root)) return r;
                    var fresh = Execute("check",null,previous.root);
                    if (r.kind=="applied" || r.kind=="restored" || r.kind=="current" || r.kind=="clean") {
                        if (r.hash == fresh.hash) fresh.lastOperation = r.kind;
                        else if (fresh.hash != null) return Error(fresh,"changed","実行後に EE2 のファイルが変わりました。");
                        return fresh;
                    }
                    fresh.kind = r.kind; fresh.reason = r.reason; fresh.phase = r.phase;
                    return fresh;
                } finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
