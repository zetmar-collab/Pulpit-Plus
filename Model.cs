using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

record Entry(string Path, string Name, string Category, long Stamp=0,string Id=null,string Source=null);
partial class Layout {
    public int Version {get;set;}=3;
    public List<string> PrivateGroups {get;set;}=new();
    public Dictionary<string,string> Ids {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,string> Kinds {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public bool Bound(string path)=>Links.ContainsKey(path)||Ungrouped.Contains(path);
    public static bool Temporary(string path){
        var name=Path.GetFileName(path);
        return name.StartsWith("~")||name.EndsWith("~")||Path.GetExtension(name).ToLowerInvariant() is ".tmp" or ".bak";
    }
    // Ścieżka ma pierwszeństwo: programy zapisują pliki przez podmianę i zmieniają identyfikator.
    // Przypisanie idzie za identyfikatorem tylko wtedy, gdy dawny plik widać pod inną nazwą tego samego typu.
    static bool Exists(string path)=>File.Exists(path)||Directory.Exists(path);
    // Tylko dopisuje brakujące identyfikatory. Przy zapisie lista ikon bywa nieaktualna, więc nic nie przenosimy.
    public void Adopt(IEnumerable<Entry> items){
        foreach(var e in items)if(e.Source==null&&e.Id!=null&&Bound(e.Path))Ids.TryAdd(e.Path,e.Id);
    }
    public void Remember(IEnumerable<Entry> items){
        var desktop=items.Where(e=>e.Source==null).ToList();
        var here=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        foreach(var e in desktop)here[e.Path]=e;
        foreach(var path in Links.Keys.Concat(Ungrouped).ToList()){
            if(!Bound(path))continue;
            here.TryGetValue(path,out var current);
            if(!Ids.TryGetValue(path,out var old)){if(current?.Id!=null)Ids[path]=current.Id;continue;}
            if(current!=null&&(current.Id==null||current.Id==old))continue;
            // Lista mogła powstać przed zmianą nazwy: sprawdzamy stan na dysku.
            if(current==null&&Exists(path))continue;
            var moved=desktop.Where(e=>e.Id==old&&!Bound(e.Path)&&!Temporary(e.Path)&&Exists(e.Path)&&
                Path.GetExtension(e.Path).Equals(Path.GetExtension(path),StringComparison.OrdinalIgnoreCase)).ToList();
            if(moved.Count==1)Rebind(path,moved[0].Path,old);
            else if(current?.Id!=null)Ids[path]=current.Id;
        }
    }
    public bool Rebind(string from,string to,string id=null,bool overwrite=false){
        if(!Bound(from)||(!overwrite&&!StringComparer.OrdinalIgnoreCase.Equals(from,to)&&Bound(to)))return false;
        Links.TryGetValue(from,out var group);
        Ids.TryGetValue(from,out var previous);
        Automatic(from);Automatic(to);
        if(group==null)Ungrouped.Add(to);else Links[to]=group;
        if((id??previous)!=null)Ids[to]=id??previous;
        return true;
    }
    public List<string> Groups {get;set;} = new();
    public Dictionary<string,string> Links {get;set;} = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Order {get;set;}=new();
    public List<string> Folded {get;set;}=new();
    public List<string> Second {get;set;}=new();
    public List<string> Stars {get;set;}=new();
    public Dictionary<string,string> Rules {get;set;}=new();
    public int Opacity {get;set;}=74;
    public Dictionary<string,string> Folders {get;set;}=new();
    public int IconSize {get;set;}=34;
    public bool Light {get;set;}
    public static readonly int[] IconSizes={34,44,56};
    public bool Dual {get;set;}
    public const string Loose = "Bez grupy";
    public HashSet<string> Ungrouped {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public void RemoveFromGroup(IEnumerable<Entry> entries){
        foreach(var entry in entries.Where(e=>e.Source==null)){
            Links.Remove(entry.Path);
            Ungrouped.Add(entry.Path);
            if(entry.Id!=null)Ids[entry.Path]=entry.Id;
        }
        Folded.Remove(Loose);
    }
    public void Assign(string path,string group){
        Ungrouped.Remove(path);
        Links[path]=group;
    }
    public void Automatic(string path){
        Links.Remove(path);
        Ungrouped.Remove(path);Ids.Remove(path);
    }
    public string RuleFor(Entry item){
        foreach(var rule in Rules){
            bool folder=item.Category=="Foldery";
            string kind=Kinds.GetValueOrDefault(rule.Key,"Wszystkie");
            if(kind=="Foldery"&&!folder||kind=="Pliki"&&folder)continue;
            if(rule.Key.StartsWith(".")?!folder&&Path.GetExtension(item.Path).Equals(rule.Key,StringComparison.OrdinalIgnoreCase):
                item.Name.Contains(rule.Key,StringComparison.CurrentCultureIgnoreCase))return rule.Key;
        }
        return null;
    }
    public string Category(Entry item){
        if(item.Source!=null)return item.Source;
        if(Ungrouped.Contains(item.Path))return Loose;
        if(Links.TryGetValue(item.Path,out var group))return group;
        var key=RuleFor(item);
        return key==null?item.Category:Rules[key];
    }
    public void Rename(string g,string n){
        if(!Groups.Contains(g))throw new InvalidDataException();
        var i=Groups.IndexOf(g);Groups.RemoveAt(i);Create(n);Groups.RemoveAt(0);Groups.Insert(i,n);
        foreach(var list in new[]{Order,Folded,Second,Stars,PrivateGroups})if(list.Contains(g))list[list.IndexOf(g)]=n;
        foreach(var d in new[]{Links,Rules})foreach(var key in d.Keys.Where(k=>d[k]==g).ToArray())d[key]=n;
        if(Folders.Remove(g,out var folder))Folders[n]=folder;
    }
    public List<string> Sorted()=>Order.Concat(Groups).Concat(Categories).Distinct().OrderByDescending(x=>Stars.Contains(x)).ToList();
    public void Delete(string group) {
        Groups.Remove(group);
        Folders.Remove(group);
        foreach(var list in new[]{Order,Folded,Second,Stars,PrivateGroups})list.Remove(group);
        foreach(var key in Rules.Keys.Where(k=>Rules[k]==group).ToArray()){Rules.Remove(key);Kinds.Remove(key);}
        foreach(var k in Links.Where(x=>x.Value==group).Select(x=>x.Key).ToList()) Automatic(k);
    }
    public void Create(string name, params Entry[] icons) {
        if(string.IsNullOrWhiteSpace(name)||name.Length>45||Groups.Concat(Categories).Contains(name,StringComparer.OrdinalIgnoreCase))
            throw new Exception("Wybierz inną, niepowtarzalną nazwę (do 45 znaków).");
        Groups.Insert(0,name);
        foreach(var e in icons.Where(e=>e.Source==null)){Assign(e.Path,name);if(e.Id!=null)Ids[e.Path]=e.Id;}
    }
    public const int FolderLimit=200,FolderGroupLimit=20;
    public static List<Entry> ReadFolders(IDictionary<string,string> folders){
        var list=new List<Entry>();
        foreach(var (group,folder) in folders){
            try{
                if(!Directory.Exists(folder))continue;
                list.AddRange(Read(false,FolderLimit,folder).Select(e=>e with{Source=group}));
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){}
        }
        return list;
    }
    static readonly string[] Tokens={"%PULPIT%","%PULPIT_PUBLICZNY%"};
    Layout Relocated(string[] from,string[] to){
        var copy=Parse(Json());
        string Move(string path){
            for(int i=0;i<from.Length&&i<to.Length;i++)
                if(path.StartsWith(from[i]+"\\",StringComparison.OrdinalIgnoreCase))return to[i]+path.Substring(from[i].Length);
            return path;
        }
        var links=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pair in copy.Links)links[Move(pair.Key)]=pair.Value;
        copy.Links=links;
        copy.Ungrouped=new(copy.Ungrouped.Select(Move).Where(p=>!links.ContainsKey(p)),StringComparer.OrdinalIgnoreCase);
        copy.Ids.Clear();
        return copy;
    }
    public string Export(string[] roots)=>Relocated(roots,Tokens).Json();
    public static Layout Import(string json,string[] roots){
        var layout=Parse(json).Relocated(Tokens,roots);
        // Obcy plik nie może kazać programowi łączyć się z serwerem w sieci.
        foreach(var key in layout.Folders.Where(f=>!LocalFolder(f.Value)||File.Exists(f.Value)).Select(f=>f.Key).ToList())
            layout.Folders.Remove(key);
        return layout;
    }
    // Dopuszczamy tylko „X:\…”. Lista zakazanych początków przepuszczała np. „\/serwer” i „\??\UNC\”.
    static bool LocalFolder(string path)=>path.Length>=3&&char.IsAsciiLetter(path[0])&&path[1]==':'&&path[2] is '\\' or '/';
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
        Warning=null;return Read(true,int.MaxValue,roots);
    }
    // limit działa w trakcie wyliczania, zanim program otworzy kolejne pliki.
    static List<Entry> Read(bool warn,int limit,params string[] roots) {
        var list=new List<Entry>();
        foreach(var root in roots.Distinct(StringComparer.OrdinalIgnoreCase)) {
            if(!Directory.Exists(root)) continue;
            string[] paths;
            // Przy limicie przeglądamy najwyżej dziesięć razy tyle wpisów (ukryte też się liczą).
            try{paths=limit==int.MaxValue?Directory.GetFileSystemEntries(root):Directory.EnumerateFileSystemEntries(root).Take(limit*10).ToArray();}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){if(warn)Warning="Brak dostępu do części pulpitu";continue;}
            foreach(var p in paths) {
                if(list.Count>=limit)break;
                try {
                    var a=File.GetAttributes(p);
                    if((a&(FileAttributes.Hidden|FileAttributes.System))!=0) continue;
                    bool dir=a.HasFlag(FileAttributes.Directory);
                    var name=!dir && Regex.IsMatch(p,@"\.(lnk|url|appref-ms)$",RegexOptions.IgnoreCase)? Path.GetFileNameWithoutExtension(p):Path.GetFileName(p);
                    list.Add(new(p,name,Classify(p,dir),dir?0:File.GetLastWriteTimeUtc(p).Ticks,FileIdentity.Read(p)));
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
        return list.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    public string Json()=>JsonSerializer.Serialize(this);
    public static Layout Parse(string s){
        using var doc=JsonDocument.Parse(s);
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("Groups",out _)||!root.TryGetProperty("Links",out _)||
            root.EnumerateObject().GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidDataException("Niepełny układ.");
        if(root.TryGetProperty("Version",out var version)){
            if(version.ValueKind!=JsonValueKind.Number||!version.TryGetInt32(out int v))throw new InvalidDataException();
            if(v!=3)throw new NotSupportedException("Ten układ wymaga innej wersji Pulpit Plus.");
            foreach(var field in new[]{"Ungrouped","Rules","PrivateGroups","Kinds","Ids","Order","Folded","Second","Stars","Dual","Opacity"})
                if(!root.TryGetProperty(field,out _))throw new InvalidDataException("Brak pola "+field);
        }
        var m=JsonSerializer.Deserialize<Layout>(s)??throw new InvalidDataException();
        if(m.Groups==null||m.Links==null||m.Rules==null||m.Opacity<25||m.Opacity>100)throw new InvalidDataException();
        if(m.Ungrouped==null||m.Ungrouped.Any(string.IsNullOrWhiteSpace))throw new InvalidDataException();
        m.Ungrouped=new(m.Ungrouped,StringComparer.OrdinalIgnoreCase);
        if(m.Folders==null||!IconSizes.Contains(m.IconSize))throw new InvalidDataException();
        if(m.PrivateGroups==null||m.Ids==null||m.Kinds==null||m.Order==null||m.Folded==null||m.Stars==null||m.Second==null)throw new InvalidDataException();
        m.Ids=new(m.Ids,StringComparer.OrdinalIgnoreCase);m.Kinds=new(m.Kinds,StringComparer.OrdinalIgnoreCase);
        if(m.Ids.Any(x=>string.IsNullOrWhiteSpace(x.Value))||m.Kinds.Values.Any(v=>v is not ("Wszystkie" or "Foldery" or "Pliki")))throw new InvalidDataException();
        // Preserve custom groups created before this name was reserved.
        var old=m.Groups.FirstOrDefault(g=>string.Equals(g,Loose,StringComparison.OrdinalIgnoreCase));
        if(old!=null){
            string replacement="Bez grupy (własna)";
            for(int i=2;m.Groups.Contains(replacement,StringComparer.OrdinalIgnoreCase);i++)replacement=$"Bez grupy (własna {i})";
            m.Rename(old,replacement);
        }
        var names=new HashSet<string>(Categories,StringComparer.OrdinalIgnoreCase);
        foreach(var g in m.Groups)if(string.IsNullOrWhiteSpace(g)||g.Length>45||!names.Add(g))throw new InvalidDataException();
        if(m.Folders.Count>FolderGroupLimit||m.Folders.Any(x=>!m.Groups.Contains(x.Key)||string.IsNullOrWhiteSpace(x.Value)))throw new InvalidDataException();
        var valid=m.Groups.Concat(Categories).ToHashSet();
        foreach(var list in new[]{m.Order,m.Folded,m.Second,m.Stars,m.PrivateGroups})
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
    static bool WellFormed(string path){
        var json=File.ReadAllText(path);
        try{Parse(json);return true;}
        catch(Exception e) when(e is JsonException or InvalidDataException or ArgumentException or FormatException or InvalidOperationException){return false;}
    }
    public static bool Valid(string path,out Layout result){
        try{result=Parse(File.ReadAllText(path));return true;}catch(Exception){result=null;return false;}
    }
    public static Layout Load(string path,out string note){
        note=null;
        Layout m;
        if(File.Exists(path)){
            try{m=Parse(File.ReadAllText(path));return m;}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or NotSupportedException){
                note="Odczyt układu jest zablokowany. "+e.Message;
                return new Layout{ReadOnly=true};
            }catch(Exception e) when(e is JsonException or InvalidDataException or ArgumentException or FormatException or InvalidOperationException){}
        }
        foreach(var file in Copies(path))if(Valid(file,out m)){
            note="Wczytano ostatnią poprawną kopię układu.";return m;
        }
        if(File.Exists(path)||File.Exists(path+".bak"))note="Nie można odczytać układu. Wyświetlam domyślne grupy. Uszkodzone pliki zostaną zachowane.";
        return new();
    }
    [System.Text.Json.Serialization.JsonIgnore] public bool ReadOnly {get;set;}
    public static int Slot(DateTime date)=>(date.Date-new DateTime(2000,1,1)).Days%30;
    public void Save(string path) {
        if(ReadOnly)throw new IOException("Zapis jest zablokowany.");
        var dir=Path.Combine(Path.GetDirectoryName(path),"Kopie");
        Directory.CreateDirectory(dir);
        var json=Json();Parse(json);
        var tmp=path+".tmp";
        File.WriteAllText(tmp,json);
        if(!File.Exists(path)){if(!File.Exists(path+".bak"))File.Copy(tmp,path+".bak");File.Move(tmp,path);return;}
        string backup=path+".bak";
        if(!WellFormed(path))backup=path+".uszkodzony-"+Guid.NewGuid();
        else{
            if(File.Exists(backup)&&!WellFormed(backup))File.Copy(backup,backup+".uszkodzony-"+Guid.NewGuid());
            var stamp=DateTime.Now;
            var slot=Path.Combine(dir,$"{Slot(stamp):D2}.json");
            if(!File.Exists(slot)||File.GetLastWriteTime(slot).Date!=stamp.Date){
                File.Copy(path,slot,true);File.SetLastWriteTime(slot,stamp);
            }
        }
        File.Replace(tmp,path,backup);
    }
}
