using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

class App {
    Window window;
    TextBox links,folder;
    TextBlock status;
    CheckBox gif;
    StackPanel rows;
    ScrollViewer scroll;
    ProgressBar progress;
    CancellationTokenSource job;
    bool exiting;
    string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XMediaSaver","options.txt");
    T Get<T>(string name) {return (T)window.FindName(name);}
    static Brush BrushFor(string color) {return (Brush)new BrushConverter().ConvertFromString(color);}
    [STAThread]
    public static void Main() {
        try {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var application=new Application();
            var app=new App();
            application.Run(app.window);
        } catch(Exception e) {
            MessageBox.Show(e.GetBaseException().Message,"X 媒体下载器");
        }
    }
    public App() {
        using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            window=(Window)XamlReader.Load(stream);
        window.Height=Math.Min(window.Height,SystemParameters.WorkArea.Height-10);
        links=Get<TextBox>("Links"); folder=Get<TextBox>("Folder");
        status=Get<TextBlock>("Status"); gif=Get<CheckBox>("AsGif");
        rows=Get<StackPanel>("Rows"); scroll=Get<ScrollViewer>("Scroll");
        progress=Get<ProgressBar>("Progress");
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string downloads=Path.Combine(home,"Downloads");
        folder.Text=Path.Combine(Directory.Exists(downloads)? downloads : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"X媒体");
        try {
            if(File.Exists(config)) {
                var settings=File.ReadAllLines(config);
                if(settings.Length>=2) {folder.Text=settings[0]; gif.IsChecked=settings[1]=="gif";}
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        links.TextChanged+=delegate { Get<TextBlock>("Hint").Visibility=links.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed; };
        Get<Button>("Clear").Click+=delegate {links.Clear(); links.Focus();};
        Get<Button>("Paste").Click+=delegate {
            try {
                string text=Clipboard.GetText().Trim();
                if (text=="") { Show("剪贴板里没有文字。",true); return; }
                if(links.SelectionLength>0) links.SelectedText=text;
                else links.AppendText((links.Text.Trim().Length>0 ? Environment.NewLine : "")+text);
                links.Focus(); links.CaretIndex=links.Text.Length; links.ScrollToEnd();
            } catch(Exception) {Show("暂时无法读取剪贴板，请直接按 Ctrl + V。",true);}
        };
        Get<Button>("Browse").Click+=delegate {
            try {
                string dir=Picker.Select(window,folder.Text.Trim());
                if(dir!=null) {folder.Text=dir; Remember(dir);}
            } catch(Exception) {Show("无法打开选择窗口，请直接输入保存路径。",true);}
        };
        Get<Button>("Open").Click+=delegate {
            try {string dir=PathForSave(); Directory.CreateDirectory(dir); OpenPath(dir);}
            catch(Exception e) {Show(e.Message,true);}
        };
        Get<Button>("Run").Click+=delegate {Start();};
        window.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && job==null) { e.Handled=true; Start(); }
        };
        window.Closing+=(s,e)=>{
            if (job!=null) { e.Cancel=true; exiting=true; Stop(); }
        };
        window.Loaded+=delegate {links.Focus();};
    }
    void Remember(string path) {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllLines(config,new[]{path,gif.IsChecked==true ? "gif" : "mp4"});
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    string PathForSave() {
        string path=Environment.ExpandEnvironmentVariables(folder.Text.Trim().Trim('"'));
        if (!System.Text.RegularExpressions.Regex.IsMatch(path,@"^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+)"))
            throw new Problem("请选择文件夹，或输入完整的保存路径。");
        return Path.GetFullPath(path);
    }
    void OpenPath(string path) {
        try { Process.Start(new ProcessStartInfo("explorer.exe",(File.Exists(path)?"/select,":"")+"\""+path+"\"") {UseShellExecute=false}); }
        catch(Exception) {Show("无法在资源管理器中打开，请检查保存路径。",true);}
    }
    void Show(string msg,bool error=false) {
        status.Text=msg; status.ToolTip=msg;
        status.Foreground=BrushFor(error ? "#C24230" : "#526584");
    }
    TextBlock Row(string name,string msg) {
        Get<FrameworkElement>("Empty").Visibility=Visibility.Collapsed;
        scroll.Visibility=Visibility.Visible;
        var grid=new DockPanel {Margin=new Thickness(0,7,6,7)};
        var label=new TextBlock { FontSize=13,MaxWidth=326,Text=msg,TextTrimming=TextTrimming.CharacterEllipsis,
            Margin=new Thickness(10,0,0,0),Foreground=BrushFor("#245FE9"),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(label,Dock.Right);
        grid.Children.Add(label);
        grid.Children.Add(new TextBlock{Text=name,ToolTip=name,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
        rows.Children.Add(grid);
        scroll.ScrollToEnd();
        return label;
    }
    void SetRow(TextBlock row,string text,bool error,string path=null) {
        row.Text=text; row.Foreground=BrushFor(error?"#C24230":"#008061");
        row.ToolTip=path==null ? text : "在文件夹中显示 "+path;
        if(path!=null) {
            row.Cursor=Cursors.Hand;
            row.MouseLeftButtonUp+=delegate {OpenPath(path);};
        }
    }
    void Busy(bool busy) {
        foreach(string name in new[]{"Links","Folder","AsGif","Paste","Clear","Browse"})
            Get<FrameworkElement>(name).IsEnabled=!busy;
        Get<TextBlock>("RunText").Text=busy ? "取消下载":"开始下载";
        Get<TextBlock>("RunIcon").Text=busy ? "\uE711":"\uE896";
        Get<Button>("Run").Background=BrushFor(busy?"#405474":"#245FE9");
        Get<Button>("Run").IsEnabled=true;
        progress.Visibility=busy ? Visibility.Visible:Visibility.Collapsed;
        progress.Value=0;
    }
    void Stop() {
        Get<Button>("Run").IsEnabled=false;
        Show("正在取消…");
        job.Cancel();
    }
    async void Start() {
        if(job!=null) {Stop();return;}
        string[] ids;
        string dir;
        try {
            ids=Saver.Ids(links.Text); dir=PathForSave();
            Directory.CreateDirectory(dir); folder.Text=dir;
        } catch(Exception e) {Show(e.Message,true);return;}
        bool convert=gif.IsChecked==true;
        Remember(dir);
        rows.Children.Clear();
        job=new CancellationTokenSource();
        var ct=job.Token;
        Busy(true);
        int saved=0,failed=0,skipped=0;
        TextBlock current=null;
        try {
            for(int i=0;i<ids.Length;i++) {
                ct.ThrowIfCancellationRequested();
                string id=ids[i];
                Show("正在解析第 "+(i+1)+" / "+ids.Length+" 条帖子…");
                progress.IsIndeterminate=true;
                current=Row("帖子 "+id,"解析中…");
                Post post;
                try {
                    post=await Task.Run(()=>Saver.Fetch(id,ct));
                    ct.ThrowIfCancellationRequested();
                } catch(Exception e) {
                    ct.ThrowIfCancellationRequested();
                    SetRow(current,e.Message,true); failed++; continue;
                }
                rows.Children.RemoveAt(rows.Children.Count-1);
                progress.IsIndeterminate=false;
                foreach(var m in post.Files) {
                    ct.ThrowIfCancellationRequested();
                    string name=post.Author+"_"+id+"_"+m.Index.ToString("00");
                    Show("第 "+(i+1)+" / "+ids.Length+" 条帖子   ·   附件 "+m.Index+" / "+post.Files.Count);
                    current=Row((m.Kind??"附件")+"   "+name,"准备下载…");
                    Action<string,double> report=(s,p)=>window.Dispatcher.Invoke(new Action(delegate {
                        current.Text=s;
                        progress.Value=(i+(m.Index-1+p)/post.Files.Count)/ids.Length;
                    }));
                    try {
                        string note="";
                        string file=await Task.Run(()=>Saver.Save(m,Path.Combine(dir,name),convert,ct,report,out note));
                        string size=Saver.Size(new FileInfo(file).Length);
                        string ext=Path.GetExtension(file).Substring(1).ToUpperInvariant();
                        if(note.Contains("跳过")) skipped++; else saved++;
                        SetRow(current,(note==""?"已保存":note)+"  ·  "+ext+"  "+size+"   ↗",false,file);
                    } catch(Exception e) {
                        ct.ThrowIfCancellationRequested();
                        SetRow(current,e.Message,true); failed++;
                    }
                    progress.Value=(i+(double)m.Index/post.Files.Count)/ids.Length;
                }
            }
        } catch(OperationCanceledException) {
            if(current!=null && current.ToolTip==null) SetRow(current,"已取消",true);
        } catch(Exception e) {
            failed++; Row("任务异常",e.Message);
        } finally {
            Show((ct.IsCancellationRequested ? "已取消   ·   " : "")+"已保存 "+saved+" 个文件"+(skipped>0?"   ·   跳过 "+skipped:"")+(failed>0?"   ·   失败 "+failed:""),failed>0);
            job.Dispose(); job=null; Busy(false);
            if(exiting) window.Close();
        }
    }
}
