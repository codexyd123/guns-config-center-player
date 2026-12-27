using System.Runtime.InteropServices;

string? Value(string name) { int i=Array.IndexOf(args,name); return i>=0 && i+1<args.Length ? args[i+1] : null; }
bool quiet=args.Length>0 && args[0]!="--no-browser";
try
{
    var panel=Library.Open(AppContext.BaseDirectory);
    if(!quiet) await PanelHost.Run(panel,launch:args.Length==0);
    else if(Value("--apply") is { } version) Report(panel.Apply(new(version))?"已写入":"无需改动");
    else if(Value("--export") is { } file) Console.WriteLine(panel.Export(Environment.ProcessPath!,Path.GetFullPath(file)));
    else if(args[0]=="--status") Report("状态");
    else throw new InvalidDataException("可用参数：--status，--apply new，--apply stock，--export 文件.zip");
    void Report(string text)
    {
        var s=panel.State();
        Console.WriteLine($"{text} | {s.Installed} | 与配置一致 {s.Synced} | {s.Game} | {s.Warning}");
        if(s.Warning!=null) Environment.ExitCode=1;
    }
}
catch(Exception ex)
{
    Environment.ExitCode=1;
    if(quiet) Console.Error.WriteLine(ex.Message);
    else MessageBox(IntPtr.Zero,"无法启动。如果是从压缩包里直接打开的，请先完整解压，再从解压后的文件夹启动。\n\n"+
        "Could not start GUNS Config Center. Extract the entire ZIP and run the application from the extracted folder.\n\n"+
        ex.Message,"GUNS 配置中心 / GUNS Config Center",0x10);
}
[DllImport("user32.dll",EntryPoint="MessageBoxW",CharSet=CharSet.Unicode)]
static extern int MessageBox(IntPtr hwnd,string text,string caption,uint type);
