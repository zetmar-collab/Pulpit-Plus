using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;
using static System.Windows.HorizontalAlignment;

partial class Board {
    void Test(string[] args) {
        UpdateClock(new DateTime(2026,12,31,23,59,59));
        if(timeText.Text!="23:59" || dateText.Text!="31 grudnia 2026") throw new Exception("Clock before midnight");
        UpdateClock(new DateTime(2027,1,1,0,0,0));
        if(timeText.Text!="00:00" || dateText.Text!="1 stycznia 2027" || weekday.Text!="Piątek") throw new Exception("Clock midnight");
        UpdateClock(DateTime.Now);
        Regressions(Directory.CreateTempSubdirectory("pp-reg-").FullName);
        var dir=Directory.CreateTempSubdirectory();
        var file=Path.Combine(dir.FullName,"test.json");
        data=file;
        if(WindowState==WindowState.Minimized){WindowState=WindowState.Normal;root.UpdateLayout();}
        items=new(){new("Dom.lnk","Google","Programy"),new("B.txt","B.txt","Dokumenty")};
        var payload=new DataObject(typeof(Entry),items[0]);
        if(payload.GetData(typeof(Entry)) is not Entry dragged)throw new Exception("drag");
        testName="Test";Pair(dragged,items[1]);
        if(model.Links.Count!=2||model.Groups.Count!=1)throw new Exception("drop");
        void ClickCommand(Entry e,string label){
            var menu=new ContextMenu();FillIconMenu(menu,e);
            var cmd=menu.Items.OfType<MenuItem>().Single(x=>x.Header.ToString()==label);
            cmd.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        ClickCommand(items[0],"Usuń z grupy");
        if(model.Category(items[0])!=Layout.Loose||model.Category(items[1])!="Test"||loosePanel==null)throw new Exception("Remove single");
        Undo();
        selected.UnionWith(items.Select(e=>e.Path));
        ClickCommand(items[0],"Usuń z grup (2)");
        var persisted=Layout.Parse(File.ReadAllText(file));
        if(items.Any(x=>persisted.Category(x)!=Layout.Loose))throw new Exception("Remove multiple");
        Undo();
        if(model.Links.Count!=2)throw new Exception("Undo ungroup");
        Redo();if(model.Ungrouped.Count!=2)throw new Exception("Redo");Undo();
        selected.UnionWith(items.Select(e=>e.Path));search.Text="Google";
        if(Chosen().Length!=1)throw new Exception("Hidden selection");
        ClickCommand(items[0],"Usuń z grupy");
        if(model.Ungrouped.Count!=1||model.Category(items[1])!="Test")throw new Exception("Filter action");
        Undo();
        var legacy=Layout.Parse("{\"Groups\":[\"Bez grupy\"],\"Links\":{\"A\":\"Bez grupy\"}}");
        if(!legacy.Groups.Contains(legacy.Links["A"])||legacy.Links["A"]==Layout.Loose)throw new Exception("Legacy");
        var example=Path.Combine(dir.FullName,"Próba, żółć.txt");
        File.WriteAllText(example,"próba");
        var input=new Entry(example,"Próba, żółć.txt","Dokumenty");
        var ruleTest=new Layout();ruleTest.Rules[".txt"]="Inne";ruleTest.RemoveFromGroup(new[]{input});
        if(ruleTest.Category(input)!=Layout.Loose||File.ReadAllText(example)!="próba")throw new Exception("Rule precedence");
        ruleTest.Automatic(example);
        if(ruleTest.Category(input)!="Inne")throw new Exception("Restore rule");
        var local=ShortcutMaker.Create(dir.FullName,example,"Zażółć");
        var again=ShortcutMaker.Create(dir.FullName,example,"Zażółć");
        var folderLink=ShortcutMaker.Create(dir.FullName,dir.FullName,"Folder");
        var web=ShortcutMaker.Create(dir.FullName,"https://example.org/a b","Strona");
        if(local==again||Target(local)!=example||Target(folderLink)!=dir.FullName||!File.ReadAllText(web).Contains("https://example.org/a%20b"))throw new Exception("New shortcut");
        foreach(var badName in new[]{"..","CON","a/b","a:b"})try{ShortcutMaker.ValidateName(badName);throw new Exception("Invalid name");}catch(ArgumentException){}
        var shortcut=Path.Combine(dir.FullName,"Mój skrót.lnk");
        dynamic ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=ws.CreateShortcut(shortcut);
        link.TargetPath=example;link.Save();
        System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);
        System.Runtime.InteropServices.Marshal.FinalReleaseComObject(ws);
        if(Target(shortcut)!=example)throw new Exception("Shortcut target");
        var shortcutBitmap=global::Background.Sta(()=>Shell.Icon(shortcut) as BitmapSource).GetAwaiter().GetResult();
        if(shortcutBitmap==null)throw new Exception("Missing shortcut icon");
        var convertedIcon=new FormatConvertedBitmap(shortcutBitmap,PixelFormats.Pbgra32,null,0);
        var iconPixels=new int[convertedIcon.PixelWidth*convertedIcon.PixelHeight];
        convertedIcon.CopyPixels(iconPixels,convertedIcon.PixelWidth*4,0);
        if(!iconPixels.Any(pixel=>(pixel&0x00ffffff)!=0))throw new Exception("Black or empty shortcut icon");
        foreach(var path in new[]{example,shortcut,dir.FullName})System.Runtime.InteropServices.Marshal.FreeCoTaskMem(LocationId(path));
        var preview=LocationWindow(new Entry(shortcut,"Mój skrót","Programy"));
        var content=(StackPanel)((ScrollViewer)preview.Content).Content;
        if(!content.Children.OfType<TextBox>().Select(x=>x.Text).SequenceEqual(new[]{shortcut,example}))throw new Exception("Location preview");
        preview.Close();
        try{LocationId(example+".missing");throw new Exception("Missing file");}catch(IOException){}
        Undo();if(model.Links.Count!=0||model.Groups.Count!=0)throw new Exception("undo");
        var safety=new Layout();safety.Create("Prywatne");
        var first=Path.Combine(dir.FullName,"first.json");safety.Save(first);
        File.WriteAllText(first,"{}");
        if(Layout.Load(first,out var msg).Groups.Count!=1||msg==null)throw new Exception("Incomplete recovery");
        safety.Save(first);
        if(!Layout.Valid(first+".bak",out var restored)||restored.Groups.Count!=1)throw new Exception("Backup integrity");
        File.WriteAllText(first,"{\"Groups\":[],\"Links\":{},\"Version\":99}");
        if(!Layout.Load(first,out _).ReadOnly)throw new Exception("Future schema");
        safety.Rules[".txt"]="Inne";
        if(safety.Category(input with{Category="Foldery"})!="Foldery")throw new Exception("Folder rule");
        safety.Assign(example,"Prywatne");safety.Remember(new[]{input with{Id="1"}});safety.Remember(new[]{input with{Id="2"}});
        if(safety.Category(input with{Id="2"})!="Prywatne"||safety.Ids[example]!="2"||FileIdentity.Read(example)==null)throw new Exception("Identity");
        var m=new Layout();
        m.Create("Test",items[0],items[1]);m.Save(file);m=Layout.Parse(File.ReadAllText(file));
        if(m.Category(items[0])!="Test"||m.Category(items[1])!="Test")throw new Exception("group");
        m.Delete("Test");m.Save(file);
        if(m.Links.Count!=0||m.Category(items[0])!=items[0].Category)throw new Exception("delete");
        File.WriteAllText(file,"{");
        var recovered=Layout.Load(file,out var note);
        if(note==null||recovered.Category(items[0] with {Path="dom.lnk"})!="Test")throw new Exception("Recovery");
        recovered.Save(file);
        foreach(var bad in new[]{"{\"Groups\":null}","{\"Links\":null}","{\"Groups\":[\"Programy\"]}"}){
            try{Layout.Parse(bad);throw new Exception("Invalid JSON accepted");}catch(InvalidDataException){}
        }
        foreach(var name in new[]{"Password Manager.lnk","Knowledge Base.lnk","Cooperation.lnk"})if(Layout.Classify(name,false)!="Programy")throw new Exception("Classifier");
        if(Layout.Classify("Notatnik MD.lnk",false)!="Dokumenty"||Layout.Classify("Pracownia promptów.lnk",false)!="Narzędzia AI")throw new Exception("Polish names");
        search.Text="google";if(!stats.Text.StartsWith("Ikony  1 / 2"))throw new Exception("filter");search.Clear();
        root.UpdateLayout();
        if(args.Contains("--wallpaper")&&(!wallpaper.HasImage||root.Background is not DrawingBrush))throw new Exception("Wallpaper not loaded");
        if(args.Contains("--wallpaper")){
            var monitor=Forms.Screen.PrimaryScreen;
            var worker=global::Background.Sta(()=>{var w=new Wallpaper();w.Update(monitor,true);return w;}).GetAwaiter().GetResult();
            if(worker.Paint(root,true,monitor)==null)throw new Exception("Worker wallpaper");
        }
        if(args.Contains("--preview")){
        var before=items;var bg=root.Background;
        wallpaper=new Wallpaper();
        items=Enumerable.Range(1,18).Select(i=>new Entry("Test"+i+".txt","Przykład "+i,Layout.Categories[1+i%5])).ToList();
        Draw();root.Background=B("#122038");root.UpdateLayout();
        var bmp=new RenderTargetBitmap(1340,860,96,96,PixelFormats.Pbgra32);
        bmp.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(dir.FullName,"preview.png")))png.Save(f);root.Background=bg;items=before;Draw();}
        var check=new Layout();
        check.Create("A");check.Create("B");check.Rules[".txt"]="A";
        check.Stars.Add("A");check.Folded.Add("A");check.Second.Add("A");check.Rename("A","X");
        if(check.Category(items[1])!="X"||check.Sorted()[0]!="X"||!check.Second.Contains("X")||check.Groups[1]!="X")throw new Exception("rename");
        check.Delete("X");if(check.Rules.Count>0||check.Second.Count>0)throw new Exception("remove");
        selected.UnionWith(items.Select(e=>e.Path));NewGroup();
        if(model.Links.Count!=2)throw new Exception("selection");
        Undo();if(model.Groups.Count!=0)throw new Exception("multi undo");
        if(args.Contains("--attach")){
            if(args.Contains("--minimized"))WindowState=WindowState.Minimized;
            model.Dual=true;model.Second.Add("Dokumenty");
            Toggle();
            if(Forms.Screen.AllScreens.Length>1){
                if(other==null)throw new Exception("second screen");
                other.root.UpdateLayout();other.Draw();Draw();
                if(other.displayed.Count!=1||displayed.Count!=1)throw new Exception("dual grouping");
            }
            search.Text="google";
            search.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(search),0,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
            if(search.Text!="")throw new Exception("Esc");
            root.UpdateLayout();
            if(host==null||host.RootVisual!=root||root.ActualWidth<500||!root.IsVisible)throw new Exception("attach");
            // Symulacja restartu Eksploratora: okno-dziecko znika, panel ma się przypiąć ponownie.
            var lost=host;lost.Dispose();Tick();root.UpdateLayout();
            if(host==null||host==lost||host.RootVisual!=root||IsVisible)throw new Exception("repin");
            Detach();
            if(Content!=root||host!=null||other!=null||displayed.Count!=2)throw new Exception("detach");
        }
        storage=Path.Combine(dir.FullName,"profiles");data=ProfilePath(DefaultName);
        model=new Layout();model.Create("Praca",items[0]);model.Save(data);
        SwitchProfile("Dom",true);
        Change(m=>m.Opacity=85);
        if(Compare(new Layout(),model).Length<20)throw new Exception("Compare");
        SwitchProfile(DefaultName,false);
        if(model.Opacity!=74||history.Count!=0||future.Count!=0)throw new Exception("Profile isolation");
        SwitchProfile("Dom",false);
        if(model.Opacity!=85)throw new Exception("Profile reload");
        if(displayed.Count!=2)throw new Exception("Test data missing");
        model.PrivateGroups.Add("Praca");Presentation();
        if(displayed.Count!=1||displayed[0]!=items[1])throw new Exception("Visible group");
        search.Text="Google";
        if(displayed.Count!=0)throw new Exception("Privacy");
        Presentation();model=new();Draw();
        var orderTest=new Layout();
        var ordered=new[]{new SortRule("B.","Internet","Pliki"),new SortRule(".txt","Inne","Pliki")};
        SetRules(orderTest,ordered);
        if(orderTest.Category(items[1])!="Internet")throw new Exception("Rule order");
        SetRules(orderTest,ordered.Reverse());
        if(Layout.Parse(orderTest.Json()).Category(items[1])!="Inne")throw new Exception("Rule priority");
        if(Login.Matches(shortcut,example))throw new Exception("Wrong login link");
        var renameSession=new DesktopSession{Data=Path.Combine(dir.FullName,"rename","uklad.json")};
        renameSession.Model.Create("Test",items[0]);renameSession.Undo.Add(renameSession.Model.Json());
        renameSession.Rename(items[0].Path,"nowy.lnk");
        if(renameSession.Undo.Count!=1||!Layout.Parse(renameSession.Undo[0]).Links.ContainsKey("nowy.lnk"))throw new Exception("Rename history");
        var different=new Layout();
        different.Create("Stara",items[0] with{Id="1"});
        different.Create("Nowa",items[0] with{Id="2"});
        if(different.Category(items[0] with{Id="2"})!="Nowa")throw new Exception("Id override");
        reading=true;Refresh(true);reading=false;
        if(!refreshPending)throw new Exception("Pending F5");refreshPending=false;
        var locked=Path.Combine(dir.FullName,"locked.json");
        safety.Save(locked);
        using(var blocker=File.Open(locked,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
            if(!Layout.Load(locked,out _).ReadOnly)throw new Exception("Lock");
            try{safety.Save(locked);throw new Exception("Overwrite");}catch(IOException){}
        }
        if(!Layout.Valid(locked,out _))throw new Exception("Corrupt after lock");
        if(global::Background.Sta(()=>Shell.Icon(example)).GetAwaiter().GetResult()==null)throw new Exception("Worker icons");
        FeatureChecks(Directory.CreateTempSubdirectory("pp-feat-").FullName);
        items=new(){new("Dom.lnk","Google","Programy"),new("B.txt","B.txt","Dokumenty")};model=new();tiles.Clear();cards.Clear();Draw();
        var result="OK regressions, features, profiles, shortcuts, privacy, redo, selection, identity,  location, ungroup, clock, midnight, recovery, rules, selection, rename, undo, filter, classifier. "+stats.Text;
        if(args.Contains("--bench")){
            items=Enumerable.Range(1,71).Select(i=>new Entry("Mock"+i+".txt","Test "+i,"Dokumenty")).ToList();
            model=new();Draw();root.UpdateLayout();
            foreach(int n in new[]{0,20,50}){
                while(model.Groups.Count<n)model.Create("Set "+model.Groups.Count,items[model.Groups.Count]);
                var sw=Stopwatch.StartNew();
                for(int i=0;i<4;i++){Draw();root.UpdateLayout();}
                result+=$" | {n} groups: {sw.ElapsedMilliseconds/4} ms";
            }
        }
        var output=Path.Combine(dir.FullName,"result.txt");
        File.WriteAllText(output,result);
        using(var fileOut=new StreamWriter(new FileStream(File.Exists("result.txt")?Path.Combine(dir.FullName,"summary.txt"):"result.txt",FileMode.CreateNew)))fileOut.WriteLine(result+" | "+dir.FullName);
        Close();
    }
}
