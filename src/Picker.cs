using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

// Native Windows folder picker, using the IFileDialog vtable through GetResult.
internal static class Picker {
    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    class OpenDialog {}
    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDialog {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise();
        void SetOptions(uint value); void GetOptions(out uint value);
        void SetDefaultFolder(); void SetFolder(Item item); void GetFolder(); void GetCurrentSelection();
        void SetFileName(); void GetFileName(); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel(); void SetFileNameLabel(); void GetResult(out Item item);
    }
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item {
        void BindToHandler(); void GetParent();
        void GetDisplayName(uint format,[MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid id,out Item item);

    public static string Select(Window w,string dir) {
        var dialog=(IDialog)new OpenDialog();
        Item start=null, result=null;
        try {
            uint flags; dialog.GetOptions(out flags);
            dialog.SetOptions(flags|0x20|0x40|0x800);
            dialog.SetTitle("选择媒体保存位置");
            var id=typeof(Item).GUID;
            if (System.IO.Directory.Exists(dir) && SHCreateItemFromParsingName(dir,IntPtr.Zero,ref id,out start)==0)
                dialog.SetFolder(start);
            int code=dialog.Show(new WindowInteropHelper(w).Handle);
            if(code==unchecked((int)0x800704C7)) return null;
            Marshal.ThrowExceptionForHR(code);
            dialog.GetResult(out result);
            string path; result.GetDisplayName(0x80058000,out path); return path;
        } finally {
            if(start!=null) Marshal.ReleaseComObject(start);
            if(result!=null) Marshal.ReleaseComObject(result);
            Marshal.ReleaseComObject(dialog);
        }
    }
}
