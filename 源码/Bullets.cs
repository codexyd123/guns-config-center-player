using System.Security.Cryptography;
using System.Text;

// The bullet and the spent case that belong to each look. Looks without an entry
// (stock, desert, the flamethrower) keep the pictures of the original game.
// bullets.bin is made by 外观打包/bullets.py.
internal static class Bullets
{
    internal const string Pack="DCE17765C4F6CC8654E344A1181AE27AAAF7A430BCD2993A91BA188581CBC22B";
    // Pivot: the point of the picture that sits on the bullet's own position. Case is empty for grenades and rockets.
    public sealed record Round(string Id,float PivotX,float PivotY,float Density,byte[] Shot,byte[] Case);
    static readonly Lazy<Dictionary<string,Round>> data=new(Load);

    static Dictionary<string,Round> Load()
    {
        if(!Looks.Enabled) return new();
        using var stream=File.OpenRead(Path.Combine(AppContext.BaseDirectory,"Skins","bullets.bin"));
        if(stream.Length!=184851) throw new InvalidDataException("本机弹药包与此版本不匹配。");
        var packed=new byte[stream.Length];
        stream.ReadExactly(packed);
        if(Convert.ToHexString(SHA256.HashData(packed))!=Pack) throw new InvalidDataException("子弹数据校验失败。");
        using var r=new BinaryReader(new MemoryStream(packed));
        r.ReadInt32();
        var all=new Dictionary<string,Round>();
        for(int n=r.ReadInt32();n>0;n--)
        {
            var id=Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
            float x=r.ReadSingle(), y=r.ReadSingle(), density=r.ReadSingle();
            int shot=r.ReadInt32(), spent=r.ReadInt32();
            all.Add(id,new(id,x,y,density,r.ReadBytes(shot),r.ReadBytes(spent)));
        }
        return all;
    }
    // Both AK-12 finishes fire the same round.
    public static Round? Of(string look) => data.Value.GetValueOrDefault(look=="ak12g" ? "ak12" : look);
    public static bool Any(Config c) => c.Guns.Values.Any(g=>Of(g.Look)!=null);
    // Kept in the installed program, so one that was built before these pictures existed is seen as out of date.
    // Change it when a picture that was already released changes. Adding new ones leaves installed games as they are.
    const string Released="A6B2AD020FCCC8CA";
    public static string? Mark(Config c) => Any(c) ? Released : null;
}
