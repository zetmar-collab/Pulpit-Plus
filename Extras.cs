using System;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

partial class Board {
    void ExportLayout(){
        var picker=new SaveFileDialog{Title="Eksportuj układ",Filter="Układ Pulpit Plus (*.json)|*.json",FileName="pulpit-plus-"+ProfileName+".json"};
        if(picker.ShowDialog()!=true)return;
        try{File.WriteAllText(picker.FileName,model.Export(roots));}catch(Exception e){Error(e);}
    }
    void ImportLayout(){
        var picker=new OpenFileDialog{Title="Importuj układ",Filter="Układ Pulpit Plus (*.json)|*.json",CheckFileExists=true};
        if(picker.ShowDialog()!=true)return;
        try{
            if(new FileInfo(picker.FileName).Length>5_000_000)throw new InvalidDataException("Plik jest za duży na układ.");
            var imported=Layout.Import(File.ReadAllText(picker.FileName),roots);
            imported.Remember(items);
            CompareCopy(imported,Path.GetFileName(picker.FileName));
        }catch(Exception e){Error(e);}
    }
    // Ścieżka pochodzi z układu (także z importu). Ukośnik na końcu nie pozwala uruchomić pliku.
    static string FolderTarget(string folder){
        if(!Directory.Exists(folder))throw new IOException("Folder jest niedostępny: "+folder);
        return Path.EndsInDirectorySeparator(folder)?folder:folder+"\\";
    }
    void AddFolderGroup(string name,string folder){
        folder=Path.TrimEndingDirectorySeparator(folder);
        if(model.Folders.Count>=Layout.FolderGroupLimit)throw new IOException("Można dodać najwyżej "+Layout.FolderGroupLimit+" grup z folderów.");
        if(roots.Any(r=>folder.Equals(r,StringComparison.OrdinalIgnoreCase)))throw new IOException("Pulpit jest już pokazywany. Wybierz inny folder.");
        Change(m=>{m.Create(name);m.Folders[name]=folder;m.Order.Insert(0,name);});
        Refresh(true);
    }
    void FolderGroup(){
        if(presenting)return;
        var picker=new OpenFolderDialog{Title="Folder pokazywany jako grupa"};
        if(picker.ShowDialog()!=true)return;
        var suggestion=new DirectoryInfo(picker.FolderName).Name;
        var name=Ask("Nazwa grupy",suggestion.Length>45?suggestion.Substring(0,45):suggestion);
        if(name==null)return;
        try{AddFolderGroup(name,picker.FolderName);}catch(Exception e){Error(e);}
    }
}
