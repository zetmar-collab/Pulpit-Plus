using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

partial class Board {
    static bool IsLink(Entry item)=>item.Category!="Foldery" && item.Path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase);

    void FillIconMenu(ContextMenu menu,Entry entry){
        Option(menu,"Otwórz",()=>Open(entry));
        Option(menu,"Podgląd lokalizacji…",()=>LocationWindow(entry).ShowDialog());
        Option(menu,IsLink(entry)?"Pokaż skrót w Eksploratorze":"Pokaż w Eksploratorze",()=>Reveal(entry.Path));
        if(IsLink(entry))Option(menu,"Pokaż cel skrótu w Eksploratorze",()=>{
            try{Reveal(Target(entry.Path));}catch(Exception e){Error(e);}
        });
        menu.Items.Add(new Separator());
        if(presenting)return;
        if(!IsLink(entry))Option(menu,"Utwórz skrót do tego elementu…",()=>ShortcutDialog(null,entry.Path));
        Option(menu,"Zmień nazwę pliku…",()=>RenameItem(entry));
        Option(menu,"Usuń do Kosza…",()=>RecycleItem(entry));
        Option(menu,"Właściwości",()=>Properties(entry));
        // Elementy z grupy-folderu należą do folderu, nie do układu.
        if(entry.Source!=null)return;
        menu.Items.Add(new Separator());
        var chosen=Chosen(entry).Where(x=>x.Source==null).ToArray();
        var grouped=chosen.Where(x=>model.Category(x)!=Layout.Loose).ToArray();
        if(grouped.Length>0){
            Option(menu,grouped.Length==1?"Usuń z grupy":$"Usuń z grup ({grouped.Length})",()=>{
                Change(m=>m.RemoveFromGroup(grouped));
                var board=primary??this;
                var dest=board.other!=null&&model.Second.Contains(Layout.Loose)?board.other:board;
                dest.search.Clear();
                dest.loosePanel?.BringIntoView();
            });
            ((MenuItem)menu.Items[menu.Items.Count-1]).ToolTip="Przenieś do „Bez grupy”. Pliki pozostaną na dysku.";
        }
        if(chosen.Any(x=>model.Links.ContainsKey(x.Path)||model.Ungrouped.Contains(x.Path)))
            Option(menu,"Przywróć kategorię automatyczną",()=>Change(m=>{foreach(var x in chosen)m.Automatic(x.Path);}));
        Option(menu,"Utwórz nową grupę…",()=>NewGroup(chosen));
        foreach(var g in model.Groups.Where(g=>!model.Folders.ContainsKey(g)))Option(menu,"Przenieś do „"+g+"”",()=>MoveIcons(chosen,g));
    }

    Border loosePanel;
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHParseDisplayName(string name,IntPtr context,out IntPtr id,uint flags,IntPtr attributes);
    [DllImport("shell32.dll",ExactSpelling=true)]
    static extern int SHOpenFolderAndSelectItems(IntPtr folder,uint count,IntPtr children,uint flags);

    static IntPtr LocationId(string path){
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||(!File.Exists(path)&&!Directory.Exists(path)))
            throw new IOException("Nie można odnaleźć pliku lub folderu. Cel może być niedostępny albo nie mieć ścieżki na dysku.");
        Marshal.ThrowExceptionForHR(SHParseDisplayName(path,IntPtr.Zero,out var id,0,IntPtr.Zero));
        if(id==IntPtr.Zero)throw new IOException("Eksplorator nie rozpoznał tej lokalizacji.");
        return id;
    }
    static async void Reveal(string path){
        try{
            await global::Background.Sta(()=>{
            var id=LocationId(path);
            try{Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(id,0,IntPtr.Zero,0));}
            finally{Marshal.FreeCoTaskMem(id);}
            return true;});
        }catch(Exception e){Error(e);}
    }
    Window LocationWindow(Entry entry){
        var dialog=new Window{Title="Lokalizacja • "+entry.Name,Width=610,SizeToContent=SizeToContent.Height,
            MinWidth=420,MaxHeight=SystemParameters.WorkArea.Height,Background=B("#102037"),
            WindowStartupLocation=host==null?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen};
        if(host==null)dialog.Owner=this;
        var panel=new StackPanel{Margin=new Thickness(22)};
        void Section(string title,string path){
            panel.Children.Add(Label(title,17,mint,true));
            if(string.IsNullOrWhiteSpace(path)){
                panel.Children.Add(Label("Ten skrót nie udostępnia ścieżki do pliku.",14));
                return;
            }
            panel.Children.Add(new TextBox{Text=path,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=15,
                Foreground=B(white),Background=B("#1D344B"),BorderThickness=new Thickness(0),
                Padding=new Thickness(10),Margin=new Thickness(0,8,0,10)});
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-4,0,0,18)};
            row.Children.Add(Btn("Pokaż w Eksploratorze",()=>Reveal(path),true));
            row.Children.Add(Btn("Kopiuj ścieżkę",()=>{try{Clipboard.SetText(path);}catch(Exception e){Error(e);}}));
            panel.Children.Add(row);
        }
        Section(IsLink(entry)?"Plik skrótu":entry.Category=="Foldery"?"Folder":"Plik",entry.Path);
        if(IsLink(entry)){
            string targetPath=null;
            try{targetPath=Target(entry.Path);}catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
            Section("Cel skrótu",targetPath);
        }
        var close=Btn("Zamknij",dialog.Close);close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;
        panel.Children.Add(close);
        dialog.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        return dialog;
    }
}
