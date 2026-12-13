using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Globalization;
using Microsoft.Win32;
using System.Text.RegularExpressions;

namespace Strata
{
    public static class Format
    {
        static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
        public static string Size(long value)
        {
            string[] units = { "Б", "КБ", "МБ", "ГБ", "ТБ", "ПБ" };
            int i = 0;
            double n = value;
            while (n >= 1024 && i < units.Length - 1) { n /= 1024; i++; }
            return n.ToString(n >= 100 ? "0" : "0.##", Ru) + " " + units[i];
        }
        public static string Count(long value) => value.ToString("N0", Ru);
        public static string Date(long time)
        {
            if (time <= 0 || time > DateTime.MaxValue.ToFileTimeUtc()) return "Нет данных";
            return DateTime.FromFileTimeUtc(time).ToLocalTime().ToString("dd.MM.yyyy  HH:mm");
        }
        public static long Before(int days) => DateTime.UtcNow.AddDays(-days).ToFileTimeUtc();
        public static bool AccessOff()
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FileSystem",
                    "NtfsDisableLastAccessUpdate", null);
                return v is int && (((int)v & 1) != 0);
            }
            catch { return false; }
        }
    }

    public sealed class Entry
    {
        public string Name;
        public Entry Parent;
        public List<Entry> Children;
        public bool Folder => Children != null;
        public bool Incomplete;
        public uint Attributes;
        public long Bytes, Access, Write, Created, Played;
        public int Count;
        public Rule Rule;
        public string Full
        {
            get
            {
                if (Parent == null) return Name;
                if(Parent.Parent==null)return Parent.Name+Name;
                var parts=new Stack<string>();
                Entry e=this;
                while(e.Parent!=null){parts.Push(e.Name);e=e.Parent;}
                return e.Name+String.Join("\\",parts);
            }
        }
        public long Latest => Played>0 ? Played : Math.Max(Access, Math.Max(Created, Write));
        public IEnumerable<Entry> Descendants()
        {
            var stack = new Stack<Entry>();
            stack.Push(this);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                yield return current;
                if (current.Folder)
                    for (int i = current.Children.Count - 1; i >= 0; --i) stack.Push(current.Children[i]);
            }
        }
    }

    public sealed class DiskScan
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        struct FindData
        {
            public uint Attributes;
            public long Created, Access, Write;
            public uint High, Low, Reserved, Reserved2;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Alternate;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstFileExW(string path, int level, out FindData data, int search, IntPtr filter, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FindNextFileW(IntPtr handle, out FindData data);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr handle);
        public int Files, Folders, Skips;
        public volatile string Current = "";
        public long Total;
        public Entry Root;
        public readonly List<string> Issues = new List<string>();
        public readonly List<Entry> Overview = new List<Entry>();
        public readonly List<Entry> All = new List<Entry>();
        public readonly List<Entry> Aged = new List<Entry>();
        public readonly List<Entry> Suggested = new List<Entry>();
        public readonly bool AccessDisabled = Format.AccessOff();
        public readonly string Drive;
        readonly long cutoff = Format.Before(30);
        public DiskScan(string drive) { Drive = drive; }
        void KnownFolders(Entry parent, Stack<Entry> queue)
        {
            if (!parent.Full.Equals(Rules.Home,StringComparison.OrdinalIgnoreCase)) return;
            string[] names={"AppData","Documents","Downloads","Pictures","Music","Videos","Saved Games",
                "Desktop","OneDrive","Favorites","Links","Searches","Contacts","3D Objects",".cache",".codex",
                ".nuget",".dotnet","source","Games","Projects",".gradle",".jdks",".vscode",".local"};
            foreach (string name in names)
            {
                var child=new Entry { Parent=parent, Name=name, Children=new List<Entry>() };
                try
                {
                    var info=new DirectoryInfo(child.Full);
                    if(!info.Exists)continue;
                    child.Attributes=(uint)info.Attributes;
                    child.Write=info.LastWriteTimeUtc.ToFileTimeUtc();
                    child.Access=info.LastAccessTimeUtc.ToFileTimeUtc();
                    child.Created=info.CreationTimeUtc.ToFileTimeUtc();
                }
                catch {continue;}
                All.Add(child);parent.Children.Add(child);
                if ((child.Attributes & 0x400)!=0)
                {
                    child.Rule=Rules.Link;
                    Miss(child,"Ссылка или облачный объект");
                }
                else
                {
                    child.Rule=Rules.Folder(child);
                    queue.Push(child);
                }
            }
        }
        static string Value(string text,string key)
        {
            return Regex.Match(text,"(?im)^\\s*\""+key+"\"\\s+\"([^\"]+)\"").Groups[1].Value;
        }
        void SteamDates(Entry folder)
        {
            var common=folder.Children.FirstOrDefault(x=>x.Folder && x.Name.Equals("common",StringComparison.OrdinalIgnoreCase));
            if(common==null)return;
            foreach(var f in folder.Children)
            {
                if(f.Folder || f.Incomplete || (f.Attributes & 0x1000)!=0 || f.Bytes>262144 ||
                    !Regex.IsMatch(f.Name,@"^appmanifest_\d+\.acf$",RegexOptions.IgnoreCase))continue;
                try
                {
                    string text;
                    using(var reader=new StreamReader(f.Full))
                    {
                        char[] buffer=new char[262144];
                        text=new string(buffer,0,reader.ReadBlock(buffer,0,buffer.Length));
                    }
                    long seconds;
                    if(!long.TryParse(Value(text,"LastPlayed"),out seconds) || seconds<=0 || seconds>DateTimeOffset.UtcNow.ToUnixTimeSeconds())continue;
                    string dir=Value(text,"installdir");
                    var game=common.Children.FirstOrDefault(x=>x.Folder && x.Rule==Rules.Game &&
                        x.Name.Equals(dir,StringComparison.OrdinalIgnoreCase));
                    if(game==null)continue;
                    game.Played=DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime.ToFileTimeUtc();
                    if(game.Played<cutoff)Aged.Add(game);
                }
                catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
            }
        }
        void Miss(Entry e, string reason)
        {
            e.Incomplete = true;
            Skips++;
            if (Issues.Count < 3000) Issues.Add(reason + "   ·   " + e.Full);
        }
        public void Run(CancellationToken stop)
        {
            Root = new Entry { Name = Drive, Children = new List<Entry>(), Rule = Rules.Disk };
            var queue = new Stack<Entry>();
            queue.Push(Root);
            while (queue.Count > 0)
            {
                stop.ThrowIfCancellationRequested();
                var dir = queue.Pop();
                Current = dir.Full;
                Folders++;
                string pattern = @"\\?\" + Current.TrimEnd('\\') + @"\*";
                FindData data;
                var h = FindFirstFileExW(pattern, 1, out data, 0, IntPtr.Zero, 2);
                if (h == new IntPtr(-1) && Marshal.GetLastWin32Error() == 87)
                    h = FindFirstFileExW(pattern, 0, out data, 0, IntPtr.Zero, 0);
                if (h == new IntPtr(-1))
                {
                    int code = Marshal.GetLastWin32Error();
                    if (code != 2) Miss(dir, code == 5 ? "Нет доступа" : "Ошибка " + code);
                    if (code==5) KnownFolders(dir,queue);
                    continue;
                }
                try
                {
                    do
                    {
                        if (data.Name == "." || data.Name == "..") continue;
                        stop.ThrowIfCancellationRequested();
                        bool folder = (data.Attributes & 16) != 0;
                        var e = new Entry {
                            Name = data.Name, Parent = dir, Attributes = data.Attributes,
                            Children = folder ? new List<Entry>() : null,
                            Write = data.Write, Access = data.Access, Created = data.Created
                        };
                        dir.Children.Add(e);
                        All.Add(e);
                        if ((data.Attributes & 0x400) != 0)
                        {
                            e.Rule = Rules.Link;
                            Miss(e, "Ссылка или облачный объект");
                            continue;
                        }
                        if (folder)
                        {
                            e.Rule = Rules.Folder(e);
                            queue.Push(e);
                        }
                        else
                        {
                            e.Bytes = ((long)data.High << 32) | data.Low;
                            e.Count = 1;
                            Total += e.Bytes;
                            Files++;
                            e.Rule = Rules.File(e);
                            if (e.Rule.Risk==0 && Rules.Eligible(e)) Suggested.Add(e);
                            if (e.Latest > 0 && e.Latest < cutoff && e.Bytes > 0) Aged.Add(e);
                        }
                    } while (FindNextFileW(h, out data));
                    int error = Marshal.GetLastWin32Error();
                    if (error != 18) Miss(dir, "Ошибка " + error);
                }
                finally { FindClose(h); }
                if(dir.Rule==Rules.Other || dir.Rule==Rules.Personal)dir.Rule=Rules.Infer(dir);
            }
            Current = "Собираем результаты";
            foreach(var dir in All.Where(e=>e.Folder && e.Name.Equals("steamapps",StringComparison.OrdinalIgnoreCase)))
            {
                stop.ThrowIfCancellationRequested();
                SteamDates(dir);
            }
            for (int i = All.Count - 1; i >= 0; --i)
            {
                stop.ThrowIfCancellationRequested();
                Entry e = All[i], p = e.Parent;
                p.Bytes += e.Bytes;
                p.Count += e.Count;
                p.Incomplete |= e.Incomplete;
                p.Write = Math.Max(p.Write, e.Write);
                p.Access = Math.Max(p.Access, e.Access);
                bool notable = e.Folder && e.Rule != p.Rule && e.Rule.Highlight;
                bool largePersonal = !e.Folder && e.Bytes >= 100L * 1024 * 1024 &&
                    e.Rule.Risk == 1 && (p.Rule == Rules.Download || p.Rule == Rules.Personal || p.Rule == Rules.Other);
                if (p == Root || (notable && e.Bytes > 0) || largePersonal ||
                    (e.Rule.Action==ActionType.Archive && e.Bytes>=10*1024*1024)) Overview.Add(e);
            }
            Overview.Sort((a,b) => b.Bytes.CompareTo(a.Bytes));
            Aged.Sort((a,b) => b.Bytes.CompareTo(a.Bytes));
        }
    }
}
