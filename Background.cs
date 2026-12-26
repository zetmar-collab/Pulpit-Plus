using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Media;

static class Background {
    public static Task<T> Sta<T>(Func<T> work){
        var source=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{
            try{source.TrySetResult(work());}
            catch(Exception e){source.TrySetException(e);}
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return source.Task;
    }
}
partial class Board {
    int wallpaperRequest,iconRequest;
    async void LoadIcons(List<Entry> batch){
        int request=++iconRequest;
        try{
            var pending=new List<Entry>();
            foreach(var e in batch)if(!icons.ContainsKey(e.Path))pending.Add(e);
            if(pending.Count==0)return;
            var loaded=await global::Background.Sta(()=>{
                var result=new Dictionary<string,ImageSource>();
                foreach(var e in pending){
                    try{result[e.Path]=Shell.Icon(e.Path);}
                    catch(Exception){result[e.Path]=null;}
                }
                return result;
            });
            if(closing||request!=iconRequest)return;
            cards.Clear();
            foreach(var e in pending){
                icons[e.Path]=loaded[e.Path];tiles.Remove(e);
            }
            Draw();
        }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.GetType().Name);}
    }
}
