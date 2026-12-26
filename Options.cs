using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

static class Login {
    public static string FileName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Pulpit Plus.lnk");
    public static bool Matches(string path,string executable){
        if(!File.Exists(path))return false;
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try{
                dynamic link=shell.CreateShortcut(path);
                try{return string.Equals((string)link.TargetPath,executable,StringComparison.OrdinalIgnoreCase)
                    &&string.Equals((string)link.Arguments,"--startup",StringComparison.Ordinal);}
                finally{Marshal.FinalReleaseComObject(link);}
            }finally{Marshal.FinalReleaseComObject(shell);}
        }catch{return false;}
    }
    public static bool Enabled=>Matches(FileName,Environment.ProcessPath);
    public static void Set(bool enable){
        if(File.Exists(FileName)&&!Enabled)throw new IOException("Skrót Autostartu należy do innej kopii programu. Nie zmieniono go.");
        if(!enable){
            if(Enabled)File.Move(FileName,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pulpit Plus-disabled-"+Guid.NewGuid()+".lnk"),false);
            return;
        }
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(FileName);
        try{
            link.TargetPath=Environment.ProcessPath;
            link.Arguments="--startup";
            link.WorkingDirectory=AppContext.BaseDirectory;
            link.Description="Pulpit Plus — uruchom i przypnij po zalogowaniu";
            link.Save();
        }finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
        if(!Enabled)throw new IOException("Nie udało się dodać skrótu do Autostartu.");
    }
}
partial class Board {
    void AutoPin(){
        int tries=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        timer.Tick+=(_,_)=>{
            if(host!=null||!IsLoaded){timer.Stop();return;}
            if(++tries<15&&!Shell.Ready())return;
            timer.Stop();Toggle();
        };
        timer.Start();
    }
    void Options(Button button){
        var menu=new ContextMenu();
        if(presenting){
            Option(menu,"Zakończ prezentację",Presentation);
            menu.PlacementTarget=button;menu.IsOpen=true;return;
        }
        menu.Items.Add(Profiles());
        Option(menu,model.PrivateGroups.Count==0?"Prezentacja • ukryj wszystkie grupy":"Prezentacja • ukryj prywatne grupy",Presentation);
        Option(menu,"Nowy skrót…",()=>ShortcutDialog());
        Option(menu,Login.Enabled?"✓  Autostart Windows — wyłącz":"Autostart Windows — włącz",()=>{
            try{Login.Set(!Login.Enabled);}catch(Exception e){Error(e);}
        });
        Option(menu,model.Dual?"✓  Drugi monitor — wyłącz":"Drugi monitor — włącz",()=>{
            Change(m=>m.Dual=!m.Dual);
            if(model.Dual&&Forms.Screen.AllScreens.Length<2)MessageBox.Show("Drugi panel pojawi się po podłączeniu monitora.",Title);
        });
        var opacity=new MenuItem{Header="Krycie grup  "+model.Opacity+"%"};
        foreach(int value in new[]{35,50,65,74,85,95,100})Option(opacity,value+"%",()=>Change(m=>m.Opacity=value));
        menu.Items.Add(opacity);
        Option(menu,"Rozwiń wszystkie grupy",()=>Change(m=>m.Folded.Clear()));
        menu.Items.Add(new Separator());
        Option(menu,"Reguły sortowania…",EditRules);
        var copies=new MenuItem{Header="Przywróć układ z kopii"};
        try{
            foreach(var path in Layout.Copies(data)){
                var label=File.GetLastWriteTime(path).ToString("dd.MM.yyyy HH:mm:ss")+(path.EndsWith(".bak")?"  •  poprzedni zapis":"");
                Option(copies,label,()=>{
                    if(!Layout.Valid(path,out var saved)){MessageBox.Show("Nieprawidłowa kopia.",Title);return;}
                    CompareCopy(saved,label);
                });
            }
        }catch(Exception e){Error(e);}
        copies.IsEnabled=copies.Items.Count>0;menu.Items.Add(copies);
        Option(menu,"Sprawdź skróty…",Review);
        var missing=model.Links.Keys.Concat(model.Ungrouped).Where(k=>!items.Any(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Path,k)&&!model.Replaced(x))).ToList();
        if(missing.Count>0){
            var submenu=new MenuItem{Header="Napraw powiązania ("+missing.Count+")"};
            foreach(var path in missing)Option(submenu,path,()=>Repair(path));
            menu.Items.Add(submenu);
        }
        menu.PlacementTarget=button;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
    }
    bool Confirm(string message)=>MessageBox.Show(message,Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No,MessageBoxOptions.DefaultDesktopOnly)==MessageBoxResult.Yes;
    static string Target(string path){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try{
            dynamic link=shell.CreateShortcut(path);
            try{return link.TargetPath;}finally{Marshal.FinalReleaseComObject(link);}
        }finally{Marshal.FinalReleaseComObject(shell);}
    }
    async void Review(){
        var inputs=items.Where(x=>x.Path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)&&x.Category!="Foldery").ToList();
        var report=await System.Threading.Tasks.Task.Run(()=>{
            var result=new List<string>();
            foreach(var e in inputs){
                try{
                    string t=Target(e.Path);
                    if(string.IsNullOrWhiteSpace(t)||!Path.IsPathFullyQualified(t)||t.StartsWith(@"\\"))
                        result.Add(e.Name+" — cel specjalny lub sieciowy, sprawdź ręcznie");
                    else if(!File.Exists(t)&&!Directory.Exists(t))result.Add(e.Name+" — cel niedostępny: "+t);
                }catch{result.Add(e.Name+" — nie można odczytać");}
            }
            return result;
        });
        var display=new Window{Title="Skróty .lnk • sprawdzono "+inputs.Count+" • do sprawdzenia "+report.Count,Width=680,Height=430,Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        display.Content=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(18),FontSize=15,
            Text=report.Count==0?"Nie znaleziono niedostępnych celów.":string.Join("\n\n",report)};
        display.ShowDialog();
    }
    static void Flip(List<string> list,string value){if(!list.Remove(value))list.Add(value);}
    void GroupMenu(Button button,string g){
        var menu=new ContextMenu();
        Option(menu,model.PrivateGroups.Contains(g)?"Pokaż podczas prezentacji":"Ukryj podczas prezentacji",()=>Change(m=>Flip(m.PrivateGroups,g)));
        Option(menu,model.Stars.Contains(g)?"Odepnij z góry":"Przypnij na górze",()=>Change(m=>Flip(m.Stars,g)));
        void Move(int step)=>Change(m=>{
            var order=m.Sorted();int i=order.IndexOf(g);
            int j=i+step;
            while(j>=0&&j<order.Count&&!VisibleGroup(order[j]))j+=step;
            if(j>=0&&j<order.Count&&m.Stars.Contains(order[j])==m.Stars.Contains(g)){
                (order[i],order[j])=(order[j],order[i]);m.Order=order;
            }
        });
        Option(menu,"Przesuń wcześniej",()=>Move(-1));Option(menu,"Przesuń później",()=>Move(1));
        Option(menu,model.Second.Contains(g)?"Na główny monitor":"Na drugi monitor",()=>Change(m=>{Flip(m.Second,g);if(m.Second.Contains(g))m.Dual=true;}));
        if(model.Groups.Contains(g)){
            Option(menu,"Nowy skrót w grupie…",()=>ShortcutDialog(g));
            Option(menu,"Zmień nazwę",()=>Rename(g));Option(menu,"Usuń grupę",()=>Delete(g));
        }
        menu.PlacementTarget=button;menu.IsOpen=true;
    }
    bool VisibleGroup(string g)=>OnThisScreen(g)&&(model.Groups.Contains(g)||items.Any(x=>model.Category(x)==g));
}
