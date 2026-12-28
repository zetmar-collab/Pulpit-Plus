using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using static System.Windows.HorizontalAlignment;

partial class Board : Window {
    static readonly string[] roots={Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)};
    Dictionary<string,ImageSource> icons=new();
    DockPanel root=new();
    Grid columns=new();
    ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    TextBox search=new();
    TextBlock stats=Label("",13,"#AEC1D8");
    Button mode,undo;
    HwndSource host;
    Forms.NotifyIcon tray;
    DispatcherTimer poll=new(){Interval=TimeSpan.FromSeconds(5)};
    string filter="";
    const string mint="#68E3C0",white="#F1F6FF",muted="#A8BBD2";
    static TextBlock Label(string s,double size=14,string color=white,bool bold=false) => new(){
        Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis
    };
    static Button Btn(string s,Action click,bool primary=false) {
        var b=new Button{Content=s,Foreground=B(primary?"#092B2A":white),Background=B(primary?mint:"#263951"),
            Padding=new Thickness(14,9,14,9),Margin=new Thickness(4,0,4,0),FontSize=14,FontWeight=FontWeights.SemiBold,Cursor=Cursors.Hand};
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        var cp=new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty,Center);
        cp.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(cp);
        b.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
        b.MouseEnter+=(_,_)=>b.Opacity=.78;
        b.MouseLeave+=(_,_)=>b.Opacity=b.IsEnabled?1:.45;
        b.IsEnabledChanged+=(_,_)=>b.Opacity=b.IsEnabled?1:.45;
        b.Click+=(_,_)=>click();
        return b;
    }
    static void Add(DockPanel p,UIElement el,Dock dock) { DockPanel.SetDock(el,dock);p.Children.Add(el); }
    static void Error(Exception ex)=>MessageBox.Show(ex.Message,"Pulpit Plus",MessageBoxButton.OK,MessageBoxImage.Warning);
    Wallpaper wallpaper=new();
    string screenName;
    void PaintWallpaper(){
        var brush=wallpaper.Paint(root,host!=null,target??Forms.Screen.PrimaryScreen);
        root.Background=brush??B("#0C1626");
    }
    async void SyncWallpaper(bool force=false){
        var screen=target??(!IsVisible?Forms.Screen.PrimaryScreen:Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle));
        screenName=screen.DeviceName;
        int request=++wallpaperRequest;
        try{
            var next=wallpaper.Copy();
            var changed=testing?next.Update(screen,force):await global::Background.Sta(()=>next.Update(screen,force));
            if(!closing&&request==wallpaperRequest&&(changed||force)){wallpaper=next;PaintWallpaper();}
        }catch(Exception ex){Debug.WriteLine(ex.GetType().Name);}
    }
    bool testing,reading,closing,initialized;
    readonly List<FileSystemWatcher> watchers=new();
    void WatchFolders(){
        foreach(var folder in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                if(!Directory.Exists(folder))continue;
                var watcher=new FileSystemWatcher(folder){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName};
                watcher.Renamed+=(_,e)=>Dispatcher.BeginInvoke(()=>{if(!closing)Renamed(e.OldFullPath,e.FullPath);});
                watcher.EnableRaisingEvents=true;watchers.Add(watcher);
            }catch(Exception e){Debug.WriteLine(e);}
        }
    }
    public Board(bool test,Board parent=null) {
        testing=test&&parent==null;primary=parent;session=parent?.session??new DesktopSession();
        Title="Pulpit Plus";Width=1340;Height=860;MinWidth=990;MinHeight=540;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=B("#0C1626");
        WindowState=test?WindowState.Normal:WindowState.Maximized;
        storage=secondary?parent.storage:Path.GetDirectoryName(data);
        if(!test&&!secondary)LoadProfile();
        root.Background=new LinearGradientBrush(Color.FromRgb(14,30,48),Color.FromRgb(9,16,30),60);
        TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);
        root.LastChildFill=true;
        var top=new DockPanel{Margin=new Thickness(24,18,24,12)};
        var brand=Label("▦  Pulpit Plus",24,mint,true);brand.Margin=new Thickness(0,0,24,0);
        Add(top,brand,Dock.Left);
        mode=Btn("Przypnij do pulpitu",Toggle);
        Add(top,mode,Dock.Right);
        settingsButton=Btn("Opcje",()=>{if(presenting)Presentation();else Options(settingsButton);});Add(top,settingsButton,Dock.Right);
        createButton=Btn("＋ Grupa",()=>NewGroup(),true);Add(top,createButton,Dock.Right);
        shortcutButton=Btn("＋ Skrót",()=>ShortcutDialog());Add(top,shortcutButton,Dock.Right);
        redo=Btn("Ponów",Redo);Add(top,redo,Dock.Right);
        undo=Btn("Cofnij",Undo);Add(top,undo,Dock.Right);
        var refresh=Btn("↻",()=>Refresh(true));refresh.ToolTip="Odśwież (F5)";Add(top,refresh,Dock.Right);
        var debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(130)};
        search.PreviewKeyDown+=(_,e)=>{
            if(e.Key!=Key.Enter&&e.Key!=Key.Down)return;
            if(filter=="")return;
            e.Handled=true;
            if(debounce.IsEnabled){debounce.Stop();Draw();}
            var first=FirstResult();
            if(first==null)return;
            if(e.Key==Key.Enter)Open(first);else if(tiles.TryGetValue(first,out var tile))tile.Focus();
        };
        var box=new Grid();
        var hint=Label("Szukaj ikon lub grup…",14,muted);
        search.Background=Brushes.Transparent;search.Foreground=B(white);search.CaretBrush=B(white);
        search.BorderThickness=new Thickness(0);search.FontSize=15;search.VerticalContentAlignment=VerticalAlignment.Center;
        box.Children.Add(hint);box.Children.Add(search);
        debounce.Tick+=(_,_)=>{debounce.Stop();if(!closing)Draw();};
        search.TextChanged+=(_,_)=>{
            filter=search.Text.Trim();SelectionChanged();hint.Visibility=filter==""?Visibility.Visible:Visibility.Hidden;scroll.ScrollToTop();
            debounce.Stop();if(filter==""||testing)Draw();else debounce.Start();
        };
        top.Children.Add(new Border{Background=B("#203248"),CornerRadius=new CornerRadius(10),Padding=new Thickness(14,4,14,4),Child=box,MaxWidth=440,HorizontalAlignment=System.Windows.HorizontalAlignment.Left,Width=185});
        top.LastChildFill=false;
        var header=new Viewbox{Child=top,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=System.Windows.HorizontalAlignment.Left};
        Add(root,new Border{Background=B("#CE0C192B"),Child=header,Margin=new Thickness(0,0,0,7)},Dock.Top);
        var bottom=new DockPanel{Margin=new Thickness(26,6,26,8)};
        Add(bottom,MakeClock(),Dock.Right);
        Add(bottom,stats,Dock.Left);
        selectionButton=Btn("",PreviewSelection);selectionButton.VerticalAlignment=VerticalAlignment.Center;selectionButton.Visibility=Visibility.Collapsed;Add(bottom,selectionButton,Dock.Left);
        var explorer=Btn("Otwórz folder pulpitu",()=>{try{Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"shell:Desktop");}catch(Exception e){Error(e);}});
        explorer.VerticalAlignment=VerticalAlignment.Center;explorer.Padding=new Thickness(10,9,10,9);explorer.Margin=new Thickness(14,0,14,0);
        Add(bottom,explorer,Dock.Left);
        var tip=Label("Ctrl lub Shift zaznacza kilka ikon.   •   Esc czyści wybór.",13,muted);
        tip.HorizontalAlignment=System.Windows.HorizontalAlignment.Left;bottom.Children.Add(tip);Add(root,new Border{Background=B("#DE0C192B"),Child=bottom,Margin=new Thickness(0,7,0,0)},Dock.Bottom);
        scroll.Margin=new Thickness(16,0,12,0);scroll.Content=columns;root.Children.Add(scroll);
        // Przezroczyste tło pozwala upuścić plik także w wolne miejsce.
        scroll.Background=Brushes.Transparent;AcceptFiles(scroll,null);
        Content=root;
        root.SizeChanged+=(_,_)=>PaintWallpaper();
        LocationChanged+=(_,_)=>{if(initialized&&IsVisible&&host==null&&Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).DeviceName!=screenName)SyncWallpaper();};
        scroll.SizeChanged+=(_,_)=>Draw();
        root.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){selected.Clear();search.Clear();SelectionChanged();}if(e.Key==Key.F5)Refresh(true);if(e.Key==Key.F8)Presentation();if(!search.IsKeyboardFocusWithin&&Keyboard.Modifiers==ModifierKeys.Control){if(e.Key==Key.Z)Undo();if(e.Key==Key.Y)Redo();}};
        Closed+=(_,_)=>{closing=true;foreach(var watcher in watchers)watcher.Dispose();poll.Stop();StopSecond();tray?.Dispose();host?.Dispose();};
        if(testing)Refresh(true);
        else if(!secondary)Loaded+=(_,_)=>{if(!initialized){initialized=true;Refresh(true);}};
        poll.Tick+=(_,_)=>Tick();
        if(!test){WatchFolders();poll.Start();}
        if(!test&&!secondary){RegisterQuickSearch();WatchSystem();}
    }
    void WatchSystem(){
        UserPreferenceChangedEventHandler changed=(_,e)=>{
            if(e.Category==UserPreferenceCategory.Desktop)Dispatcher.BeginInvoke(()=>{if(!closing){SyncWallpaper();other?.SyncWallpaper();}});
        };
        SystemEvents.UserPreferenceChanged+=changed;
        Closed+=(_,_)=>SystemEvents.UserPreferenceChanged-=changed;
    }
    // Po zapisie przez program plik na chwilę znika; czekamy, zanim uznamy to za zmianę nazwy.
    void Renamed(string from,string to){
        var wait=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};
        wait.Tick+=(_,_)=>{
            wait.Stop();
            if(closing)return;
            try{session.Rename(from,to);}catch(Exception ex){Error(ex);}
            Refresh(true);
        };
        wait.Start();
    }
    async void Refresh(bool force) {
        try {
            if(secondary){primary.Refresh(force);return;}
            if(force){SyncWallpaper(true);other?.SyncWallpaper(true);}
            if(reading){refreshPending|=force;return;}
            reading=true;
            List<Entry> next;
            var oldWarning=Layout.Warning;
            var folders=new Dictionary<string,string>(model.Folders);
            try{next=testing?items.Where(e=>e.Source==null).Concat(Layout.ReadFolders(folders)).ToList()
                :await System.Threading.Tasks.Task.Run(()=>Layout.Read(roots).Concat(Layout.ReadFolders(folders)).ToList());}
            finally{reading=false;if(refreshPending&&!closing){refreshPending=false;_ = Dispatcher.BeginInvoke(()=>Refresh(true));}}
            if(closing)return;
            if(force){ClearImages();other?.ClearImages();}
            var known=model.Json();
            model.Remember(next);
            if(!testing&&!model.ReadOnly&&model.Json()!=known&&File.Exists(data)){
                try{model.Save(data);}catch(Exception ex){if(force)Error(ex);}
            }
            force|=oldWarning!=Layout.Warning;
            if(force||!items.SequenceEqual(next)){
                foreach(var e in items.Except(next)){icons.Remove(e.Path);tiles.Remove(e);other?.icons.Remove(e.Path);other?.tiles.Remove(e);selected.Remove(e.Path);}
                items=next;Draw();other?.Draw();if(!testing){LoadIcons(items);other?.LoadIcons(items);}
            }
        }catch(Exception e){if(force)Error(e);else stats.Text="Nie udało się odświeżyć pulpitu. Naciśnij F5.";}
    }
    void Change(Action<Layout> edit) {
        try {
            if(presenting)return;var next=Layout.Parse(model.Json());edit(next);if(next.Json()!=model.Json())Apply(next);
        }catch(Exception e){Error(e);}
    }
    void Apply(Layout next){
        try{
            session.Persist(next);future.Clear();history.Add(model.Json());if(history.Count>50)history.RemoveAt(0);
            model=next;Changed();
        }catch(Exception e){Error(e);}
    }
    void Changed(){
        var owner=primary??this;
        owner.selected.Clear();owner.other?.selected.Clear();
        search.Clear();SyncScreens();
        // Po cofnięciu lub zmianie profilu zestaw grup-folderów może być inny.
        if(!owner.testing)owner.Refresh(false);
    }
    string Ask(string title,string initial,int limit=45) {
        var w=new Window{Title=title,Width=430,Height=205,ResizeMode=ResizeMode.NoResize,Background=B("#122138"),Topmost=true,
            WindowStartupLocation=host==null?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen};
        if(host==null)w.Owner=this;
        var stack=new StackPanel{Margin=new Thickness(22)};
        stack.Children.Add(Label(title,18,white,true));
        var input=new TextBox{Text=initial,MaxLength=limit,FontSize=16,Padding=new Thickness(6),Margin=new Thickness(0,12,0,14)};
        stack.Children.Add(input);
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=Right};
        var cancel=Btn("Anuluj",()=>w.DialogResult=false);cancel.IsCancel=true;row.Children.Add(cancel);
        var ok=Btn("Zapisz",()=>w.DialogResult=true,true);ok.IsDefault=true;row.Children.Add(ok);
        stack.Children.Add(row);w.Content=stack;w.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};
        return w.ShowDialog()==true?input.Text.Trim():null;
    }
    string testName;
    void Pair(Entry x,Entry y) => NewGroup(Chosen(x).Append(y).Distinct().ToArray());
    void NewGroup(params Entry[] entries) {
        var n=testName??Ask("Nazwa nowej grupy","");if(n==null)return;
        Change(m=>{m.Create(n,entries.Length==0?Chosen():entries);m.Order.Insert(0,n);if(secondary)m.Second.Add(n);});scroll.ScrollToTop();
    }
    void Rename(string g) {
        var n=Ask("Zmień nazwę grupy",g);if(n==null||n==g)return;
        Change(m=>m.Rename(g,n));
    }
    void Delete(string g) {
        if(MessageBox.Show("Usunąć grupę „"+g+"”?\nIkony wrócą do automatycznych kategorii. Pliki pozostaną na miejscu.",Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No,MessageBoxOptions.DefaultDesktopOnly)==MessageBoxResult.Yes)Change(m=>m.Delete(g));
    }
    static void Option(ItemsControl menu,string title,Action click) {
        var option=new MenuItem{Header=title};option.Click+=(_,_)=>click();menu.Items.Add(option);
    }
    void Open(Entry item) {
        try{Process.Start(new ProcessStartInfo(item.Path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(item.Path)});}
        catch(Exception ex){Error(ex);}
    }
    HashSet<string> selected=new(StringComparer.OrdinalIgnoreCase);
    Entry[] Chosen(Entry one=null)=>one!=null&&!selected.Contains(one.Path)?new[]{one}:displayed.Where(e=>selected.Contains(e.Path)&&Match(e)).ToArray();
    void MoveIcons(Entry e,string g)=>MoveIcons(Chosen(e),g);
    void MoveIcons(Entry[] set,string g)=>Change(m=>{foreach(var x in set.Where(x=>x.Source==null)){m.Assign(x.Path,g);if(x.Id!=null)m.Ids[x.Path]=x.Id;}m.Folded.Remove(g);});
    List<Entry> displayed=new();
    Entry anchor;
    void DropOn(Border b,Action<Entry> action,Entry skip=null) {
        b.AllowDrop=true;
        var original=b.Background;
        b.DragOver+=(_,e)=>{
            if(e.Data.GetDataPresent(DataFormats.FileDrop))return;
            var x=e.Data.GetData(typeof(Entry)) as Entry;
            e.Effects=x==null||x==skip||x.Source!=null?DragDropEffects.None:DragDropEffects.Move;
            if(e.Effects!=DragDropEffects.None)b.Background=B("#305466");e.Handled=true;
        };
        b.DragLeave+=(_,_)=>b.Background=original;
        b.Drop+=(_,e)=>{
            b.Background=original;
            if(e.Data.GetDataPresent(DataFormats.FileDrop))return;
            e.Handled=true;
            if(e.Data.GetData(typeof(Entry)) is Entry x && x!=skip && x.Source==null && items.Contains(x))Dispatcher.BeginInvoke(()=>action(x));
        };
    }
    Dictionary<Entry,Border> tiles=new();
    void ClearImages(){cards.Clear();tiles.Clear();icons.Clear();iconRequest++;}
    Border Tile(Entry entry,double width) {
        if(tiles.TryGetValue(entry,out var cached)){
            if(cached.Parent is WrapPanel parent)parent.Children.Remove(cached);
            cached.Width=width;cached.BorderBrush=selected.Contains(entry.Path)?B(mint):Brushes.Transparent;
            displayed.Add(entry);return cached;
        }
        displayed.Add(entry);
        var stack=new StackPanel();
        if(!icons.TryGetValue(entry.Path,out var img)&&testing)icons[entry.Path]=img=Shell.Icon(entry.Path);
        int size=model.IconSize;
        if(img!=null)stack.Children.Add(new Image{Source=img,Width=size,Height=size,Margin=new Thickness(0,0,0,5)});
        else stack.Children.Add(Label("◈",size*.75,mint));
        var name=Label(entry.Name,12.5+(size-34)/11.0);
        name.TextAlignment=TextAlignment.Center;name.TextWrapping=TextWrapping.Wrap;name.MaxHeight=34+(size-34)/3.0;
        stack.Children.Add(name);
        var b=new Border{Width=width,Height=TileHeight,Padding=new Thickness(4,7,4,0),Background=Brushes.Transparent,Child=stack,
            CornerRadius=new CornerRadius(10),ToolTip=(Path.GetExtension(entry.Path).ToLowerInvariant() is ".lnk" or ".url" or ".appref-ms"?"Skrót • ":"")+(Path.GetDirectoryName(entry.Path)==roots[1]?"Publiczny":"Osobisty")+"\n"+entry.Path,Cursor=Cursors.Hand};
        b.BorderThickness=new Thickness(2);b.BorderBrush=selected.Contains(entry.Path)?B(mint):Brushes.Transparent;
        b.ContextMenu=new ContextMenu();
        b.ContextMenuOpening+=(_,_)=>{
            var menu=b.ContextMenu;menu.Items.Clear();
            FillIconMenu(menu,entry);
        };
        Point? start=null;
        b.MouseEnter+=(_,_)=>b.Background=B("#2A4059");
        b.MouseLeave+=(_,_)=>b.Background=b.IsKeyboardFocused?B("#2A4059"):Brushes.Transparent;
        b.Focusable=true;b.FocusVisualStyle=null;
        System.Windows.Automation.AutomationProperties.SetName(b,entry.Name);
        b.GotKeyboardFocus+=(_,_)=>{b.Background=B("#2A4059");b.BringIntoView();};
        b.LostKeyboardFocus+=(_,_)=>b.Background=Brushes.Transparent;
        b.KeyDown+=(_,e)=>{
            if(e.Key==Key.Enter){e.Handled=true;Open(entry);}
            else if(e.Key==Key.Space){e.Handled=true;if(!selected.Add(entry.Path))selected.Remove(entry.Path);anchor=entry;SelectionChanged();}
            else if(e.Key is Key.Left or Key.Right or Key.Up or Key.Down){
                e.Handled=true;
                b.MoveFocus(new TraversalRequest(e.Key==Key.Left?FocusNavigationDirection.Left:e.Key==Key.Right?FocusNavigationDirection.Right:
                    e.Key==Key.Up?FocusNavigationDirection.Up:FocusNavigationDirection.Down));
            }
        };
        b.MouseLeftButtonDown+=(_,e)=>{
            b.Focus();
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){
                int i=displayed.IndexOf(anchor),j=displayed.IndexOf(entry);
                if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)&&i>=0){
                    for(int k=Math.Min(i,j);k<=Math.Max(i,j);k++)selected.Add(displayed[k].Path);
                }else{if(!selected.Add(entry.Path))selected.Remove(entry.Path);anchor=entry;}
                start=null;e.Handled=true;SelectionChanged();return;
            }
            anchor=entry;
            if(e.ClickCount==2){start=null;Open(entry);}else start=e.GetPosition(b);
        };
        b.MouseLeftButtonUp+=(_,_)=>{if(start!=null&&selected.Count>0&&!selected.Contains(entry.Path)){selected.Clear();SelectionChanged();}start=null;};
        b.MouseMove+=(_,e)=>{
            if(e.LeftButton==MouseButtonState.Released)start=null;
            if(!presenting&&start.HasValue&&(e.GetPosition(b)-start.Value).Length>6) {
                start=null;DragDrop.DoDragDrop(b,new DataObject(typeof(Entry),entry),DragDropEffects.Move);
                b.Background=Brushes.Transparent;
            }
        };
        if(presenting)b.ToolTip=null;else if(entry.Source==null)DropOn(b,x=>Pair(x,entry),entry);
        tiles[entry]=b;return b;
    }
    double TileHeight=>model.IconSize+55+(model.IconSize-34)/4.0;
    int drawnSize=34;
    Entry FirstResult()=>displayed.FirstOrDefault(e=>e.Name.Contains(filter,StringComparison.CurrentCultureIgnoreCase))??displayed.FirstOrDefault();
    record GroupView(Border Element,List<Entry> Items,double Width,bool Folded,bool Starred,bool Presenting,int Opacity);
    Dictionary<string,GroupView> cards=new();
    void Draw() {
        ApplyTheme(model.Light);
        if(drawnSize!=model.IconSize){drawnSize=model.IconSize;tiles.Clear();cards.Clear();}
        if(scroll.ActualWidth<100)return;
        if(secondary&&!primary.testing&&items.Count>0&&icons.Count==0&&iconRequest==0)LoadIcons(items);
        var previous=cards;
        cards=new();
        loosePanel=null;displayed.Clear();columns.Children.Clear();columns.ColumnDefinitions.Clear();
        var width=scroll.ActualWidth-22;
        int count=Math.Max(1,(int)(width/385));
        var lists=new StackPanel[count];var heights=new double[count];
        for(int i=0;i<count;i++){
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            var s=lists[i]=new StackPanel();Grid.SetColumn(s,i);columns.Children.Add(s);
        }
        int per=Math.Max(1,(int)((width/count-40)/(model.IconSize+53)));
        double cell=(width/count-42)/per;
        int shown=0,groups=0;
        bool Match(string s)=>s.Contains(filter,StringComparison.CurrentCultureIgnoreCase);
        var grouped=items.GroupBy(model.Category).ToDictionary(x=>x.Key,x=>x.ToList());
        foreach(var g in model.Sorted()) {
            if(!OnThisScreen(g)||presenting&&(model.PrivateGroups.Count==0||model.PrivateGroups.Contains(g)))continue;
            bool custom=model.Groups.Contains(g);
            var set=grouped.GetValueOrDefault(g,new List<Entry>()).Where(x=>Match(g)||Match(x.Name)).ToList();
            if(set.Count==0&&(!custom||!Match(g)))continue;
            shown+=set.Count;groups++;
            int col=Array.IndexOf(heights,heights.Min());
            heights[col]+=72+Math.Max(1,Math.Ceiling((double)set.Count/per))*TileHeight;
            bool folded=model.Folded.Contains(g)&&filter=="";
            bool starred=model.Stars.Contains(g);
            if(previous.TryGetValue(g,out var saved)&&saved.Items.SequenceEqual(set)&&saved.Width==cell&&saved.Folded==folded&&
               saved.Starred==starred&&saved.Presenting==presenting&&saved.Opacity==model.Opacity){
                if(saved.Element.Parent is StackPanel owner)owner.Children.Remove(saved.Element);
                cards[g]=saved;lists[col].Children.Add(saved.Element);
                if(g==Layout.Loose)loosePanel=saved.Element;
                if(!folded)displayed.AddRange(set);else heights[col]-=Math.Max(1,Math.Ceiling((double)set.Count/per))*TileHeight;
                continue;
            }
            var panel=new StackPanel();
            var card=new Border{Child=panel,Padding=new Thickness(10,10,10,9),Margin=new Thickness(7),
                BorderBrush=B(custom?"#397770":"#293D55"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16),Background=B($"#{model.Opacity*255/100:X2}102037")};
            cards[g]=new(card,set,cell,folded,starred,presenting,model.Opacity);
            if(g==Layout.Loose)loosePanel=card;
            var head=new DockPanel{Height=32,Margin=new Thickness(6,0,4,6)};
            var colors=new[]{"#FFD693",mint,"#A7BEFF","#FFD28B","#79D2FF","#F0AECC","#CAA9FF","#72E4D8","#A2D8AF","#FFD28B",muted};
            var color=custom?mint:colors[Array.IndexOf(Layout.Categories,g)];
            var mark=new Border{Width=4,Height=17,CornerRadius=new CornerRadius(2),Background=B(color),Margin=new Thickness(0,0,10,0)};
            Add(head,mark,Dock.Left);
            bool fromFolder=model.Folders.ContainsKey(g);
            if(custom&&!fromFolder&&!presenting)DropOn(card,x=>MoveIcons(x,g));
            if(!presenting&&(custom||g==Layout.Loose))AcceptFiles(card,g,fromFolder);
            Button opts=null;opts=Btn("•••",()=>GroupMenu(opts,g));opts.Padding=new Thickness(8,3,8,3);opts.ToolTip="Opcje grupy";opts.Visibility=presenting?Visibility.Collapsed:Visibility.Visible;Add(head,opts,Dock.Right);

            var collapse=Btn(folded?"＋":"−",()=>Change(m=>Flip(m.Folded,g)));
            collapse.IsEnabled=!presenting;collapse.Padding=new Thickness(7,3,7,3);collapse.ToolTip=folded?"Rozwiń":"Zwiń";Add(head,collapse,Dock.Right);
            Add(head,Label("  "+set.Count+"  ",13,muted),Dock.Right);
            var title=Label((model.Stars.Contains(g)?"★ ":"")+g,16,color,true);
            title.ToolTip=g+" • przeciągnij na nagłówek innej grupy";
            Point? from=null;
            title.MouseLeftButtonDown+=(_,e)=>from=e.GetPosition(title);
            title.MouseMove+=(_,e)=>{
                if(e.LeftButton==MouseButtonState.Released)from=null;
                if(!presenting&&from.HasValue&&(from.Value-e.GetPosition(title)).Length>6){
                    from=null;DragDrop.DoDragDrop(title,new DataObject("PulpitPlus.Group",g),DragDropEffects.Move);
                }
            };
            head.AllowDrop=!presenting;
            head.DragOver+=(_,e)=>{
                if(e.Data.GetData("PulpitPlus.Group") is string name){
                    e.Effects=name!=g&&model.Sorted().Contains(name)?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
                }
            };
            head.Drop+=(_,e)=>{
                if(e.Data.GetData("PulpitPlus.Group") is string name&&name!=g&&model.Sorted().Contains(name)){
                    e.Handled=true;Dispatcher.BeginInvoke(()=>Change(m=>{
                        var order=m.Sorted();order.Remove(name);order.Insert(order.IndexOf(g),name);m.Order=order;
                        foreach(var list in new[]{m.Second,m.Stars})if(list.Contains(name)!=list.Contains(g))Flip(list,name);
                    }));
                }
            };
            head.Children.Add(title);panel.Children.Add(head);
            if(folded){heights[col]-=Math.Max(1,Math.Ceiling((double)set.Count/per))*TileHeight;lists[col].Children.Add(card);continue;}
            var wrap=new WrapPanel();
            foreach(var e in set)wrap.Children.Add(Tile(e,cell));
            if(set.Count==0){var tip=Label(fromFolder?"Folder jest pusty lub niedostępny":"Przeciągnij ikonę tutaj",14,muted);tip.Margin=new Thickness(15,22,0,22);wrap.Children.Add(tip);}
            panel.Children.Add(wrap);lists[col].Children.Add(card);
        }
        if(groups==0)lists[0].Children.Add(Label("Brak pasujących ikon",18,muted));
        createButton.IsEnabled=shortcutButton.IsEnabled=!presenting;
        settingsButton.Content=presenting?"Zakończ pokaz":"Opcje";
        summary=presenting?"Tryb prezentacji":$"Ikony  {shown} / {items.Count}   •   Grupy  {groups}"+(Layout.Warning==null?"":"   •   "+Layout.Warning);
        SelectionChanged();
        redo.IsEnabled=future.Count>0&&!presenting;redo.Opacity=redo.IsEnabled?1:.45;
        undo.IsEnabled=history.Count>0&&!presenting;undo.Opacity=undo.IsEnabled?1:.45;
    }
    void Toggle() {
        if(secondary){primary.Detach();return;}
        if(host!=null){Detach();return;}
        try{
            AttachScreen(Forms.Screen.PrimaryScreen);SyncScreens();
            tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath),Text=Title,Visible=true};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Wróć do okna",null,(_,_)=>Dispatcher.BeginInvoke(Detach));
            menu.Items.Add("Zakończ",null,(_,_)=>Dispatcher.BeginInvoke(Close));
            tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Dispatcher.BeginInvoke(Detach);
            Hide();
        }catch(Exception e){Detach();if(testName!=null)throw;Error(e);}
    }
    void Detach() {
        repin=false;Unpin();
        ShowActivated=true;tray?.Dispose();tray=null;Content=root;mode.Content="Przypnij do pulpitu";if(WindowState==WindowState.Minimized)WindowState=WindowState.Maximized;Show();Activate();SyncWallpaper(true);Draw();
    }
    [STAThread] static int Main(string[] args) {
        if(args.Contains("--enable-autostart")||args.Contains("--disable-autostart")){
            try{Login.Set(args.Contains("--enable-autostart"));return 0;}catch(Exception ex){Error(ex);return 1;}
        }
        bool test=args.Contains("--test");
        using var mutex=new System.Threading.Mutex(true,test?"PulpitPlusTest":"PulpitPlusMain",out bool first);
        if(!first){if(args.Contains("--startup"))return 0;MessageBox.Show("Pulpit Plus jest już uruchomiony. Sprawdź pulpit lub pasek zadań.");return 0;}
        try {
            var app=new Application();
            var w=new Board(test);
            if(!test&&args.Contains("--startup")){
                w.ShowActivated=false;w.WindowState=WindowState.Minimized;w.Loaded+=(_,_)=>w.AutoPin();
            }
            if(test) {
                if(args.Contains("--minimized")){w.ShowActivated=false;w.WindowState=WindowState.Minimized;}
                w.ShowInTaskbar=false;w.Left=-9000;w.Top=-9000;w.WindowStartupLocation=WindowStartupLocation.Manual;
                w.Loaded+=(_,_)=>w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>w.Test(args)));
            }
            app.Run(w);return 0;
        }catch(Exception e){if(test)File.WriteAllText(File.Exists("test-error.txt")?"test-error-"+Guid.NewGuid()+".txt":"test-error.txt",e.ToString());else Error(e);return 1;}
    }
}
