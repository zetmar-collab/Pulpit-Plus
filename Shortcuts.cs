using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

static class ShortcutMaker {
    public static bool Web(string input,out Uri url)=>Uri.TryCreate(input,UriKind.Absolute,out url)&&
        (url.Scheme=="http"||url.Scheme=="https")&&url.Host.Length>0;
    public static void ValidateName(string name){
        if(string.IsNullOrWhiteSpace(name)||name.Length>100||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
            name.EndsWith(".")||name.Trim()!=name||System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9]) *(?:\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new ArgumentException("Podaj poprawną nazwę Windows bez końcowej kropki i znaków specjalnych.");
    }
    public static string Create(string folder,string target,string name){
        ValidateName(name);
        if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Folder pulpitu jest niedostępny.");
        bool web=Web(target,out var url);
        bool dir=!web&&Directory.Exists(target);
        if(!web&&(!Path.IsPathFullyQualified(target)||(!dir&&!File.Exists(target))))
            throw new ArgumentException("Wybierz istniejący plik, folder lub adres https:// lub http://.");
        string ext=web?".url":".lnk";
        string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+ext);
        try{
            if(web){
                // Plik .url jest w ASCII, więc domena z polskimi znakami musi być w punycode.
                if(url.HostNameType==UriHostNameType.Dns&&url.Host!=url.IdnHost)url=new UriBuilder(url){Host=url.IdnHost}.Uri;
                File.WriteAllText(temp,"[InternetShortcut]\r\nURL="+url.AbsoluteUri+"\r\n",Encoding.ASCII);
            }else ShellLink.Create(temp,target,dir?null:Path.GetDirectoryName(target));
            return Place(folder,name,ext,path=>File.Move(temp,path,false));
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    // Zajęta nazwa dostaje numer. Istniejące pliki nie są nadpisywane.
    public static string Place(string folder,string name,string ext,Action<string> write){
        for(int i=1;i<=1000;i++){
            string path=Path.Combine(folder,name+(i==1?"":$" ({i})")+ext);
            try{write(path);return path;}
            catch(IOException) when(File.Exists(path)||Directory.Exists(path)){}
        }
        throw new IOException("Zbyt wiele skrótów o tej nazwie.");
    }
}
partial class Board {
    static TextBox Field(string text="")=>new(){Text=text,Padding=new Thickness(9),FontSize=15,Margin=new Thickness(0,6,0,12)};
    static ComboBox Choice(string[] options)=>new(){ItemsSource=options,SelectedIndex=0,Padding=new Thickness(8),FontSize=14,Margin=new Thickness(0,6,0,12)};
    static string Pick(bool directory,Window owner){
        if(directory){
            var picker=new OpenFolderDialog{Title="Wybierz folder"};
            return picker.ShowDialog(owner)==true?picker.FolderName:null;
        }
        var file=new OpenFileDialog{Title="Wybierz plik lub program",CheckFileExists=true};
        return file.ShowDialog(owner)==true?file.FileName:null;
    }
    void ShortcutDialog(string destination=null,string initial=null){
        if(presenting)return;
        var panel=new StackPanel{Margin=new Thickness(22)};
        var w=Dialog("Nowy skrót na pulpicie",panel,580);
        panel.Children.Add(Label("Plik, folder lub adres strony",19,mint,true));
        var input=Field(initial??"");var name=Field();name.MaxLength=100;
        panel.Children.Add(input);
        void Suggest(){
            string t=input.Text.Trim();
            name.Text=ShortcutMaker.Web(t,out var u)?u.Host:Directory.Exists(t)?new DirectoryInfo(t).Name:Path.GetFileNameWithoutExtension(t);
        }
        void Choose(bool dir){
            var path=Pick(dir,w);
            if(path!=null){input.Text=path;Suggest();}
        }
        var browse=new WrapPanel{Margin=new Thickness(-4,0,0,18)};
        browse.Children.Add(Btn("Wybierz plik…",()=>Choose(false)));
        browse.Children.Add(Btn("Wybierz folder…",()=>Choose(true)));
        panel.Children.Add(browse);
        input.LostKeyboardFocus+=(_,_)=>{if(name.Text.Length==0&&input.Text.Length>0)Suggest();};
        if(initial!=null)Suggest();
        panel.Children.Add(Label("Nazwa skrótu"));panel.Children.Add(name);
        panel.Children.Add(Label("Grupa"));
        var group=Choice(new[]{"Sortowanie automatyczne",Layout.Loose}.Concat(model.Groups.Where(g=>!model.Folders.ContainsKey(g))).ToArray());
        if(destination!=null&&group.Items.Contains(destination))group.SelectedItem=destination;
        panel.Children.Add(group);
        var tip=Label("Skrót powstanie na Twoim pulpicie. Zajęta nazwa otrzyma numer.",13,muted);
        tip.TextWrapping=TextWrapping.Wrap;panel.Children.Add(tip);
        var row=new WrapPanel{Margin=new Thickness(-4,16,0,0)};
        var cancel=Btn("Anuluj",w.Close);cancel.IsCancel=true;row.Children.Add(cancel);
        var make=Btn("Utwórz skrót",()=>{
            try{
                string path=ShortcutMaker.Create(roots[0],input.Text.Trim().Trim('"'),name.Text.Trim());
                int index=group.SelectedIndex;var g=(string)group.SelectedItem;
                w.Close();
                Change(m=>{
                    m.Automatic(path);
                    if(index==1)m.Ungrouped.Add(path);
                    if(index>=2&&m.Groups.Contains(g))m.Assign(path,g);
                    if(m.Bound(path)&&FileIdentity.Read(path) is string id)m.Ids[path]=id;
                    if(index>0)m.Folded.Remove(g);
                });
                search.Clear();Refresh(true);
                if(Path.GetFileNameWithoutExtension(path)!=name.Text.Trim())MessageBox.Show("Utworzono "+Path.GetFileName(path),Title);
            }catch(Exception e){Error(e);}
        },true);
        make.IsDefault=true;row.Children.Add(make);panel.Children.Add(row);w.ShowDialog();
    }
}
