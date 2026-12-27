using System.Text.Json;
using System.Text.Json.Serialization;

// Clip: rounds in the original magazine, 0 for a gun that has none. ClipStep: what the magazine can be changed by.
// Rounds: the looks that come with a bullet of their own, and its picture.
public sealed record GunInfo(string Id,string Name,int Ticks,bool Bullet,int Clip,int ClipStep,string[] Looks,Dictionary<string,string> Rounds);

// Everything the new version can change. Each gun has its own complete record.
// NoReload and Clip came later: files written before them mean false and the original magazine.
// Clip 0 is only for the two guns without a magazine: they never reload. Any other number gives them one.
public sealed record GunConfig(bool Start, bool Ammo, decimal Damage, decimal Rate, int Pierce, decimal Push,
    int Heal, bool Slow, string Look, bool NoReload=false, int Clip=0);
public sealed record CommonConfig(string Held, int MeleeHeal, decimal Speed, decimal Duration, decimal Cooldown);
// The two play modes, both off unless the player wants them. Count: enemies for each one the level places. Limit: at most this many alive.
public sealed record HordeConfig(bool On=false, decimal Count=3, decimal Speed=1.2m, decimal Health=1, int Limit=40);
// Window: seconds between two kills. Fast, Slow, Blast: kills in a row for that reward, 0 for none.
public sealed record StreakConfig(bool On=false, decimal Window=3, int Fast=5, int Slow=10, int Blast=20);

// Files written before the modes existed have neither.
public sealed record Config(int Format, Dictionary<string,GunConfig> Guns, CommonConfig Common, HordeConfig? Horde=null, StreakConfig? Streak=null)
{
    // id, name, stock ticks between attacks at 60 Hz, bullets that can pierce, rounds in the stock magazine.
    // The machine gun and the flamethrower have none: they feed straight from their supply.
    public static readonly (string id,string name,int ticks,bool bullet,int clip)[] List=[
        ("pistol","单手枪",20,true,10),("pistols","双枪",12,true,20),("mauser","毛瑟手枪",42,true,6),("spas","SPAS 霰弹枪",44,true,8),
        ("schmeisser","施迈瑟冲锋枪",6,true,30),("tommyGun","汤普森冲锋枪",6,true,25),("ak47","突击步枪",6,true,25),("mg42","机枪",5,true,0),
        ("flamethrower","喷火器",6,false,0),("rocketLauncher","火箭筒",26,false,1),("grenadeLauncher","榴弹发射器",36,false,6)];
    public static readonly string[] Ids=List.Select(g=>g.id).ToArray();
    public const int MaxClip=200;
    public static int StockClip(string id) => List.Single(g=>g.id==id).clip;
    // The pair shares one count and fires in turn, so both pistols hold the same.
    public static int ClipStep(string id) => id=="pistols" ? 2 : 1;
    public static readonly GunInfo[] Catalog=List.Select(g=>new GunInfo(g.id,g.name,g.ticks,g.bullet,g.clip,ClipStep(g.id),
        Looks.All.Where(l=>Looks.Has(g.id,l)).ToArray(),
        Looks.All.Where(l=>Looks.Has(g.id,l) && Bullets.Of(l)!=null).ToDictionary(l=>l,l=>Bullets.Of(l)!.Id))).ToArray();

    // `shots` attacks in every `ticks` ticks, in lowest terms.
    public static (int shots,int ticks) Cadence(string id,decimal rate)
    {
        int shots=(int)(rate*10), ticks=List.Single(g=>g.id==id).ticks*10, a=shots, b=ticks;
        while(b!=0) (a,b)=(b,a%b);
        return (shots/a,ticks/a);
    }
    // The same effects as the last single-setting version, C001 with skin S07.
    public static Config Default() => new(1,Ids.ToDictionary(id=>id,id=>new GunConfig(true,true,2,id=="mg42"?3:1,
        List.Single(g=>g.id==id).bullet?3:0,5,50,List.Single(g=>g.id==id).bullet, !Looks.Enabled?"stock":id switch{"ak47"=>"m7","mg42"=>"m249",_=>"desert"},false,StockClip(id))),
        new("mg42",50,.45m,.24m,.9m),new(),new());

