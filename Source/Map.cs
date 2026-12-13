using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Strata.Art;

namespace Strata
{
    public sealed partial class Shell
    {
        long largeLimit=100L*1024*1024;
        readonly List<MapBlock> mapBlocks=new List<MapBlock>();
        Entry mapSelection;
        Border activeTile;
        sealed class MapBlock
        {
            public Entry Item;
            public long Bytes;
            public int Count;
        }
        static readonly string[,] tileColors={
            {"#20534F","#163B41","#7BEAD5"}, {"#29446D","#202E50","#93C3FF"},
            {"#443969","#29274D","#C6AFFB"}, {"#5C4037","#372C30","#FBC99D"},
            {"#204356","#162E42","#89D7EF"}, {"#57364F","#34263D","#F7AECB"},
            {"#32465D","#1D293D","#BBCDE8"}
        };
        void BuildMap(Entry dir)
        {
            mapBlocks.Clear();
            mapSelection=null;
            activeTile=null;
            var items=dir.Children.Where(e=>e.Bytes>0).OrderByDescending(e=>e.Bytes).ToList();
            int n=0;
            long remaining=dir.Bytes;
            foreach(var entry in items)
            {
                if(n==14 || (n>0 && entry.Bytes<dir.Bytes*.013))break;
                mapBlocks.Add(new MapBlock{ Item=entry, Bytes=entry.Bytes });
                remaining-=entry.Bytes;n++;
            }
            if(remaining>0)
            {
                if(items.Count==n+1)mapBlocks.Add(new MapBlock{Item=items[n],Bytes=remaining});
                else mapBlocks.Add(new MapBlock{Count=items.Count-n,Bytes=remaining});
            }
            Empty(items.Count==0?"Нет доступных данных":"",dir.Incomplete?"Проверьте список пропусков внизу окна.":"В папке нет файлов с ненулевым размером.");
            Txt("Status").Text="Объём по файлам  "+Format.Size(dir.Bytes)+"    ·    Объектов "+Format.Count(dir.Children.Count)+
                (dir.Incomplete?"    ·    Есть пропуски":"");
            mapSelection=items.FirstOrDefault();
            Details(mapSelection==null?null:new Row(mapSelection,3,dir.Bytes));
            DrawMap();
        }
        void DrawMap()
        {
            var canvas=Get<Canvas>("Map");
            canvas.Children.Clear();
            activeTile=null;
            if(mapBlocks.Count==0 || canvas.ActualWidth<2 || canvas.ActualHeight<2)return;
            Partition(canvas,0,mapBlocks.Count,location.Bytes,new Rect(0,0,canvas.ActualWidth,canvas.ActualHeight));
        }
        // Keep blocks proportional while splitting along the longest axis.
        void Partition(Canvas canvas,int from,int to,long total,Rect area)
        {
            if(to-from==1){AddTile(canvas,from,area);return;}
            int boundary=from+1;
            long leading=mapBlocks[from].Bytes;
            while(boundary<to-1 && Math.Abs(total*.5-leading-mapBlocks[boundary].Bytes)<Math.Abs(total*.5-leading))
            {
                leading+=mapBlocks[boundary++].Bytes;
            }
            double ratio=(double)leading/total;
            bool wide=area.Width>=area.Height;
            double w=wide?area.Width*ratio:area.Width;
            double h=wide?area.Height:area.Height*ratio;
            Partition(canvas,from,boundary,leading,new Rect(area.X,area.Y,w,h));
            var rest=wide?new Rect(area.X+w,area.Y,Math.Max(0,area.Width-w),h):
                new Rect(area.X,area.Y+h,w,Math.Max(0,area.Height-h));
            Partition(canvas,boundary,to,total-leading,rest);
        }
        void AddTile(Canvas canvas,int index,Rect area)
        {
            if(area.Width<6 || area.Height<6)return;
            var block=mapBlocks[index];
            var item=block.Item;
            int tone=item==null?6:index%6;
            var ink=B(tileColors[tone,2]);
            var fill=new LinearGradientBrush(((SolidColorBrush)B(tileColors[tone,0])).Color,
                ((SolidColorBrush)B(tileColors[tone,1])).Color,60);
            string name=item==null?"Ещё "+Format.Count(block.Count):item.Name;
            string size=(item!=null && item.Incomplete?"≥ ":"")+Format.Size(block.Bytes);
            string portion=(100.0*block.Bytes/location.Bytes).ToString("0.#")+"%";
            bool tall=area.Height>=111 && area.Width>=116;
            var border=new Border{
                Background=fill,Width=area.Width-5,Height=area.Height-5,CornerRadius=new CornerRadius(9),
                Padding=new Thickness(tall?13:6),BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(1.5),
                Cursor=Cursors.Hand,Focusable=true,ClipToBounds=true,
                ToolTip=(item==null?"Показать все объекты списком":item.Full)+"\n"+size+"  ·  "+portion
            };
            var body=new Grid{ClipToBounds=true};
            border.Child=body;
            if(tall)
            {
                var head=new Grid{VerticalAlignment=VerticalAlignment.Top};
                var icon=Icon(item==null?"overview":item.Folder?"folder":"file",ink,18);
                icon.HorizontalAlignment=HorizontalAlignment.Left;
                head.Children.Add(icon);
                head.Children.Add(new TextBlock{Text=portion,Foreground=ink,HorizontalAlignment=HorizontalAlignment.Right,FontSize=12,FontWeight=FontWeights.SemiBold});
                body.Children.Add(head);
            }
            var label=new StackPanel{VerticalAlignment=tall?VerticalAlignment.Bottom:VerticalAlignment.Center};
            var title=new TextBlock{Text=name,FontWeight=FontWeights.SemiBold,FontSize=tall?16:13,Foreground=B("#F2F6FE"),TextTrimming=TextTrimming.CharacterEllipsis};
            label.Children.Add(title);
            if(area.Height>=57)
                label.Children.Add(new TextBlock{Text=size,Foreground=ink,FontSize=tall?15:12,Margin=new Thickness(0,2,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
            if(area.Height>=36 && area.Width>=40)body.Children.Add(label);
            Action select=()=>{
                if(item==null){Switch(1);return;}
                if(activeTile!=null)activeTile.BorderBrush=Brushes.Transparent;
                mapSelection=item;activeTile=border;border.BorderBrush=mint;
                Details(new Row(item,3,location.Bytes));
            };
            if(item!=null && item==mapSelection){activeTile=border;border.BorderBrush=mint;}
            border.MouseEnter+=(s,e)=>{if(border!=activeTile)border.BorderBrush=ink;};
            border.MouseLeave+=(s,e)=>{if(border!=activeTile)border.BorderBrush=Brushes.Transparent;};
            border.MouseLeftButtonDown+=(s,e)=>{
                e.Handled=true;
                if(e.ClickCount==2 && item!=null){Drill(item);return;}
                border.Focus();select();
            };
            border.GotKeyboardFocus+=(s,e)=>{if(item!=null)select();};
            border.KeyDown+=(s,e)=>{
                if(e.Key==Key.Enter || e.Key==Key.Space)
                {
                    e.Handled=true;
                    if(e.Key==Key.Enter && item!=null)Drill(item);else select();
                }
            };
            Canvas.SetLeft(border,area.X+2);Canvas.SetTop(border,area.Y+2);
            canvas.Children.Add(border);
        }
    }
}
