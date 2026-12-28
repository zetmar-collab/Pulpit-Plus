using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;
class Shell {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Info {
        public IntPtr Icon; public int index; public uint flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path,uint attrs,out Info info,uint size,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    [DllImport("comctl32.dll",ExactSpelling=true)]
    static extern IntPtr ImageList_GetIcon(IntPtr list,int index,uint style);
    [DllImport("shell32.dll",ExactSpelling=true)] static extern int SHGetImageList(int size,ref Guid id,out IntPtr list);
    public static ImageSource Icon(string p) {
        // Request the base image only. SHGFI_ICON may include a broken shortcut overlay.
        const uint SHGFI_SYSICONINDEX=0x4000, ILD_TRANSPARENT=1;
        var list=SHGetFileInfo(p,0,out var info,(uint)Marshal.SizeOf<Info>(),SHGFI_SYSICONINDEX);
        if(list==IntPtr.Zero||info.index<0)return null;
        // Lista 48 px, żeby większe rozmiary ikon w panelu nie były rozmyte.
        var id=new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
        if(SHGetImageList(2,ref id,out var large)==0&&large!=IntPtr.Zero)list=large;
        var icon=ImageList_GetIcon(list,info.index,ILD_TRANSPARENT);
        if(icon==IntPtr.Zero)return null;
        try {
            var b=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            b.Freeze(); return b;
        } finally {DestroyIcon(icon);}
    }
    delegate bool Callback(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr parent,ref System.Drawing.Point p);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    static IntPtr Desktop() {
        IntPtr parent=IntPtr.Zero;
        EnumWindows((w,d)=> {
            parent=FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null);
            return parent==IntPtr.Zero;
        },IntPtr.Zero);
        return parent;
    }
    public static bool Ready()=>Desktop()!=IntPtr.Zero;
    public static HwndSource Attach(Forms.Screen screen) {
        var parent=Desktop();
        if(parent==IntPtr.Zero) throw new Exception("Nie znaleziono pulpitu Eksploratora Windows.");
        var r=screen.WorkingArea;
        var pt=r.Location;
        ScreenToClient(parent,ref pt);
        var param=new HwndSourceParameters("Pulpit Plus",r.Width,r.Height) {
            ParentWindow=parent, WindowStyle=0x50000000|0x06000000,PositionX=pt.X,PositionY=pt.Y
        };
        var h=new HwndSource(param);
        if(!SetWindowPos(h.Handle,IntPtr.Zero,pt.X,pt.Y,r.Width,r.Height,0x50)||!IsWindowVisible(h.Handle)) {
            h.Dispose();throw new Exception("Nie można przypiąć panelu do pulpitu.");
        }
        return h;
    }
}
