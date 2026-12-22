using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Ee2JP;

// Exercise the actual WPF buttons and page changes off-screen, with no app or file writes.
class FolderWindowTests {
    const string Target=@"D:\ゲーム\Exiled Exchange 2";
    static Ui ui;
    static int applies;

    static void Require(bool ok,string message) {
        if (!ok) throw new Exception(message);
    }
    static void Click(string id) {
        var button=ui.Get<Button>(id);
        Require(button.IsEnabled && button.Visibility==Visibility.Visible,"disabled "+id);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Wait() {
        var frame=new DispatcherFrame();
        ui.Pending.ContinueWith(t=>ui.View.Dispatcher.InvokeAsync(()=>frame.Continue=false));
        Dispatcher.PushFrame(frame);
        ui.Pending.GetAwaiter().GetResult();
    }
    static Report Worker(string mode,Report previous,string folder) {
        if (mode=="check") {
            if (folder==null) return new Report {kind="missing"};
            if (folder=="invalid") return new Report {kind="folder"};
            Require(folder==Target,"wrong refresh target");
        } else {
            Require(mode=="apply" && folder==Target && previous.root==Target &&
                previous.compact,"unexpected operation");
            applies++;
        }
        return new Report {
            kind=applies==0 ? "ready" : "current", running=false, version="1.0.104",
            root=Target, manualFolder=Target, patch=applies==0 ? "off" : "on",
            hash=new string('b',64), labelsHash=new string('c',64),
            font="yu-gothic-ui",preview=new[]{"変成のオーブ","増強のオーブ","王者のオーブ"},
            shortPreview=new[]{"変成","増強","王者"},unit="高貴"
        };
    }

    [STAThread]
    static int Main() {
        var app=new Application();
        try {
            ui=new Ui(Worker);
            ui.Begin("check"); Wait();
            Require(ui.View.FindName("Automatic")==null,"no auto button");
            Require(ui.Get<StackPanel>("FolderPage").Visibility==Visibility.Visible &&
                ui.Get<Button>("Browse").IsEnabled,"automatic switch to picker");
            ui.SelectFolder(Target); Wait();
            Require(ui.Get<StackPanel>("MainPage").Visibility==Visibility.Visible &&
                (string)ui.Get<Button>("Apply").Content=="日本語化を適用","ready to apply");
            Click("ChangeFolder"); ui.SelectFolder("invalid"); Wait(); Click("Back");
            ui.Get<RadioButton>("Compact").IsChecked=true;
            Click("Apply");
            string body=ui.Get<TextBlock>("PromptBody").Text;
            Require(body.Contains(Target) && body.Contains("短縮表示"),"confirm destination and settings");
            Click("Cancel"); Require(applies==0,"cancel should not write");
            Click("Apply"); Click("Proceed"); Wait();
            Require(applies==1 && ui.state.root==Target,"apply should finish in one confirmation");
            Click("Refresh"); Wait();
            Require(ui.state.root==Target,"refresh should use prepared folder");
            return 0;
        } catch(Exception e) {Console.Error.WriteLine(e); return 1;}
        finally { app.Shutdown(); }
    }
}
