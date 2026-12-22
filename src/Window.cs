using System;
using System.IO;
using System.IO.Packaging;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

[assembly: AssemblyTitle("EE2 日本語化ツール")]
[assembly: AssemblyProduct("EE2-JP")]
[assembly: AssemblyDescription("Exiled Exchange 2 の価格チェックに日本語の通貨名を表示する非公式ツール")]
[assembly: AssemblyVersion("5.7.0.0")]

namespace Ee2JP {
    // WPF Glyphs can load a pack URI directly. Keep the installed game's
    // Small Caps face in memory for this window only, never in the ZIP or on disk.
    internal sealed class PriceTypeface : IDisposable {
        readonly Uri store = new Uri("memory://ee2jp/"+Guid.NewGuid().ToString("N"));
        Package package;
        string source;
        public Uri Face { get; private set; }
        public void Load(string encoded) {
            if (encoded==source) return;
            Dispose();
            if (String.IsNullOrEmpty(encoded) || encoded.Length>350000) return;
            source=encoded;
            try {
                byte[] bytes=Convert.FromBase64String(encoded);
                package=Package.Open(new MemoryStream(),FileMode.Create,FileAccess.ReadWrite);
                var part=package.CreatePart(new Uri("/price.ttf",UriKind.Relative),"application/x-font-ttf");
                using (var stream=part.GetStream()) stream.Write(bytes,0,bytes.Length);
                package.Flush();
                PackageStore.AddPackage(store,package);
                var uri=PackUriHelper.Create(store,part.Uri);
                var face=new GlyphTypeface(uri);
                foreach (char c in "0123456789 transmute().xgl")
                    if (!face.CharacterToGlyphMap.ContainsKey(c)) { Dispose(); return; }
                Face=uri;
            } catch (Exception) {
                // A preview font is optional. Keep the system-font fallback.
                Dispose();
            }
        }
        public void Dispose() {
            if (package!=null) {
                PackageStore.RemovePackage(store);
                package.Close();
                package=null;
            }
            Face=null;
            source=null;
        }
    }

