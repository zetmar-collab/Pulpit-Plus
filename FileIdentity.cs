using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

static class FileIdentity {
    [StructLayout(LayoutKind.Sequential)]
    struct Info {
        public uint attributes,createdLow,createdHigh,accessLow,accessHigh,writeLow,writeHigh;
        public uint volume,sizeHigh,sizeLow,links,indexHigh,indexLow;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll")]
    static extern bool GetFileInformationByHandle(SafeFileHandle h,out Info info);
    public static string Read(string path){
        using var h=CreateFile(path,0,7,IntPtr.Zero,3,0x02200000,IntPtr.Zero);
        if(h.IsInvalid||!GetFileInformationByHandle(h,out var f)||(f.indexHigh|f.indexLow)==0)return null;
        return $"{f.volume:X8}-{f.indexHigh:X8}{f.indexLow:X8}";
    }
}
