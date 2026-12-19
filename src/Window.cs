using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

[assembly: AssemblyTitle("EE2 日本語化ツール")]
[assembly: AssemblyProduct("EE2-JP")]
[assembly: AssemblyDescription("Exiled Exchange 2 の価格チェックに日本語の通貨名を表示する非公式ツール")]
[assembly: AssemblyVersion("5.4.1.0")]

namespace Ee2JP {
    internal sealed class Ui {
        readonly Func<string,Report,Report> worker;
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

        internal Ui(Func<string,Report,Report> run) {
            worker = run;
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
                View = (Window)XamlReader.Load(source);
            View.Title += "  "+PatchRelease.Included;
            Text("TargetPatch").Text="v"+PatchRelease.Included.version;
            Text("TargetDate").Text=PatchRelease.Included.DateText;
            View.MaxHeight = SystemParameters.WorkArea.Height;
            View.MaxWidth = SystemParameters.WorkArea.Width;
            Btn("Refresh").Click += (s,e) => Begin("check");
            Get<RadioButton>("Full").Checked += (s,e) => Choose(false);
            Get<RadioButton>("Compact").Checked += (s,e) => Choose(true);
            Btn("Apply").Click += (s,e) => OpenDialog("apply");
            Btn("Restore").Click += (s,e) => OpenDialog("restore");
            Btn("Details").Click += (s,e) => OpenDialog("details");
            Btn("CopyError").Click += (s,e) => Copy(Btn("CopyError"));
            Btn("Cancel").Click += (s,e) => CloseDialog();
            Btn("Proceed").Click += (s,e) => {
                if (dialog=="details") { Copy(Btn("Proceed")); return; }
                var action=dialog;
                CloseDialog();
                if (action=="apply" || action=="restore") Begin(action);
            };
            View.PreviewKeyDown += (s,e) => {
                if (e.Key==Key.Escape && dialog!=null) { CloseDialog(); e.Handled=true; }
                if (e.Key==Key.F5 && dialog==null && !busy) { Begin("check"); e.Handled=true; }
            };
            View.Closing += (s,e) => { if (busy) e.Cancel=true; };
            View.Closed += (s,e) => { closed=true; };
            Btn("Refresh").IsEnabled=false;
            Btn("Details").IsEnabled=false;
            SetRows(null);
        }

        bool closed;
        internal void Begin(string mode) { if (!busy && dialog==null) Pending = Execute(mode); }

