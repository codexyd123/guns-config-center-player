// "finder": looks for the game in made-up Steam folders, then checks a panel without a game.
// "finder serve": opens the page of that panel. Its folder window is replaced by a fixed answer.
internal static class FinderTest
{
    public static Task Run(string box,bool serve)
    {
        void Same(string? got,string? want,string what)
        {
            if(!string.Equals(got,want,StringComparison.OrdinalIgnoreCase))throw new Exception($"{what}: {got??"null"} instead of {want??"null"}");
            Console.WriteLine("ok  "+what);
        }
        string Dir(params string[] parts){var path=Path.Combine([box,..parts]);Directory.CreateDirectory(path);return path;}
        void Game(string path)
        {
            Directory.CreateDirectory(GameFinder.ManagedDir(path));
            foreach(var file in new[]{"ggc2.exe",@"ggc2_Data\resources.assets",@"ggc2_Data\resources.assets.resS",@"ggc2_Data\Managed\Assembly-CSharp.dll",@"ggc2_Data\Managed\UnityEngine.dll",@"ggc2_Data\Managed\UnityEngine.Networking.dll"})File.WriteAllText(Path.Combine(path,file),"x");
        }
        string Vdf(string path)=>path.Replace(@"\",@"\\");
        void Libraries(string steam,bool old,params string[] paths)
        {
            var body=string.Concat(paths.Select((p,i)=>old?$"\t\"{i+1}\"\t\t\"{Vdf(p)}\"\n":$"\t\"{i}\"\n\t{{\n\t\t\"path\"\t\t\"{Vdf(p)}\"\n\t\t\"contentid\"\t\t\"987654321\"\n\t\t\"apps\"\n\t\t{{\n\t\t\t\"525510\"\t\t\"2898791508\"\n\t\t}}\n\t}}\n"));
            Directory.CreateDirectory(Path.Combine(steam,"steamapps"));
            File.WriteAllText(Path.Combine(steam,"steamapps","libraryfolders.vdf"),"\"libraryfolders\"\n{\n"+body+"}\n");
        }
        void Manifest(string library,string folder)=>File.WriteAllText(Path.Combine(library,"steamapps","appmanifest_525510.acf"),$"\"AppState\"\n{{\n\t\"appid\"\t\t\"525510\"\n\t\"installdir\"\t\t\"{folder}\"\n}}\n");
        const string Name="Guns, Gore and Cannoli 2";

        // The game sits in a second library whose path has spaces and Chinese characters.
        var steam=Dir("steam A");var second=Dir("第二个 游戏库");Dir("第二个 游戏库","steamapps");
        Libraries(steam,false,steam,second);
        Same(GameFinder.Search([steam]),null,"no game anywhere");
        var there=Path.Combine(second,"steamapps","common",Name);
        Game(there);Manifest(second,Name);
        Same(GameFinder.Search([steam.Replace('\\','/')]),there,"second library, forward slashes in the registry value");
        // A leftover copy without a manifest must not win over the installed one.
        var stale=Path.Combine(steam,"steamapps","common",Name);
        Game(stale);
        Same(GameFinder.Search([steam]),there,"manifest beats a leftover copy");
        File.Delete(Path.Combine(second,"steamapps","appmanifest_525510.acf"));Directory.Delete(there,true);
        Same(GameFinder.Search([steam]),stale,"copy without a manifest");

        var older=Dir("steam old");var third=Dir("lib3");Dir("lib3","steamapps");
        Libraries(older,true,third);
        var renamed=Path.Combine(third,"steamapps","common","GGC2 custom");
        Game(renamed);Manifest(third,"GGC2 custom");
        Same(GameFinder.Search([older]),renamed,"old library list and another folder name");
        Manifest(third,@"..\..\..\steam A");
        Same(GameFinder.Search([older]),null,"folder name that points elsewhere");
        Same(GameFinder.Search([Path.Combine(box,"missing"),"","bad\0path"]),null,"missing or invalid Steam folders");

        Same(GameFinder.Resolve(stale),stale,"pick the game folder");
        Same(GameFinder.Resolve(stale+@"\"),stale,"pick with a trailing slash");
        Same(GameFinder.Resolve(GameFinder.ManagedDir(stale)),stale,"pick a folder inside the game");
        Same(GameFinder.Resolve('"'+Path.Combine(stale,"ggc2.exe")+'"'),stale,"quoted path of the program");
        Same(GameFinder.Resolve(steam),stale,"pick the Steam folder");
        Same(GameFinder.Resolve(Path.Combine(steam,"steamapps","common")),stale,"pick the common folder");
        Same(GameFinder.Resolve(third),null,"pick an unrelated folder");
        Same(GameFinder.Resolve(Path.GetPathRoot(box)),null,"pick a whole drive");
        Same(GameFinder.Resolve("  "),null,"empty text");
        File.Delete(Path.Combine(stale,"ggc2.exe"));
        Same(GameFinder.Resolve(stale),null,"incomplete game");
        Same(GameFinder.Search([steam]),null,"incomplete game is not found");

        // A panel without a game: keeps the configuration, installs nothing, then accepts a folder.
        var home=Dir("panel");
        var panel=new Library(home,null,true,()=>false);
        void Refuse(Action action,string what)
        {
            try{action();}catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException){Console.WriteLine("ok  refused: "+what+" / "+ex.Message);return;}
            throw new Exception("Did not refuse: "+what);
        }
        if(panel.State() is not {Game:null,Installed:"none",Synced:false,Warning:null})throw new Exception("State without a game");
        panel.Save(Config.Default() with { Common=Config.Default().Common with { MeleeHeal=9 } });
        if(panel.State().Saved.Common.MeleeHeal!=9)throw new Exception("Configuration not saved without a game");
        Refuse(()=>panel.Apply(new("new")),"apply");
        Refuse(()=>panel.Apply(new("stock")),"restore");
        Refuse(()=>panel.UseGame(third),"folder without the game");
        Game(stale);
        Refuse(()=>panel.UseGame(stale),"test panel pointed outside its own copy");
        var note=Path.Combine(home,"游戏位置.txt");
        if(File.Exists(note))throw new Exception("Location saved after a refusal");
        var inside=Path.Combine(home,"game");
        Game(inside);
        panel.UseGame(inside);
        if(panel.State().Game!=inside)throw new Exception("Location not used");
        if(File.ReadAllText(note).Trim()!=inside||Library.Open(home).Game!=inside)throw new Exception("Location not remembered");
        // The remembered folder is gone, as on another computer: fall back to Steam.
        Directory.Move(inside,inside+"-moved");
        Same(Library.Open(home).Game,GameFinder.Search(),"remembered folder is gone");
        Console.WriteLine("PASS: finder, "+box);
        return serve?PanelHost.Run(new Library(home,null,true,()=>false),false,pick:_=>inside+"-moved"):Task.CompletedTask;
    }
}
