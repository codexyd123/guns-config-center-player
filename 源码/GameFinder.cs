using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

// Finds the game on this computer. Nothing here writes to the game or to Steam.
internal static class GameFinder
{
    const string AppManifest="appmanifest_525510.acf";
    const string FolderName="Guns, Gore and Cannoli 2";

    internal static string ManagedDir(string game) => Path.Combine(game,"ggc2_Data","Managed");

    internal static bool IsGame(string game) =>
        File.Exists(Path.Combine(game,"ggc2.exe")) &&
        File.Exists(Path.Combine(ManagedDir(game),"Assembly-CSharp.dll")) &&
        File.Exists(Path.Combine(ManagedDir(game),"UnityEngine.dll")) &&
        File.Exists(Path.Combine(ManagedDir(game),"UnityEngine.Networking.dll")) &&
        File.Exists(Path.Combine(game,"ggc2_Data","resources.assets.resS")) &&
        File.Exists(Path.Combine(game,"ggc2_Data","resources.assets"));

    // Accept the game folder itself, a folder inside it, or a Steam library above it.
    internal static string? Resolve(string? picked)
    {
        if(string.IsNullOrWhiteSpace(picked)) return null;
        string start;
        try { start=Path.TrimEndingDirectorySeparator(Path.GetFullPath(picked.Trim().Trim('"'))); }
        catch(Exception ex) when(ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
        string? up=start;
        for(int level=0;level<3&&up!=null;level++,up=Path.GetDirectoryName(up))
            if(IsGame(up)) return up;
        foreach(var below in new[]{"",@"common\",@"steamapps\common\"})
        {
            var candidate=Path.Combine(start,below+FolderName);
            if(IsGame(candidate)) return candidate;
        }
        return null;
    }

    internal static string? Search() => Search(SteamRoots());

    internal static string? Search(IEnumerable<string> steamRoots)
    {
        var libraries=new List<string>();
        void Add(string path)
        {
            try
            {
                path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
                if(path.Length>1&&path[1]==':') path=char.ToUpperInvariant(path[0])+path[1..];
                if(!libraries.Contains(path,StringComparer.OrdinalIgnoreCase)) libraries.Add(path);
            }
            catch(Exception ex) when(ex is ArgumentException or NotSupportedException or PathTooLongException) {}
        }
        foreach(var steam in steamRoots.Where(x=>!string.IsNullOrWhiteSpace(x)))
        {
            Add(steam);
            foreach(var list in new[]{@"steamapps\libraryfolders.vdf",@"config\libraryfolders.vdf"})
                foreach(var library in ReadLibraries(Path.Combine(steam,list))) Add(library);
        }
        string? leftover=null;
        foreach(var library in libraries)
        {
            var apps=Path.Combine(library,"steamapps");
            var folder=InstallDir(Path.Combine(apps,AppManifest));
            if(folder!=null && IsGame(Path.Combine(apps,"common",folder))) return Path.Combine(apps,"common",folder);
            // Without a manifest it may be an old copy, so keep looking first.
            var copy=Path.Combine(apps,"common",FolderName);
            if(leftover==null && IsGame(copy)) leftover=copy;
        }
        return leftover;
    }

    static string? ReadSmall(string path)
    {
        try { return new FileInfo(path) is {Exists:true,Length:<1<<20} ? File.ReadAllText(path) : null; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }
    static IEnumerable<string> ReadLibraries(string path)
    {
        var text=ReadSmall(path);
        if(text==null) return [];
        // Current files use "path". Before 2021 the entries were "1", "2" and so on.
        return Regex.Matches(text,"\"(?:path|\\d+)\"[ \\t]+\"((?:[^\"\\\\\\r\\n]|\\\\.)*)\"",RegexOptions.IgnoreCase)
            .Select(m=>Regex.Replace(m.Groups[1].Value,@"\\(.)","$1"))
            .Where(p=>p.Length>2&&p[1]==':');
    }
    static string? InstallDir(string manifest)
    {
        var text=ReadSmall(manifest);
        var name=text==null?null:Regex.Match(text,"\"installdir\"[ \\t]+\"([^\"\\r\\n]+)\"",RegexOptions.IgnoreCase) is {Success:true} m?m.Groups[1].Value:null;
        return name!=null&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&name is not ("." or "..")?name:null;
    }
    static IEnumerable<string> SteamRoots()
    {
        foreach(var (hive,key,value) in new[]{
            (RegistryHive.CurrentUser,@"Software\Valve\Steam","SteamPath"),
            (RegistryHive.LocalMachine,@"SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),
            (RegistryHive.LocalMachine,@"SOFTWARE\Valve\Steam","InstallPath")})
        {
            string? path=null;
            try
            {
                using var root=RegistryKey.OpenBaseKey(hive,RegistryView.Registry64);
                using var item=root.OpenSubKey(key);
                path=item?.GetValue(value) as string;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) {}
            if(path!=null) yield return path;
        }
        foreach(var folder in new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles})
            yield return Path.Combine(Environment.GetFolderPath(folder),"Steam");
        // A library can outlive the Steam installation that created it.
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed))
            foreach(var name in new[]{"SteamLibrary","Steam",@"Games\Steam"})
                yield return Path.Combine(drive.Name,name);
    }
}

// The Windows folder window. The page can only ask for it to open. It never sends a path.
internal static class FolderDialog
{
    static int open;
    public static string? Pick(string? start,bool english=false)
    {
        if(Interlocked.Exchange(ref open,1)==1) throw new InvalidDataException("选择文件夹的窗口已经打开，请在任务栏中查看。");
        string? result=null; Exception? error=null;
        try
        {
            var thread=new Thread(()=>{ try { result=Show(start,english); } catch(Exception ex) { error=ex; } }){IsBackground=true};
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start(); thread.Join();
        }
        finally { Volatile.Write(ref open,0); }
        if(error!=null) throw new InvalidOperationException("Folder window failed",error);
        return result;
    }
    static string? Show(string? start,bool english)
    {
        // The browser is in front. A topmost owner keeps the window from opening behind it.
        var owner=CreateWindowEx(0x88,"Static",english?"GUNS Config Center":"GUNS 配置中心",0x80000000,GetSystemMetrics(0)/5,GetSystemMetrics(1)/6,0,0,0,0,0,0);
        var dialog=(IFileOpenDialog)new FileOpenDialogClass();
        try
        {
            dialog.GetOptions(out uint options);
            dialog.SetOptions(options|0x20|0x40|0x800); // folders, file system only, must exist
            dialog.SetTitle(english?"Select the Guns, Gore and Cannoli 2 folder":"选择 Guns, Gore and Cannoli 2 所在的文件夹");
            dialog.SetOkButtonLabel(english?"Use this folder":"使用这个文件夹");
            if(start!=null&&Directory.Exists(start)&&SHCreateItemFromParsingName(start,0,typeof(IShellItem).GUID,out var item)==0)
                dialog.SetFolder(item);
            SetForegroundWindow(owner);
            int code=dialog.Show(owner);
            if(code==unchecked((int)0x800704C7)) return null; // cancelled
            Marshal.ThrowExceptionForHR(code);
            dialog.GetResult(out var chosen);
            chosen.GetDisplayName(0x80058000,out string path);
            return path;
        }
        finally
        {
            Marshal.FinalReleaseComObject(dialog);
            if(owner!=0) DestroyWindow(owner);
        }
    }
    [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class FileOpenDialogClass {}
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(nint context,in Guid handler,in Guid iid,out nint result);
        void GetParent(out IShellItem item);
        void GetDisplayName(uint form,[MarshalAs(UnmanagedType.LPWStr)] out string name);
        void GetAttributes(uint mask,out uint attributes);
        void Compare(IShellItem item,uint hint,out int order);
    }
    // Method order is the vtable order in shobjidl_core.h. Unused entries hold their place.
    [ComImport,Guid("D57C7288-D4AD-4768-BE02-9D969532D960"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOpenDialog
    {
        [PreserveSig] int Show(nint owner);
        void SetFileTypes(uint count,nint types);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(nint events,out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(IShellItem item);
        void SetFolder(IShellItem item);
        void GetFolder(out IShellItem item);
        void GetCurrentSelection(out IShellItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetResult(out IShellItem item);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path,nint context,in Guid iid,out IShellItem item);
    [DllImport("user32.dll",EntryPoint="CreateWindowExW",CharSet=CharSet.Unicode)]
    static extern nint CreateWindowEx(uint extended,string kind,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint module,nint data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
}
