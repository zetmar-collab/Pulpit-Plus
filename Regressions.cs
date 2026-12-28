using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Board {
    // Zbiera wszystkie niepowodzenia, aby jeden przebieg pokazał pełną listę.
    static void Regressions(string root){
        var failures=new List<string>();
        void Check(string name,Func<bool> test){
            try{if(!test())failures.Add(name);}catch(Exception e){failures.Add(name+" ["+e.GetType().Name+": "+e.Message+"]");}
        }
        string Folder(string name)=>Directory.CreateDirectory(Path.Combine(root,name)).FullName;
        string Write(string folder,string name,string text="x"){var p=Path.Combine(folder,name);File.WriteAllText(p,text);return p;}
        Entry Find(string p)=>Layout.Read(Path.GetDirectoryName(p)).Single(x=>x.Path==p);

        Check("atomic save keeps group",()=>{
            var dir=Folder("atomic");var p=Write(dir,"raport.txt");
            var m=new Layout();m.Create("Praca",Find(p));
            File.Replace(Write(root,"atomic.tmp","2"),p,null);
            var items=Layout.Read(dir);m.Remember(items);
            return m.Category(items.Single())=="Praca";
        });
        Check("renamed file keeps group when a new file takes its name",()=>{
            var dir=Folder("moved");var p=Write(dir,"plan.txt");
            var m=new Layout();m.Create("Praca",Find(p));
            var renamed=Path.Combine(dir,"plan-stary.txt");File.Move(p,renamed);Write(dir,"plan.txt","nowy");
            var items=Layout.Read(dir);m.Remember(items);
            return m.Category(items.Single(x=>x.Path==renamed))=="Praca"&&m.Category(items.Single(x=>x.Path==p))=="Dokumenty";
        });
        Check("offline rename is reconnected",()=>{
            var dir=Folder("offline");var p=Write(dir,"a.txt");
            var m=new Layout();m.Create("Praca",Find(p));
            var renamed=Path.Combine(dir,"b.txt");File.Move(p,renamed);
            var items=Layout.Read(dir);m.Remember(items);
            return m.Category(items.Single())=="Praca"&&!m.Links.ContainsKey(p);
        });
        Check("office-style save keeps group",()=>{
            var dir=Folder("office");var p=Write(dir,"raport.docx");
            var s=new DesktopSession{Data=Path.Combine(root,"office-data","uklad.json")};s.Model.Create("Praca",Find(p));
            var fresh=Write(dir,"~WRD1.tmp","2");var old=Path.Combine(dir,"~WRL1.tmp");
            File.Move(p,old);File.Move(fresh,p);
            s.Rename(p,old);s.Rename(fresh,p);File.Delete(old);
            var items=Layout.Read(dir);s.Model.Remember(items);
            return s.Model.Category(items.Single())=="Praca";
        });
        Check("rename is not reverted by a stale item list",()=>{
            var dir=Folder("stale");var p=Write(dir,"a.txt");
            var s=new DesktopSession{Data=Path.Combine(root,"stale-data","uklad.json")};s.Model.Create("Praca",Find(p));
            s.Items=Layout.Read(dir);
            var renamed=Path.Combine(dir,"b.txt");File.Move(p,renamed);
            s.Rename(p,renamed);
            bool afterRename=s.Model.Links.ContainsKey(renamed);
            s.Model.Remember(s.Items);
            return afterRename&&s.Model.Links.ContainsKey(renamed);
        });
        Check("undo collision does not block rename",()=>{
            var s=new DesktopSession{Data=Path.Combine(root,"collision","uklad.json")};
            var old=new Layout();old.Create("A",new Entry("x.lnk","x","Programy"),new Entry("y.lnk","y","Programy"));
            s.Model.Create("A",new Entry("x.lnk","x","Programy"));s.Undo.Add(old.Json());
            s.Rename("x.lnk","y.lnk");
            return s.Model.Links.ContainsKey("y.lnk")&&s.Undo.Count==1;
        });
        Check("international domain in url shortcut",()=>{
            var f=ShortcutMaker.Create(Folder("idn"),"https://żółw.pl/x","idn");
            return File.ReadAllText(f).Contains("URL=https://xn--");
        });
        Check("shortcut to unicode target",()=>{
            var dir=Folder("unicode");var p=Write(dir,"файл-日本.txt");
            return Target(ShortcutMaker.Create(dir,p,"uni"))==p;
        });
        Check("backup slots around new year",()=>Layout.Slot(new DateTime(2026,12,27))!=Layout.Slot(new DateTime(2027,1,1))
            &&Layout.Slot(new DateTime(2026,12,27))==Layout.Slot(new DateTime(2027,1,26)));

        if(failures.Count>0)throw new Exception("Regressions:\n"+string.Join("\n",failures));
    }
}
