// Only the player suite needs a local game fixture.
string? Value(string flag) => args.SkipWhile(a=>a!=flag).Skip(1).FirstOrDefault();
string sandbox=Path.Combine(Value("--work")??Path.GetTempPath(),"guns-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(sandbox);
try
{
    if(args.FirstOrDefault()=="finder") await FinderTest.Run(sandbox,false);
    else if(args.FirstOrDefault()=="language") await LanguageTest.Run(sandbox);
    else if(args.FirstOrDefault()=="player")
        PlayerTest.Run(Value("--game") ?? throw new ArgumentException("请用 --game 指定游戏目录。"),sandbox);
    else throw new ArgumentException("可用测试：finder、language 或 player --game <游戏目录>");
}
finally
{
    for(int i=0;i<5;i++)
        try { Directory.Delete(sandbox,true); break; }
        catch(Exception ex) when(i<4 && ex is IOException or UnauthorizedAccessException) { Thread.Sleep(300); }
}
