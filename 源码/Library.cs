using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

public sealed record ApplyRequest(string Version,Config? Config=null);
// Installed: stock, new, old (an earlier release of this mod), none, unknown
public sealed record Snapshot(GunInfo[] Catalog,string Installed,bool Synced,Config Saved,Config Default,string? Game,bool Running,
    string? Warning,string? ConfigIssue,string[] Log,bool Test);

// The whole tool is one exe plus the files it writes beside itself.
internal sealed class Library
{
    const string Dll="Assembly-CSharp.dll";
    const string NoGame="没有找到游戏，请先选择游戏文件夹。";
    readonly string home;
    readonly bool test;
    readonly Func<bool> running;
    readonly object gate=new();
    readonly Dictionary<string,(long size,DateTime modified,object value)> cache=[];
    string? managed;                                          // null until the game is found
    public Library(string home,string? managed,bool test=false,Func<bool>? running=null)
    {
        this.home=home; this.managed=managed; this.test=test; this.running=running ?? GameRunning;
        if(managed!=null) CheckTestTarget(managed);
    }
    string ConfigFile => Path.Combine(home,"枪械配置.json");
    internal string LanguageFile => Path.Combine(home,"ui-language.txt");
    string LogFile => Path.Combine(home,"切换记录.csv");
    static string LocationFile(string home) => Path.Combine(home,"游戏位置.txt");
    string Managed => managed ?? throw new InvalidDataException(NoGame);
    string Program => Path.Combine(Managed,Dll);
    string Backup => Path.Combine(Managed,"ggc2-player-stock.bak");
    string Images => Path.Combine(Directory.GetParent(Managed)!.FullName,"resources.assets.resS");
    string Index => Path.Combine(Directory.GetParent(Managed)!.FullName,"resources.assets");
    public string? Game => managed==null ? null : Path.GetFullPath(Path.Combine(managed,"..",".."));

