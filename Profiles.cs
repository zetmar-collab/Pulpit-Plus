using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

partial class Board {
    const string DefaultName="Domyślny";
    string storage;
    string ProfileName=>StringComparer.OrdinalIgnoreCase.Equals(Path.GetDirectoryName(data),storage)?DefaultName:Path.GetFileName(Path.GetDirectoryName(data));
    string ProfilePath(string name){
        ShortcutMaker.ValidateName(name);
        return Path.Combine(name.Equals(DefaultName,StringComparison.OrdinalIgnoreCase)?storage:Path.Combine(storage,"Profile",name),"uklad.json");
    }
    void LoadProfile(){
        storage=Path.GetDirectoryName(data);
        var pointer=Path.Combine(storage,"aktywny.txt");
        string note=null;
        if(File.Exists(pointer))try{
            var path=ProfilePath(File.ReadAllText(pointer));
            if(File.Exists(path)||Layout.Copies(path).Any())data=path;
            else note="Nie znaleziono aktywnego profilu. Wczytano profil domyślny.";
        }catch(Exception){note="Nie można odczytać wyboru profilu.";}
        model=Layout.Load(data,out var warning);
        if(warning!=null||note!=null)Loaded+=(_,_)=>MessageBox.Show(warning??note,Title);
    }
    void SwitchProfile(string name,bool create){
        if(secondary){primary.SwitchProfile(name,create);return;}
        string path=ProfilePath(name);
        if(create){
            if(File.Exists(path)||Directory.Exists(Path.GetDirectoryName(path))||name.Equals(DefaultName,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Taki profil już istnieje.");
            Layout.Parse(model.Json()).Save(path);
        }else if(!File.Exists(path)&&!Layout.Copies(path).Any()&&name!=DefaultName)throw new IOException("Brak zapisów profilu.");
        var next=Layout.Load(path,out var warning);
        if(next.ReadOnly)throw new IOException(warning);
        if(!File.Exists(data)&&!model.ReadOnly)model.Save(data);
        WritePointer(name);
        data=path;model=next;model.Remember(items);
        history.Clear();future.Clear();session.Presenting=false;
        other?.search.Clear();Changed();Refresh(true);
        if(warning!=null)MessageBox.Show(warning,Title);
    }
    void RenameProfile(string name){
        if(secondary){primary.RenameProfile(name);return;}
        if(ProfileName==DefaultName)throw new IOException("Profilu domyślnego nie można zmienić.");
        var target=Path.GetDirectoryName(ProfilePath(name));
        if(name.Equals(DefaultName,StringComparison.OrdinalIgnoreCase)||Directory.Exists(target))throw new IOException("Taki profil już istnieje.");
        Directory.Move(Path.GetDirectoryName(data),target);
        data=Path.Combine(target,"uklad.json");
        WritePointer(name);
    }
    void DeleteProfile(Action<string> discard){
        if(secondary){primary.DeleteProfile(discard);return;}
        if(ProfileName==DefaultName)throw new IOException("Profilu domyślnego nie można usunąć.");
        var folder=Path.GetDirectoryName(data);
        SwitchProfile(DefaultName,false);
        discard(folder);
    }
    void WritePointer(string name){
        Directory.CreateDirectory(storage);
        string pointer=Path.Combine(storage,"aktywny.txt");
        File.WriteAllText(pointer+".tmp",name);
        File.Move(pointer+".tmp",pointer,true);
    }
    MenuItem Profiles(){
        var menu=new MenuItem{Header="Profil • "+ProfileName};
        var dir=Path.Combine(storage,"Profile");
        var names=new List<string>{DefaultName};
        try{
            if(Directory.Exists(dir))names.AddRange(Directory.GetDirectories(dir).Select(Path.GetFileName).OrderBy(n=>n));
        }catch(Exception ex){Error(ex);}
        foreach(var name in names)Option(menu,(name==ProfileName?"✓  ":"")+name,()=>{
            if(name==ProfileName)return;
            try{SwitchProfile(name,false);}catch(Exception e){Error(e);}
        });
        menu.Items.Add(new Separator());
        Option(menu,"Nowy profil z bieżącego układu…",()=>{
            var n=Ask("Nazwa profilu","");
            if(n!=null)try{SwitchProfile(n,true);}catch(Exception e){Error(e);}
        });
        if(ProfileName!=DefaultName){
            Option(menu,"Zmień nazwę profilu…",()=>{
                var n=Ask("Nazwa profilu",ProfileName);
                if(n!=null&&n!=ProfileName)try{RenameProfile(n);}catch(Exception e){Error(e);}
            });
            Option(menu,"Usuń profil…",()=>{
                if(!Confirm("Usunąć profil „"+ProfileName+"”?\nJego układ i kopie trafią do Kosza. Ikony pulpitu pozostaną."))return;
                try{DeleteProfile(FileOps.Recycle);}catch(Exception e){Error(e);}
            });
        }
        return menu;
    }
    void Presentation(){
        session.Presenting=!presenting;
        var owner=primary??this;
        foreach(var b in new[]{owner,owner.other}){
            if(b==null)continue;
            b.search.Clear();b.selected.Clear();b.tiles.Clear();b.Draw();
        }
    }
    static string Compare(Layout current,Layout backup){
        var rows=new List<string>();
        void ListDiff(string title,IEnumerable<string> a,IEnumerable<string> b){
            rows.AddRange(a.Except(b).Select(x=>"−  "+title+"   "+x));
            rows.AddRange(b.Except(a).Select(x=>"+  "+title+"   "+x));
        }
        ListDiff("Grupa",current.Groups,backup.Groups);
        ListDiff("Przypisanie",current.Links.Select(p=>p.Key+" → "+p.Value),backup.Links.Select(p=>p.Key+" → "+p.Value));
        ListDiff("Bez grupy",current.Ungrouped,backup.Ungrouped);
        static IEnumerable<string> Rules(Layout m)=>m.Rules.Select((p,i)=>$"{i+1}. {p.Key} ({m.Kinds.GetValueOrDefault(p.Key,"Wszystkie")}) → {p.Value}");
        ListDiff("Reguła",Rules(current),Rules(backup));
        ListDiff("Drugi ekran",current.Second,backup.Second);
        ListDiff("Prywatne",current.PrivateGroups,backup.PrivateGroups);
        ListDiff("Ulubione",current.Stars,backup.Stars);
        ListDiff("Zwinięte",current.Folded,backup.Folded);
        if(current.Opacity!=backup.Opacity)rows.Add($"Krycie {current.Opacity}% → {backup.Opacity}%");
        if(current.Dual!=backup.Dual)rows.Add(backup.Dual?"Włączenie drugiego ekranu":"Wyłączenie drugiego ekranu");
        ListDiff("Grupa z folderu",current.Folders.Select(p=>p.Key+" → "+p.Value),backup.Folders.Select(p=>p.Key+" → "+p.Value));
        if(current.IconSize!=backup.IconSize)rows.Add($"Rozmiar ikon {current.IconSize} → {backup.IconSize}");
        if(current.Light!=backup.Light)rows.Add(backup.Light?"Włączenie jasnego motywu":"Wyłączenie jasnego motywu");
        if(!current.Sorted().SequenceEqual(backup.Sorted()))rows.Add("Kolejność po przywróceniu\n"+string.Join(" • ",backup.Sorted()));
        if(!current.Ids.OrderBy(x=>x.Key).SequenceEqual(backup.Ids.OrderBy(x=>x.Key)))rows.Add("Różne identyfikatory przypisanych plików");
        return rows.Count==0?"Brak różnic w układzie.":string.Join("\n",rows);
    }
    void CompareCopy(Layout saved,string label){
        var panel=new StackPanel{Margin=new Thickness(22)};
        var dialog=Dialog("Porównaj kopię • "+label,panel,730);
        panel.Children.Add(Label("Zmiany po przywróceniu",20,mint,true));
        panel.Children.Add(Label("−  zniknie z układu      +  pojawi się w układzie      •     Pliki pozostaną na dysku.",14));
        var previous=model.Json();
        panel.Children.Add(new TextBox{IsReadOnly=true,Text=Compare(model,saved),TextWrapping=TextWrapping.Wrap,
            Height=320,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=14,Padding=new Thickness(10),Margin=new Thickness(0,14,0,14)});
        var row=new WrapPanel();
        row.Children.Add(Btn("Anuluj",dialog.Close));
        row.Children.Add(Btn("Przywróć układ",()=>{
            if(previous!=model.Json()){MessageBox.Show("Układ uległ zmianie. Porównaj ponownie.");dialog.Close();return;}
            dialog.Close();Apply(saved);
        },true));
        panel.Children.Add(row);dialog.ShowDialog();
    }
    void Repair(string from){
        var panel=new StackPanel{Margin=new Thickness(20)};
        var w=Dialog("Napraw powiązanie",panel,650);
        panel.Children.Add(Label("Dotychczasowe przypisanie",18,mint,true));
        panel.Children.Add(new TextBox{Text=from+" → "+model.Links.GetValueOrDefault(from,Layout.Loose),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,12)});
        panel.Children.Add(Label("Wybierz ikonę z pulpitu, która ma przejąć przypisanie."));
        var ordered=items.OrderByDescending(e=>e.Id!=null&&model.Ids.GetValueOrDefault(from)==e.Id).ThenBy(x=>x.Name).ToList();
        var list=new ListBox{Height=265,ItemsSource=ordered.Select(x=>x.Path).ToArray(),Margin=new Thickness(0,10,0,10)};
        panel.Children.Add(list);
        var row=new WrapPanel();
        row.Children.Add(Btn("Anuluj",w.Close));
        row.Children.Add(Btn("Zapomnij przypisanie",()=>{w.Close();Change(m=>m.Automatic(from));}));
        row.Children.Add(Btn("Połącz",()=>{
            if(list.SelectedIndex<0)return;
            var target=ordered[list.SelectedIndex];
            if(model.Bound(target.Path)&&!Confirm("Zastąpić poprzednie przypisanie wybranej ikony?"))return;
            w.Close();Change(m=>{if(!m.Rebind(from,target.Path,target.Id,true))throw new IOException("Wpis zmienił się. Ponów wybór.");});
        },true));
        panel.Children.Add(row);w.ShowDialog();
    }
}
