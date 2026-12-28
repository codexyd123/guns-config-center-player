using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

// Appearance per gun. looks.bin lists, for each gun, the bytes of
// resources.assets.resS that belong to that gun alone, and an XOR mask from the
// original for each look. Regions never overlap, so any mix can be installed.
internal static class Looks
{
    const string Pack="47F45E1C85B6554132FFC17646252B41A62FEDB7A11689E307037D4FDC834785";
    public const string IndexHash="68FACF1C31D474F950BEF9020797DDC873AC2D3A602F2D7BACA2AD694445A440";
    const long Length=391957524;
    sealed record Option(string Hash,byte[]? Mask);
    sealed record Group(string Id,(long offset,int length)[] Spans,int Size,Dictionary<string,Option> Options);
    static readonly Lazy<(Group[] groups,string rest,(long offset,int length,int group,int at)[] map)> data=new(Load);

    static readonly Dictionary<string,string[]> own=new()
    {
        ["pistol"]=["deagle","combat","pitviper","sandviper","g34","copperhead"], ["mauser"]=["tec9"], ["spas"]=["spas12"], ["schmeisser"]=["mp5"], ["tommyGun"]=["vector"],
        ["ak47"]=["m7","akm","ak12g","ak12","hk416","ebr","ebrb"], ["mg42"]=["m249","m134","armor","don","aurora","gold"],
        ["flamethrower"]=["m2"], ["rocketLauncher"]=["rpg7"], ["grenadeLauncher"]=["m32"]
    };
    public static readonly string[] All=["stock","desert",..own.Values.SelectMany(l=>l)];
    public static string Owner(string gun) => gun=="pistols" ? "pistol" : gun;
    public static bool Has(string gun,string look) => look is "stock" or "desert" || (own.TryGetValue(Owner(gun),out var l) && l.Contains(look));

    static (Group[],string,(long,int,int,int)[]) Load()
    {
        using var stream=typeof(Looks).Assembly.GetManifestResourceStream("Data.looks.bin") ?? throw new InvalidDataException("缺少外观数据。");
        var packed=new byte[stream.Length];
        stream.ReadExactly(packed);
        if(Convert.ToHexString(SHA256.HashData(packed))!=Pack) throw new InvalidDataException("外观数据校验失败。");
        using var plain=new BinaryReader(new BrotliStream(new MemoryStream(packed),CompressionMode.Decompress),Encoding.ASCII);
        string Name() => Encoding.ASCII.GetString(plain.ReadBytes(plain.ReadByte()));
        if(Encoding.ASCII.GetString(plain.ReadBytes(4))!="GL01") throw new InvalidDataException("外观数据格式不匹配。");
        var groups=new Group[plain.ReadInt32()];
        var map=new List<(long,int,int,int)>();
        for(int n=0;n<groups.Length;n++)
        {
            var id=Name();
            var spans=new (long,int)[plain.ReadInt32()];
            long offset=0; int size=0;
            for(int i=0;i<spans.Length;i++)
            {
                offset+=plain.ReadInt32();
                int length=plain.ReadInt32();
                spans[i]=(offset,length);
                map.Add((offset,length,n,size));
                size+=length;
            }
            var options=new Dictionary<string,Option>();
            for(int left=plain.ReadByte();left>0;left--)
            {
                var look=Name();
                options.Add(look,new(Convert.ToHexString(plain.ReadBytes(32)),look=="stock"?null:plain.ReadBytes(size)));
            }
            groups[n]=new(id,spans,size,options);
        }
        var rest=Convert.ToHexString(plain.ReadBytes(32));
        map.Sort();
        return (groups,rest,map.ToArray());
    }

    // One pass over the file. Everything outside the gun regions must match the
    // original game, and each region must be a look this program knows.
    public static Dictionary<string,string> Read(string file)
    {
        var (groups,rest,map)=data.Value;
        using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,1,FileOptions.SequentialScan);
        if(input.Length!=Length) throw new InvalidDataException("游戏资源文件的长度不对，可能是游戏版本不同。");
        var regions=groups.Select(g=>new byte[g.Size]).ToArray();
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer=new byte[1<<22];
        long start=0; int next=0;
        while(start<Length)
        {
            int size=(int)Math.Min(buffer.Length,Length-start);
            input.ReadExactly(buffer,0,size);
            while(next<map.Length && map[next].offset<start+size)
            {
                var (offset,length,group,at)=map[next];
                long from=Math.Max(offset,start), to=Math.Min(offset+length,start+size);
                var part=buffer.AsSpan((int)(from-start),(int)(to-from));
                part.CopyTo(regions[group].AsSpan(at+(int)(from-offset)));
                part.Clear();
                if(offset+length>start+size) break;
                next++;
            }
            sha.AppendData(buffer,0,size);
            start+=size;
        }
        if(Convert.ToHexString(sha.GetHashAndReset())!=rest)
            throw new InvalidDataException("游戏资源文件和本程序不匹配，可能是游戏版本不同，或装过其他贴图。");
        var result=new Dictionary<string,string>();
        for(int n=0;n<groups.Length;n++)
        {
            var digest=Convert.ToHexString(SHA256.HashData(regions[n]));
            result[groups[n].Id]=groups[n].Options.FirstOrDefault(o=>o.Value.Hash==digest).Key ??
                throw new InvalidDataException("有枪的贴图无法识别，可能装过其他贴图。");
        }
        return result;
    }

    // Only ever called on a private copy.
    public static void Change(string copy,Dictionary<string,string> from,Dictionary<string,string> to)
    {
        using var file=new FileStream(copy,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
        if(file.Length!=Length) throw new InvalidDataException("游戏资源文件的长度不对。");
        foreach(var group in data.Value.groups)
        {
            string a=from[group.Id], b=to[group.Id];
            if(a==b) continue;
            byte[]? undo=group.Options[a].Mask, put=group.Options[b].Mask;
            var bytes=new byte[group.Spans.Max(s=>s.length)];
            int at=0;
            foreach(var (offset,length) in group.Spans)
            {
                file.Position=offset;
                file.ReadExactly(bytes,0,length);
                for(int i=0;i<length;i++,at++) bytes[i]^=(byte)((undo?[at]??0)^(put?[at]??0));
                file.Position=offset;
                file.Write(bytes,0,length);
            }
        }
        file.Flush(true);
    }
    public static Dictionary<string,string> Stock() => data.Value.groups.ToDictionary(g=>g.Id,_=>"stock");
    public static Dictionary<string,string> Of(Config c) => data.Value.groups.ToDictionary(g=>g.Id,g=>c.Guns[g.Id].Look);
}
