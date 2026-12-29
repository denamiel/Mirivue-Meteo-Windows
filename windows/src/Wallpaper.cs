using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MeteoWindows;

// Read only the desktop picture configured by Windows. No desktop capture, no registry writes,
// no window enumeration, no network paths. All samples stay in memory.
internal enum WallpaperPosition { Center, Tile, Stretch, Fit, Fill, Span }
internal sealed record WallImage(BitmapSource Image,int RawWidth,int RawHeight);
internal sealed record WallMonitor(Rect Bounds,WallImage? Picture);
internal sealed record WallScene(Color Color,WallpaperPosition Position,List<WallMonitor> Monitors)
{
    internal Rect Bounds {
        get { Rect r=Rect.Empty;foreach(var m in Monitors)r.Union(m.Bounds);return r; }
    }
}
internal sealed class WallpaperReader
{
    readonly Dictionary<string,(DateTime Modified,WallImage Picture)> images=new(StringComparer.OrdinalIgnoreCase);
    WallImage? ReadImage(string? path)
    {
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal))return null;
        try {
            var file=new FileInfo(path);
            if(!file.Exists||file.Length<4||file.Length>80_000_000||(file.Attributes&FileAttributes.Offline)!=0)return null;
            // Do not hydrate cloud placeholders; only read files already available on a local disk.
            if((file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            if(images.TryGetValue(path,out var cache)&&file.LastWriteTimeUtc==cache.Modified)return cache.Picture;
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            int w=decoder.Frames[0].PixelWidth,h=decoder.Frames[0].PixelHeight;
            if(w<=0||h<=0||w>20000||h>20000||(long)w*h>150_000_000)return null;
            stream.Position=0;var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.StreamSource=stream; if(w>=h&&w>4096)bitmap.DecodePixelWidth=4096;else if(h>w&&h>4096)bitmap.DecodePixelHeight=4096;
            bitmap.EndInit();bitmap.Freeze();
            var result=new WallImage(bitmap,w,h);
            if(images.Count>=6)images.Clear();images[path]=(file.LastWriteTimeUtc,result);return result;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException or COMException){return null;}
    }
    public WallScene? Read()
    {
        object? obj=null;
        try {
            var type=Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"));
            if(type==null)return null;obj=Activator.CreateInstance(type);if(obj is not DesktopWallpaper api)return null;
            if(api.GetMonitorDevicePathCount(out uint n)<0||n==0||n>32)return null;
            if(api.GetPosition(out WallpaperPosition position)<0||!Enum.IsDefined(position))return null;
            uint c=0;api.GetBackgroundColor(out c);
            var color=Color.FromRgb((byte)(c&255),(byte)((c>>8)&255),(byte)((c>>16)&255));
            var monitors=new List<WallMonitor>();
            for(uint i=0;i<n;i++) {
                IntPtr id=IntPtr.Zero,p=IntPtr.Zero;
                try {
                    if(api.GetMonitorDevicePathAt(i,out id)<0||id==IntPtr.Zero)continue;
                    string? name=Marshal.PtrToStringUni(id);
                    if(name==null||api.GetMonitorRECT(name,out NativeRect r)!=0||r.Right<=r.Left||r.Bottom<=r.Top)continue;
                    WallImage? image=null;if(api.GetWallpaper(name,out p)>=0&&p!=IntPtr.Zero)image=ReadImage(Marshal.PtrToStringUni(p));
                    monitors.Add(new(new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top),image));
                } finally{if(id!=IntPtr.Zero)Marshal.FreeCoTaskMem(id);if(p!=IntPtr.Zero)Marshal.FreeCoTaskMem(p);}
            }
            return monitors.Count>0&&monitors.Any(m=>m.Picture!=null)?new(color,position,monitors):null;
        } catch(Exception e) when(e is COMException or InvalidCastException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return null;}
        finally { if(obj!=null&&Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj); }
    }

    [StructLayout(LayoutKind.Sequential)] internal struct NativeRect { public int Left,Top,Right,Bottom; }
    // Vtable order from shobjidl_core.h. Setter methods are declared solely to keep
    // the COM ABI aligned; they are never invoked.
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface DesktopWallpaper
    {
        [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,out IntPtr wallpaper);
        [PreserveSig] int GetMonitorDevicePathAt(uint index,out IntPtr id);
        [PreserveSig] int GetMonitorDevicePathCount(out uint count);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor,out NativeRect rect);
        [PreserveSig] int SetBackgroundColor(uint color);
        [PreserveSig] int GetBackgroundColor(out uint color);
        [PreserveSig] int SetPosition(WallpaperPosition position);
        [PreserveSig] int GetPosition(out WallpaperPosition position);
    }
}
internal static class FrostedWallpaper
{
    internal static Rect Placement(Rect screen,WallImage picture,WallpaperPosition position)
    {
        double w=picture.RawWidth,h=picture.RawHeight;
        if(position==WallpaperPosition.Stretch)return screen;
        if(position is WallpaperPosition.Fit or WallpaperPosition.Fill or WallpaperPosition.Span) {
            double ratio=position==WallpaperPosition.Fit?Math.Min(screen.Width/w,screen.Height/h):Math.Max(screen.Width/w,screen.Height/h);
            w*=ratio;h*=ratio;
        }
        return new Rect(screen.X+(screen.Width-w)/2,screen.Y+(screen.Height-h)/2,w,h);
    }
    public static BitmapSource? Sample(WallScene? scene,Rect region,int intensity,double dpiScale=1,bool tint=true)
    {
        if(scene==null||region.IsEmpty||region.Width<1||region.Height<1||region.Width>5000||region.Height>5000||!double.IsFinite(dpiScale))return null;
        if(!scene.Monitors.Any(m=>m.Bounds.IntersectsWith(region)&&(m.Picture!=null||scene.Position==WallpaperPosition.Span)))return null;
        // A sample slightly larger than the visible card keeps the blur correct at its edges.
        var strength=Math.Clamp(intensity,0,100);
        double radius=54*Math.Clamp(dpiScale,0.5,4)*strength/100.0;
        int pad=(int)Math.Ceiling(radius*2+2);
        var crop=new Rect(region.X-pad,region.Y-pad,region.Width+2*pad,region.Height+2*pad);
        double factor=Math.Min(1,768.0/Math.Max(crop.Width,crop.Height));
        int width=Math.Max(1,(int)Math.Ceiling(crop.Width*factor)), height=Math.Max(1,(int)Math.Ceiling(crop.Height*factor));
        Rect Map(Rect r)=>new((r.X-crop.X)*factor,(r.Y-crop.Y)*factor,r.Width*factor,r.Height*factor);
        // A DrawingVisual only rasterizes the configured image and color, never
        // samples the screen or captures any application windows.
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(scene.Color),null,new Rect(0,0,width,height));
            var all=scene.Bounds;
            var span=scene.Monitors.FirstOrDefault(x=>x.Picture!=null)?.Picture;
            foreach(var m in scene.Monitors){
                var visible=Rect.Intersect(m.Bounds,crop);if(visible.IsEmpty)continue;
                var pic=scene.Position==WallpaperPosition.Span?span:m.Picture;if(pic==null)continue;
                dc.PushClip(new RectangleGeometry(Map(visible)));
                if(scene.Position==WallpaperPosition.Tile){
                    var brush=new ImageBrush(pic.Image){Stretch=Stretch.Fill,TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
                        Viewport=new Rect((all.X-visible.X)*factor,(all.Y-visible.Y)*factor,pic.RawWidth*factor,pic.RawHeight*factor)};
                    dc.DrawRectangle(brush,null,Map(visible));
                }else{
                    var area=scene.Position==WallpaperPosition.Span?all:m.Bounds;
                    dc.DrawImage(pic.Image,Map(Placement(area,pic,scene.Position)));
                }
                dc.Pop();
            }
        }
        var rendered=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        rendered.Render(v);
        byte[] pixels=new byte[width*height*4];rendered.CopyPixels(pixels,width*4,0);
        // Three separable box passes approximate Gaussian blur; radius is in
        // sampled physical pixels. Complexity is bounded independently of strength.
        int r=(int)Math.Round(radius*factor/2);if(r>0)Blur(pixels,width,height,r);
        if(tint){for(int i=0;i<pixels.Length;i+=4){pixels[i]=(byte)((pixels[i]*45+40*55)/100);pixels[i+1]=(byte)((pixels[i+1]*45+28*55)/100);pixels[i+2]=(byte)((pixels[i+2]*45+29*55)/100);pixels[i+3]=255;}}
        var source=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,pixels,width*4);
        int x=Math.Clamp((int)Math.Round(pad*factor),0,width-1),y=Math.Clamp((int)Math.Round(pad*factor),0,height-1);
        int w=Math.Clamp((int)Math.Round(region.Width*factor),1,width-x), h=Math.Clamp((int)Math.Round(region.Height*factor),1,height-y);
        var result=new CroppedBitmap(source,new Int32Rect(x,y,w,h));result.Freeze();return result;
    }
    static void Blur(byte[] data,int w,int h,int radius)
    {
        byte[] tmp=new byte[data.Length];int count=2*radius+1;
        for(int pass=0;pass<3;pass++){
            for(int y=0;y<h;y++)for(int c=0;c<3;c++){
                int sum=0;for(int dx=-radius;dx<=radius;dx++)sum+=data[(y*w+Math.Clamp(dx,0,w-1))*4+c];
                for(int x=0;x<w;x++){
                    tmp[(y*w+x)*4+c]=(byte)(sum/count);
                    sum+=data[(y*w+Math.Clamp(x+radius+1,0,w-1))*4+c]-data[(y*w+Math.Clamp(x-radius,0,w-1))*4+c];
                }
            }
            for(int x=0;x<w;x++)for(int c=0;c<3;c++){
                int sum=0;for(int dy=-radius;dy<=radius;dy++)sum+=tmp[(Math.Clamp(dy,0,h-1)*w+x)*4+c];
                for(int y=0;y<h;y++){
                    data[(y*w+x)*4+c]=(byte)(sum/count);
                    sum+=tmp[(Math.Clamp(y+radius+1,0,h-1)*w+x)*4+c]-tmp[(Math.Clamp(y-radius,0,h-1)*w+x)*4+c];
                }
            }
        }
    }
    public static WallScene Fixture(Rect region,bool stripes)
    {
        int w=1000,h=800;var bytes=new byte[w*h*4];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int i=(y*w+x)*4;
            if(stripes){byte a=(byte)((x/4)%2==0?0:255);bytes[i]=bytes[i+1]=bytes[i+2]=a;}
            else {double wave=(Math.Sin(x/72.0+y/100.0)+1)/2;bytes[i]=(byte)(55+180*wave);bytes[i+1]=(byte)(24+80*wave);bytes[i+2]=(byte)(15+20*wave);}
            bytes[i+3]=255;
        }
        var p=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);p.Freeze();
        return new(Colors.Black,WallpaperPosition.Stretch,new(){new(region,new(p,w,h))});
    }
    public static string Validate()
    {
        var scene=Fixture(new Rect(0,0,1000,800),true);var region=new Rect(150,150,200,200);
        var a=Sample(scene,region,0,1,false)??throw new InvalidOperationException("Échantillon net absent");
        var b=Sample(scene,region,100,1,false)??throw new InvalidOperationException("Échantillon flou absent");
        static double Dev(BitmapSource s){var bytes=new byte[s.PixelWidth*s.PixelHeight*4];s.CopyPixels(bytes,s.PixelWidth*4,0);double n=0,sq=0;int count=0;for(int y=20;y<s.PixelHeight-20;y++)for(int x=20;x<s.PixelWidth-20;x++){double i=bytes[(y*s.PixelWidth+x)*4];n+=i;sq+=i*i;count++;}return Math.Sqrt(Math.Max(0,sq/count-n*n/count/count));}
        if(Dev(a)<100||Dev(b)>5)throw new InvalidOperationException($"Flou non mesuré : {Dev(a):F2}/{Dev(b):F2}");
        var p=scene.Monitors[0].Picture!;
        if(Placement(new Rect(0,0,1000,1000),p,WallpaperPosition.Fit).Height!=800||Placement(new Rect(0,0,1000,1000),p,WallpaperPosition.Fill).Width!=1250)
            throw new InvalidOperationException("Géométrie du fond incorrecte");
        if(Sample(null,region,100)!=null)throw new InvalidOperationException("Repli absent");
        byte[] split=new byte[300*100*4];for(int y=0;y<100;y++)for(int x=0;x<300;x++){int i=(y*300+x)*4;split[i]=(byte)(x<150?0:255);split[i+2]=(byte)(x<150?255:0);split[i+3]=255;}
        var source=BitmapSource.Create(300,100,96,96,PixelFormats.Bgra32,null,split,1200);source.Freeze();
        var splitScene=new WallScene(Colors.Black,WallpaperPosition.Stretch,new(){new(new Rect(-300,10,300,100),new(source,300,100))});
        var left=Sample(splitScene,new Rect(-280,20,60,55),0,1,false)!;
        var right=Sample(splitScene,new Rect(-80,20,60,55),0,1,false)!;
        byte[] l=new byte[left.PixelWidth*left.PixelHeight*4],rr=new byte[right.PixelWidth*right.PixelHeight*4];left.CopyPixels(l,left.PixelWidth*4,0);right.CopyPixels(rr,right.PixelWidth*4,0);
        if(l[2]<240||rr[0]<240||l[0]>10||rr[2]>10)throw new InvalidOperationException("Décalage écran / recadrage incorrect");
        return FormattableString.Invariant($"FROSTED_PIXELS_OK net={Dev(a):F3} flou={Dev(b):F3}; red/blue OK, placement et repli OK");
    }
}
