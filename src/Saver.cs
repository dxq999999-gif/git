using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

internal class Media
{
    public string Kind, Ext;
    public string[] Sources = new string[0];
    public int Index;
}
internal class Post
{
    public string Author;
    public List<Media> Files = new List<Media>();
}
internal class Problem : Exception { public Problem(string message) : base(message) {} }

internal static class Saver
{
    static readonly Regex Link = new Regex(@"^(?:https?://)?(?:(?:mobile|www|m)\.)?(?:x|twitter)\.com/(?:i/web/|[a-z0-9_]{1,15}/)?status(?:es)?/([0-9]{1,20})(?:[/?#][^\s]*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static string[] Ids(string text)
    {
        var ids = new List<string>();
        foreach(string token in Regex.Split(text.Trim(), @"[\s，,；;]+")) {
            if (token.Length == 0) continue;
            var m = Link.Match(token.TrimEnd('。','.'));
            if (!m.Success) throw new Problem("请粘贴完整的帖子链接，例如 https://x.com/用户名/status/帖子编号");
            if (!ids.Contains(m.Groups[1].Value)) ids.Add(m.Groups[1].Value);
        }
        if (ids.Count == 0) throw new Problem("请先输入 X 帖子链接。");
        return ids.ToArray();
    }
    static object Val(Map obj, string key) {
        object v;
        return obj != null && obj.TryGetValue(key,out v) ? v : null;
    }
    static string Str(Map obj, string key) { return Convert.ToString(Val(obj,key)) ?? ""; }
    static IEnumerable<Map> Many(Map obj, string key) {
        return (Val(obj,key) as object[] ?? new object[0]).OfType<Map>();
    }
    static bool Allowed(string url, bool photo) {
        Uri u;
        return Uri.TryCreate(url,UriKind.Absolute,out u) && u.Scheme=="https" && u.IsDefaultPort &&
            u.UserInfo.Length==0 && u.Host==(photo ? "pbs.twimg.com" : "video.twimg.com") &&
            (photo || u.AbsolutePath.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase));
    }
    static long Rate(Map item) {
        long n;
        return Int64.TryParse(Str(item,"bitrate"),out n) ? n : 0;
    }
    public static Post Parse(string json,string id) {
        Map root = new JavaScriptSerializer().DeserializeObject(json) as Map;
        var tweet = Val(root,"tweet") as Map;
        if (tweet == null || Str(tweet,"id") != id) throw new Problem("无法读取这条帖子，请确认链接正确且帖子公开。");
        var post = new Post();
        post.Author = Str(Val(tweet,"author") as Map,"screen_name");
        if (!Regex.IsMatch(post.Author,@"^[a-zA-Z0-9_]{1,15}$")) post.Author = "X";
        var media = Val(tweet,"media") as Map;
        var items = Many(media,"all");
        if (!items.Any()) items = Many(media,"photos").Concat(Many(media,"videos"));
        foreach (Map item in items) {
            string type = Str(item,"type"), url = Str(item,"url");
            var file = new Media { Index=post.Files.Count+1 };
            if(type=="photo" && Allowed(url,true)) {
                var uri = new Uri(url);
                string path = uri.GetLeftPart(UriPartial.Path);
                string ext = Path.GetExtension(uri.AbsolutePath).TrimStart('.').ToLowerInvariant();
                if (ext=="") ext = Regex.Match(uri.Query,@"[?&]format=([a-z]+)").Groups[1].Value;
                if (ext=="jpeg") ext="jpg";
                if (!new[]{"jpg","png","webp","gif"}.Contains(ext)) ext="jpg";
                file.Kind="图片"; file.Ext=ext;
                string orig = Path.HasExtension(uri.AbsolutePath) ? path+"?name=orig" : path+"?format="+ext+"&name=orig";
                file.Sources = new[]{orig,url,orig.Replace("name=orig","name=large")}.Distinct().ToArray();
            } else if (type=="video" || type=="gif" || type=="animated_gif") {
                file.Kind=type=="video" ? "视频" : "动图"; file.Ext="mp4";
                var variants=Many(item,"variants").Concat(Many(item,"formats"))
                    .OrderByDescending(Rate).Select(x=>Str(x,"url")).Where(x=>Allowed(x,false));
                file.Sources = variants.Concat(new[]{url}).Where(x=>Allowed(x,false)).Distinct().ToArray();
            }
            post.Files.Add(file);
        }
        if(post.Files.Count==0) throw new Problem("帖子没有可下载的附件。如为引用帖，请粘贴原帖链接。");
        return post;
    }

