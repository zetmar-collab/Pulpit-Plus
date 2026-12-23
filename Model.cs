using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

record Entry(string Path, string Name, string Category, long Stamp=0);
class Layout {
    public List<string> Groups {get;set;} = new();
    public Dictionary<string,string> Links {get;set;} = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Order {get;set;}=new();
    public List<string> Folded {get;set;}=new();
    public List<string> Second {get;set;}=new();
    public List<string> Stars {get;set;}=new();
    public Dictionary<string,string> Rules {get;set;}=new();
    public int Opacity {get;set;}=74;
    public bool Dual {get;set;}
    public const string Loose = "Bez grupy";
    public HashSet<string> Ungrouped {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public void RemoveFromGroup(IEnumerable<Entry> entries){
        foreach(var entry in entries){
            Links.Remove(entry.Path);
            Ungrouped.Add(entry.Path);
        }
        Folded.Remove(Loose);
    }
    public void Assign(string path,string group){
        Ungrouped.Remove(path);
        Links[path]=group;
    }
    public void Automatic(string path){
        Links.Remove(path);
        Ungrouped.Remove(path);
    }
    public string Category(Entry item) {
        if(Ungrouped.Contains(item.Path))return Loose;
        if(Links.TryGetValue(item.Path,out var g))return g;
        foreach(var rule in Rules)
            if(rule.Key.StartsWith(".")?Path.GetExtension(item.Path).Equals(rule.Key,StringComparison.OrdinalIgnoreCase):
                item.Name.Contains(rule.Key,StringComparison.CurrentCultureIgnoreCase))return rule.Value;
        return item.Category;
    }
    public void Rename(string g,string n){
        if(!Groups.Contains(g))throw new InvalidDataException();
        var i=Groups.IndexOf(g);Groups.RemoveAt(i);Create(n);Groups.RemoveAt(0);Groups.Insert(i,n);
        foreach(var list in new[]{Order,Folded,Second,Stars})if(list.Contains(g))list[list.IndexOf(g)]=n;
        foreach(var d in new[]{Links,Rules})foreach(var key in d.Keys.Where(k=>d[k]==g).ToArray())d[key]=n;
    }
    public List<string> Sorted()=>Order.Concat(Groups).Concat(Categories).Distinct().OrderByDescending(x=>Stars.Contains(x)).ToList();
    public void Delete(string group) {
        Groups.Remove(group);
        foreach(var list in new[]{Order,Folded,Second,Stars})list.Remove(group);
        foreach(var key in Rules.Keys.Where(k=>Rules[k]==group).ToArray())Rules.Remove(key);
        foreach(var k in Links.Where(x=>x.Value==group).Select(x=>x.Key).ToList()) Links.Remove(k);
    }
    public void Create(string name, params Entry[] icons) {
        if(string.IsNullOrWhiteSpace(name)||name.Length>45||Groups.Concat(Categories).Contains(name,StringComparer.OrdinalIgnoreCase))
            throw new Exception("Wybierz inną, niepowtarzalną nazwę (do 45 znaków).");
        Groups.Insert(0,name);
        foreach(var e in icons) Assign(e.Path,name);
    }
    public static string[] Categories={Loose,"Programy","Dokumenty","Foldery","Internet","Grafika i zdjęcia","Muzyka i wideo","Narzędzia AI","Narzędzia","Archiwa","Inne"};
    public static string Classify(string p,bool folder) {
        if(folder) return "Foldery";
        var ext=Path.GetExtension(p).ToLowerInvariant().TrimStart('.');
        var n=Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
        bool Has(string re)=>Regex.IsMatch(n,@"(?<![\p{L}])(?:"+re+@")(?![\p{L}])");
        return ext switch {
            "lnk" or "exe" or "url" or "appref-ms" =>
                Has("gemini|grok|prompt(?:y|ów|s)?|open webui|openbot|chatgpt|copilot|wispr|claude")?"Narzędzia AI":
                Has("gimp|(?:element)?foto|photoshop(?:elementseditor)?|luminar|obrazy|zdjęć|sharex|paint|canva")?"Grafika i zdjęcia":
                Has("spotify|muzy|music|radio|suno|kinowo|podwave|subtitle|voice(?:studio)?|vlc|płyt|muse")?"Muzyka i wideo":
                Has("docs|sheets|slides|notat(?:ki|nik)?|(?:zet)?pdf|calibre|book studio|czytnik|docx|ocr|word|excel")?"Dokumenty":
                Has("chrome|edge|firefox|thunderbird|messages|na bieżąco|google drive|opera|brave")||ext=="url"?"Internet":
                Has("commander|windhawk|cleaner|geek|zegar|calendar|j?downloader|intellij|pulpit x")?"Narzędzia":"Programy",
            "bat" or "cmd" or "vbs" or "ps1" or "reg" => "Narzędzia",
            "msi" or "msix" => "Programy",
            "pdf" or "txt" or "doc" or "docx" or "xlsx" or "xls" or "ppt" or "pptx" or "csv" or "md" or "epub" or "rtf" or "odt" or "ods" => "Dokumenty",
            "jpg" or "jpeg" or "png" or "gif" or "svg" or "bmp" or "webp" or "heic" or "psd" or "ico" => "Grafika i zdjęcia",
            "mp3" or "mp4" or "mkv" or "avi" or "wav" or "mov" or "flac" or "m4a" or "webm" => "Muzyka i wideo",
            "zip" or "rar" or "7z" or "tar" or "gz" => "Archiwa",
            "htm" or "html" => "Internet",
            _ => "Inne"
        };
    }
    public static string Warning;
    public static List<Entry> Read(params string[] roots) {
        Warning=null;var list=new List<Entry>();
        foreach(var root in roots.Distinct(StringComparer.OrdinalIgnoreCase)) {
            if(!Directory.Exists(root)) continue;
            string[] paths;
            try{paths=Directory.GetFileSystemEntries(root);}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){Warning="Brak dostępu do części pulpitu";continue;}
            foreach(var p in paths) {
                try {
                    var a=File.GetAttributes(p);
                    if((a&(FileAttributes.Hidden|FileAttributes.System))!=0) continue;
                    bool dir=a.HasFlag(FileAttributes.Directory);
                    var name=!dir && Regex.IsMatch(p,@"\.(lnk|url|appref-ms)$",RegexOptions.IgnoreCase)? Path.GetFileNameWithoutExtension(p):Path.GetFileName(p);
                    list.Add(new(p,name,Classify(p,dir),dir?0:File.GetLastWriteTimeUtc(p).Ticks));
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
        return list.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    public string Json()=>JsonSerializer.Serialize(this);
    public static Layout Parse(string s){
        var m=JsonSerializer.Deserialize<Layout>(s)??throw new InvalidDataException();
        if(m.Groups==null||m.Links==null||m.Rules==null||m.Opacity<25||m.Opacity>100)throw new InvalidDataException();
        if(m.Ungrouped==null||m.Ungrouped.Any(string.IsNullOrWhiteSpace))throw new InvalidDataException();
        m.Ungrouped=new(m.Ungrouped,StringComparer.OrdinalIgnoreCase);
        // Preserve custom groups created before this name was reserved.
        var old=m.Groups.FirstOrDefault(g=>string.Equals(g,Loose,StringComparison.OrdinalIgnoreCase));
        if(old!=null){
            string replacement="Bez grupy (własna)";
            for(int i=2;m.Groups.Contains(replacement,StringComparer.OrdinalIgnoreCase);i++)replacement=$"Bez grupy (własna {i})";
            m.Rename(old,replacement);
        }
        var names=new HashSet<string>(Categories,StringComparer.OrdinalIgnoreCase);
        foreach(var g in m.Groups)if(string.IsNullOrWhiteSpace(g)||g.Length>45||!names.Add(g))throw new InvalidDataException();
        var valid=m.Groups.Concat(Categories).ToHashSet();
        foreach(var list in new[]{m.Order,m.Folded,m.Second,m.Stars})
            if(list==null||list.Any(x=>!valid.Contains(x))||list.Count!=list.Distinct().Count())throw new InvalidDataException();
        if(m.Links.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!m.Groups.Contains(x.Value))||
           m.Rules.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!valid.Contains(x.Value)))throw new InvalidDataException();
        m.Links=new(m.Links,StringComparer.OrdinalIgnoreCase);
        if(m.Ungrouped.Overlaps(m.Links.Keys))throw new InvalidDataException();
        m.Rules=new(m.Rules,StringComparer.OrdinalIgnoreCase);
        return m;
    }
    public static IEnumerable<string> Copies(string path){
        if(File.Exists(path+".bak"))yield return path+".bak";
        var dir=Path.Combine(Path.GetDirectoryName(path),"Kopie");
        string[] files;
        try{files=Directory.Exists(dir)?Directory.GetFiles(dir,"*.json").OrderByDescending(x=>File.GetLastWriteTimeUtc(x)).ToArray():Array.Empty<string>();}
        catch(IOException){files=Array.Empty<string>();}catch(UnauthorizedAccessException){files=Array.Empty<string>();}
        foreach(var f in files)yield return f;
    }
    public static bool Valid(string path,out Layout result){
        try{result=Parse(File.ReadAllText(path));return true;}catch(Exception){result=null;return false;}
    }
    public static Layout Load(string path,out string note){
        note=null;
        if(Valid(path,out var m))return m;
        foreach(var file in Copies(path))if(Valid(file,out m)){
            note="Wczytano ostatnią poprawną kopię układu.";return m;
        }
        if(File.Exists(path)||File.Exists(path+".bak"))note="Nie można odczytać układu. Wyświetlam domyślne grupy. Uszkodzone pliki zostaną zachowane.";
        return new();
    }
    public void Save(string path) {
        var dir=Path.Combine(Path.GetDirectoryName(path),"Kopie");
        Directory.CreateDirectory(dir);
        var json=Json();Parse(json);
        var tmp=path+".tmp";
        File.WriteAllText(tmp,json);
        if(!File.Exists(path)){File.Move(tmp,path);return;}
        string backup=path+".bak";
        if(!Valid(path,out _))backup=path+".uszkodzony-"+Guid.NewGuid();
        else{
            if(File.Exists(backup)&&!Valid(backup,out _))File.Copy(backup,backup+".uszkodzony-"+Guid.NewGuid());
            var stamp=DateTime.Now;
            var slot=Path.Combine(dir,$"{stamp.DayOfYear%30:D2}.json");
            if(!File.Exists(slot)||File.GetLastWriteTime(slot).Date!=stamp.Date){
                File.Copy(path,slot,true);File.SetLastWriteTime(slot,stamp);
            }
        }
        File.Replace(tmp,path,backup);
    }
}
