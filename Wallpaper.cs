using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

sealed class Wallpaper {
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int Left,Top,Right,Bottom; }
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor,[MarshalAs(UnmanagedType.LPWStr)] string path);
        [return:MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        [return:MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        Bounds GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(int position);
        int GetPosition();
    }
    record State(string File,long Stamp,int Position,uint Color,System.Drawing.Rectangle Monitor,System.Drawing.Rectangle Desktop);
    State state;
    BitmapSource image;
    public bool HasImage=>image!=null;
    static State Current(Forms.Screen screen) {
        var shell=(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
        try {
            string file=null;
            var bounds=screen.Bounds;
            uint count=shell.GetMonitorDevicePathCount();
            for(uint i=0;i<count;i++){
                var id=shell.GetMonitorDevicePathAt(i);
                var r=shell.GetMonitorRECT(id);
                if(r.Left!=bounds.Left||r.Top!=bounds.Top)continue;
                file=shell.GetWallpaper(id)??"";
                break;
            }
            if(file==null)throw new InvalidOperationException("Monitor");
            if(file.Length>0&&!File.Exists(file)){
                var cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Microsoft","Windows","Themes","TranscodedWallpaper");
                if(screen.Primary&&File.Exists(cache))file=cache;
            }
            return new(file,file.Length==0?0:File.GetLastWriteTimeUtc(file).Ticks,shell.GetPosition(),shell.GetBackgroundColor(),bounds,Forms.SystemInformation.VirtualScreen);
        } finally { Marshal.ReleaseComObject(shell); }
    }
    public Wallpaper Copy()=>(Wallpaper)MemberwiseClone();
    public bool Update(Forms.Screen screen,bool force) {
        try {
            var next=Current(screen);
            if(!force&&state==next)return false;
            BitmapSource source=null;
            if(next.File.Length!=0){
                using var stream=new FileStream(next.File,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                var frame=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
                // Copy pixels so the UI never accesses a decoder owned by the STA worker.
                var converted=new FormatConvertedBitmap(frame,PixelFormats.Pbgra32,null,0);
                int stride=checked(converted.PixelWidth*4);
                byte[] pixels=new byte[checked(stride*converted.PixelHeight)];
                converted.CopyPixels(pixels,stride,0);
                source=BitmapSource.Create(converted.PixelWidth,converted.PixelHeight,96,96,PixelFormats.Pbgra32,null,pixels,stride);
                source.Freeze();
            }
            image=source;state=next;return true;
        }catch(Exception e){System.Diagnostics.Debug.WriteLine(e);if(state?.Monitor!=screen.Bounds){state=null;image=null;return true;}return false;}
    }
    public Brush Paint(FrameworkElement panel,bool pinned,Forms.Screen screen) {
        if(state==null||panel.ActualWidth<=0||panel.ActualHeight<=0)return null;
        var monitor=state.Monitor;
        var work=screen.WorkingArea;
        var view=pinned?new Rect(work.Left,work.Top,work.Width,work.Height):
            new Rect(monitor.Left,monitor.Top,panel.ActualWidth,panel.ActualHeight);
        var area=state.Position==5?new Rect(state.Desktop.X,state.Desktop.Y,state.Desktop.Width,state.Desktop.Height):
            pinned?new Rect(monitor.X,monitor.Y,monitor.Width,monitor.Height):view;
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open()){
            var c=state.Color;
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)c,(byte)(c>>8),(byte)(c>>16))),null,view);
            if(image!=null){
                double w=image.PixelWidth,h=image.PixelHeight;
                if(state.Position==1){
                    var tile=new ImageBrush(image){TileMode=TileMode.Tile,Stretch=Stretch.Fill,
                        ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(-view.X,-view.Y,w,h)};
                    dc.DrawRectangle(tile,null,view);
                }else {
                    if(state.Position==2){w=area.Width;h=area.Height;}
                    else if(state.Position>=3){
                        double scale=state.Position==3?Math.Min(area.Width/w,area.Height/h):Math.Max(area.Width/w,area.Height/h);
                        w*=scale;h*=scale;
                    }
                    dc.DrawImage(image,new Rect(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h));
                }
            }
        }
        var brush=new DrawingBrush(drawing){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=view,Stretch=Stretch.Fill};
        brush.Freeze();return brush;
    }
}