        async Task Execute(string mode) {
            if (mode!="check" && (state==null ||
                !(mode=="apply" && state.CanApply || mode=="restore" && state.CanRestore))) return;
            busy=true;
            Get<Border>("ModePicker").IsEnabled=false;
            foreach (string k in new[]{"Apply","Restore","Refresh","Details","CopyError"}) Btn(k).IsEnabled=false;
            Get<ProgressBar>("Progress").Visibility=Visibility.Visible;
            string verb = mode=="apply" ? "日本語化を適用しています" :
                mode=="restore" ? "元の状態に戻しています" : "状態を確認しています";
            SetHeading(new Status(verb,mode=="check" ? "EE2 のバージョンとパッチの状態を調べています。" :
                "処理後にファイルを再確認します。完了まで EE2 は起動しないでください。","#A1C4FA","M18,8 A8,8 0 1 0 17,15 M18,2 L18,8 12,8"));
            var prev = state;
            var status = new Report();
            var dispatcher=View.Dispatcher;
            try { status = await Task.Run(() => worker(mode,prev)).ConfigureAwait(false); }
            catch(Exception e) { status=new Report {kind="runtime",reason=e.Message}; }
            await dispatcher.InvokeAsync(() => {
                busy=false;
                if (!closed) Show(status);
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

        void Choose(bool compact) {
            if (busy || dialog!=null || state==null || !state.HasPreview || state.compact==compact) return;
            // Only update the view. The worker is invoked after explicit confirmation.
            state.compact=compact;
            state.Chosen=true;
            state.lastOperation=null;
            Show(state);
        }

        void ShowVersions(Report r) {
            Text("ActivePatch").Text=r.AppliedPatch;
            Text("ActiveDate").Text=r.activeRelease!=null ? r.activeRelease.DateText : "";
            bool same=r.SameVersion && r.HasPreview;
            Text("TargetLabel").Text=same ? (r.ModeChanged ? "変更後の表示" : "適用中の表示") : r.TargetLabel;
            Text("TargetPatch").Text=same ? r.DisplayMode : "v"+PatchRelease.Included.version;
            Text("TargetPatch").Foreground=BrushOf(same ? "#F1F4FA" : "#FFD78F");
            Text("TargetDate").Text=same ? "" : PatchRelease.Included.DateText;
            Get<System.Windows.Shapes.Path>("ChangeArrow").Visibility=
                !same && r.HasPreview ? Visibility.Visible : Visibility.Hidden;
        }

        internal void Show(Report r) {
            state=r;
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
            Btn("CopyError").IsEnabled=Btn("Details").IsEnabled=Btn("Refresh").IsEnabled=true;
            Btn("Apply").Content=r.Downgrade ? "旧版を適用" : r.kind=="outdated" || r.ModeChanged ? "変更を再適用" :
                r.kind=="current" ? "適用済み" : "日本語化を適用";
            Btn("Apply").IsEnabled=r.CanApply;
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

        void SetRows(Report r) {
            var rows=Get<StackPanel>("Rows");
            rows.Children.Clear();
            var examples = new[]{"1 TRANSMUTE (0.3 EX)","1 AUG","1 REGAL"};
            for(int i=0;i<3;i++) {
                var g=new Grid { Height=39, Background=BrushOf(i==1?"#1D2A3B":"#00000000") };
                g.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(46,GridUnitType.Star)});
                g.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(24)});
                g.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(54,GridUnitType.Star)});
                var before=Cell(examples[i],"#B4C3D8");
                before.FontFamily=new FontFamily("Segoe UI");
                var after=Cell(PriceExample(r,i),"#F3F6FA");
                after.FontWeight=FontWeights.SemiBold;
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
            if (r.activeCompact.HasValue) text.AppendLine("適用中の表示　"+(r.activeCompact.Value?"短縮表示":"通常表示"));
            if (r.HasPreview) text.AppendLine("選択中の表示　"+r.DisplayMode);
            text.AppendLine("バックアップ　"+Status.Backup(r));
            text.AppendLine("判定　"+r.kind+" / "+(r.phase??"start"));
            if (!String.IsNullOrWhiteSpace(r.reason)) text.AppendLine("詳細　"+r.reason);
            if (r.root!=null) text.AppendLine("\n対象　"+System.IO.Path.Combine(r.root,"resources","app.asar"));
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
            if (mode=="apply" && !state.CanApply || mode=="restore" && !state.CanRestore) return;
            dialog=mode;
            bool details=mode=="details", apply=mode=="apply";
            returnFocus=Btn(details?"Details":apply?"Apply":"Restore");
            Get<StackPanel>("Base").IsEnabled=false;
            Text("Prompt").Text=details?"詳細情報":!apply?"適用前の状態に戻しますか？":
                state.Downgrade?"古いバージョンに戻しますか？":state.DisplayMode+"で適用しますか？";
            Text("PromptBody").Visibility=details?Visibility.Collapsed:Visibility.Visible;
            Text("PromptBody").Text="Exiled Exchange 2  v"+state.version+"\n"+
                "適用中のパッチ　"+state.AppliedInfo+"\n"+
                (apply ? "適用後のパッチ　"+PatchRelease.Included : "復元後のパッチ　未適用")+"\n\n"+(apply?
                "価格欄の表示例　"+PriceExample(state,0)+"　／　"+PriceExample(state,1)+"\n"+
                (state.patch=="on" ? "最初のバックアップを残したまま、表示を更新します。" :
                 "元のファイルをバックアップしてから、通貨名を日本語にします。"):
                "このバージョンのバックアップを照合し、価格欄を元の表示に戻します。EE2 の設定はそのままです。");
            Get<TextBox>("ReportBox").Margin=new Thickness(0,14,0,0);
            Get<TextBox>("ReportBox").Visibility=details?Visibility.Visible:Visibility.Collapsed;
            Get<TextBox>("ReportBox").Text=details?Diagnostics():"";
            Btn("Cancel").Content=details?"閉じる":"キャンセル";
            Btn("Proceed").Content=details?"診断情報をコピー":!apply?"元に戻す":state.Downgrade?"旧版を適用":"適用する";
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
