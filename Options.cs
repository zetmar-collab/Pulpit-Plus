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
    public static bool Enabled=>File.Exists(FileName);
    public static void Set(bool enable){
        if(!enable){
            if(Enabled)File.Move(FileName,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pulpit Plus-disabled.lnk"),true);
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
        var rules=new MenuItem{Header="Reguły sortowania"};
        foreach(var g in model.Sorted().Where(x=>x!=Layout.Loose))Option(rules,"Dodaj regułę do „"+g+"”…",()=>{
            var key=Ask("Fragment nazwy lub rozszerzenie, np. .pdf","");
            if(string.IsNullOrWhiteSpace(key))return;
            Change(m=>m.Rules[key]=g);
        });
        if(model.Rules.Count>0)rules.Items.Add(new Separator());
        foreach(var pair in model.Rules)Option(rules,"Usuń: "+pair.Key+" → "+pair.Value,()=>Change(m=>m.Rules.Remove(pair.Key)));
        menu.Items.Add(rules);
        var copies=new MenuItem{Header="Przywróć układ z kopii"};
        try{
            foreach(var path in Layout.Copies(data)){
                var label=File.GetLastWriteTime(path).ToString("dd.MM.yyyy HH:mm:ss")+(path.EndsWith(".bak")?"  •  poprzedni zapis":"");
                Option(copies,label,()=>{
                    if(!Layout.Valid(path,out var saved)){MessageBox.Show("Nieprawidłowa kopia.",Title);return;}
                    if(Confirm("Przywrócić układ z "+label+"?\nGrupy własne: "+string.Join(", ",saved.Groups)+"\nPrzypisania: "+saved.Links.Count))Apply(saved);
                });
            }
        }catch(Exception e){Error(e);}
        copies.IsEnabled=copies.Items.Count>0;menu.Items.Add(copies);
        Option(menu,"Sprawdź skróty…",Review);
        var missing=model.Links.Keys.Concat(model.Ungrouped).Where(k=>!items.Any(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Path,k))).ToList();
        if(missing.Count>0){
            var submenu=new MenuItem{Header="Nieobecne ikony ("+missing.Count+")"};
            foreach(var path in missing)Option(submenu,"Zapomnij przypisanie: "+path,()=>Change(m=>m.Automatic(path)));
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
            Option(menu,"Zmień nazwę",()=>Rename(g));Option(menu,"Usuń grupę",()=>Delete(g));
        }
        menu.PlacementTarget=button;menu.IsOpen=true;
    }
    bool VisibleGroup(string g)=>OnThisScreen(g)&&(model.Groups.Contains(g)||items.Any(x=>model.Category(x)==g));
}
