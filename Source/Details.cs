using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Input;
using static Strata.Art;

namespace Strata
{
    public sealed partial class Shell
    {
        TextBlock Paragraph(string text,double size=14,Brush color=null,bool bold=false)
        {
            return new TextBlock {
                Text=text, TextWrapping=TextWrapping.Wrap, FontSize=size,
                Foreground=color??B("#EAF0FB"), FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                Margin=new Thickness(0,4,0,5), LineHeight=Math.Ceiling(size*1.41)
            };
        }
        ScrollViewer Scroll(UIElement body) => new ScrollViewer {Content=body,MaxHeight=400,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        void Fact(string label,string value)
        {
            var grid=new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
            grid.Children.Add(Paragraph(label,13,muted));
            var text=Paragraph(value,13,B("#D9E4F4"),true);Grid.SetColumn(text,1);grid.Children.Add(text);
            Stack("Info").Children.Add(grid);
        }
        void Divider() => Stack("Info").Children.Add(new Border { Background=B("#293444"),Height=1,Margin=new Thickness(0,10,0,10) });
        void Details(Row row)
        {
            var info=Stack("Info");info.Children.Clear();
            var actions=Stack("Actions");actions.Children.Clear();
            Get<ScrollViewer>("InfoScroll").ScrollToTop();
            Get<Border>("InfoBadge").Visibility=Visible(row!=null);
            if(row==null)
            {
                info.Children.Add(Paragraph(busy?"Проверяем "+disk:"Что означают метки",21,null,true));
                info.Children.Add(Paragraph("Можно очистить",15,mint,true));
                info.Children.Add(Paragraph("Распознаны временные данные. Перед очисткой вы увидите список подходящих файлов.",13,muted));
                info.Children.Add(Paragraph("Проверить",15,B("#F4C27A"),true));
                info.Children.Add(Paragraph("Возможны личные данные, архивы и локальный прогресс.",13,muted));
                info.Children.Add(Paragraph("Защищено",15,B("#ADBDF5"),true));
                info.Children.Add(Paragraph("Ручное удаление через Strata заблокировано.",13,muted));
                return;
            }
            var item=row.Item;
            Get<Border>("InfoBadge").Background=row.BadgeBg;
            Txt("InfoRisk").Text=row.Badge;Txt("InfoRisk").Foreground=row.BadgeColor;
            var heading=new Grid();
            heading.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
            heading.ColumnDefinitions.Add(new ColumnDefinition());
            heading.Children.Add(new Border {Width=43,Height=43,CornerRadius=new CornerRadius(12),Background=row.Tint,
                Child=Icon(item.Folder?item.Rule.Icon:"file",row.Color,22),VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,12,0)});
            var title=new StackPanel();
            var titleText=Paragraph(item.Name,18,null,true);
            titleText.MaxHeight=53;titleText.TextTrimming=TextTrimming.CharacterEllipsis;
            titleText.Margin=new Thickness(0);titleText.ToolTip=item.Name;
            title.Children.Add(titleText);
            var size=Paragraph(row.Size+(item.Folder?"   ·   Файлов "+Format.Count(item.Count):""),13,muted);
            size.Margin=new Thickness(0,2,0,0);title.Children.Add(size);Grid.SetColumn(title,1);heading.Children.Add(title);
            info.Children.Add(heading);
            var copy=new Button { Style=(Style)View.FindResource("Quiet"), BorderBrush=B("#293644"), Background=B("#0F1621"),
                Margin=new Thickness(0,13,0,7), Padding=new Thickness(10,8,10,8), HorizontalContentAlignment=HorizontalAlignment.Stretch, ToolTip="Скопировать путь"};
            var pathGrid=new Grid();
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition());
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var path=Paragraph(item.Full,12,B("#ACC0D6"));path.Margin=new Thickness(0,0,8,0);
            pathGrid.Children.Add(path);
            var symbol=Icon("copy",muted,14);Grid.SetColumn(symbol,1);pathGrid.Children.Add(symbol);
            copy.Content=pathGrid;copy.Click+=(s,e)=>{
                try{Clipboard.SetText(item.Full);symbol.Data=G("check");symbol.Stroke=mint;}catch{Message("Путь к файлу",item.Full);}
            };
            info.Children.Add(copy);
            info.Children.Add(Paragraph(item.Rule.Title==""?"Назначение папки":item.Rule.Title,15,null,true));
            info.Children.Add(Paragraph(item.Rule.Description,13.5,B("#B6C5D8")));
            if(item.Incomplete)info.Children.Add(Paragraph("Часть данных недоступна или пропущена. Показан доступный объём.",12,B("#F4C27A")));
            Divider();
            if(item.Played>0)Fact("Запуск Steam",Format.Date(item.Played));
            Fact("Изменение",Format.Date(item.Write));
            Fact("Доступ Windows",Format.Date(item.Access));
            if(tab==2 || scan.AccessDisabled)
                info.Children.Add(Paragraph(scan.AccessDisabled?"Обновление даты доступа на NTFS отключено. Метка может быть устаревшей.":"Доступ учитывает фоновые процессы. Дата запуска программы может отличаться.",12,muted));
            var pair=new Grid();
            pair.ColumnDefinitions.Add(new ColumnDefinition());
            var show=Make("Проводник",()=>ShowInExplorer(item),"open");
            show.ToolTip="Показать расположение в Проводнике";
            pair.Children.Add(show);
            if(item.Folder && item.Rule!=Rules.Link)
            {
                pair.ColumnDefinitions.Add(new ColumnDefinition());
                var drill=Make("Внутри",()=>Drill(item),"folder");
                drill.Margin=new Thickness(8,0,0,0);Grid.SetColumn(drill,1);pair.Children.Add(drill);
            }
            actions.Children.Add(pair);
            if(item.Rule.Action!=ActionType.None)
            {
                var targets=item.Descendants().Where(e=>e.Rule==item.Rule && Rules.Eligible(e)).ToList();
                if(targets.Count>0 && RecycleSupported(targets[0]))
                {
                    var button=Make("Проверить  ·  "+Format.Size(targets.Sum(x=>x.Bytes)),()=>Review(item,targets,false),"bin","Accent");
                    button.Margin=new Thickness(0,8,0,0);actions.Children.Add(button);
                }
                else
                {
                    string note=item.Rule.Risk==0?"Нет подходящих файлов. Для кэша нужен возраст от суток, для журналов и временных файлов — от 7 дней.":"Проверьте этот объект вручную в Проводнике.";
                    info.Children.Add(Paragraph(note,12,muted));
                }
            }
            if(item.Rule.Action==ActionType.Temp || item.Rule==Rules.Disk || (item.Folder && item.Name.Equals("Windows",StringComparison.OrdinalIgnoreCase)))
            {
                var settings=Make("Очистка Windows",()=>Launch("ms-settings:storagesense"),"windows","Quiet");
                settings.Margin=new Thickness(0,6,0,0);actions.Children.Add(settings);
            }
        }
        static bool RecycleSupported(Entry entry)
        {
            try {return entry.Full.StartsWith(Rules.Home+"\\",StringComparison.OrdinalIgnoreCase) &&
                new DriveInfo(Path.GetPathRoot(entry.Full)).DriveType==DriveType.Fixed;}
            catch {return false;}
        }
        void ShowInExplorer(Entry e)
        {
            if(e.Full.IndexOf('"')>=0 || (!Directory.Exists(e.Full) && !File.Exists(e.Full)))
            {Message("Путь недоступен","Файл мог переместиться или для доступа нужны дополнительные права.\n"+e.Full);return;}
            Launch("explorer.exe","/select,\""+e.Full+"\"");
        }
        void Launch(string app,string args="")
        {
            try{Process.Start(new ProcessStartInfo(app,args){UseShellExecute=true});}
            catch(Exception e){Message("Не удалось открыть",e.Message);}
        }
        void Dialog(string title,UIElement body,params Button[] buttons)
        {
            if(cleaning)return;
            var shade=Get<Grid>("Shade");
            foreach(UIElement element in Get<Grid>("WindowGrid").Children)if(element!=shade)element.IsHitTestVisible=false;
            KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
            shade.Visibility=Visibility.Visible;
            Get<Border>("DialogCard").MaxHeight=Math.Max(310,Math.Min(610,Get<Grid>("WindowGrid").ActualHeight-48));
            Txt("DialogTitle").Text=title;
            Get<ContentControl>("DialogBody").Content=body;
            var actions=Stack("DialogButtons");actions.Children.Clear();
            foreach(var b in buttons){b.Margin=new Thickness(8,0,0,0);actions.Children.Add(b);}
            Btn("CloseDialog").Focus();
        }
        void Dismiss()
        {
            if(cleaning)return;
            duplicateStop?.Cancel();
            duplicateStop=null;
            Get<Grid>("Shade").Visibility=Visibility.Collapsed;
            Get<ContentControl>("DialogBody").Content=null;Stack("DialogButtons").Children.Clear();
            foreach(UIElement element in Get<Grid>("WindowGrid").Children)element.IsHitTestVisible=true;
            results.Focus();
        }
        void Choices(string title,string[] options,Action<int> choose)
        {
            var panel=new StackPanel();
            for(int i=0;i<options.Length;i++)
            {
                int n=i;
                var btn=Make(options[i],()=>{Dismiss();choose(n);});
                btn.HorizontalContentAlignment=HorizontalAlignment.Left;btn.Margin=new Thickness(0,3,0,3);
                panel.Children.Add(btn);
            }
            Dialog(title,panel,Make("Отмена",Dismiss));
        }
        void Message(string title,string body) => Dialog(title,Scroll(Paragraph(body,14,B("#C0CDE0"))),Make("Понятно",Dismiss,null,"Accent"));
        void ShowIssues()
        {
            if(!ready)return;
            var box=new StackPanel();
            box.Children.Add(Paragraph("Недоступные пути, ссылки и облачные объекты. Размер родительских папок может быть неполным. Показано "+Format.Count(scan.Issues.Count)+" из "+Format.Count(scan.Skips)+".",14,muted));
            var list=new ListBox {ItemsSource=scan.Issues,MaxHeight=282,Margin=new Thickness(0,8,0,0),FontSize=12};
            list.ItemTemplate=(DataTemplate)System.Windows.Markup.XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='{Binding}' TextWrapping='Wrap' Foreground='#CFDBEB'/></DataTemplate>");
            box.Children.Add(list);
            var buttons=new List<Button> {Make("Закрыть",Dismiss)};
            if(!Admin)buttons.Add(Make("Запросить права администратора",Elevate,"shield","Accent"));
            Dialog("Пропущенные объекты",box,buttons.ToArray());
        }
        void Elevate()
        {
            try
            {
                Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,"--drive "+disk.Substring(0,2)){UseShellExecute=true,Verb="runas"});
                View.Close();
            }
            catch { Message("Права не изменены","Продолжаем с текущими правами доступа."); }
        }
        void Help()
        {
            var box=new StackPanel();
            Action<string,string> add=(label,text)=>{box.Children.Add(Paragraph(label,15,mint,true));box.Children.Add(Paragraph(text,14,B("#BDCCDF")));};
            add("Сканирование","Нажмите на название диска для выбора тома. Strata читает имена, размеры и даты локальных файлов, включая скрытые. Для игр на этом томе проверяется LastPlayed из манифестов Steam. Ссылки и точки подключения пропускаются. Данные остаются на ПК.");
            add("Карта и крупные файлы","На карте выберите блок для подробностей. Двойной щелчок открывает папку, Backspace возвращает на уровень выше. В разделе «Крупные» выберите порог размера. Кнопка «Дубликаты» запускает отдельную проверку по SHA-256.");
            add("Как читать объём","Показаны логические размеры в единицах по 1024. Папки включают вложенные файлы. В обзоре встречаются родительские и дочерние каталоги. Их размеры нельзя складывать. Жёсткие ссылки, сжатие и пропуски влияют на результат.");
            add("Давние файлы","Фильтр использует самую позднюю из меток создания, изменения и доступа. Для каталогов игр Steam используется последний запуск из манифеста. Для папок доступ и изменение показывают наиболее свежие метки с учётом содержимого. Windows может не записывать доступ, а антивирусы могут его обновлять.");
            add("Очистка","Назначение оценивается по расположению и расширению. В Корзину можно отправить отдельные файлы из известных кэшей, старые журналы, временные файлы, повторы Fortnite и архивы в Загрузках текущего профиля на локальном диске. Для кеша нужен возраст от суток, для журналов и временных файлов — от 7 дней. Остальные данные доступны для просмотра.");
            add("Освобождение места","Проверьте файлы в Корзине Windows и окончательно удалите только те, которые больше не нужны. Второй диск не требуется.");
            add("Быстрые клавиши","Ctrl + F — поиск. F5 — повторить сканирование. Enter — открыть папку. Backspace — вверх. Esc — закрыть диалог или сбросить поиск.");
            Dialog("Strata 1.1   ·   Как пользоваться",Scroll(box),Make("Понятно",Dismiss,null,"Accent"));
        }
        void Review(Entry item,List<Entry> entries,bool preselected)
        {
            var box=new Grid();
            box.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            box.RowDefinitions.Add(new RowDefinition());
            box.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var top=new StackPanel();
            top.Children.Add(Paragraph(item==null?"Диск "+disk.Substring(0,2)+"   ·   Кэш и временные данные":item.Full,13,mint,true));
            top.Children.Add(Paragraph(item==null?"В списке кэши, старые временные файлы и отчёты о сбоях. Закройте приложения. Отметьте только те файлы, которые хотите убрать.":item.Rule.Description,13,muted));
            var all=new CheckBox {Content="Выбрать все подходящие файлы",Foreground=B("#E6F2FF"),Margin=new Thickness(2,10,0,8)};
            top.Children.Add(all);box.Children.Add(top);
            var list=new ListBox{MaxHeight=240,SelectionMode=SelectionMode.Multiple};
            list.ItemTemplate=(DataTemplate)System.Windows.Markup.XamlReader.Parse(
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>"+
                "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='26'/><ColumnDefinition/></Grid.ColumnDefinitions>"+
                "<CheckBox VerticalAlignment='Center' Focusable='False' IsHitTestVisible='False' IsChecked='{Binding RelativeSource={RelativeSource AncestorType=ListBoxItem},Path=IsSelected,Mode=OneWay}'/>"+
                "<StackPanel Grid.Column='1'><TextBlock FontWeight='SemiBold' Text='{Binding Label}' TextTrimming='CharacterEllipsis'/>"+
                "<TextBlock Text='{Binding Path}' TextWrapping='Wrap' Foreground='#A5B9CE' FontSize='12' Margin='0,3,0,0'/></StackPanel></Grid></DataTemplate>");
            list.ItemsSource=entries.OrderByDescending(x=>x.Bytes).Select(x=>new Choice(x)).ToList();
            Grid.SetRow(list,1);box.Children.Add(list);
            var summary=Paragraph("",13,muted);
            summary.Margin=new Thickness(0,12,0,2);Grid.SetRow(summary,2);box.Children.Add(summary);
            var send=Make("В Корзину",()=>Confirm(list.SelectedItems.Cast<Choice>().Select(x=>x.Item).ToList(),item),"bin","Accent");
            bool bulk=false;
            Action update=()=>{
                if(bulk)return;
                var picked=list.SelectedItems.Cast<Choice>().Select(x=>x.Item).ToList();
                all.IsChecked=picked.Count==entries.Count;
                send.IsEnabled=picked.Count>0;
                summary.Text="Выбрано "+Format.Count(picked.Count)+" из "+Format.Count(entries.Count)+"   ·   "+Format.Size(picked.Sum(x=>x.Bytes))+
                    "\nМесто освободится после удаления этих файлов из Корзины Windows.";
            };
            list.SelectionChanged+=(s,e)=>update();
            all.Click+=(s,e)=>{bulk=true;if(all.IsChecked==true)list.SelectAll();else list.UnselectAll();bulk=false;update();};
            if(preselected)list.SelectAll();
            update();
            Dialog("Проверка перед очисткой",box,preselected?Make("К группам",ReviewGroups):Make("Отмена",Dismiss),send);
        }
        public sealed class Choice
        {
            public readonly Entry Item;
            public Choice(Entry item){Item=item;}
            public string Path => Item.Full;
            public string Label => Item.Name+"   ·   "+Format.Size(Item.Bytes)+"   ·   "+Item.Rule.Title;
        }
        void Confirm(List<Entry> chosen,Entry item)
        {
            if(chosen.Count==0)return;
            var box=new StackPanel();
            box.Children.Add(Paragraph(item==null?"Кэш и временные данные на "+disk.Substring(0,2):item.Full,14,mint,true));
            box.Children.Add(Paragraph("Выбрано файлов — "+Format.Count(chosen.Count)+". Общий размер — "+Format.Size(chosen.Sum(x=>x.Bytes))+"."));
            box.Children.Add(Paragraph("Закройте связанные приложения. Изменившиеся и недоступные файлы будут пропущены. Корзину можно проверить отдельно после операции.",14,muted));
            Dialog("Переместить в Корзину?",Scroll(box),Make("Отмена",Dismiss),Make("Переместить",()=>Execute(chosen),"bin","Accent"));
        }
        async void Execute(List<Entry> chosen)
        {
            var hwnd=new WindowInteropHelper(View).Handle;
            Dialog("Очистка",Paragraph("Проверяем файлы и отправляем их в Корзину…"));
            cleaning=true;
            Btn("CloseDialog").IsEnabled=false;
            var recycle=new Recycle();
            var finished=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread=new Thread(()=>{try{recycle.Run(chosen,hwnd);}finally{finished.TrySetResult(true);}});
            thread.SetApartmentState(ApartmentState.STA);
            try {thread.Start();await finished.Task;}
            finally {cleaning=false; Btn("CloseDialog").IsEnabled=true;}
            Dismiss();
            Start(disk);
            var body=Paragraph("Windows подтвердила перемещение "+Format.Count(recycle.Done)+" из "+Format.Count(chosen.Count)+" файлов.\n"+recycle.Problem+"\nПроверьте Корзину. Место освободится после окончательного удаления выбранных файлов из неё.");
            Dialog("Результат очистки",Scroll(body),Make("Закрыть",Dismiss),Make("Открыть Корзину",()=>{Dismiss();Launch("explorer.exe","shell:RecycleBinFolder");},"bin","Accent"));
        }
    }
}
