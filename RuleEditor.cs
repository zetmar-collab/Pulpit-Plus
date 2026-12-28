using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

partial class Board {
    record SortRule(string Key,string Group,string Kind){
        public override string ToString()=>$"{Key}   →   {Group}   ·   {Kind}";
    }
    static void SetRules(Layout layout,IEnumerable<SortRule> rules){
        layout.Rules=new(StringComparer.OrdinalIgnoreCase);
        layout.Kinds=new(StringComparer.OrdinalIgnoreCase);
        foreach(var r in rules){
            layout.Rules.Add(r.Key,r.Group);
            layout.Kinds.Add(r.Key,r.Kind);
        }
    }
    void EditRules(){
        var original=model.Json();
        var draft=Layout.Parse(original);
        var rules=model.Rules.Select(x=>new SortRule(x.Key,x.Value,model.Kinds.GetValueOrDefault(x.Key,"Wszystkie"))).ToList();
        var panel=new StackPanel{Margin=new Thickness(22)};
        var w=Dialog("Reguły sortowania",panel,730);
        panel.Children.Add(Label("Kolejność reguł",19,mint,true));
        panel.Children.Add(Label("Pierwsze dopasowanie wygrywa. Ręczne przypisania mają pierwszeństwo.",14));
        var list=new ListBox{Height=115,Margin=new Thickness(0,12,0,10),FontSize=15};
        panel.Children.Add(list);
        var row=new WrapPanel();
        var key=Field();key.MaxLength=90;key.Width=215;
        var kind=Choice(new[]{"Wszystkie","Pliki","Foldery"});kind.Width=120;
        var group=Choice(model.Sorted().Where(x=>x!=Layout.Loose&&!model.Folders.ContainsKey(x)).ToArray());group.Width=225;
        panel.Children.Add(Label("Fragment nazwy lub rozszerzenie (np. .pdf)     •     Typ elementu     •     Grupa"));
        foreach(var field in new Control[]{key,kind,group}){field.Margin=new Thickness(0,8,10,10);row.Children.Add(field);}
        panel.Children.Add(row);
        var actions=new WrapPanel{Margin=new Thickness(-4,0,0,15)};
        panel.Children.Add(actions);
        var caption=Label("",16,mint,true);
        panel.Children.Add(caption);
        var preview=new ListBox{Height=144,Margin=new Thickness(0,8,0,15),FontSize=14};panel.Children.Add(preview);
        void Render(int i){
            SetRules(draft,rules);
            list.ItemsSource=rules.ToArray();list.SelectedIndex=i;
            if(i>=0)list.ScrollIntoView(list.SelectedItem);
            int count=0;var rows=new List<string>();
            foreach(var e in items){
                var old=model.Category(e);var next=draft.Category(e);
                if(next!=old)count++;
                string match=e.Source!=null?"z folderu":draft.Bound(e.Path)?"ręcznie":draft.RuleFor(e)??"automatycznie";
                rows.Add((next!=old?"●  ":"    ")+e.Name+"    ·    "+(next==old?old:old+" → "+next)+"    ·    "+match);
            }
            caption.Text=$"Podgląd zmian   •   {count} z {items.Count} ikon zmieni grupę";
            preview.ItemsSource=rows.OrderByDescending(x=>x.StartsWith("●")).ToList();
        }
        list.SelectionChanged+=(_,_)=>{
            if(list.SelectedItem is SortRule r){key.Text=r.Key;kind.SelectedItem=r.Kind;group.SelectedItem=r.Group;}
        };
        void Put(bool replace){
            string value=key.Text.Trim();
            int i=replace?list.SelectedIndex:rules.Count;
            if(i<0||value.Length==0||value=="."||value.StartsWith(".")&&kind.SelectedIndex==2){
                MessageBox.Show(w,"Wybierz pozycję i wpisz poprawny warunek. Rozszerzenia dotyczą plików.");return;
            }
            if(rules.Where((_,n)=>n!=i).Any(r=>r.Key.Equals(value,StringComparison.OrdinalIgnoreCase))){
                MessageBox.Show(w,"Taki warunek już istnieje. Zaznacz go i użyj „Zmień”.");return;
            }
            var item=new SortRule(value,(string)group.SelectedItem,(string)kind.SelectedItem);
            if(replace)rules[i]=item;else rules.Add(item);
            Render(i);
        }
        void Shift(int direction){
            int i=list.SelectedIndex,j=i+direction;
            if(i<0||j<0||j>=rules.Count)return;
            (rules[i],rules[j])=(rules[j],rules[i]);Render(j);
        }
        actions.Children.Add(Btn("Dodaj",()=>Put(false)));
        actions.Children.Add(Btn("Zmień",()=>Put(true)));
        actions.Children.Add(Btn("↑ Wyżej",()=>Shift(-1)));
        actions.Children.Add(Btn("↓ Niżej",()=>Shift(1)));
        actions.Children.Add(Btn("Usuń",()=>{
            int i=list.SelectedIndex;if(i<0)return;rules.RemoveAt(i);Render(Math.Min(i,rules.Count-1));
        }));
        var footer=new WrapPanel();
        footer.Children.Add(Btn("Anuluj",w.Close));
        footer.Children.Add(Btn("Zapisz listę reguł",()=>{
            if(original!=model.Json()){MessageBox.Show(w,"Układ uległ zmianie. Otwórz edytor ponownie.");w.Close();return;}
            w.Close();Change(m=>SetRules(m,rules));
        },true));
        panel.Children.Add(footer);Render(-1);w.ShowDialog();
    }
}
