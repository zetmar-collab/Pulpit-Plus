using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using Forms=System.Windows.Forms;

partial class Board {
    void FeatureChecks(string temp){
        var failures=new List<string>();
        void Check(string name,Func<bool> test){
            try{if(!test())failures.Add(name);}catch(Exception e){failures.Add(name+" ["+e.GetType().Name+": "+e.Message+"]");}
        }
        bool Throws(Action action){try{action();return false;}catch(IOException){return true;}}
        string Folder(string name)=>Directory.CreateDirectory(Path.Combine(temp,name)).FullName;
        string Write(string folder,string name,string text="x"){var p=Path.Combine(folder,name);File.WriteAllText(p,text);return p;}

        Check("battery states",()=>{
            var none=BatteryState.From(Forms.BatteryChargeStatus.NoSystemBattery,1,Forms.PowerLineStatus.Online);
            var unknown=BatteryState.From(Forms.BatteryChargeStatus.Unknown,2.55f,Forms.PowerLineStatus.Unknown);
            var charging=BatteryState.From(Forms.BatteryChargeStatus.Charging,.47f,Forms.PowerLineStatus.Online);
            var low=BatteryState.From(Forms.BatteryChargeStatus.Low,.15f,Forms.PowerLineStatus.Offline);
            var plugged=BatteryState.From(0,1,Forms.PowerLineStatus.Online);
            return !none.Present&&!unknown.Present&&charging is {Present:true,Percent:47,Status:"ładowanie",Low:false}
                &&low is {Percent:15,Status:"bateria",Low:true}&&plugged.Status=="zasilacz";
        });
        Check("battery widget",()=>{
            ShowBattery(new(true,50,"bateria",false));
            bool shown=batteryPanel.Visibility==Visibility.Visible&&batteryPercent.Text=="50%"&&batteryFill.Width==BatteryWidth/2;
            ShowBattery(new(false,0,"",false));
            bool hidden=batteryPanel.Visibility==Visibility.Collapsed;
            UpdateBattery();return shown&&hidden;
        });
        Check("export and import move desktop paths",()=>{
            var m=new Layout();m.Create("Praca",new Entry(@"C:\Users\a\Desktop\x.txt","x.txt","Dokumenty",0,"1"));
            m.Create("Siec");m.Folders["Siec"]=@"\\serwer\udzial";
            var json=m.Export(new[]{@"C:\Users\a\Desktop",@"C:\Users\Public\Desktop"});
            var back=Layout.Import(json,new[]{@"D:\Pulpit",@"D:\Publiczny"});
            return !json.Contains("Users\\\\a")&&back.Links[@"D:\Pulpit\x.txt"]=="Praca"&&back.Ids.Count==0&&back.Folders.Count==0;
        });
        Check("import keeps only local drive folders",()=>{
            var m=new Layout();
            var folders=new[]{@"D:\Dane","E:/Zdjecia",@"\\s\x","//s/x",@"\/s\x",@"/\s\x",@"\??\UNC\s\x",@"\\?\UNC\s\x",@"C:wzgledna",@"wzgledna"};
            for(int i=0;i<folders.Length;i++){m.Create("F"+i);m.Folders["F"+i]=folders[i];}
            var back=Layout.Import(m.Json(),roots);
            return back.Folders.Values.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(new[]{@"D:\Dane","E:/Zdjecia"});
        });
        Check("folder group opens only directories",()=>{
            var dir=Folder("otwieranie");var program=Write(dir,"program.exe");
            bool refused=Throws(()=>FolderTarget(program))&&Throws(()=>FolderTarget(Path.Combine(dir,"brak")));
            var m=new Layout();m.Create("Plik");m.Folders["Plik"]=program;m.Create("Folder");m.Folders["Folder"]=dir;
            var back=Layout.Import(m.Json(),roots);
            return refused&&FolderTarget(dir)==dir+"\\"&&back.Folders.Keys.SequenceEqual(new[]{"Folder"});
        });
        Check("folder groups are capped",()=>{
            var dir=Folder("duzy");for(int i=0;i<230;i++)Write(dir,"p"+i+".txt");
            var m=new Layout();
            for(int i=0;i<=20;i++){m.Create("G"+i);m.Folders["G"+i]=dir;}
            try{Layout.Parse(m.Json());return false;}catch(InvalidDataException){}
            m.Delete("G0");Layout.Parse(m.Json());
            return Layout.ReadFolders(new Dictionary<string,string>{{"G",dir}}).Count==200;
        });
        Check("old layout gets defaults, bad icon size is rejected",()=>{
            var old=Layout.Parse("{\"Groups\":[],\"Links\":{}}");
            var bad=new Layout{IconSize=7}.Json();
            try{Layout.Parse(bad);return false;}catch(InvalidDataException){}
            return old.IconSize==34&&!old.Light&&old.Folders.Count==0;
        });
        Check("folder group",()=>{
            var dir=Folder("zrodlo");var inside=Write(dir,"notatka.txt");
            model=new Layout();AddFolderGroup("Z folderu",dir);
            var entry=items.Single(e=>e.Path==inside);
            bool shown=model.Category(entry)=="Z folderu"&&displayed.Contains(entry);
            MoveIcons(new[]{entry},Layout.Loose);
            Change(m=>m.RemoveFromGroup(new[]{entry}));
            bool fixedPlace=model.Category(entry)=="Z folderu"&&!model.Links.ContainsKey(inside)&&!model.Ungrouped.Contains(inside);
            Change(m=>m.Rename("Z folderu","Nowa"));Refresh(true);
            bool renamed=items.Any(e=>e.Path==inside&&e.Source=="Nowa")&&model.Folders.ContainsKey("Nowa");
            Change(m=>m.Delete("Nowa"));Refresh(true);
            return shown&&fixedPlace&&renamed&&items.All(e=>e.Source==null)&&File.Exists(inside);
        });
        Check("file rename",()=>{
            var dir=Folder("nazwy");var link=Write(dir,"a.lnk");var text=Write(dir,"b.txt");Write(dir,"c.txt");
            var renamed=FileOps.Rename(link,"nowy");
            return Path.GetFileName(renamed)=="nowy.lnk"&&File.Exists(renamed)&&Throws(()=>FileOps.Rename(text,"c.txt"))&&File.Exists(text);
        });
        Check("dropped files",()=>{
            var desk=Folder("pulpit");var away=Folder("obce");
            var document=Write(away,"raport.pdf");var url=Write(away,"strona.url","[InternetShortcut]");var there=Write(desk,"jest.txt");
            var errors=new List<string>();
            var placed=FileOps.Place(new[]{document,url,there,Path.Combine(away,"brak.txt")},new[]{desk},errors);
            return placed.Count==3&&errors.Count==1&&Target(placed[0])==document&&Path.GetFileName(placed[0])=="raport.lnk"
                &&Path.GetFileName(placed[1])=="strona.url"&&placed[2]==there&&File.Exists(document)&&File.Exists(url);
        });
        Check("profile rename and delete",()=>{
            storage=Folder("profile");data=ProfilePath(DefaultName);model=new Layout();model.Save(data);
            SwitchProfile("Stary",true);RenameProfile("Nowy");
            bool renamed=ProfileName=="Nowy"&&File.Exists(data)&&File.ReadAllText(Path.Combine(storage,"aktywny.txt"))=="Nowy";
            var folder=Path.GetDirectoryName(data);
            DeleteProfile(f=>Directory.Delete(f,true));
            return renamed&&ProfileName==DefaultName&&!Directory.Exists(folder)&&Throws(()=>DeleteProfile(_=>{}))&&Throws(()=>RenameProfile("x"));
        });
        items=new(){new("Dom.lnk","Google","Programy"),new("B.txt","B.txt","Dokumenty")};
        model=new Layout();tiles.Clear();cards.Clear();Draw();root.UpdateLayout();
        Check("light theme recolors existing controls",()=>{
            var brush=(System.Windows.Media.SolidColorBrush)B(white);var dark=brush.Color;
            Change(m=>m.Light=true);bool light=brush.Color!=dark&&B(white)==brush;
            Change(m=>m.Light=false);return light&&brush.Color==dark;
        });
        Check("icon size",()=>{
            Change(m=>m.IconSize=56);bool big=tiles[items[0]].Height>100;
            Change(m=>m.IconSize=34);return big&&tiles[items[0]].Height==89;
        });
        Check("keyboard on tiles",()=>{
            var tile=tiles[items[0]];
            void Press(Key key)=>tile.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(tile),0,key){RoutedEvent=Keyboard.KeyDownEvent});
            selected.Clear();Press(Key.Space);bool on=selected.Contains(items[0].Path);
            Press(Key.Space);return tile.Focusable&&on&&!selected.Contains(items[0].Path);
        });
        Check("first search result",()=>{
            search.Text="B.t";var found=FirstResult();search.Clear();return found==items[1];
        });
        Check("quick search respects presentation",()=>{
            model.Create("Tajne",items[0]);model.PrivateGroups.Add("Tajne");
            bool all=QuickResults("").Length==2;
            session.Presenting=true;var visible=QuickResults("");session.Presenting=false;
            QuickSearch();bool open=quickWindow!=null;quickWindow?.Close();
            model=new Layout();return all&&visible.Length==1&&visible[0]==items[1]&&open;
        });
        if(failures.Count>0)throw new Exception("Features:\n"+string.Join("\n",failures));
    }
}