    // A folder chosen by hand wins while it still holds the game. On another computer
    // that path is usually gone, so fall back to what Steam knows.
    public static Library Open(string home)
    {
        string? saved=null;
        try { saved=GameFinder.Resolve(File.ReadAllText(LocationFile(home))); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {}
        var game=saved ?? GameFinder.Search();
        return new(home,game==null?null:GameFinder.ManagedDir(game));
    }
    public Snapshot Rescan()
    {
        lock(gate)
        {
            if(Game is not { } path || !GameFinder.IsGame(path))
            {
                var game=GameFinder.Search();
                var next=game==null ? null : GameFinder.ManagedDir(game);
                if(next!=null) CheckTestTarget(next);
                managed=next;
            }
            cache.Clear();
            return State();
        }
    }
    void CheckTestTarget(string folder)
    {
        if(test && !Path.GetFullPath(folder).StartsWith(Path.GetFullPath(home)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("测试目标必须位于副本目录。");
    }
    public void UseGame(string picked)
    {
        lock(gate)
        {
            var game=GameFinder.Resolve(picked) ??
                throw new InvalidDataException("这个文件夹里没有找到完整的游戏，请选择 ggc2.exe 所在的文件夹。");
            var folder=GameFinder.ManagedDir(game);
            CheckTestTarget(folder);
            File.WriteAllText(LocationFile(home),game+"\r\n");
            managed=folder;
            cache.Clear();
        }
    }
    static bool GameRunning()
    {
        var games=Process.GetProcessesByName("ggc2");
        foreach(var one in games) one.Dispose();
        return games.Length!=0;
    }
    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    static string HashFile(string path) { using var input=File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(input)); }
    const string NeedStock="没有找到此版本的有效原版备份。若曾使用开发版，请先用开发版还原。否则请在 Steam 中验证游戏文件完整性，再点刷新。";
    byte[] StockBackup()
    {
        var file=new FileInfo(Backup);
        if(!file.Exists || file.Length!=2041344 || (file.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException(NeedStock);
        var bytes=File.ReadAllBytes(Backup);
        return Hash(bytes)==GunPatch.OriginalHash ? bytes : throw new InvalidDataException(NeedStock);
    }
    // Only an exact stock installation can seed a backup. Never overwrite a pre-existing file.
    byte[] Original(Status status, bool installing)
    {
        if(status.Program.Hash!=GunPatch.OriginalHash) return StockBackup();
        var original=File.ReadAllBytes(Program);
        if(Hash(original)!=GunPatch.OriginalHash) throw new InvalidDataException("游戏文件已变化，请刷新后重试。");
        if(!installing) return original;
        if(!File.Exists(Backup))
        {
            var tmp=Backup+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    output.Write(original);
                    output.Flush(true);
                }
                if(HashFile(tmp)!=GunPatch.OriginalHash) throw new InvalidDataException("备份校验失败，未应用配置。");
                File.Move(tmp,Backup);
            }
            finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
        try { return StockBackup(); }
        catch(InvalidDataException)
        {
            throw new InvalidDataException("游戏程序为原版，但 ggc2-player-stock.bak 备份不匹配。请把该备份移到别处，刷新后重试。");
        }
    }
    // Screen refreshes reuse a result while the file is untouched. Installing never does.
    T Cached<T>(string path,bool force,Func<T> read) where T: class
    {
        var file=new FileInfo(path);
        if(!file.Exists) throw new InvalidDataException("游戏文件不完整，请在 Steam 里验证游戏文件完整性。");
        if((file.Attributes&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("游戏文件不能是链接。");
        if(!force && cache.TryGetValue(path,out var hit) && hit.size==file.Length && hit.modified==file.LastWriteTimeUtc) return (T)hit.value;
        var value=read();
        cache[path]=(file.Length,file.LastWriteTimeUtc,value);
        return value;
    }
    sealed record ProgramInfo(string Hash,Config? Config,string? Pictures=null);
    sealed record Status(ProgramInfo Program,Dictionary<string,string> Looks);
    Status Inspect(bool force)
    {
        var program=Cached(Program,force,()=>{
            var bytes=File.ReadAllBytes(Program);
            var hash=Hash(bytes);
            if(hash==GunPatch.OriginalHash) return new ProgramInfo(hash,null);
            var (ours,mark,pictures)=GunPatch.Inspect(bytes);
            if(!ours) throw new InvalidDataException("游戏程序无法识别，可能是游戏更新过，或装过其他修改。为安全起见已停止写入。");
            Config? config=null;
            if(mark!=null) try { config=Config.Read(mark); } catch(Exception ex) when(ex is InvalidDataException or System.Text.Json.JsonException) {}
            if(config==null) throw new InvalidDataException("当前游戏程序含有其他改动，请先用原工具还原游戏。");
            return new ProgramInfo(hash,config,pictures);
        });
        if(program.Hash!=GunPatch.OriginalHash)
        {
            var clean=StockBackup();
            if(force && Hash(GunPatch.Build(clean,Managed,program.Config!))!=program.Hash)
                throw new InvalidDataException("游戏程序还有其他改动，已停止写入。请先恢复原版。");
        }
        if(Cached(Index,force,()=>HashFile(Index))!=Looks.IndexHash) throw new InvalidDataException("游戏资源索引和本程序不匹配，可能是游戏版本不同。");
        return new(program,Cached(Images,force,()=>Looks.Read(Images)));
    }
    static bool IsStock(Status s) => s.Program.Hash==GunPatch.OriginalHash && s.Looks.Values.All(l=>l=="stock");
    (Config config,string? issue) Load()
    {
        try { return (File.Exists(ConfigFile) ? Config.Read(File.ReadAllText(ConfigFile)) : Config.Default().Validate(),null); }
        catch(Exception ex) when(ex is InvalidDataException or System.Text.Json.JsonException or IOException or UnauthorizedAccessException)
        { return (Config.Default().Validate(),"枪械配置.json 无法读取，页面显示的是默认配置。"+(ex is InvalidDataException?ex.Message:"")); }
    }
    public Snapshot State()
    {
        lock(gate)
        {
            var (saved,issue)=Load();
            string installed="none"; string? warning=null; bool synced=false;
            if(managed!=null) try
            {
                var status=Inspect(false);
                installed=IsStock(status) ? "stock" : status.Program.Config!=null ? "new" : "old";
                synced=installed=="new" && WithLooks(status)==saved.Compact() && status.Program.Pictures==Bullets.Mark(saved);
            }
            catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException)
            { installed="unknown"; warning=ex is InvalidDataException ? ex.Message : "无法读取游戏文件，请检查游戏安装目录。"; }
            string[] log=[];
            try { if(File.Exists(LogFile)) log=File.ReadLines(LogFile).Skip(1).Where(l=>l.Length>0).Reverse().Take(8).ToArray(); }
            catch(IOException) {}
            return new(Config.Catalog,installed,synced,saved,Config.Default().Validate(),Game,running(),warning,issue,log,test);
        }
    }
    static string? WithLooks(Status s)
    {
        if(s.Program.Config is not { } c) return null;
        return (c with { Guns=c.Guns.ToDictionary(g=>g.Key,g=>g.Value with { Look=s.Looks[Looks.Owner(g.Key)] }) }).Compact();
    }
    FileStream Hold(string? file=null)
    {
        try { return new FileStream(file??Path.Combine(home,".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose); }
        catch(IOException) { throw new IOException("另一个窗口正在写入，请稍后重试。"); }
    }
    public void Save(Config config)
    {
        lock(gate) { using var held=Hold(); Write(config.Validate()); }
    }
    void Write(Config config)
    {
        var temp=ConfigFile+".tmp";
        File.WriteAllText(temp,System.Text.Json.JsonSerializer.Serialize(config,Text.Json)+"\n");
        File.Move(temp,ConfigFile,true);
    }
    void RequireExit() { if(running()) throw new InvalidDataException("请先退出游戏，再切换版本。"); }

    // Two versions only: "stock" puts back the untouched game, "new" installs the whole configuration.
    public bool Apply(ApplyRequest request)
    {
        lock(gate)
        {
            using var held=Hold();
            if(request.Version is not ("stock" or "new")) throw new InvalidDataException("请选择原版或新版。");
            var (saved,issue)=Load();
            if(request.Version=="new" && request.Config==null && issue!=null) throw new InvalidDataException(issue);
            var config=(request.Config ?? saved).Validate();
            if(request.Config!=null && request.Version=="new") Write(config);
            RequireExit();
            using var gameLock=Hold(Path.Combine(Managed,"ggc2-player.lock"));
            var status=Inspect(true);
            var program=Original(status,request.Version=="new");
            if(request.Version=="new") program=GunPatch.Build(program,Managed,config);
            var looks=request.Version=="new" ? Looks.Of(config) : Looks.Stock();
            string before=status.Program.Hash, after=Hash(program);
            bool code=before!=after, art=looks.Any(l=>status.Looks[l.Key]!=l.Value);
            if(!code && !art) return false;
            var token=Guid.NewGuid().ToString("N");
            var swaps=new List<(string staged,string live,string backup)>();
            void Stage(string live) => swaps.Add((Path.Combine(Path.GetDirectoryName(live)!,$"ggc2-guns-{token}.{swaps.Count}.tmp"),live,
                Path.Combine(Path.GetDirectoryName(live)!,$"ggc2-guns-{token}.{swaps.Count}.bak")));
            int done=0;
            try
            {
                // Prepare and check complete files beside the originals, then swap them in.
                if(art)
                {
                    Stage(Images);
                    File.Copy(Images,swaps[^1].staged);
                    Looks.Change(swaps[^1].staged,status.Looks,looks);
                    CheckLooks(swaps[^1].staged,looks);
                }
                if(code)
                {
                    Stage(Program);
                    File.WriteAllBytes(swaps[^1].staged,program);
                    if(HashFile(swaps[^1].staged)!=after) throw new InvalidDataException("待安装的程序校验失败。");
                }
                if(HashFile(Program)!=before) throw new InvalidDataException("游戏文件刚刚被改动过，请刷新后重试。");
                if(art) CheckLooks(Images,status.Looks);
                if(request.Version=="new") StockBackup();
                RequireExit();
                using var log=new FileStream(LogFile,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);
                foreach(var (staged,live,backup) in swaps) { File.Replace(staged,live,backup); done++; }
                cache.Clear();
                if(HashFile(Program)!=after) throw new InvalidDataException("安装后的程序校验失败，已恢复。");
                if(art) CheckLooks(Images,looks);
                var line=$"{Text.Date()},{(request.Version=="new"?"自定义":"原版")},{after}\r\n";
                if(log.Length==0) line="\uFEFF时间,切换到,游戏程序SHA256\r\n"+line;
                log.Position=log.Length;
                log.Write(Encoding.UTF8.GetBytes(line));
                log.Flush(true);
                done=0;
            }
            finally
            {
                cache.Clear();
                while(done>0) { done--; File.Replace(swaps[done].backup,swaps[done].live,null); }
                foreach(var (staged,_,backup) in swaps)
                    foreach(var file in new[]{staged,backup})
                        try { File.Delete(file); } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {}
            }
            return true;
        }
    }
    static void CheckLooks(string file,Dictionary<string,string> looks)
    {
        var found=Looks.Read(file);
        if(looks.Any(l=>found[l.Key]!=l.Value)) throw new InvalidDataException("外观写入后的校验失败。");
    }

    // This exe, the saved configuration and the guide: all another computer needs.
    public string Export(string exe,string? target=null)
    {
        lock(gate)
        {
            target ??= Path.Combine(home,"GUNS配置中心-便携版.zip");
            var temp=target+".tmp";
            try
            {
                using(var zip=ZipFile.Open(temp,ZipArchiveMode.Create,Encoding.UTF8))
                {
                    void Add(string name,Stream from) { using(from) { using var to=zip.CreateEntry("GUNS配置中心/"+name,CompressionLevel.Fastest).Open(); from.CopyTo(to); } }
                    Add("GunsPlayer.exe",new FileStream(exe,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete));
                    Add("枪械配置.json",new MemoryStream(Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(Load().config,Text.Json)+"\n")));
                    foreach(var file in new[]{"使用说明.txt","THIRD-PARTY-NOTICES.txt","LICENSE.txt"})
                        Add(file,typeof(Library).Assembly.GetManifestResourceStream("Data."+file)!);
                }
                File.Move(temp,target,true);
                return target;
            }
            finally { File.Delete(temp); }
        }
    }
}