    static void Request(string url,CancellationToken ct,Action<HttpWebResponse> read) {
        ct.ThrowIfCancellationRequested();
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="XMediaSaver/1.0 (Windows)";
        req.AllowAutoRedirect=false;
        req.Timeout=22000; req.ReadWriteTimeout=30000;
        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        using (ct.Register(req.Abort)) {
            try {
                using (var resp=(HttpWebResponse)req.GetResponse()) {
                    if (resp.StatusCode!=HttpStatusCode.OK) throw new Problem("服务器未返回完整文件。");
                    read(resp);
                }
            } catch(WebException e) {
                ct.ThrowIfCancellationRequested();
                using(var resp=e.Response as HttpWebResponse) {
                    int status=resp==null ? 0 : (int)resp.StatusCode;
                    if (status==404) throw new Problem("内容不存在或已删除。");
                    if (status==401 || status==403) throw new Problem("无法访问，请确认帖子公开且不需要登录。");
                    if (status==429) throw new Problem("请求过于频繁，请稍后再试。");
                    if (status!=0) throw new Problem("服务暂时不可用（HTTP "+status+"），请稍后重试。");
                    throw new Problem("连接失败，请检查网络或 Windows 系统代理。");
                }
            }
        }
    }
    public static Post Fetch(string id,CancellationToken ct) {
        string json=null;
        Request("https://api.fxtwitter.com/status/"+id,ct,delegate(HttpWebResponse r) {
            using(var reader=new StreamReader(r.GetResponseStream(),Encoding.UTF8)) {
                var data=new char[2097152];
                int n=reader.ReadBlock(data,0,data.Length);
                if (n==data.Length) throw new Problem("帖子数据过大。");
                json=new string(data,0,n);
            }
        });
        try { return Parse(json,id); }
        catch(ArgumentException) {throw new Problem("解析服务未返回有效的帖子信息。");}
    }
    public static string Format(byte[] b) {
        if (b.Length<12) return "";
        if (b[0]==255 && b[1]==216 && b[2]==255) return "jpg";
        string s=Encoding.ASCII.GetString(b,0,12);
        if (b[0]==137 && s.Substring(1,3)=="PNG") return "png";
        if (s.StartsWith("GIF8")) return "gif";
        if (s.StartsWith("RIFF") && s.Substring(8)=="WEBP") return "webp";
        if (s.Substring(4,4)=="ftyp") return "mp4";
        return "";
    }
    static string Check(string path) {
        using (var reader=new BinaryReader(File.OpenRead(path))) return Format(reader.ReadBytes(12));
    }
    public static string Size(long n) {
        return n>=1048576 ? (n/1048576.0).ToString("0.0")+" MB" : Math.Max(1,n/1024)+" KB";
    }
    static void Download(string url,string tmp,CancellationToken ct,Action<string,double> report) {
        Request(url,ct,delegate(HttpWebResponse r) {
            using(var input=r.GetResponseStream())
            using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                long total=r.ContentLength, written=0;
                byte[] buffer=new byte[65536];
                var timer=Stopwatch.StartNew();
                int n;
                while((n=input.Read(buffer,0,buffer.Length))>0) {
                    ct.ThrowIfCancellationRequested();
                    output.Write(buffer,0,n);
                    written+=n;
                    if (timer.ElapsedMilliseconds>=120) {
                        report(Size(written)+(total>0 ? " / "+Size(total) : ""),total>0 ? (double)written/total : 0);
                        timer.Restart();
                    }
                }
                if (written<12 || (total>=0 && total!=written)) throw new Problem("文件不完整，请重试。");
            }
        });
    }
    static bool ConvertGif(string tmp,string result,CancellationToken ct) {
        // Keep the program directory read-only. Each conversion owns its temporary copy.
        var dir=Path.Combine(Path.GetTempPath(),"XMediaSaver-"+Guid.NewGuid().ToString("N"));
        var exe=Path.Combine(dir,"ffmpeg.exe");
        try {
            using(var resource=typeof(Saver).Assembly.GetManifestResourceStream("ffmpeg.exe.gz")) {
                if(resource==null) return false;
                Directory.CreateDirectory(dir);
                using(var data=new GZipStream(resource,CompressionMode.Decompress))
                using(var output=new FileStream(exe,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    byte[] buffer=new byte[131072];
                    int count;
                    while((count=data.Read(buffer,0,buffer.Length))>0) {
                        ct.ThrowIfCancellationRequested();
                        output.Write(buffer,0,count);
                    }
                }
            }
            ct.ThrowIfCancellationRequested();
            return RunConverter(exe,tmp,result,ct);
        } catch(UnauthorizedAccessException) {return false;}
          catch(InvalidDataException) {return false;}
          catch(IOException) {return false;}
        finally {
            try { File.Delete(exe); Directory.Delete(dir); }
            catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
    static bool RunConverter(string exe,string tmp,string result,CancellationToken ct) {
        string filter="fps=15,scale='min(960,iw)':-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=single[p];[b][p]paletteuse=new=1:dither=bayer";
        var info=new ProcessStartInfo(exe, "-nostdin -loglevel error -n -protocol_whitelist file -f mov -i \""+tmp+"\" -an -filter_complex \""+filter+"\" -loop 0 -f gif \""+result+"\"") {UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)};
        try {
            using(var process=Process.Start(info)) {
                while(!process.WaitForExit(150)) {
                    if(ct.IsCancellationRequested) {
                        try { process.Kill(); } catch(InvalidOperationException) { }
                        process.WaitForExit();
                        ct.ThrowIfCancellationRequested();
                    }
                }
                return process.ExitCode==0 && File.Exists(result) && Check(result)=="gif";
            }
        } catch(System.ComponentModel.Win32Exception) {return false;}
    }
    public static string Save(Media m, string stem, bool gif,CancellationToken ct,Action<string,double> report,out string note) {
        ct.ThrowIfCancellationRequested();
        if (m.Sources.Length==0) throw new Problem("没有可用的图片或 MP4 直链。");
        bool convert=gif && m.Kind=="动图";
        string dest=stem+"."+(convert ? "gif" : m.Ext);
        note="";
        if(File.Exists(dest)) { note="已跳过同名文件"; return dest; }
        string tmp=Path.Combine(Path.GetDirectoryName(stem),".xsave-"+Guid.NewGuid().ToString("N")+".part");
        string anim=tmp+".gif";
        try {
            for(int i=0;i<m.Sources.Length;i++) {
                try {
                    Download(m.Sources[i],tmp,ct,(s,p)=>report(s,p*(convert ? .75 : 1)));
                    string format=Check(tmp);
                    if (format=="" || (m.Kind=="图片")== (format=="mp4")) throw new Problem("媒体格式不正确，请重试。");
                    if (m.Kind=="图片") dest=stem+"."+format;
                    if (i>0) note="使用备用画质";
                    break;
                } catch(Problem) {
                    if (i==m.Sources.Length-1) throw;
                    File.Delete(tmp);
                }
            }
            ct.ThrowIfCancellationRequested();
            if (convert) {
                report("正在转换 GIF",.78);
                if (!ConvertGif(tmp,anim,ct)) { dest=stem+".mp4"; note="转换失败，保留 MP4"; }
            }
            ct.ThrowIfCancellationRequested();
            if (File.Exists(dest)) note="已跳过同名文件";
            else File.Move(dest.EndsWith(".gif") && convert ? anim : tmp,dest);
            return dest;
        } finally {
            File.Delete(tmp);
            File.Delete(anim);
        }
    }
}
