using System.IO.Compression;
using System.Security.Cryptography;

// All writes, including the simulated corruptions, are made inside the test copy.
internal static class PlayerTest
{
    const string StockArt="B6143E7C39A8C90337982F104CED68625B417032BB22D4A3700FEF7FD5B532FF";
    static string Hash(string path)
    {
        using var input=File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidDataException("Player test failed: "+message);
    }

    public static void Run(string source,string sandbox)
    {
        var original=Path.Combine(AppContext.BaseDirectory,"original.dll");
        Check(Hash(original)==GunPatch.OriginalHash,"local clean fixture");
        Check(!typeof(Library).Assembly.GetManifestResourceNames().Contains("Data.original.dll"),"game binary must not be embedded");
        // Both homes contain the simulated game, as required by Library's test guard.
        var home=Path.Combine(sandbox,"第一份配置中心");
        var game=Path.Combine(home,"game");
        var data=Path.Combine(game,"ggc2_Data");
        var managed=GameFinder.ManagedDir(game);
        var dll=Path.Combine(managed,"Assembly-CSharp.dll");
        var backup=Path.Combine(managed,"ggc2-player-stock.bak");
        var art=Path.Combine(data,"resources.assets.resS");
        Check(!Directory.Exists(home),"fresh test folder");
        Directory.CreateDirectory(managed);
        File.WriteAllText(Path.Combine(game,"ggc2.exe"),"");
        foreach(var path in Directory.EnumerateFiles(GameFinder.ManagedDir(source),"*.dll"))
            if(!Path.GetFileName(path).Equals("Assembly-CSharp.dll",StringComparison.OrdinalIgnoreCase))
                File.Copy(path,Path.Combine(managed,Path.GetFileName(path)));
        File.Copy(original,dll);
        foreach(var file in new[]{"resources.assets","resources.assets.resS"})
            File.Copy(Path.Combine(source,"ggc2_Data",file),Path.Combine(data,file));
        // The player's real installation may already have the developer edition's skins.
        if(Hash(art)!=StockArt) Looks.Change(art,Looks.Read(art),Looks.Stock());
        Check(Hash(art)==StockArt,"clean art fixture");

        bool playing=false;
        var panel=new Library(home,null,true,()=>playing);
        panel.UseGame(game);
        var first=Config.Default().Validate();
        Check(panel.State() is {Installed:"stock",Warning:null} && !File.Exists(backup),"read-only discovery");
        string Files() => Hash(dll)+Hash(art)+(File.Exists(backup)?Hash(backup):"missing");
        void Refused(string reason,ApplyRequest request)
        {
            var before=Files();
            try { panel.Apply(request); }
            catch(InvalidDataException)
            {
                Check(before==Files(),reason+" altered game files");
                Console.WriteLine("ok  refused: "+reason);
                return;
            }
            throw new InvalidDataException("Expected refusal: "+reason);
        }
        playing=true;
        Refused("game running",new("new",first));
        playing=false;
        Check(panel.Apply(new("new",first)),"initial installation");
        Check(Hash(backup)==GunPatch.OriginalHash && Hash(dll)!=GunPatch.OriginalHash,"verified local backup");
        Check(panel.State() is {Installed:"new",Synced:true,Warning:null},"initial readback");
        var once=Files();
        Check(!panel.Apply(new("new",first)) && Files()==once,"idempotent apply");

        var next=(first with {
            Guns=first.Guns.ToDictionary(g=>g.Key,g=>g.Key=="mg42"
                ? g.Value with { Damage=g.Value.Damage==3?4:3, Clip=100 } : g.Value),
            Horde=new(true,3,1.2m,1,40), Streak=new(true,3,5,10,20)
        }).Validate();
        Check(panel.Apply(new("new",next)) && Hash(backup)==GunPatch.OriginalHash,"second configuration retains stock backup");
        var mark=GunPatch.Inspect(File.ReadAllBytes(dll)).Item2;
        Check(mark!=null && Config.Read(mark).Compact()==next.Compact() && panel.State().Synced,"custom weapon and both modes");
        VerifyExport(panel,next,home);

        // Alone, each M14 EBR equals the texture file it was packed from. Both fire the same new round.
        Config Rifle(string look) => (first with { Guns=first.Guns.ToDictionary(g=>g.Key,g=>g.Value with { Look=g.Key=="ak47"?look:"stock" }) }).Validate();
        foreach(var (look,hash) in new[]{("ebr","9A5FA39C78E8894D5FA433D4ECD811D3C1B9B764D9316E52C618328EE7358ABB"),("ebrb","54B424A4BE0C67B700FFD344B83C87B9DAFCED8887A997FF1EF6FC0D394AD60E")})
        {
            Check(panel.Apply(new("new",Rifle(look))) && Hash(art)==hash && panel.State() is {Installed:"new",Synced:true,Warning:null},"M14 EBR: "+look);
            Check(Bullets.Of(look) is { Id:"ebr" },"M14 EBR round: "+look);
        }
        foreach(var name in new[]{"ak47-ebr.webp","ak47-ebrb.webp","round-ebr.webp"})
            Check(typeof(Library).Assembly.GetManifestResourceNames().Contains("UI."+name),"preview included: "+name);
        Check(panel.Apply(new("new",next)) && panel.State().Synced,"back to the earlier looks");

        var installed=File.ReadAllBytes(dll);
        File.Copy(Path.Combine(managed,"UnityEngine.dll"),dll,true);
        Refused("unknown game / install",new("new",first));
        Refused("unknown game / restore",new("stock"));
        File.WriteAllBytes(dll,installed);
        File.WriteAllText(backup,"not the original");
        Refused("invalid backup / install",new("new",first));
        Refused("invalid backup / restore",new("stock"));
        File.Delete(backup);
        Refused("missing backup / install",new("new",first));
        Refused("missing backup / restore",new("stock"));
        File.Copy(original,backup);

        var fresh=new Library(sandbox,managed,true,()=>false);
        Check(fresh.Apply(new("stock")),"restore from another panel folder");
        Check(Hash(dll)==GunPatch.OriginalHash && Hash(art)==StockArt && fresh.State().Installed=="stock","byte-exact restore");
        Check(!fresh.Apply(new("stock")),"idempotent restore");
        Check(!Directory.EnumerateFiles(game,"ggc2-guns-*",SearchOption.AllDirectories).Any(),"no abandoned swaps");
        Console.WriteLine("PASS: local backup, apply, modes, export, refusal on changed inputs and exact restore from a fresh panel");
    }

