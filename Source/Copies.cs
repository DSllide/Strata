using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;
using static Strata.Art;

namespace Strata
{
    public sealed class DuplicateScan
    {
        [StructLayout(LayoutKind.Sequential)]
        struct FileData
        {
            public uint Attributes, CreatedLow, CreatedHigh, ReadLow, ReadHigh, WriteLow, WriteHigh,
                Volume, SizeHigh, SizeLow, LinkCount, IndexHigh, IndexLow;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file,out FileData info);
        public int Skipped, Checked;
        public long Total, Processed;
        public volatile string Current="";
        readonly byte[] buffer=new byte[262144];
        readonly CancellationToken stop;
        public DuplicateScan(CancellationToken token){stop=token;}
        static bool Unchanged(FileStream stream,Entry item)
        {
            FileData props;
            return GetFileInformationByHandle(stream.SafeFileHandle,out props) && props.LinkCount==1 &&
                (props.Attributes & (0x400|0x1000|4))==0 &&
                ((long)props.WriteHigh<<32 | props.WriteLow)==item.Write &&
                ((long)props.CreatedHigh<<32 | props.CreatedLow)==item.Created &&
                ((long)props.SizeHigh<<32 | props.SizeLow)==item.Bytes;
        }
        string Hash(Entry entry)
        {
            try
            {
                var path=entry.Full;
                for(var dir=new DirectoryInfo(Path.GetDirectoryName(path));dir!=null;dir=dir.Parent)
                    if(!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint)!=0)return null;
                var flags=File.GetAttributes(path);
                if((flags & (FileAttributes.Offline|FileAttributes.ReparsePoint|FileAttributes.System))!=0)return null;
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan))
                using(var sha=SHA256.Create())
                {
                    if(!Unchanged(file,entry))return null;
                    int count;
                    while((count=file.Read(buffer,0,buffer.Length))!=0)
                    {
                        stop.ThrowIfCancellationRequested();
                        sha.TransformBlock(buffer,0,count,null,0);
                        Interlocked.Add(ref Processed,count);
                    }
                    sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
                    if(!Unchanged(file,entry) || file.Position!=entry.Bytes)return null;
                    return Convert.ToBase64String(sha.Hash);
                }
            }
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}
            catch(ArgumentException){return null;}
            catch(NotSupportedException){return null;}
        }
        public List<List<Entry>> Run(IEnumerable<Entry> source,long threshold)
        {
            var inputs=source.Where(e=>!e.Folder && e.Bytes>=threshold && !e.Incomplete && e.Rule.Risk!=2)
                .GroupBy(e=>e.Bytes).Where(g=>g.Count()>1).OrderByDescending(g=>g.Key).ToList();
            Total=inputs.Sum(g=>g.Key*g.Count());
            var matches=new List<List<Entry>>();
            foreach(var size in inputs)
            {
                var groups=new Dictionary<string,List<Entry>>();
                foreach(var item in size)
                {
                    stop.ThrowIfCancellationRequested();
                    Current=item.Name;
                    string digest=Hash(item);
                    if(digest==null){Skipped++;continue;}
                    Checked++;
                    if(!groups.ContainsKey(digest))groups[digest]=new List<Entry>();
                    groups[digest].Add(item);
                }
                matches.AddRange(groups.Values.Where(g=>g.Count>1));
            }
            return matches.OrderByDescending(g=>g[0].Bytes*(g.Count-1)).ToList();
        }
    }

    public sealed partial class Shell
    {
        CancellationTokenSource duplicateStop;
        void AskCopies()
        {
            var intro=new StackPanel();
            intro.Children.Add(Paragraph("Диск "+disk.Substring(0,2)+"    ·    Файлы от "+Format.Size(largeLimit),16,mint,true));
            intro.Children.Add(Paragraph("Проверка охватывает доступные файлы выбранного диска независимо от поиска и меток в списке. Защищённые области, ссылки и облачные объекты пропускаются.",14,muted));
            intro.Children.Add(Paragraph("Strata читает содержимое файлов одинакового размера и сравнивает SHA-256. Это может обновить дату доступа. Результаты доступны только для просмотра.",14,muted));
            Dialog("Поиск дубликатов",intro,Make("Отмена",Dismiss),Make("Сравнить файлы",FindCopies,"copy","Accent"));
        }
        async void FindCopies()
        {
            var cancel=duplicateStop=new CancellationTokenSource();
            var work=new DuplicateScan(cancel.Token);
            var source=scan.All;
            long minimum=largeLimit;
            var panel=new StackPanel();
            var status=Paragraph("Сравниваем размеры…",15,mint,true);
            var path=Paragraph("",13,muted);
            path.MaxHeight=50;path.TextTrimming=TextTrimming.CharacterEllipsis;
            var bar=new ProgressBar{Height=5,IsIndeterminate=true,Foreground=mint,Background=B("#293A4B"),BorderThickness=new Thickness(0),Margin=new Thickness(0,12,0,10)};
            panel.Children.Add(status);panel.Children.Add(bar);panel.Children.Add(path);
            Dialog("Поиск дубликатов",panel,Make("Остановить",Dismiss));
            var pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
            pulse.Tick+=(s,e)=>{
                if(work.Total<=0)return;
                bar.IsIndeterminate=false;
                var done=Interlocked.Read(ref work.Processed);
                bar.Value=100.0*done/work.Total;
                status.Text=Format.Size(done)+" из "+Format.Size(work.Total)+"   ·   Проверено "+Format.Count(work.Checked);
                path.Text=work.Current;
            };
            pulse.Start();
            try
            {
                var matches=await Task.Run(()=>work.Run(source,minimum),cancel.Token);
                if(cancel.IsCancellationRequested || closed)return;
                duplicateStop=null;
                CopiesFound(work,matches);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(!closed && !cancel.IsCancellationRequested)Message("Проверка прервана",ex.Message);}
            finally{pulse.Stop();if(duplicateStop==cancel)duplicateStop=null;cancel.Dispose();}
        }
        public class DuplicateRow
        {
            public Entry Item;
            public int Group;
            public string Label => "Группа "+Group+"   ·   "+Format.Size(Item.Bytes)+"   ·   "+Item.Name;
            public string Path => Item.Full;
        }
        void CopiesFound(DuplicateScan work,List<List<Entry>> matches)
        {
            var box=new StackPanel();
            string note="Проверено файлов одного размера — "+Format.Count(work.Checked)+". Пропущено при чтении — "+Format.Count(work.Skipped)+".";
            if(matches.Count==0){Message("Совпадений не найдено",note+"\nПопробуйте уменьшить порог размера в разделе «Крупные».");return;}
            long repeated=matches.Sum(group=>group[0].Bytes*(group.Count-1));
            box.Children.Add(Paragraph("Групп совпадений — "+matches.Count+"    ·    Повторные копии — "+Format.Size(repeated),16,mint,true));
            box.Children.Add(Paragraph(note+" Один экземпляр на группу исключён из суммы. Совпадающие файлы могут использоваться разными программами.",13,muted));
            var list=new ListBox{MaxHeight=288,Margin=new Thickness(0,7,0,0)};
            list.ItemTemplate=(DataTemplate)System.Windows.Markup.XamlReader.Parse(
                "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><StackPanel>"+
                "<TextBlock FontWeight='SemiBold' Text='{Binding Label}' TextTrimming='CharacterEllipsis'/>"+
                "<TextBlock Text='{Binding Path}' Foreground='#ACBDD1' FontSize='12' TextWrapping='Wrap' Margin='0,4,0,0'/>"+
                "</StackPanel></DataTemplate>");
            list.ItemsSource=matches.SelectMany((g,i)=>g.Select(e=>new DuplicateRow{Item=e,Group=i+1})).ToList();
            list.SelectedIndex=0;
            box.Children.Add(list);
            Action show=()=>{var row=list.SelectedItem as DuplicateRow;if(row!=null)ShowInExplorer(row.Item);};
            list.MouseDoubleClick+=(s,e)=>show();
            Dialog("Дубликаты",box,Make("Закрыть",Dismiss),Make("Показать в Проводнике",show,"open","Accent"));
        }
    }
}
