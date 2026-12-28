using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

// Skróty .lnk przez IShellLinkW. WScript.Shell gubił znaki spoza strony kodowej systemu.
static class ShellLink {
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILink {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder file,int length,IntPtr data,uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int length);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int length);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int length);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int length,out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
        void Resolve(IntPtr window,uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
    static ILink New()=>(ILink)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
    public static void Create(string path,string target,string workingDirectory=null,string arguments=null,string description=null){
        var link=New();
        try{
            link.SetPath(target);
            if(workingDirectory!=null)link.SetWorkingDirectory(workingDirectory);
            if(arguments!=null)link.SetArguments(arguments);
            if(description!=null)link.SetDescription(description);
            ((IPersistFile)link).Save(path,true);
        }finally{Marshal.FinalReleaseComObject(link);}
    }
    public static (string Target,string Arguments) Read(string path){
        var link=New();
        try{
            ((IPersistFile)link).Load(path,0);
            var target=new StringBuilder(1024);var arguments=new StringBuilder(1024);
            link.GetPath(target,target.Capacity,IntPtr.Zero,0);
            link.GetArguments(arguments,arguments.Capacity);
            return (target.ToString(),arguments.ToString());
        }finally{Marshal.FinalReleaseComObject(link);}
    }
}