    internal sealed class Ui {
        readonly PriceTypeface priceTypeface=new PriceTypeface();
        readonly Func<string,Report,string,Report> worker;
        string selectedFolder;
        internal Window View;
        internal Report state;
        internal Task Pending;
        internal string dialog;
        bool busy;
        Button returnFocus;
        internal T Get<T>(string id) where T:FrameworkElement { return (T)View.FindName(id); }
        Button Btn(string id) { return Get<Button>(id); }
        TextBlock Text(string id) { return Get<TextBlock>(id); }
        static SolidColorBrush BrushOf(string c) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); }

        internal Ui(Func<string,Report,string,Report> run) {
            worker = run;
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
                View = (Window)XamlReader.Load(source);
            View.Title += "  "+PatchRelease.Included;
            Text("TargetPatch").Text="v"+PatchRelease.Included.version;
            Text("TargetDate").Text=PatchRelease.Included.DateText;
            View.MaxHeight = SystemParameters.WorkArea.Height;
            View.MaxWidth = SystemParameters.WorkArea.Width;
            Btn("Refresh").Click += (s,e) => Begin("check");
            Btn("Browse").Click += (s,e) => Browse();
            Btn("Automatic").Click += (s,e) => SelectFolder(null);
            Btn("OpenFolder").Click += (s,e) => {
                if (busy || state==null || dialog!=null) return;
                var folder=state.CanExtract ? selectedFolder : state.root;
                try {
                    if (Installations.LocalFolder(folder)==null) { Begin("check"); return; }
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) {UseShellExecute=true});
                } catch (Exception error) { MessageBox.Show(View,error.Message,"フォルダーを開けません"); }
            };
            BuildFontPicker();
            Get<RadioButton>("Full").Checked += (s,e) => Choose(false);
            Get<RadioButton>("Compact").Checked += (s,e) => Choose(true);
            Btn("Apply").Click += (s,e) => OpenDialog(state!=null && state.CanExtract ? "extract" : "apply");
            Btn("Restore").Click += (s,e) => OpenDialog("restore");
            Btn("Details").Click += (s,e) => OpenDialog("details");
            Btn("CopyError").Click += (s,e) => Copy(Btn("CopyError"));
            Btn("Cancel").Click += (s,e) => CloseDialog();
            Btn("Proceed").Click += (s,e) => {
                if (dialog=="details") { Copy(Btn("Proceed")); return; }
                var action=dialog;
                CloseDialog();
                if (action=="apply" || action=="restore" || action=="extract") Begin(action);
            };
            View.PreviewKeyDown += (s,e) => {
                if (e.Key==Key.Escape && dialog!=null) { CloseDialog(); e.Handled=true; }
                if (e.Key==Key.F5 && dialog==null && !busy) { Begin("check"); e.Handled=true; }
            };
            View.Closing += (s,e) => { if (busy) e.Cancel=true; };
            View.Closed += (s,e) => { closed=true; priceTypeface.Dispose(); };
            Btn("Refresh").IsEnabled=false;
            Btn("Details").IsEnabled=false;
            SetRows(null);
        }

        bool closed;
        internal void Begin(string mode) { if (!busy && dialog==null) Pending = Execute(mode); }

        sealed class Owner : System.Windows.Forms.IWin32Window {
            public IntPtr Handle {get;set;}
        }
        void Browse() {
            if (busy || dialog!=null) return;
            using (var picker=new System.Windows.Forms.FolderBrowserDialog()) {
                picker.Description="公式の Exiled Exchange 2 本体、またはポータブル版の exe があるフォルダーを選んでください。";
                picker.ShowNewFolderButton=false;
                if (selectedFolder!=null && Directory.Exists(selectedFolder)) picker.SelectedPath=selectedFolder;
                var owner=new Owner {Handle=new System.Windows.Interop.WindowInteropHelper(View).Handle};
                if (picker.ShowDialog(owner)==System.Windows.Forms.DialogResult.OK) SelectFolder(picker.SelectedPath);
            }
        }
        internal void SelectFolder(string folder) {
            if (busy || dialog!=null) return;
            selectedFolder=folder;
            state=null;
            Text("LocationPath").Text=folder ?? "確認中…";
            Begin("check");
        }

        async Task Execute(string mode) {
            if (mode!="check" && (state==null ||
                !(mode=="apply" && state.CanApply || mode=="restore" && state.CanRestore ||
                  mode=="extract" && state.CanExtract))) return;
            busy=true;
            Get<Border>("ModePicker").IsEnabled=false;
            Get<Panel>("FontPicker").IsEnabled=false;
            foreach (string k in new[]{"Apply","Restore","Refresh","Details","CopyError","Browse","Automatic","OpenFolder"}) Btn(k).IsEnabled=false;
            Get<ProgressBar>("Progress").Visibility=Visibility.Visible;
            string verb = mode=="extract" ? "ポータブル版を展開しています" :
                mode=="apply" && state.SaveOnly ? "表示設定を保存しています" :
                mode=="apply" ? "日本語化を適用しています" :
                mode=="restore" ? "元の状態に戻しています" : "状態を確認しています";
            SetHeading(new Status(verb,mode=="check" ? "EE2 のバージョンとパッチの状態を調べています。" :
                "処理後にファイルを再確認します。完了まで EE2 は起動しないでください。","#A1C4FA","M18,8 A8,8 0 1 0 17,15 M18,2 L18,8 12,8"));
            var prev = state;
            var folder=selectedFolder;
            var status = new Report();
            var dispatcher=View.Dispatcher;
            try { status = await Task.Run(() => worker(mode,prev,folder)).ConfigureAwait(false); }
            catch(Exception e) { status=new Report {kind="runtime",reason=e.Message}; }
            await dispatcher.InvokeAsync(() => {
                busy=false;
                if (!closed) {
                    if (folder!=null && status.portable && status.root!=null) selectedFolder=status.root;
                    Show(status);
                }
            });
        }

        void SetHeading(Status s) {
            Text("TitleText").Text=s.Title;
            Text("TitleText").Foreground=BrushOf(s.Color);
            Text("Hint").Text=s.Hint;
            Get<Border>("Badge").Background=BrushOf("#20"+s.Color.Substring(1));
            Get<System.Windows.Shapes.Path>("Symbol").Data=Geometry.Parse(s.Icon);
            Get<System.Windows.Shapes.Path>("Symbol").Stroke=BrushOf(s.Color);
        }

        static Typeface InstalledFace(PriceFont font) {
            try {
                var face = new Typeface(new FontFamily(font.Family),FontStyles.Normal,
                    FontWeight.FromOpenTypeWeight(font.Weight),FontStretches.Normal);
                GlyphTypeface glyph;
                if (!face.TryGetGlyphTypeface(out glyph) || glyph.StyleSimulations!=StyleSimulations.None ||
                    glyph.Weight.ToOpenTypeWeight()!=font.Weight) return null;
                foreach (string name in glyph.FamilyNames.Values)
                    if (name==font.Family || name==font.Family+" "+font.Style) return face;
            } catch (IOException) {} catch (ArgumentException) {}
            return null;
        }

        readonly System.Collections.Generic.Dictionary<string,Typeface> available=new System.Collections.Generic.Dictionary<string,Typeface>();
        void BuildFontPicker() {
            var panel=Get<Panel>("FontPicker");
            foreach (var font in PriceFont.Choices) {
                var face=InstalledFace(font);
                bool found=face!=null;
                var label=new TextBlock {Text=font.Name,FontSize=15,HorizontalAlignment=HorizontalAlignment.Center};
                var detail=new TextBlock {Text=font.Style+(found?"":"・未導入"),FontSize=found?12:11,
                    HorizontalAlignment=HorizontalAlignment.Center,Opacity=.85,Margin=new Thickness(0,1,0,0)};
                if (found) {
                    available.Add(font.Id,face);
                    label.FontFamily=detail.FontFamily=face.FontFamily;
                    label.FontWeight=detail.FontWeight=face.Weight;
                }
                var stack=new StackPanel();
                stack.Children.Add(label); stack.Children.Add(detail);
                var option=new RadioButton {GroupName="JapaneseFont", Tag=font,
                    Style=(Style)View.FindResource("FontChoice"), IsEnabled=found,
                    ToolTip=found?font.Caption:font.Caption+" はこのPCにインストールされていません。",
                    Content=new Viewbox {Child=stack,StretchDirection=StretchDirection.DownOnly}};
                System.Windows.Automation.AutomationProperties.SetName(option,font.Caption+(found?"":" 未導入"));
                ToolTipService.SetShowOnDisabled(option,true);
                option.Checked += (s,e) => {
                    if (state!=null && found) Choose(state.compact,font);
                };
                panel.Children.Add(option);
            }
        }

        void Choose(bool compact,PriceFont font=null) {
            if (busy || dialog!=null || state==null || !state.HasPreview) return;
            font=font ?? state.SelectedFont;
            if (state.compact==compact && state.SelectedFont==font) return;
            // Only update the view. The worker is invoked after explicit confirmation.
            state.compact=compact;
            state.font=font.Id;
            state.Chosen=true;
            state.lastOperation=null;
            Show(state);
        }

        void ShowVersions(Report r) {
            Text("ActivePatch").Text=r.AppliedPatch;
            Text("ActiveDate").Text=r.activeRelease!=null ? r.activeRelease.DateText : "";
            bool same=r.SameVersion && r.HasPreview;
            Text("TargetLabel").Text=same ? (r.SelectionChanged ? "変更後の表示" : "適用中の表示") : r.TargetLabel;
            Text("TargetPatch").Text=same ? r.DisplayMode : "v"+PatchRelease.Included.version;
            Text("TargetPatch").Foreground=BrushOf(same ? "#F1F4FA" : "#FFD78F");
            Text("TargetDate").Text=same ? r.SelectedFont.Caption : PatchRelease.Included.DateText;
            Get<System.Windows.Shapes.Path>("ChangeArrow").Visibility=
                !same && r.HasPreview ? Visibility.Visible : Visibility.Hidden;
        }

        internal void Show(Report r) {
            var folder=r.CanExtract ? selectedFolder : r.root ?? selectedFolder;
            Text("LocationLabel").Text=r.CanExtract ? "ポータブル版　·　展開前" :
                r.portable ? "対象フォルダー　·　ポータブル版" :
                selectedFolder==null ? "対象フォルダー　·　自動検出" : "対象フォルダー　·　手動選択";
            var path=folder ?? "見つかりません";
            if (path.Length>(selectedFolder==null ? 58 : 42) && path.LastIndexOf('\\')>3)
                path=path.Substring(0,3)+"…"+path.Substring(path.LastIndexOf('\\'));
            Text("LocationPath").Text=path;
            Btn("OpenFolder").ToolTip=folder==null ? null : folder+"\nフォルダーを開く";
            Btn("OpenFolder").IsEnabled=folder!=null && Directory.Exists(folder);
            Btn("Automatic").Visibility=selectedFolder==null?Visibility.Collapsed:Visibility.Visible;
            Btn("Automatic").IsEnabled=Btn("Browse").IsEnabled=true;
            // A clean installation must start on an enabled choice. Keep applied settings on upgrades.
            bool missing=r.kind=="ready" && !available.ContainsKey(r.SelectedFont.Id);
            if (missing) {
                var installed=Array.Find(PriceFont.Choices, f => available.ContainsKey(f.Id));
                r.font=(installed ?? PriceFont.Choices[0]).Id;
                r.remembered=false;
            }
            state=r;
            var fonts=Get<Panel>("FontPicker");
            fonts.IsEnabled=r.HasPreview;
            foreach (RadioButton item in fonts.Children)
                item.IsChecked=r.HasPreview && item.Tag==r.SelectedFont;
            Text("FontHint").Text=!r.HasPreview ? "" :
                !available.ContainsKey(r.SelectedFont.Id) ? "未導入のため代替書体で表示します" :
                missing ? "未導入のため別の書体を選択しました" :
                r.patch=="on" && !r.SameVersion ? "適用中　"+r.AppliedFontCaption : "数字の書体は変わりません";
            Get<Border>("ModePicker").IsEnabled=r.HasPreview;
            Get<RadioButton>("Full").IsChecked=r.HasPreview && !r.compact;
            Get<RadioButton>("Compact").IsChecked=r.HasPreview && r.compact;
            var s=Status.Describe(r);
            SetHeading(s);
            Get<ProgressBar>("Progress").Visibility=Visibility.Hidden;
            ShowVersions(r);
            Text("Version").Text=String.IsNullOrEmpty(r.version)?"未確認":"v"+r.version;
            Text("Version").ToolTip=Text("Version").Text;
            Text("ProcessState").Text=Status.Running(r);
            Text("ProcessState").Foreground=BrushOf(r.running==true?"#F4C783":"#F1F4FA");
            Text("Backup").Text=Status.Backup(r);
            Text("Backup").Foreground=BrushOf(r.backup=="verified"?"#72E1B0":"#F1F4FA");
            Get<StackPanel>("Example").Visibility=s.Advice==null?Visibility.Visible:Visibility.Collapsed;
            Get<StackPanel>("Help").Visibility=s.Advice==null?Visibility.Collapsed:Visibility.Visible;
            Text("Advice").Text=s.Advice ?? "";
            SetRows(r);
            Btn("CopyError").Content="診断情報をコピー";
            Btn("CopyError").Visibility=r.CanExtract ? Visibility.Collapsed : Visibility.Visible;
            Btn("CopyError").IsEnabled=Btn("Details").IsEnabled=Btn("Refresh").IsEnabled=true;
            Btn("Apply").Content=r.CanExtract ? "ポータブル版を展開" : r.SaveOnly ? "設定を保存" : r.Downgrade ? "旧版を適用" : r.kind=="outdated" || r.SelectionChanged ? "変更を再適用" :
                r.kind=="current" ? "適用済み" : "日本語化を適用";
            Btn("Apply").IsEnabled=r.CanApply || r.CanExtract;
            Btn("Restore").IsEnabled=r.CanRestore;
            if (r.CanRestore && !r.CanApply) {
                Btn("Restore").Background=BrushOf("#31465A");
                Btn("Restore").BorderBrush=BrushOf("#7690AA");
            } else {
                Btn("Restore").ClearValue(Control.BackgroundProperty);
                Btn("Restore").ClearValue(Control.BorderBrushProperty);
            }
        }

        static TextBlock Cell(string value,string color) {
            return new TextBlock { Text=value, Margin=new Thickness(15,0,12,0),
                VerticalAlignment=VerticalAlignment.Center, FontSize=14, Foreground=BrushOf(color),
                TextTrimming=TextTrimming.CharacterEllipsis, ToolTip=value };
        }
        static string PriceExample(Report r, int index) {
            if (r==null || !r.HasPreview) return "—";
            if (index==0) return "1 "+r.shortPreview[0]+" (0.3 "+r.unit+")";
            return "1 "+(r.compact ? r.shortPreview[index] : r.preview[index]);
        }

        void SetPreviewFont(TextBlock cell,PriceFont choice) {
            Typeface face;
            if (!available.TryGetValue(choice.Id,out face)) face=new Typeface("Meiryo, Yu Gothic UI");
            var parts=System.Text.RegularExpressions.Regex.Split(cell.Text,
                @"([\u3000-\u30ff\u31f0-\u31ff\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff\uff66-\uff9f]+)");
            cell.Inlines.Clear();
            for (int i=0;i<parts.Length;i++) {
                var run=new Run(parts[i]);
                if (i%2==1) { run.FontFamily=face.FontFamily; run.FontWeight=face.Weight; }
                cell.Inlines.Add(run);
            }
        }

        FrameworkElement OriginalPrice(string example) {
            if (priceTypeface.Face==null) {
                var fallback=Cell(example,"#FFFFFF");
                fallback.FontFamily=new FontFamily("Georgia, Times New Roman");
                fallback.FontSize=13;
                return fallback;
            }
            var price=new Glyphs { FontUri=priceTypeface.Face, FontRenderingEmSize=14,
                UnicodeString=example.ToLowerInvariant(), Fill=Brushes.White,
                Margin=new Thickness(15,0,12,0),VerticalAlignment=VerticalAlignment.Center,
                HorizontalAlignment=HorizontalAlignment.Left,ToolTip=example };
            System.Windows.Automation.AutomationProperties.SetName(price,example);
            return price;
        }

        void SetRows(Report r) {
            var rows=Get<StackPanel>("Rows");
            rows.Children.Clear();
            priceTypeface.Load(r==null ? null : r.priceTypeface);
            var examples = new[]{"1 TRANSMUTE (0.3 EX)","1 AUG","1 REGAL"};
            for(int i=0;i<3;i++) {
                var g=new Grid { Height=34, Background=i==1?BrushOf("#2D3748"):Brushes.Transparent };
                g.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(46,GridUnitType.Star)});
                g.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(24)});
                g.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(54,GridUnitType.Star)});
                var before=OriginalPrice(examples[i]);
                var after=Cell(PriceExample(r,i),"#FFFFFF");
                after.FontWeight=FontWeights.SemiBold;
                if (r!=null && r.HasPreview) SetPreviewFont(after,r.SelectedFont);
                var arrow=new System.Windows.Shapes.Path { Data=Geometry.Parse("M0,6 L15,6 M10,1 L15,6 10,11"),
                    Width=17,Height=13, Stroke=BrushOf("#BA995F"),StrokeLineJoin=PenLineJoin.Round,
                    HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center, StrokeThickness=1.6 };
                Grid.SetColumn(arrow,1); Grid.SetColumn(after,2);
                g.Children.Add(before); g.Children.Add(arrow); g.Children.Add(after);
                rows.Children.Add(g);
            }
        }

        internal string Diagnostics() {
            var r=state;
            var text=new StringBuilder();
            text.AppendLine("EE2-JP "+PatchRelease.Included+"　"+Status.Describe(r).Title);
            text.AppendLine("EE2　"+(r.version??"不明")+"　"+Status.Running(r));
            text.AppendLine("適用状態　"+Status.Phase(r));
            text.AppendLine("適用中のパッチ　"+r.AppliedInfo);
            text.AppendLine(r.TargetLabel+"　"+PatchRelease.Included);
            if (r.activeCompact.HasValue) text.AppendLine("適用中の表示　"+(r.activeCompact.Value?"短縮表示":"通常表示")+" / "+r.AppliedFontCaption);
            if (r.HasPreview) text.AppendLine("選択中の表示　"+r.Selection);
            if (r.HasPreview) text.AppendLine(@"表示設定の保存先　%LOCALAPPDATA%\EE2-JP-Backups\display.json");
            text.AppendLine("バックアップ　"+Status.Backup(r));
            text.AppendLine("判定　"+r.kind+" / "+(r.phase??"start"));
            if (!String.IsNullOrWhiteSpace(r.reason)) text.AppendLine("詳細　"+r.reason);
            if (r.portableFile!=null) text.AppendLine("配布ファイル　"+r.portableFile);
            if (r.root!=null) text.AppendLine("\n対象フォルダー　"+r.root);
            if (r.backupPath!=null && r.backup=="verified") text.AppendLine("保存先　"+r.backupPath);
            if (r.hash!=null) text.AppendLine("SHA-256　"+r.hash);
            string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return String.IsNullOrEmpty(home)?text.ToString():text.ToString().Replace(home,@"%USERPROFILE%");
        }
        void Copy(Button button) {
            try { Clipboard.SetText(Diagnostics()); button.Content="コピーしました"; }
            catch { button.Content="コピーに失敗"; }
        }
        void OpenDialog(string mode) {
            if (busy || dialog!=null || state==null) return;
            if (mode=="apply" && !state.CanApply || mode=="restore" && !state.CanRestore ||
                mode=="extract" && !state.CanExtract) return;
            dialog=mode;
            Get<ScrollViewer>("PromptScroll").ScrollToTop();
            bool details=mode=="details", apply=mode=="apply";
            returnFocus=Btn(details?"Details":mode=="restore"?"Restore":"Apply");
            Get<StackPanel>("Base").IsEnabled=false;
            Text("Prompt").Text=details?"詳細情報":!apply?"適用前の状態に戻しますか？":
                state.Downgrade?"古いバージョンに戻しますか？":state.DisplayMode+"で適用しますか？";
            Text("PromptBody").Visibility=details?Visibility.Collapsed:Visibility.Visible;
            Text("PromptBody").Text="Exiled Exchange 2  v"+state.version+"\n"+
                "適用中のパッチ　"+state.AppliedInfo+"\n"+
                (apply ? "適用後のパッチ　"+PatchRelease.Included : "復元後のパッチ　未適用")+"\n\n"+(apply?
                "日本語フォント　"+state.SelectedFont.Caption+"\n"+
                "価格欄の表示例　"+PriceExample(state,0)+"　／　"+PriceExample(state,1)+"\n"+
                (state.patch=="on" ? "最初のバックアップを残したまま、表示を更新します。" :
                 "元のファイルをバックアップしてから、通貨名を日本語にします。"):
                "このバージョンのバックアップを照合し、価格欄を元の表示に戻します。EE2 の設定はそのままです。");
            Get<TextBox>("ReportBox").Margin=new Thickness(0,14,0,0);
            Get<TextBox>("ReportBox").Visibility=details?Visibility.Visible:Visibility.Collapsed;
            Get<TextBox>("ReportBox").Text=details?Diagnostics():"";
            Btn("Cancel").Content=details?"閉じる":"キャンセル";
            Btn("Proceed").Content=details?"診断情報をコピー":!apply?"元に戻す":state.Downgrade?"旧版を適用":"適用する";
            if (apply && state.SaveOnly) {
                Text("Prompt").Text="適用中の表示設定を保存しますか？";
                Text("PromptBody").Text=state.Selection+"\n\n"+@"保存先　%LOCALAPPDATA%\EE2-JP-Backups\display.json"+
                    "\n\n本体の更新でパッチが外れたときに、この設定を読み込みます。";
                Btn("Proceed").Content="保存する";
            } else if (mode=="extract") {
                Text("Prompt").Text="ポータブル版を展開しますか？";
                Text("PromptBody").Text="配布ファイル\n"+System.IO.Path.GetFileName(state.portableFile)+
                    "\n\n展開先\n"+state.root+"\n\n元の exe はそのまま残ります。展開後に日本語化を適用してください。";
                Btn("Proceed").Content="展開する";
            } else if (!details) {
                Text("PromptBody").Text="対象　"+state.root+"\n\n"+Text("PromptBody").Text;
            }
            Get<Grid>("Dialog").Visibility=Visibility.Visible;
            Btn("Cancel").Focus();
        }
        void CloseDialog() {
            dialog=null;
            Get<Grid>("Dialog").Visibility=Visibility.Collapsed;
            Get<StackPanel>("Base").IsEnabled=true;
            if(returnFocus!=null) returnFocus.Focus();
        }
    }

    internal static class Program {
        [STAThread]
        public static void Main() {
            try {
                var app=new Application();
                var engine=new Engine();
                var ui=new Ui(engine.Run);
                ui.View.Loaded += (s,e) => ui.Begin("check");
                app.Run(ui.View);
            } catch (Exception e) {
                MessageBox.Show(e.GetBaseException().Message,"EE2 日本語化ツール",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
    }
}
