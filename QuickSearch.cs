using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

partial class Board {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    HwndSource hotkeyWindow;
    string hotkeyName;
    Window quickWindow;

    void RegisterQuickSearch(){
        // Okno tylko na komunikaty: działa także wtedy, gdy panel jest przypięty, a okno ukryte.
        hotkeyWindow=new HwndSource(new HwndSourceParameters("PulpitPlusHotkey",0,0){WindowStyle=0,ParentWindow=new IntPtr(-3)});
        hotkeyWindow.AddHook((IntPtr window,int message,IntPtr w,IntPtr l,ref bool handled)=>{
            if(message==0x0312){handled=true;Dispatcher.BeginInvoke(QuickSearch);}
            return IntPtr.Zero;
        });
        const uint alt=1,win=8,noRepeat=0x4000;
        // Win+Alt+P bywa zajęty przez system lub inne programy, więc mamy skrót zapasowy.
        const uint control=2;
        foreach(var (label,modifiers) in new[]{("Win+Alt+P",win|alt),("Ctrl+Alt+P",control|alt)})
            if(RegisterHotKey(hotkeyWindow.Handle,1,modifiers|noRepeat,(uint)KeyInterop.VirtualKeyFromKey(Key.P))){hotkeyName=label;break;}
        Closed+=(_,_)=>{UnregisterHotKey(hotkeyWindow.Handle,1);hotkeyWindow.Dispose();};
    }
    bool Hidden(string group)=>presenting&&(model.PrivateGroups.Count==0||model.PrivateGroups.Contains(group));
    Entry[] QuickResults(string query)=>items
        .Where(e=>!Hidden(model.Category(e)))
        .Where(e=>e.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)||model.Category(e).Contains(query,StringComparison.CurrentCultureIgnoreCase))
        .OrderByDescending(e=>e.Name.StartsWith(query,StringComparison.CurrentCultureIgnoreCase))
        .ThenByDescending(e=>e.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase))
        .Take(12).ToArray();
    void QuickSearch(){
        if(quickWindow!=null){quickWindow.Activate();return;}
        var panel=new StackPanel{Margin=new Thickness(18)};
        var box=Field();var list=new ListBox{Height=300,FontSize=15};
        panel.Children.Add(Label("Szukaj ikony  •  Enter otwiera, Esc zamyka",14,muted));
        panel.Children.Add(box);panel.Children.Add(list);
        var w=quickWindow=new Window{Title="Pulpit Plus • wyszukiwarka",Width=520,SizeToContent=SizeToContent.Height,
            WindowStyle=WindowStyle.ToolWindow,ResizeMode=ResizeMode.NoResize,Topmost=true,Background=B("#102037"),
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=panel};
        Entry[] results=Array.Empty<Entry>();
        bool closed=false;
        void Shut(){if(!closed){closed=true;w.Close();}}
        void Fill(){
            results=QuickResults(box.Text.Trim());
            list.ItemsSource=results.Select(e=>e.Name+"   ·   "+model.Category(e)).ToArray();
            list.SelectedIndex=results.Length>0?0:-1;
        }
        void Run(){
            int i=list.SelectedIndex;if(i<0||i>=results.Length)return;
            var entry=results[i];Shut();Open(entry);
        }
        box.TextChanged+=(_,_)=>Fill();
        w.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Shut();}
            else if(e.Key==Key.Enter){e.Handled=true;Run();}
            else if((e.Key==Key.Down||e.Key==Key.Up)&&results.Length>0){
                e.Handled=true;
                list.SelectedIndex=Math.Clamp(list.SelectedIndex+(e.Key==Key.Down?1:-1),0,results.Length-1);
                list.ScrollIntoView(list.SelectedItem);
            }
        };
        list.MouseDoubleClick+=(_,_)=>Run();
        w.Closing+=(_,_)=>closed=true;
        w.Deactivated+=(_,_)=>Dispatcher.BeginInvoke(Shut);
        w.Closed+=(_,_)=>quickWindow=null;
        Fill();w.Show();w.Activate();box.Focus();
    }
}
