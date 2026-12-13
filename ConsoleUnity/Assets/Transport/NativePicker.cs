using System;
using System.Runtime.InteropServices;
using System.Text;
internal static class NativePicker
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    sealed class OpenFile
    {
        public int size;
        public IntPtr owner,instance;
        public string filter;
        public IntPtr custom;
        public int maxCustom,filterIndex;
        public StringBuilder file;
        public int maxFile;
        public IntPtr fileTitle;
        public int maxFileTitle;
        public string initialDir,title;
        public int flags;
        public short fileOffset,extensionOffset;
        public string defaultExtension;
        public IntPtr user,hook,template,reserved;
        public int reserved32,extendedFlags;
    }
    [DllImport("comdlg32.dll",EntryPoint="GetOpenFileNameW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool GetOpenFileName([In,Out] OpenFile data);
    [DllImport("user32.dll")]static extern IntPtr GetActiveWindow();
    [DllImport("comdlg32.dll",EntryPoint="GetSaveFileNameW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool GetSaveFileName([In,Out] OpenFile data);
    public static string Preset(bool save)
    {
        var data=new OpenFile{owner=GetActiveWindow(),filter="照明プリセット\0*.prismlook.json\0\0",
            file=new StringBuilder(8192),maxFile=8192,title=save?"現在の照明を保存":"照明プリセットを読込",
            defaultExtension="prismlook.json",flags=0x00080000|0x00000800|0x00000008|(save?0x00000002:0x00001000)};
        data.size=Marshal.SizeOf(typeof(OpenFile));
        return (save?GetSaveFileName(data):GetOpenFileName(data))?data.file.ToString():null;
    }
    public static string Choose()
    {
        var data=new OpenFile{owner=GetActiveWindow(),filter="映像ファイル\0*.mp4;*.mov;*.mkv;*.webm;*.m4v;*.ts;*.m3u8\0全ファイル\0*.*\0\0",
            file=new StringBuilder(8192),maxFile=8192,title="VJ映像を選択",flags=0x00080000|0x00001000|0x00000800|0x00000008};
        data.size=Marshal.SizeOf(typeof(OpenFile));
        return GetOpenFileName(data)?data.file.ToString():null;
    }
}
