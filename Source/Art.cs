using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Strata
{
    public static class Art
    {
        static readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();
        static readonly Dictionary<string, Geometry> icons = new Dictionary<string, Geometry>();
        static readonly Dictionary<string,string> lines = new Dictionary<string,string> {
            ["map"]="M2 3 H22 V21 H2 Z M11 3 V21 M11 12 H22 M17 12 V21",
            ["large"]="M3 21 V13 H7 V21 Z M10 21 V8 H14 V21 Z M17 21 V3 H21 V21 Z",
            ["drive"]="M4 4 H20 L23 14 V19 Q23 21 21 21 H3 Q1 21 1 19 V14 Z M1 14 H23 M5 17.5 H6 M9 17.5 H10",
            ["folder"]="M2 7 V5 Q2 3 4 3 H9 L12 6 H20 Q22 6 22 8 V19 Q22 21 20 21 H4 Q2 21 2 19 Z M2 10 H22",
            ["file"]="M5 2 H14 L20 8 V22 H5 Z M14 2 V8 H20 M9 13 H16 M9 17 H14",
            ["overview"]="M2 2 H10 V10 H2 Z M14 2 H22 V10 H14 Z M2 14 H10 V22 H2 Z M14 14 H22 V22 H14 Z",
            ["layers"]="M2 7 L12 2 22 7 12 12 Z M2 12 L12 17 22 12 M2 17 L12 22 22 17",
            ["clock"]="M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 M12 6 V12 L16 15",
            ["shield"]="M12 2 L21 6 V11 Q21 18 12 22 Q3 18 3 11 V6 Z M8 12 L11 15 16 9",
            ["windows"]="M2 4 L10 3 V11 H2 Z M14 2.5 L22 1.5 V11 H14 Z M2 14 H10 V21 L2 20 Z M14 14 H22 V22 L14 21 Z",
            ["box"]="M2 6 L12 1 22 6 V18 L12 23 2 18 Z M2 6 L12 11 22 6 M12 11 V23 M7 3.5 L17 8.5",
            ["game"]="M8 5 H16 Q20 5 21 10 L23 18 Q22 23 18 19 L15 16 H9 L6 19 Q2 23 1 18 L3 10 Q4 5 8 5 M5 11 H11 M8 8 V14 M16 10 H16.3 M19 12 H19.3",
            ["download"]="M12 2 V15 M6 9 L12 15 18 9 M2 16 V21 H22 V16",
            ["scan"]="M2 8 V4 Q2 2 4 2 H8 M16 2 H20 Q22 2 22 4 V8 M22 16 V20 Q22 22 20 22 H16 M8 22 H4 Q2 22 2 20 V16 M3 12 H21",
            ["bin"]="M2 6 H22 M9 6 V2 H15 V6 M5 6 L6 22 H18 L19 6 M10 10 V18 M14 10 V18",
            ["globe"]="M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 M2 12 H22 M12 2 C5 9 5 15 12 22 C19 15 19 9 12 2",
            ["user"]="M16 7 A4 4 0 1 1 8 7 A4 4 0 1 1 16 7 M3 22 Q3 14 12 14 Q21 14 21 22",
            ["cloud"]="M6 19 C0 19 0 10 6 10 C6 2 18 2 18 10 C24 10 24 19 18 19 Z",
            ["sort"]="M2 5 H15 M2 11 H12 M2 17 H8 M19 4 V21 M15 17 L19 21 23 17",
            ["link"]="M10 13 L14 9 M12 6 L15 3 A5 5 0 0 1 22 10 L18 14 M12 18 L9 21 A5 5 0 0 1 2 14 L6 10",
            ["copy"]="M8 8 H21 V21 H8 Z M4 16 H2 V2 H16 V4",
            ["help"]="M22 12 A10 10 0 1 1 2 12 A10 10 0 1 1 22 12 M9 9 A3 3 0 1 1 13 12 Q12 12 12 14 M12 17 V17.3",
            ["down"]="M3 7 L12 16 21 7", ["back"]="M10 3 L2 11 10 19 M2 11 H22", ["close"]="M4 4 L20 20 M20 4 L4 20",
            ["max"]="M3 3 H21 V21 H3 Z", ["min"]="M3 12 H21", ["stop"]="M4 4 H20 V20 H4 Z",
            ["open"]="M13 2 H22 V11 M22 2 L11 13 M9 4 H3 V21 H20 V15",
            ["check"]="M2 12 L8 18 22 4", ["spark"]="M10 2 Q10 12 1 12 Q10 12 10 22 Q10 12 19 12 Q10 12 10 2 M19 2 V8 M16 5 H22"
        };
        public static Brush B(string hex)
        {
            Brush found;
            if (!brushes.TryGetValue(hex,out found))
            {
                found = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                found.Freeze(); brushes[hex]=found;
            }
            return found;
        }
        public static Geometry G(string key)
        {
            Geometry geo;
            if (!icons.TryGetValue(key,out geo))
            {
                geo=Geometry.Parse(lines[key]); geo.Freeze(); icons[key]=geo;
            }
            return geo;
        }
        public static Path Icon(string key,Brush brush,double size=16)
        {
            return new Path { Data=G(key), Stroke=brush, StrokeThickness=1.65, Width=size, Height=key=="min"?2:size,
                Stretch=Stretch.Uniform, StrokeLineJoin=PenLineJoin.Round, StrokeStartLineCap=PenLineCap.Round,
                StrokeEndLineCap=PenLineCap.Round, VerticalAlignment=VerticalAlignment.Center };
        }
        public static StackPanel Label(string icon,string text,Brush ink,double size=16)
        {
            var panel=new StackPanel { Orientation=Orientation.Horizontal };
            if (icon!=null) panel.Children.Add(Icon(icon,ink,size));
            if (text!="") panel.Children.Add(new TextBlock { Text=text, VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(icon==null?0:9,0,0,0) });
            return panel;
        }
        public static DrawingImage Dial(double used)
        {
            var group=new DrawingGroup();
            using (var dc=group.Open())
            {
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,144,144));
                var center=new Point(72,72);
                Func<double,double,Point> point=(v,r)=> new Point(72+Math.Sin(v*Math.PI*2)*r,72-Math.Cos(v*Math.PI*2)*r);
                for(int i=0;i<72;i++)
                    dc.DrawLine(new Pen(B(i<used*72?"#678B92":"#364E5D"),1),point(i/72.0,67),point(i/72.0,i%6==0?71:69));
                dc.DrawEllipse(null,new Pen(B("#2D4556"),10),center,57,57);
                if(used>0)
                {
                    double end=Math.Min(.99999,used);
                    var arc=new StreamGeometry();
                    using(var ctx=arc.Open())
                    {
                        ctx.BeginFigure(point(0,57),false,false);
                        ctx.ArcTo(point(end,57),new Size(57,57),0,end>.5,SweepDirection.Clockwise,true,false);
                    }
                    var gradient=new LinearGradientBrush(Color.FromRgb(99,132,243),Color.FromRgb(94,239,204),-35);
                    dc.DrawGeometry(null,new Pen(gradient,10){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},arc);
                }
            }
            group.Freeze(); return new DrawingImage(group);
        }
        public static DrawingImage Terrain()
        {
            var group=new DrawingGroup();
            using(var dc=group.Open())
            {
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,1200,166));
                dc.PushClip(new RectangleGeometry(new Rect(0,0,1200,166),16,16));
                var glow=new RadialGradientBrush(Color.FromArgb(68,40,189,182),Colors.Transparent);
                dc.DrawEllipse(glow,null,new Point(770,100),360,125);
                var gradient=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
                gradient.GradientStops.Add(new GradientStop(Colors.Transparent,0));
                gradient.GradientStops.Add(new GradientStop(Color.FromArgb(105,100,147,255),.28));
                gradient.GradientStops.Add(new GradientStop(Color.FromArgb(175,73,236,198),.54));
                gradient.GradientStops.Add(new GradientStop(Color.FromArgb(36,95,219,194),.83));
                gradient.GradientStops.Add(new GradientStop(Color.FromArgb(60,92,213,209),1));
                for(int i=0;i<42;i++)
                {
                    double t=i/41.0;
                    var curve=new StreamGeometry();
                    using(var c=curve.Open())
                    {
                        c.BeginFigure(new Point(355,130+t*60),false,false);
                        c.BezierTo(new Point(530,160-t*90),new Point(535,60+t*170),new Point(643+t*68,77+t*78),true,false);
                        c.BezierTo(new Point(745,88+t*12),new Point(755+t*170,-35+t*200),new Point(888+t*68,54+t*86),true,false);
                        c.BezierTo(new Point(995,144+t*20),new Point(1090,170-t*42),new Point(1220,50+t*155),true,false);
                    }
                    dc.DrawGeometry(null,new Pen(gradient,.84),curve);
                }
                dc.Pop();
            }
            group.Freeze(); return new DrawingImage(group);
        }
    }
    public sealed class Row
    {
        public Entry Item;
        readonly int tab;
        readonly long max;
        public Row(Entry item,int tab,long max){Item=item;this.tab=tab;this.max=max;}
        public string Full => Item.Full;
        string Product
        {
            get
            {
                string p=Full.ToLowerInvariant();
                if(p.Contains(@"\opera software\"))return "Opera GX";
                if(p.Contains(@"\discord\"))return "Discord";
                if(p.Contains(@"\steam\"))return "Steam";
                if(p.Contains(@"\microsoft\edge\"))return "Edge";
                if(p.Contains(@"\google\chrome\"))return "Chrome";
                if(p.Contains(@"\nvidia\"))return "NVIDIA";
                if(p.Contains(@"\fortnitegame\"))return "Fortnite";
                if(p.EndsWith(@"\d3dscache"))return "DirectX";
                return "";
            }
        }
        public string Name
        {
            get
            {
                if(tab!=0 || !Item.Folder || Item.Rule.Title=="" || Item.Rule==Rules.Other ||
                    Item.Rule==Rules.Personal || Item.Rule==Rules.Link || Item.Rule==Rules.Game ||
                    Item.Rule.Title=="Сохранения игры")return Item.Name;
                if(Item.Rule.Action==ActionType.Cache)
                {
                    string kind=Item.Name=="Code Cache"?"Кэш скриптов":Item.Rule.Title;
                    return Product==""?kind:Product+"  ·  "+kind;
                }
                if(Item.Rule.Action==ActionType.Log)return Product+"  ·  "+(Item.Name=="Crashes"?"Отчёты о сбоях":"Журналы");
                if(Item.Name=="Program Files (x86)")return "Программы x86";
                return Item.Rule.Title;
            }
        }
        public string Sub => Item.Played>0 ? "Steam  ·  "+Format.Date(Item.Played).Substring(0,10)+"   ·   "+Full :
            tab==2 ? Format.Date(Item.Latest).Split(' ')[0]+"   ·   "+Full : Full;
        public string Size => Item.Incomplete && Item.Count==0 ? "—" : (Item.Incomplete?"≥ ":"")+Format.Size(Item.Bytes);
        public double Bar => Item.Bytes==0?0:Math.Min(70,Math.Max(3,70.0*Item.Bytes/Math.Max(1,max)));
        public string Badge => new[]{"Можно","Проверить","Защищено"}[Item.Rule.Risk];
        public Brush BadgeColor => Art.B(new[]{"#62E4C8","#F4C27A","#ADBDF5"}[Item.Rule.Risk]);
        public Brush BadgeBg => Art.B(new[]{"#173932","#3A3026","#272F49"}[Item.Rule.Risk]);
        string Key => Item.Rule.Action==ActionType.Cache && Item.Name=="Code Cache"?"layers":
            Item.Folder || Item.Rule.Risk==2 ? Item.Rule.Icon : (Item.Rule.Icon=="folder"?"file":Item.Rule.Icon);
        public Geometry Geometry => Art.G(Key);
        string Tone
        {
            get
            {
                if(Item.Rule.Action==ActionType.Cache)
                {
                    if(Product=="Discord")return "A3A5FF";
                    if(Product=="Steam")return "73B7FF";
                    if(Product=="Opera GX" && Item.Name!="Code Cache")return "FF93AE";
                    if(Product=="NVIDIA")return "ACDC81";
                }
                switch(Key)
                {
                    case "game": case "layers": return "AD9AFF";
                    case "windows": case "shield": case "user": return "85AEFF";
                    case "clock": case "globe": case "download": return "59DDC6";
                    case "box":return "F2BB76";
                    default:return "7EC9EA";
                }
            }
        }
        public Brush Tint => Art.B("#1C"+Tone);
        public Brush Color => Art.B("#"+Tone);
    }
}
