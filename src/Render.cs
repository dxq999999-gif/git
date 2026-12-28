using System;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class Render {
    static byte[] Png(FrameworkElement item,int scale) {
        var surface=new RenderTargetBitmap((int)item.ActualWidth*scale,(int)item.ActualHeight*scale,96*scale,96*scale,PixelFormats.Pbgra32);
        var dv=new DrawingVisual();
        using(var g=dv.RenderOpen()) g.DrawRectangle(new VisualBrush(item),null,new Rect(0,0,item.ActualWidth,item.ActualHeight));
        surface.Render(dv);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(surface));
        using(var buffer=new MemoryStream()) { encoder.Save(buffer);return buffer.ToArray(); }
    }
    [STAThread] public static int Main() {
        try {
            Window w;
            using(var s=File.OpenRead("src/Main.xaml")) w=(Window)XamlReader.Load(s);
            var root=(FrameworkElement)w.Content;
            var logo=(FrameworkElement)w.FindName("Logo");
            ((System.Windows.Controls.TextBox)w.FindName("Folder")).Text=@"D:\下载\X媒体";
            w.Content=null;
            var frame=new System.Windows.Controls.Border { Background=w.Background, Child=root, Resources=w.Resources };
            System.Windows.Documents.TextElement.SetFontFamily(frame,w.FontFamily);
            System.Windows.Documents.TextElement.SetFontSize(frame,w.FontSize);
            System.Windows.Documents.TextElement.SetForeground(frame,w.Foreground);
            frame.Measure(new Size(726,639)); frame.Arrange(new Rect(0,0,726,639));frame.UpdateLayout();
            File.WriteAllBytes("src/preview.png",Png(frame,1));
            var png=Png(logo,4);
            using(var f=new BinaryWriter(File.Create("src/app.ico"))) {
                f.Write(new byte[]{0,0,1,0,1,0,176,176,0,0,1,0,32,0});
                f.Write(png.Length); f.Write(22); f.Write(png);
            }
            return 0;
        } catch(Exception ex) {Console.WriteLine(ex);return 1;}
    }
}
