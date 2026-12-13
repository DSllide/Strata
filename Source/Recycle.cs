using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Strata
{
    // The unused COM methods preserve the native IFileOperation vtable order.
    [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        uint Advise(IProgressSink sink);
        void Unadvise(uint cookie);
        void SetOperationFlags(uint flags);
        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);
        void SetProgressDialog(IntPtr dialog);
        void SetProperties(IntPtr props);
        void SetOwnerWindow(IntPtr owner);
        void ApplyPropertiesToItem(IntPtr item);
        void ApplyPropertiesToItems(IntPtr items);
        void RenameItem(IntPtr item,IntPtr name,IntPtr sink);
        void RenameItems(IntPtr items,IntPtr name);
        void MoveItem(IntPtr item,IntPtr dest,IntPtr name,IntPtr sink);
        void MoveItems(IntPtr items,IntPtr dest);
        void CopyItem(IntPtr item,IntPtr dest,IntPtr name,IntPtr sink);
        void CopyItems(IntPtr items,IntPtr dest);
        void DeleteItem(IShellItem item, IProgressSink sink);
        void DeleteItems(IntPtr items);
        void NewItem(IntPtr folder, uint attrs, IntPtr name,IntPtr template,IntPtr sink);
        void PerformOperations();
        [return: MarshalAs(UnmanagedType.Bool)] bool GetAnyOperationsAborted();
    }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItem
    {
        void BindToHandler(IntPtr context,ref Guid bind,ref Guid iid,out IntPtr result);
        void GetParent(out IShellItem parent);
        void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        void GetAttributes(uint mask,out uint attributes);
        void Compare(IShellItem other,uint hint,out int order);
    }
    [ComVisible(true), Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IProgressSink
    {
        void StartOperations();
        void FinishOperations(int result);
        void PreRenameItem(uint flags, IntPtr item, IntPtr name);
        void PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr after);
        void PreMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name);
        void PostMoveItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int hr,IntPtr after);
        void PreCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name);
        void PostCopyItem(uint flags,IntPtr item,IntPtr folder,IntPtr name,int hr,IntPtr after);
        [PreserveSig] int PreDeleteItem(uint flags,IShellItem item);
        void PostDeleteItem(uint flags,IShellItem item,int hr,IntPtr after);
        void PreNewItem(uint flags,IntPtr folder,IntPtr name);
        void PostNewItem(uint flags,IntPtr folder,IntPtr name,IntPtr template,uint attrs,int hr,IntPtr after);
        void UpdateProgress(uint work,uint done);
        void ResetTimer();
        void PauseTimer();
        void ResumeTimer();
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class Recycle : IProgressSink
    {
        [DllImport("shell32.dll",CharSet=CharSet.Unicode, PreserveSig=false)]
        static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IShellItem item);
        readonly Dictionary<string,Entry> allowed = new Dictionary<string,Entry>(StringComparer.Ordinal);
        public int Done;
        public string Problem = "";
        public static bool Matches(Entry e)
        {
            try
            {
                if (!Rules.Eligible(e) || e.Full.Length >= 260 || Rules.Home.Length < 4 ||
                    !e.Full.StartsWith(Rules.Home+"\\",StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(Path.GetFullPath(e.Full),e.Full,StringComparison.Ordinal)) return false;
                if (new DriveInfo(Path.GetPathRoot(e.Full)).DriveType != DriveType.Fixed) return false;
                var info = new FileInfo(e.Full);
                if (!info.Exists || info.Length != e.Bytes || info.CreationTimeUtc.ToFileTimeUtc()!=e.Created ||
                    info.LastWriteTimeUtc.ToFileTimeUtc()!=e.Write || (uint)info.Attributes!=e.Attributes) return false;
                for (DirectoryInfo dir=info.Directory;dir!=null;dir=dir.Parent)
                    if (!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint)!=0) return false;
                return true;
            }
            catch { return false; }
        }
        public int PreDeleteItem(uint flags,IShellItem item)
        {
            try
            {
                string path;
                item.GetDisplayName(0x80058000,out path);
                Entry entry;
                if ((flags & 0x80)!=0 && allowed.TryGetValue(path,out entry) && Matches(entry)) return 0;
            }
            catch { }
            Problem="Путь или файл изменился, либо Корзина недоступна.";
            return unchecked((int)0x80004004);
        }
        public void PostDeleteItem(uint flags,IShellItem item,int hr,IntPtr after)
        {
            if (hr==0 && after!=IntPtr.Zero) Interlocked.Increment(ref Done);
            else if (hr!=0) Problem="Часть файлов занята или пропущена Windows.";
        }
        public void Run(List<Entry> entries,IntPtr hwnd)
        {
            IFileOperation op = null;
            try
            {
                op=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
                op.SetOwnerWindow(hwnd);
                // Recycle only, no automatic elevation, no recursion into folders or paired files.
                op.SetOperationFlags(0x00080000 | 0x20000000 | 0x00004000 | 0x00002000 | 0x00001000 | 0x00000040 | 0x00000400 | 0x00000004);
                var iid=typeof(IShellItem).GUID;
                foreach (var entry in entries)
                {
                    if (!Matches(entry)) continue;
                    IShellItem shellItem=null;
                    try
                    {
                        SHCreateItemFromParsingName(entry.Full,IntPtr.Zero,ref iid,out shellItem);
                        allowed.Add(entry.Full,entry);
                        op.DeleteItem(shellItem,this);
                    }
                    finally { if (shellItem!=null) Marshal.ReleaseComObject(shellItem); }
                }
                if (allowed.Count>0)
                {
                    op.PerformOperations();
                    if (op.GetAnyOperationsAborted() && Problem=="") Problem="Операция прервана.";
                }
                else Problem="Файлы изменились или недоступны. Обновите результаты.";
            }
            catch (Exception e) { if (Problem=="") Problem="Windows прервала операцию. "+e.Message; }
            finally { if (op!=null) Marshal.ReleaseComObject(op); }
        }
        public void StartOperations() {}
        public void FinishOperations(int result) {}
        public void PreRenameItem(uint f,IntPtr i,IntPtr n) {}
        public void PostRenameItem(uint f,IntPtr i,IntPtr n,int r,IntPtr a) {}
        public void PreMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n) {}
        public void PostMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n,int h,IntPtr a) {}
        public void PreCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n) {}
        public void PostCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n,int h,IntPtr a) {}
        public void PreNewItem(uint f,IntPtr d,IntPtr n) {}
        public void PostNewItem(uint f,IntPtr d,IntPtr n,IntPtr t,uint a,int h,IntPtr b) {}
        public void UpdateProgress(uint work,uint done) {}
        public void ResetTimer() {}
        public void PauseTimer() {}
        public void ResumeTimer() {}
    }
}
