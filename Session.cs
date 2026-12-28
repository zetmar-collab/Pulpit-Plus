using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

sealed class DesktopSession {
    public string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pulpit Plus","uklad.json");
    public Layout Model=new();
    public List<Entry> Items=new();
    public List<string> Undo=new(),Redo=new();
    public bool Presenting=false;
    public void Persist(Layout next){
        if(Model.ReadOnly)throw new IOException("Zapis jest zablokowany. Sprawdź dostęp do układu.");
        next.Adopt(Items);
        next.Save(Data);
    }
    public void Rename(string from,string to){
        // Zapis w stylu Office: plik na chwilę dostaje nazwę tymczasową, a potem stara nazwa wraca.
        if(!from.Equals(to,StringComparison.OrdinalIgnoreCase)&&(Layout.Temporary(to)||File.Exists(from)||Directory.Exists(from)))return;
        var next=Layout.Parse(Model.Json());
        var id=FileIdentity.Read(to);
        bool Update(Layout m){
            if(!m.Bound(from))return false;
            if(id!=null&&m.Ids.TryGetValue(from,out var old)&&old!=id)return false;
            if(!m.Rebind(from,to,id))throw new IOException("Kolizja przypisań. Użyj opcji Napraw powiązania.");
            return true;
        }
        string Rewrite(string json){
            var m=Layout.Parse(json);
            // Kolizja w starym stanie historii nie może blokować bieżącej zmiany.
            try{return Update(m)?m.Json():json;}catch(IOException){return json;}
        }
        var undo=Undo.Select(Rewrite).ToList();
        var redo=Redo.Select(Rewrite).ToList();
        if(Update(next)){Persist(next);Model=next;}
        Undo=undo;Redo=redo;
    }
}
partial class Board {
    DesktopSession session;
    string data {get=>session.Data;set=>session.Data=value;}
    Layout model {get=>session.Model;set=>session.Model=value;}
    List<Entry> items {get=>session.Items;set=>session.Items=value;}
    List<string> history=>session.Undo;
    List<string> future=>session.Redo;
    bool presenting=>session.Presenting;
    Button redo,selectionButton,createButton,shortcutButton,settingsButton;
    string summary="";
    bool refreshPending;
    void Navigate(List<string> source,List<string> destination){
        if(source.Count==0||presenting)return;
        try{
            var next=Layout.Parse(source[^1]);
            session.Persist(next);
            destination.Add(model.Json());source.RemoveAt(source.Count-1);model=next;Changed();
        }catch(Exception e){Error(e);}
    }
    void Undo()=>Navigate(history,future);
    void Redo()=>Navigate(future,history);
    bool Match(Entry item)=>filter.Length==0||item.Name.Contains(filter,StringComparison.CurrentCultureIgnoreCase)||
        model.Category(item).Contains(filter,StringComparison.CurrentCultureIgnoreCase);
    void SelectionChanged(){
        selected.IntersectWith(displayed.Where(Match).Select(e=>e.Path));
        foreach(var e in displayed)if(tiles.TryGetValue(e,out var tile))
            tile.BorderBrush=selected.Contains(e.Path)?B(mint):System.Windows.Media.Brushes.Transparent;
        stats.Text=summary;
        selectionButton.Visibility=selected.Count>0?Visibility.Visible:Visibility.Collapsed;
        selectionButton.Content="Wybrano "+selected.Count+"  ›";
    }
    void PreviewSelection(){
        var snapshot=Chosen();
        if(snapshot.Length==0)return;
        var panel=new StackPanel{Margin=new Thickness(20)};
        panel.Children.Add(Label("Wybrane ikony • "+snapshot.Length,19,mint,true));
        var list=new ListBox{Height=285,Margin=new Thickness(0,14,0,14)};
        var rows=snapshot.Select(x=>new CheckBox{Content=x.Name+"   ·   "+model.Category(x),IsChecked=true,ToolTip=x.Path,Margin=new Thickness(5)}).ToList();
        list.ItemsSource=rows;panel.Children.Add(list);
        var win=Dialog("Podgląd zaznaczenia",panel,560);
        var actions=new WrapPanel();
        actions.Children.Add(Btn("Wyczyść",()=>rows.ForEach(r=>r.IsChecked=false)));
        actions.Children.Add(Btn("Zastosuj wybór",()=>{
            selected.Clear();
            for(int i=0;i<rows.Count;i++)if(rows[i].IsChecked==true)selected.Add(snapshot[i].Path);
            SelectionChanged();win.Close();
        },true));
        panel.Children.Add(actions);win.ShowDialog();
    }
    Window Dialog(string name,FrameworkElement panel,double width=540){
        var w=new Window{Title=name,Width=Math.Min(width,SystemParameters.WorkArea.Width),SizeToContent=SizeToContent.Height,
            MaxHeight=SystemParameters.WorkArea.Height*.94,WindowStartupLocation=host==null?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen,
            Background=B("#102037"),Topmost=host!=null,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        if(host==null)w.Owner=this;
        return w;
    }
}
