using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

class Smoke {
    static Window w;
    static object app;
    static string dir;
    static T Find<T>(string name) {return (T)w.FindName(name);}
    static void Click() {Find<Button>("Run").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static async Task Wait(string text) {
        for(int i=0;i<900 && !Find<TextBox>("Links").IsEnabled;i++) await Task.Delay(100);
        string s=Find<TextBlock>("Status").Text;
        Console.WriteLine(s);
        if(!s.Contains(text)) {
            foreach(DockPanel panel in Find<StackPanel>("Rows").Children) Console.WriteLine(((TextBlock)panel.Children[0]).Text);
            throw new Exception("Expected "+text);
        }
    }
    static async void Run(object sender,RoutedEventArgs e) {
        try {
            var links=Find<TextBox>("Links");
            Find<TextBox>("Folder").Text=dir;
            Find<CheckBox>("AsGif").IsChecked=true;
            links.Text="not-a-post";
            Click(); await Wait("完整");
            links.Text="https://x.com/i/status/604341487988576256/photo/1?s=12\nhttps://x.com/i/web/status/1577924293023133696\nhttps://twitter.com/GrimboGrim/status/1839019491835129889";
            Click(); Click(); await Wait("已取消");
            Click(); await Wait("已保存 4 个文件");
            Click(); await Wait("跳过 4");
            Find<CheckBox>("AsGif").IsChecked=false;
            links.Text="https://twitter.com/GrimboGrim/status/1839019491835129889";
            Click(); await Wait("已保存 1 个文件");
            if(Directory.GetFiles(dir,"*.mp4").Length!=2 || Directory.GetFiles(dir,"*.gif").Length!=1 ||
                Directory.GetFiles(dir,"*.jpg").Length!=2 || Directory.GetFiles(dir,"*.part*").Length!=0)
                throw new Exception("bad files");
            Console.WriteLine("UI OK");
        } catch(Exception ex) {Console.WriteLine(ex);Environment.ExitCode=1;}
        finally {w.Close();}
    }
    [STAThread] static void Main(string[] args) {
        var a=new Application();
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"X媒体测试 "+Guid.NewGuid().ToString("N"))).FullName;
        Console.WriteLine(dir);
        var exe=Path.GetFullPath(args[0]);
        Directory.SetCurrentDirectory(Path.GetDirectoryName(exe));
        var appType=Assembly.LoadFrom(exe).GetType("App",true);
        app=Activator.CreateInstance(appType);
        var f=BindingFlags.Instance|BindingFlags.NonPublic;
        appType.GetField("config",f).SetValue(app,Path.Combine(dir,"cfg.txt"));
        w=(Window)appType.GetField("window",f).GetValue(app);
        w.ShowActivated=false; w.ShowInTaskbar=false;w.Opacity=0;
        w.Loaded+=Run;
        a.Run(w);
    }
}
