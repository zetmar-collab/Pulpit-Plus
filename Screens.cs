using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
partial class Board {
    Board primary,other;
    bool secondary=>primary!=null;
    Forms.Screen target;
    System.Drawing.Rectangle attachedArea;
    bool OnThisScreen(string g)=>secondary?model.Second.Contains(g):other==null||!model.Second.Contains(g);
    void AttachScreen(Forms.Screen screen){
        target=screen;attachedArea=screen.WorkingArea;
        host=Shell.Attach(screen);Content=null;host.RootVisual=root;
        mode.Content="Wróć do okna";SyncWallpaper();Draw();
    }
    void StopSecond(){
        if(other==null)return;
        var old=other;other=null;
        if(old.host!=null&&!old.host.IsDisposed)old.host.RootVisual=null;
        old.Close();
    }
    DateTime retryAfter;
    int failures;
    void SyncScreens(){
        if(secondary){primary.SyncScreens();return;}
        var second=model.Dual&&host!=null?Forms.Screen.AllScreens.FirstOrDefault(x=>!x.Primary):null;
        if(other!=null&&(second==null||other.host.IsDisposed||!Shell.IsWindowVisible(other.host.Handle)||second.DeviceName!=other.target.DeviceName||second.WorkingArea!=other.attachedArea))StopSecond();
        if(second==null){failures=0;retryAfter=default;}
        if(second!=null&&other==null&&DateTime.UtcNow>=retryAfter){
            try{
                other=new Board(true,this);
                other.AttachScreen(second);failures=0;retryAfter=default;
            }catch(Exception e){StopSecond();failures++;retryAfter=DateTime.UtcNow.AddSeconds(Math.Min(300,10*Math.Pow(2,failures)));if(failures==1)Error(e);}
        }
        Draw();other?.Draw();
    }
    void Tick(){
        if(host!=null){
            if(host.IsDisposed||!Shell.IsWindowVisible(host.Handle))Detach();
            else if(target.DeviceName!=Forms.Screen.PrimaryScreen.DeviceName||attachedArea!=Forms.Screen.PrimaryScreen.WorkingArea){Detach();Toggle();}
            else{
                var screen=model.Dual?Forms.Screen.AllScreens.FirstOrDefault(x=>!x.Primary):null;
                if((screen!=null&&other==null&&DateTime.UtcNow>=retryAfter)||(screen==null&&other!=null)||other!=null&&(other.host.IsDisposed||!Shell.IsWindowVisible(other.host.Handle)||screen.DeviceName!=other.target.DeviceName||screen.WorkingArea!=other.attachedArea))SyncScreens();
            }
        }
        Refresh(false);
    }
}
