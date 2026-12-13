using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using static Strata.Art;

namespace Strata
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                var app=new Application();
                var main=new Shell();
                app.Run(main.View);
            }
            catch(Exception e) { MessageBox.Show(e.GetBaseException().Message,"Strata",MessageBoxButton.OK,MessageBoxImage.Error); }
        }
    }
    public sealed partial class Shell
    {
        public readonly Window View;
        T Get<T>(string id) where T:class => (T)View.FindName(id);
        Button Btn(string id) => Get<Button>(id);
        TextBlock Txt(string id) => Get<TextBlock>(id);
        StackPanel Stack(string id) => Get<StackPanel>(id);
        readonly ListBox results;
        readonly TextBox search;
        readonly DispatcherTimer progress=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(180) };
        readonly DispatcherTimer debounce=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(260) };
        readonly Stopwatch timer=new Stopwatch();
        CancellationTokenSource scanStop,filterStop;
        DiskScan scan;
        Entry location;
        int tab, risk=-1, order=4, days=90, request;
        bool busy, cleaning, closed, ready;
        string disk=Path.GetPathRoot(Environment.SystemDirectory);
        readonly Brush mint=B("#62E4C8"), muted=B("#9EB0C9");
        bool Admin => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        public Shell(bool auto=true)
        {
            var args=Environment.GetCommandLineArgs();
            if(args.Length==3 && args[1]=="--drive" && args[2].Length==2 && args[2][1]==':' &&
                DriveInfo.GetDrives().Any(x=>x.Name==args[2]+"\\" && x.IsReady &&
                    (x.DriveType==DriveType.Fixed || x.DriveType==DriveType.Removable))) disk=args[2]+"\\";
            using (var stream=typeof(Shell).Assembly.GetManifestResourceStream("Window.xaml"))
                View=(Window)XamlReader.Load(stream);
            WindowChrome.SetWindowChrome(View,new WindowChrome { CaptionHeight=0, ResizeBorderThickness=new Thickness(6), CornerRadius=new CornerRadius(0), GlassFrameThickness=new Thickness(0), UseAeroCaptionButtons=false });
            Rect area=SystemParameters.WorkArea;
            View.Width=Math.Min(View.Width,area.Width-12);
            View.Height=Math.Min(View.Height,area.Height-10);
            if (area.Height<680 || area.Width<1040)
            {
                var grid=Get<Grid>("WindowGrid");
                var scale=Math.Min(1.0,Math.Min((area.Height-14)/660,(area.Width-14)/1040));
                grid.LayoutTransform=new ScaleTransform(scale,scale);
                View.MinWidth=1030*scale; View.MinHeight=648*scale;
                View.Width=Math.Min(1240*scale,area.Width-10); View.Height=Math.Min(826*scale,area.Height-10);
            }
            View.SizeChanged+=(s,e)=> Get<RowDefinition>("HeroRow").Height=new GridLength(View.ActualHeight<740?150:181);
            View.Closed+=(s,e)=>{closed=true; duplicateStop?.Cancel();scanStop?.Cancel(); filterStop?.Cancel(); progress.Stop(); debounce.Stop();};
            View.Closing+=(s,e)=>{if(cleaning)e.Cancel=true;};
            Get<Grid>("Top").MouseLeftButtonDown+=(s,e)=>{
                if(e.ClickCount==2) Maximize();
                else if(e.LeftButton==MouseButtonState.Pressed) View.DragMove();
            };
            Get<Image>("Waves").Source=Terrain();
            results=Get<ListBox>("Results");
            Get<Canvas>("Map").SizeChanged+=(s,e)=>{if(ready && tab==3)DrawMap();};
            results.SizeChanged+=(s,e)=>{
                if(!e.WidthChanged || e.NewSize.Width<=100)return;
                View.Resources["RowWidth"]=e.NewSize.Width-20.0;
            };
            search=Get<TextBox>("Search");
            results.SelectionChanged+=(s,e)=>Details(results.SelectedItem as Row);
            results.MouseDoubleClick+=(s,e)=>{
                var item=ItemsControl.ContainerFromElement(results,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(item!=null) Drill((item.Content as Row)?.Item);
            };
            results.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Drill((results.SelectedItem as Row)?.Item);};
            search.TextChanged+=(s,e)=>{
                Txt("Placeholder").Visibility=Visible(search.Text==""); Btn("Clear").Visibility=Visible(search.Text!="");
                debounce.Stop(); debounce.Start();
            };
            debounce.Tick+=(s,e)=>{debounce.Stop();Refresh();};
            progress.Tick+=(s,e)=>Progress();
            Btn("Clear").Click+=(s,e)=>search.Clear();
            Btn("Suggested").Click+=(s,e)=>{
                if(!ready)return;
                if(tab==4)AskCopies();else ReviewGroups();
            };
            Btn("Scan").Click+=(s,e)=>{if(busy)scanStop.Cancel();else Start(disk);};
            Btn("DriveButton").Click+=(s,e)=>Drives();
            Btn("Bin").Content=Label("bin","Корзина",muted,13);
            Btn("Bin").Click+=(s,e)=>Launch("explorer.exe","shell:RecycleBinFolder");
            Btn("Skipped").Click+=(s,e)=>ShowIssues();
            Btn("Back").Content=Icon("back",muted);
            Btn("Back").ToolTip="На уровень выше";
            Btn("Back").Click+=(s,e)=>Up();
            Btn("Sort").Click+=(s,e)=>SortMenu();
            Btn("CloseDialog").Click+=(s,e)=>Dismiss();
            var actions=Stack("WindowActions");
            actions.Children.Add(IconButton("help","Справка и настройки",Help));
            actions.Children.Add(IconButton("min","Свернуть",()=>View.WindowState=WindowState.Minimized));
            actions.Children.Add(IconButton("max","Развернуть / восстановить",Maximize));
            actions.Children.Add(IconButton("close","Закрыть",()=>View.Close()));
            View.PreviewKeyDown+=(s,e)=>{
                if (Get<Grid>("Shade").IsVisible)
                {
                    if(e.Key==Key.Escape){ Dismiss(); e.Handled=true; }
                    return;
                }
                if(e.Key==Key.F5 && !busy)Start(disk);
                if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control){if(tab==3)Switch(1);search.Focus();search.SelectAll();e.Handled=true;}
                if(e.Key==Key.Escape && search.Text!="")search.Clear();
                if(e.Key==Key.Back && !search.IsKeyboardFocused && (tab==1 || tab==3))Up();
            };
            Nav(); Capacity(); Details(null);
            Empty("Выберите диск","Запустите сканирование для разбора файлов.");
            Btn("Scan").Content=Label("scan","Сканировать",B("#082B29"),18);
            if(auto) View.ContentRendered+=(s,e)=>{if(scan==null)Start(disk);};
        }
        static Visibility Visible(bool show) => show?Visibility.Visible:Visibility.Collapsed;
        void Maximize()
        {
            View.WindowState=View.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
        }
        Button Make(string title,Action click,string icon=null,string style=null)
        {
            var button=new Button();
            button.Style=style==null?(Style)View.FindResource(typeof(Button)):(Style)View.FindResource(style);
            button.Content=icon==null?(object)title:Label(icon,title,button.Foreground);
            button.Click+=(s,e)=>click();
            return button;
        }
        Button IconButton(string icon,string tip,Action click)
        {
            var btn=Make("",click,null,"Quiet");
            btn.Content=Icon(icon,muted,icon=="help"?18:13);
            btn.Width=icon=="help"?48:40; btn.Height=35; btn.ToolTip=tip; return btn;
        }
        void Nav()
        {
            var tabs=Stack("Tabs"); tabs.Children.Clear();
            string[] captions={"Обзор","Все файлы","Давние","Карта","Крупные"};
            string[] icons={"overview","folder","clock","map","large"};
            for(int i=0;i<captions.Length;i++)
            {
                int n=i;
                var b=Make("",()=>Switch(n),null,"Quiet");
                b.Padding=new Thickness(10,9,10,9);
                b.Margin=new Thickness(2,0,2,0);
                if(tab==i){b.Background=B("#1B3539");b.Foreground=mint;}
                b.Content=Label(icons[i],captions[i],b.Foreground,15);
                tabs.Children.Add(b);
            }
            Filters();
        }
        void Switch(int n)
        {
            if (!((tab==1 || tab==3) && (n==1 || n==3))) location=scan?.Root;
            tab=n; risk=-1; search.Clear(); order=n==1 || n==4?0:4;
            Nav();Refresh();
        }
        void Drill(Entry e)
        {
            if(e==null)return;
            if(!e.Folder || e.Rule==Rules.Link){ShowInExplorer(e);return;}
            if(tab!=3)tab=1;
            location=e; risk=-1; order=0; search.Clear(); Nav(); Refresh();
        }
        void Up()
        {
            if(search.Text!=""){search.Clear();return;}
            if(location?.Parent!=null)Drill(location.Parent);
        }
        void Filters()
        {
            var filters=Stack("Filters"); filters.Children.Clear();
            if(tab==4)
            {
                var size=Make(Format.Size(largeLimit)+"+",()=>Choices("Минимальный размер",new[]{"10 МБ","50 МБ","100 МБ","500 МБ","1 ГБ","5 ГБ"},
                    n=>{largeLimit=new long[]{10,50,100,500,1024,5120}[n]*1048576L;Filters();Refresh();}),"large");
                size.FontSize=12;size.Padding=new Thickness(8,5,8,5);size.Margin=new Thickness(0,0,6,0);filters.Children.Add(size);
            }
            if(tab==2)
            {
                var age=Make(days+"+ дней",()=>Choices("Срок без активности",new[]{"30 дней","90 дней","180 дней","365 дней"},
                    n=>{days=new[]{30,90,180,365}[n];Filters();Refresh();}),"clock");
                age.FontSize=12;age.Padding=new Thickness(8,5,8,5);age.Margin=new Thickness(0,0,6,0);filters.Children.Add(age);
            }
            string[] names={"Все","Можно очистить","Проверить","Защищено"};
            for(int i=0;i<4;i++)
            {
                int n=i-1;
                var b=Make(names[i],()=>{risk=n;Filters();Refresh();},null,"Quiet");
                b.FontSize=13; b.Padding=new Thickness(10,5,10,5); b.Margin=new Thickness(0,0,3,0);
                if(n==risk){b.Background=B("#273548");b.Foreground=B("#F2F6FF");}
                filters.Children.Add(b);
            }
            Btn("Sort").Content=Label("sort",new[]{"Размер","Изменение","Доступ","Имя","Приоритет"}[order],muted,14);
            Btn("Back").Visibility=Visible((tab==1 || tab==3) && location?.Parent!=null);
            Get<Border>("SearchFrame").Visibility=Visible(tab!=3);
            Btn("Sort").Visibility=Visible(tab!=3);
            Get<Canvas>("Map").Visibility=Visible(tab==3 && ready);
            results.Visibility=Visible(tab!=3);
            if(tab==3)
            {
                filters.Children.Clear();
                var asList=Make("Списком",()=>Switch(1),"folder");
                asList.FontSize=12;asList.Padding=new Thickness(9,5,9,5);
                filters.Children.Add(asList);
                var note=Paragraph("Площадь блока показывает размер. Двойной щелчок открывает папку.",12,muted);
                note.Margin=new Thickness(12,4,0,0);
                filters.Children.Add(note);
            }
            bool showSuggested=tab==0 && ready && scan.Suggested.Count>0;
            Btn("Suggested").Visibility=Visible(showSuggested || (tab==4 && ready));
            Btn("Suggested").ToolTip=tab==4?"Поиск совпадений по размеру и SHA-256":"Выбрать кэши и временные файлы по группам";
            if(tab==4) Btn("Suggested").Content=Label("copy","Дубликаты",mint,13);
            if(showSuggested)
                Btn("Suggested").Content=Label("spark","К очистке  "+Format.Size(scan.Suggested.Sum(x=>x.Bytes)),mint,14);
            Txt("ListTitle").Text=tab==0?"Разбор диска":tab==3?"Карта  ·  "+(location?.Full??disk):tab==4?"Крупные файлы":tab==1?(location?.Full??disk):"Давние файлы";
            Txt("ListTitle").ToolTip=tab==1 || tab==3?location?.Full:"";
            Txt("Placeholder").Text=tab==1?"Поиск в папке":"Поиск в списке";
        }
        void SortMenu() => Choices("Сортировка", new[]{"Сначала крупные","Давно не изменялись","Давняя дата доступа","По имени","Сначала кандидаты на очистку"},i=>{order=i;Filters();Refresh();});
        public void Capacity()
        {
            try
            {
                var info=new DriveInfo(disk);
                long total=info.TotalSize,free=info.AvailableFreeSpace;
                var name=String.IsNullOrWhiteSpace(info.VolumeLabel)?"Локальный диск":info.VolumeLabel;
                string caption=name+" ("+disk.Substring(0,2)+")";
                var label=Label("drive",caption.Length>35?caption.Substring(0,32)+"…":caption,mint,16);
                var down=Icon("down",mint,11);down.Margin=new Thickness(12,0,0,0);
                label.Children.Add(down); Btn("DriveButton").Content=label;
                double used=total>0?1-(double)free/total:0;
                Get<Image>("Gauge").Source=Dial(used);
                Txt("Percent").Text=Math.Round(used*100)+"%";
                Txt("Free").Text=Format.Size(free);
                Txt("Used").Text="Занято "+Format.Size(total-free)+" из "+Format.Size(total)+"  ·  "+info.DriveFormat;
            }
            catch
            {
                Btn("DriveButton").Content="Выбрать диск  ▾";Txt("Free").Text="—";Txt("Used").Text="Том недоступен";
                Txt("Percent").Text="—";Get<Image>("Gauge").Source=Dial(0);
            }
        }
        void Drives()
        {
            var choices=new StackPanel();
            foreach(var d in DriveInfo.GetDrives())
            {
                try
                {
                    if(!d.IsReady || (d.DriveType!=DriveType.Fixed && d.DriveType!=DriveType.Removable && d.DriveType!=DriveType.Ram))continue;
                    string name=d.Name;
                    string caption=name.Substring(0,2)+"    "+(d.VolumeLabel==""?"Локальный диск":d.VolumeLabel)+"    ·    "+Format.Size(d.AvailableFreeSpace)+" свободно из "+Format.Size(d.TotalSize);
                    var b=Make(caption,()=>{Dismiss();Start(name);},"drive");
                    b.HorizontalContentAlignment=HorizontalAlignment.Left;
                    b.Margin=new Thickness(0,3,0,3);b.Padding=new Thickness(14,12,14,12);
                    if(name==disk){b.BorderBrush=mint;b.Foreground=mint;}
                    choices.Children.Add(b);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            choices.Children.Add(Paragraph("Нажмите на диск, чтобы начать полное сканирование. Недоступные папки и ссылки попадут в список пропусков.",13,muted));
            Dialog("Выберите диск",Scroll(choices),Make("Отмена",Dismiss));
        }
        void Empty(string title,string body)
        {
            Stack("Empty").Visibility=Visible(!String.IsNullOrEmpty(title));
            Txt("EmptyTitle").Text=title; Txt("EmptyText").Text=body;
            Get<ProgressBar>("ScanProgress").Visibility=Visible(busy);
        }
        void Progress()
        {
            if(!busy)return;
            Txt("EmptyTitle").Text=Format.Count(scan.Files)+" файлов  ·  "+Format.Size(Interlocked.Read(ref scan.Total));
            Txt("EmptyText").Text=scan.Current.Length>108?"…"+scan.Current.Substring(scan.Current.Length-105):scan.Current;
            Txt("Status").Text="Проверка "+disk+"    ·    Папок "+Format.Count(scan.Folders)+"    ·    Пропущено "+Format.Count(scan.Skips);
            Txt("ScanLabel").Text="Сканирование   "+timer.Elapsed.ToString(@"mm\:ss");
        }
        public async void Start(string drive)
        {
            if(cleaning)return;
            scanStop?.Cancel(); filterStop?.Cancel(); ++request;
            var stop=scanStop=new CancellationTokenSource();
            disk=drive; Capacity();
            busy=true; ready=false; mapBlocks.Clear(); mapSelection=null;
            var current=scan=new DiskScan(drive);
            search.Clear(); tab=0; risk=-1; order=4; location=null; Nav();
            results.ItemsSource=null; Details(null);
            Btn("Skipped").Visibility=Visibility.Collapsed;
            Btn("Scan").Content=Label("stop","Остановить",B("#082B29"),15);
            timer.Restart();progress.Start();Empty("Читаем каталоги","");Progress();
            string failure=null;
            try { await Task.Run(()=>current.Run(stop.Token),stop.Token); }
            catch(OperationCanceledException){ failure="Сканирование остановлено"; }
            catch(Exception e){ failure="Не удалось проверить диск. "+e.Message; }
            if(closed || current!=scan)return;
            if(stop.IsCancellationRequested)failure="Сканирование остановлено";
            busy=false; timer.Stop(); progress.Stop();
            Btn("Scan").Content=Label("scan","Сканировать снова",B("#082B29"),17);
            Txt("ScanLabel").Text=failure==null?"Проверено в "+DateTime.Now.ToString("HH:mm")+"   ·   "+timer.Elapsed.TotalSeconds.ToString("0.0")+" с":"Проверка прервана";
            if(failure!=null){Empty(failure,"Попробуйте снова или выберите другой диск.");Txt("Status").Text=failure;Details(null);return;}
            ready=true; location=scan.Root;
            Btn("Skipped").Content="Пропуски  ·  "+Format.Count(scan.Skips);
            Btn("Skipped").Visibility=Visible(scan.Skips>0);
            Capacity();Filters();Refresh();
        }
        static int Priority(Entry e)
        {
            if(e.Rule.Risk==2)return 3;
            if(e.Bytes<1024*1024)return 2;
            if(e.Rule.Risk==0 || e.Rule.Action==ActionType.Archive || e.Rule.Action==ActionType.Replay)return 0;
            return 1;
        }
        async void Refresh()
        {
            if(!ready || busy || closed)return;
            int id=++request;
            filterStop?.Cancel();
            var token=(filterStop=new CancellationTokenSource()).Token;
            string term=search.Text.Trim();
            int category=risk, page=tab, sort=order;
            var at=location; var data=scan; long cutoff=Format.Before(days), limit=largeLimit;
            if(page==3)
            {
                results.ItemsSource=null;
                BuildMap(at);
                return;
            }
            IEnumerable<Entry> source=page==0?data.Overview:page==2?data.Aged:page==4?data.All:
                (term==""?at.Children.AsEnumerable():at.Descendants().Skip(1));
            results.ItemsSource=null;
            Empty("Собираем список…","");
            try
            {
                var rows=await Task.Run(()=>{
                    var hits=new List<Entry>();
                    foreach(var e in source)
                    {
                        token.ThrowIfCancellationRequested();
                        if(page==4 && (e.Folder || e.Bytes<limit))continue;
                        if(category>=0 && category!=e.Rule.Risk)continue;
                        if(page==2 && e.Latest>=cutoff)continue;
                        if(term!="" && e.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0 &&
                            e.Rule.Title.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0 &&
                            (term.IndexOf('\\')<0 || e.Full.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0))continue;
                        hits.Add(e);
                    }
                    hits.Sort((a,b)=>{
                        if(sort==1)return a.Write.CompareTo(b.Write);
                        if(sort==2)return a.Access.CompareTo(b.Access);
                        if(sort==3)return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name,b.Name);
                        if(sort==4)
                        {
                            int rank=Priority(a).CompareTo(Priority(b));
                            if(rank!=0)return rank;
                        }
                        return b.Bytes.CompareTo(a.Bytes);
                    });
                    long max=hits.Count==0?1:sort==4?hits[0].Bytes:hits.Max(x=>x.Bytes);
                    return hits.Select(x=>new Row(x,page,max)).ToList();
                },token);
                if(closed || id!=request || token.IsCancellationRequested)return;
                results.ItemsSource=rows;
                Empty(rows.Count==0?"Здесь пусто":"",at.Incomplete && page==1?"Есть пропуски. Смотрите список внизу окна.":"Измените фильтр или строку поиска.");
                if(rows.Count>0)
                {
                    results.SelectedIndex=0;results.ScrollIntoView(rows[0]);
                }
                else Details(null);
                Txt("Status").Text="Файлов "+Format.Count(data.Files)+"    ·    Папок "+Format.Count(data.Folders)+"    ·    В списке "+Format.Count(rows.Count)+
                    (page==2?(data.AccessDisabled?"    ·    Обновление доступа отключено":"    ·    По меткам Windows"):"");
            }
            catch(OperationCanceledException){}
        }
    }
}
