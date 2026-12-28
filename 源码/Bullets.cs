using System.Security.Cryptography;
using System.Text;

// The bullet and the spent case that belong to each look. Looks without an entry
// (stock, desert, the flamethrower) keep the pictures of the original game.
// bullets.bin is made by 外观打包/bullets.py.
internal static class Bullets
{
    const string Pack="4C21E4FC41D2E29382AB449B7CC52649927D5F0D10094D4A36F68FDE84FB5097";
    // Pivot: the point of the picture that sits on the bullet's own position. Case is empty for grenades and rockets.
    public sealed record Round(string Id,float PivotX,float PivotY,float Density,byte[] Shot,byte[] Case);
    static readonly Lazy<Dictionary<string,Round>> data=new(Load);

    static Dictionary<string,Round> Load()
    {
        using var stream=typeof(Bullets).Assembly.GetManifestResourceStream("Data.bullets.bin") ?? throw new InvalidDataException("缺少子弹数据。");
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
    // Both finishes of the AK-12 and of the M14 EBR fire the same round.
    public static Round? Of(string look) => data.Value.GetValueOrDefault(look switch { "ak12g"=>"ak12", "ebrb"=>"ebr", _=>look });
    public static bool Any(Config c) => c.Guns.Values.Any(g=>Of(g.Look)!=null);
    // Kept in the installed program, so one that was built before these pictures existed is seen as out of date.
    // Change it when a picture that was already released changes. Adding new ones leaves installed games as they are.
    const string Released="A6B2AD020FCCC8CA";
    public static string? Mark(Config c) => Any(c) ? Released : null;
}
