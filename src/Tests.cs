using System;
using System.IO;
using System.Threading;
using System.Net;
class Tests {
    static void Assert(bool b) { if (!b) throw new Exception("test failed"); }
    static void Main(string[] args) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var ids=Saver.Ids("https://x.com/a/status/123?s=20\nmobile.twitter.com/i/web/status/123/video/1 https://X.com/i/status/456");
        Assert(ids.Length==2 && ids[1]=="456");
        try { Saver.Ids("https://otherx.com/a/status/123"); Assert(false); } catch(Problem) {}
        var file=Saver.Parse(@"{""tweet"":{""id"":""1"",""media"":{""all"":[{""type"":""video"",""variants"":[{""url"":""https://video.twimg.com/lo.mp4"",""bitrate"":1},{""url"":""https://video.twimg.com/hi.mp4"",""bitrate"":5},{""url"":""https://other.test/hi.mp4"",""bitrate"":8}]}]}}}","1").Files[0];
        Assert(file.Sources.Length==2 && file.Sources[0].EndsWith("hi.mp4"));
        Assert(Saver.Format(new byte[15])=="");
        Console.WriteLine("offline OK");
        if(args.Length==0) return;
        string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"X保存测试 "+Guid.NewGuid().ToString("N"))).FullName;
        Console.WriteLine(dir);
        var ct=CancellationToken.None;
        foreach(string id in args) {
            try {
                var post=Saver.Fetch(id,ct);
                Console.WriteLine(post.Author+" "+post.Files.Count);
                foreach (var item in post.Files) {
                    string note, stem=Path.Combine(dir,post.Author+"_"+id+"_"+item.Index);
                    var result=Saver.Save(item,stem,true,ct,delegate{},out note);
                    Console.WriteLine(Path.GetFileName(result)+" "+new FileInfo(result).Length+" "+note);
                    Assert(item.Kind!="动图" || result.EndsWith(".gif"));
                    Assert(result==Saver.Save(item,stem,true,ct,delegate{},out note) && note.Contains("跳过"));
                }
            } catch(Exception e) {Console.WriteLine(e); Environment.ExitCode=1;}
        }
        Assert(Directory.GetFiles(dir,"*.part*").Length==0);
    }
}
