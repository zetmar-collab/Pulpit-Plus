using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.VisualBasic.FileIO;

static class FileOps {
    static bool HiddenExtension(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".lnk" or ".url" or ".appref-ms";
    // Zwraca nową ścieżkę. Rozszerzenia skrótów są niewidoczne w nazwie, więc zostają bez zmian.
    public static string Rename(string path,string name){
        ShortcutMaker.ValidateName(name);
        bool folder=Directory.Exists(path);
        string target=Path.Combine(Path.GetDirectoryName(path),name+(!folder&&HiddenExtension(path)?Path.GetExtension(path):""));
        if(target==path)return path;
        if(!target.Equals(path,StringComparison.OrdinalIgnoreCase)&&(File.Exists(target)||Directory.Exists(target)))
            throw new IOException("Element o tej nazwie już istnieje.");
        if(folder)Directory.Move(path,target);else File.Move(path,target);
        return target;
    }
    public static void Recycle(string path){
        if(Directory.Exists(path))FileSystem.DeleteDirectory(path,UIOption.AllDialogs,RecycleOption.SendToRecycleBin,UICancelOption.DoNothing);
        else FileSystem.DeleteFile(path,UIOption.AllDialogs,RecycleOption.SendToRecycleBin,UICancelOption.DoNothing);
    }
    // Skróty do upuszczonych elementów. Elementy już leżące na pulpicie tylko zwracamy.
    public static List<string> Place(IEnumerable<string> paths,string[] desktops,List<string> errors){
        var result=new List<string>();
        foreach(var source in paths){
            try{
                var path=Path.TrimEndingDirectorySeparator(source);
                if(desktops.Any(d=>string.Equals(Path.GetDirectoryName(path),d,StringComparison.OrdinalIgnoreCase))){result.Add(path);continue;}
                bool folder=Directory.Exists(path);
                if(!folder&&!File.Exists(path))throw new IOException("Element jest niedostępny.");
                bool link=!folder&&HiddenExtension(path);
                string name=(folder?Path.GetFileName(path):Path.GetFileNameWithoutExtension(path)).Trim();
                if(name.Length>100)name=name.Substring(0,100);
                name=name.TrimEnd('.',' ');
                if(name.Length==0)name="Skrót";
                result.Add(link?ShortcutMaker.Place(desktops[0],name,Path.GetExtension(path),to=>File.Copy(path,to,false))
                    :ShortcutMaker.Create(desktops[0],path,name));
            }catch(Exception e){errors.Add(source+" — "+e.Message);}
        }
        return result;
    }
}
partial class Board {
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool SHObjectProperties(IntPtr window,uint type,string name,string page);

    void RenameItem(Entry entry){
        var name=Ask("Zmień nazwę",entry.Name,100);
        if(name==null||name==entry.Name)return;
        try{
            var target=FileOps.Rename(entry.Path,name);
            if(entry.Source==null)session.Rename(entry.Path,target);
        }catch(Exception e){Error(e);}
        Refresh(true);
    }
    void RecycleItem(Entry entry){
        if(!Confirm("Przenieść „"+entry.Name+"” do Kosza?\nTo operacja na pliku, przycisk Cofnij jej nie odwróci."))return;
        try{FileOps.Recycle(entry.Path);}catch(Exception e){Error(e);}
        Refresh(true);
    }
    void Properties(Entry entry){
        if(!SHObjectProperties(IntPtr.Zero,2,entry.Path,null))MessageBox.Show("Nie można otworzyć właściwości.",Title);
    }
    void AddFiles(string[] paths,string group){
        if(presenting||paths==null)return;
        var errors=new List<string>();
        var placed=FileOps.Place(paths,roots,errors);
        if(group!=null&&placed.Count>0)Change(m=>{
            foreach(var path in placed){
                m.Automatic(path);
                if(group==Layout.Loose)m.Ungrouped.Add(path);
                else if(m.Groups.Contains(group))m.Assign(path,group);
                if(m.Bound(path)&&FileIdentity.Read(path) is string id)m.Ids[path]=id;
            }
            m.Folded.Remove(group);
        });
        Refresh(true);
        if(errors.Count>0)MessageBox.Show("Nie dodano:\n"+string.Join("\n",errors.Take(8)),Title);
    }
    // Upuszczanie z Eksploratora. group==null oznacza sortowanie automatyczne; refuse blokuje upuszczenie.
    void AcceptFiles(FrameworkElement element,string group,bool refuse=false){
        element.AllowDrop=true;
        element.DragOver+=(_,e)=>{
            if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            e.Handled=true;
            // Nigdy Move: Eksplorator mógłby wtedy usunąć plik źródłowy.
            e.Effects=refuse||presenting?DragDropEffects.None:e.AllowedEffects.HasFlag(DragDropEffects.Link)?DragDropEffects.Link:DragDropEffects.Copy;
        };
        element.Drop+=(_,e)=>{
            if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            e.Handled=true;
            if(refuse||presenting)return;
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            e.Effects=e.AllowedEffects.HasFlag(DragDropEffects.Link)?DragDropEffects.Link:DragDropEffects.Copy;
            Dispatcher.BeginInvoke(()=>AddFiles(paths,group));
        };
    }
}