    static void VerifyExport(Library panel,Config expected,string home)
    {
        var exe=Environment.ProcessPath!;
        var export=panel.Export(exe,Path.Combine(home,"player-test.zip"));
        using var archive=ZipFile.OpenRead(export);
        var files=archive.Entries.ToDictionary(e=>e.Name,StringComparer.OrdinalIgnoreCase);
        var executable=files.Values.Single(e=>e.Name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase));
        using(var input=executable.Open())
            Check(Convert.ToHexString(SHA256.HashData(input))==Hash(exe),"export keeps the executable intact");
        using(var reader=new StreamReader(files["枪械配置.json"].Open()))
            Check(Config.Read(reader.ReadToEnd()).Compact()==expected.Compact(),"exported settings");
        Check(files["使用说明.txt"].Length>0,"included instructions");
        bool Notices(string name) => name.StartsWith("第三方") || name.StartsWith("THIRD",StringComparison.OrdinalIgnoreCase);
        Check(files.Values.Any(e=>Notices(e.Name) && e.Length>0),"third-party notices");
        var folder=executable.FullName[..^executable.Name.Length];
        Check(!folder.Contains("..") && !folder.Contains(':') && !folder.StartsWith('/'),"relative archive path");
        foreach(var entry in files.Values)
        {
            Check(entry.FullName==folder+entry.Name,"only one export folder");
            Check(entry==executable || entry.Name is "枪械配置.json" or "使用说明.txt" or "LICENSE" or "LICENSE.txt"
                || (Notices(entry.Name) && Path.GetExtension(entry.Name) is ".txt" or ".md"),
                "unexpected exported data: "+entry.Name);
        }
    }
}
