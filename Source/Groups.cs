using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static Strata.Art;

namespace Strata
{
    public sealed partial class Shell
    {
        static Entry CategoryRoot(Entry e)
        {
            while(e.Parent!=null && e.Rule==e.Parent.Rule)e=e.Parent;
            return e;
        }

        void ReviewGroups()
        {
            var sections=scan.Suggested.GroupBy(CategoryRoot)
                .OrderByDescending(group=>group.Sum(e=>e.Bytes)).ToList();
            var box=new StackPanel();
            box.Children.Add(Paragraph("Выберите приложения. На следующем шаге можно проверить каждый файл и снять лишние отметки.",14,muted));
            var rows=new StackPanel();
            var scroll=Scroll(rows);
            scroll.MaxHeight=306;
            scroll.Margin=new Thickness(0,10,0,8);
            box.Children.Add(scroll);
            var summary=Paragraph("",14,mint,true);
            box.Children.Add(summary);
            var selected=new HashSet<Entry>();
            var next=Make("Проверить файлы",()=>{
                var files=sections.Where(g=>selected.Contains(g.Key)).SelectMany(g=>g).ToList();
                if(files.Count>0)Review(null,files,true);
            },"check","Accent");
            var displayed=new List<Button>();
            var toggle=Make("Выбрать все",()=>{},null,"Quiet");
            Action update=()=>{
                int count=0; long bytes=0;
                for(int i=0;i<sections.Count;i++)
                {
                    var group=sections[i];bool chosen=selected.Contains(group.Key);
                    if(chosen){bytes+=group.Sum(e=>e.Bytes);count+=group.Count();}
                    var button=displayed[i];
                    button.Background=chosen?B("#173931"):B("#202B3B");
                    button.BorderBrush=chosen?B("#448878"):B("#2C394C");
                    var check=(Border)((Grid)button.Content).Children[0];
                    check.Background=chosen?mint:B("#111A26");
                    check.BorderBrush=chosen?mint:B("#718AA5");
                    check.Child.Visibility=Visible(chosen);
                }
                summary.Text="Выбрано  "+Format.Size(bytes)+"    ·    Файлов "+Format.Count(count);
                next.IsEnabled=count>0;
                toggle.Content=selected.Count==sections.Count?"Снять выделение":"Выбрать все";
            };
            foreach(var group in sections)
            {
                var root=group.Key;
                var row=new Row(root,0,root.Bytes);
                var btn=Make("",()=>{if(!selected.Add(root))selected.Remove(root);update();});
                btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                btn.Padding=new Thickness(11,8,11,8);
                btn.Margin=new Thickness(0,0,5,6);
                var grid=new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(33)});
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                grid.Children.Add(new Border{
                    BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Width=19,Height=19,
                    HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
                    Child=Icon("check",B("#0E3430"),12)
                });
                var text=new StackPanel();
                text.Children.Add(new TextBlock{Text=row.Name,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
                text.Children.Add(new TextBlock{Text=root.Full,Foreground=muted,FontSize=12,FontWeight=FontWeights.Normal,
                    TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,3,10,0),ToolTip=root.Full});
                Grid.SetColumn(text,1);grid.Children.Add(text);
                var size=Paragraph(Format.Size(group.Sum(e=>e.Bytes)),14,mint,true);
                size.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(size,2);grid.Children.Add(size);
                btn.Content=grid;displayed.Add(btn);rows.Children.Add(btn);
            }
            toggle.Click+=(s,e)=>{
                if(selected.Count==sections.Count)selected.Clear();
                else foreach(var group in sections)selected.Add(group.Key);
                update();
            };
            update();
            Dialog("Что очистить на "+disk.Substring(0,2),box,toggle,Make("Отмена",Dismiss),next);
        }
    }
}