    public Config Validate()
    {
        static void Range(decimal v,decimal lo,decimal hi,decimal step,string label)
        {
            if(v<lo || v>hi || (v-lo)%step!=0) throw new InvalidDataException($"{label}应在 {lo} 到 {hi} 之间，每次可调 {step}。");
        }
        if(Format!=1 || Guns.Count!=Ids.Length || !Ids.All(Guns.ContainsKey)) throw new InvalidDataException("配置文件的枪械列表不完整。");
        var guns=new Dictionary<string,GunConfig>();
        foreach(var (id,name,_,bullet,stock) in List)
        {
            var g=Guns[id];
            Range(g.Damage,.5m,10,.1m,name+"的伤害");
            Range(g.Rate,.5m,5,.1m,name+"的射速");
            Range(g.Pierce,0,bullet?10:0,1,name+"的穿透");
            Range(g.Push,0,10,.5m,name+"的击退");
            Range(g.Heal,0,50,1,name+"的击杀回血");
            int clip=g.Clip==0 ? stock : g.Clip, step=ClipStep(id);
            if(clip!=0) Range(clip,step,MaxClip,step,name+"的弹夹");
            // One pistol model: the pair is the same picture drawn twice.
            var look=id=="pistols" ? Guns["pistol"].Look : g.Look;
            if(!Looks.Has(id,look)) throw new InvalidDataException(name+"没有这种外观。");
            // The single pistol never runs out in the original game. Fire and blasts are never headshots.
            guns[id]=g with { Damage=N(g.Damage),Rate=N(g.Rate),Push=N(g.Push),Look=look,Ammo=g.Ammo||id=="pistol",Slow=g.Slow&&bullet,
                NoReload=g.NoReload&&stock>0,Clip=clip };
        }
        var c=Common;
        Range(c.MeleeHeal,0,50,1,"近战击杀回血");
        Range(c.Speed,.1m,.95m,.01m,"慢动作速度");
        Range(c.Duration,.05m,2,.01m,"慢动作时长");
        Range(c.Cooldown,.1m,10,.01m,"触发间隔");
        if(c.Cooldown<c.Duration) throw new InvalidDataException("触发间隔不能短于慢动作时长。");
        if(!Ids.Contains(c.Held)) throw new InvalidDataException("请选择开局手持的枪。");
        HordeConfig h=Horde??new(); StreakConfig k=Streak??new();
        Range(h.Count,1,5,.5m,"尸潮的敌人数量");
        Range(h.Speed,1,2,.1m,"尸潮的敌人速度");
        Range(h.Health,1,10,.5m,"尸潮的敌人血量");
        Range(h.Limit,20,60,1,"尸潮的同屏上限");
        Range(k.Window,1,10,.5m,"连杀的间隔");
        Range(k.Fast,0,50,1,"射速加快的连杀数");
        Range(k.Slow,0,50,1,"慢动作的连杀数");
        Range(k.Blast,0,50,1,"爆炸的连杀数");
        return new(1,guns,c with { Speed=N(c.Speed),Duration=N(c.Duration),Cooldown=N(c.Cooldown) },
            h with { Count=N(h.Count),Speed=N(h.Speed),Health=N(h.Health) },k with { Window=N(k.Window) });
        static decimal N(decimal v) => v/1.0000000000000000000000000000m; // 2.0 and 2 are the same setting
    }
    // The mark kept in the installed program. Leaving out what is unused keeps every
    // configuration without it byte for byte the program it was before the setting existed.
    public string Compact() => JsonSerializer.Serialize(this with { Horde=Horde is { On:true } ? Horde : null,Streak=Streak is { On:true } ? Streak : null,Guns=Guns.ToDictionary(g=>g.Key,g=>g.Value with { Clip=g.Value.Clip==StockClip(g.Key)?0:g.Value.Clip }) },Text.Line)
        .Replace(",\"noReload\":false","").Replace(",\"clip\":0","").Replace(",\"horde\":null","").Replace(",\"streak\":null","");
    public static Config Read(string json) => (JsonSerializer.Deserialize<Config>(json,Text.Json) ?? throw new InvalidDataException("配置文件是空的。")).Validate();
}

internal static class Text
{
    static JsonSerializerOptions Make(bool indent) => new(JsonSerializerDefaults.Web) {
        WriteIndented=indent, UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters=true, RespectNullableAnnotations=true,
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    public static readonly JsonSerializerOptions Json=Make(true), Line=Make(false);
    public static string Date() => DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz");
}
