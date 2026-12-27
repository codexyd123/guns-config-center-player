using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

// Build from the original, never from the currently installed game. The caller
// controls installation.
internal static class GunPatch
{
    public const string OriginalHash = "6BB6AFE1EFD15EF87E1692E38532DAF8B5C7F463DEB343E32CCFADEA2C228CCB";
    static readonly Guid GameBuild = new("fbb356f8-6503-4cfd-873c-32473f69ee45");
    const string TableType = "CampaignGunTable", MarkField = "Config";

    public static byte[] Build(byte[] source, string managed, Config s)
    {
        s = s.Validate();
        if (Convert.ToHexString(SHA256.HashData(source)) != OriginalHash)
            throw new InvalidDataException("游戏原版备份校验失败，无法生成配置。");
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managed);
        var reader = new ReaderParameters { AssemblyResolver = resolver, InMemory = true };
        using var input = new MemoryStream(source, writable: false);
        using var game = ModuleDefinition.ReadModule(input, reader);
        using var network = ModuleDefinition.ReadModule(Path.Combine(managed,"UnityEngine.Networking.dll"), reader);
        var offline = game.ImportReference(network.GetType("UnityEngine.Networking.NetworkServer")
            .Methods.Single(m => m.Name == "get_dontListen" && m.IsStatic && m.IsPublic));

        var guns = Method(game,"WeaponFamilyTypeData","Init").Body.Instructions
            .SkipWhile(i => i.OpCode != Ldstr || (string)i.Operand != "ALL_WEAPONS")
            .TakeWhile(i => i.OpCode != Stsfld)
            .Where(i => i.OpCode == Ldsfld).Select(i => (FieldReference)i.Operand)
            .Where(f => f.DeclaringType.Name == "WeaponTypeData" &&
                f.FieldType.Name is "ProjectileWeaponType" or "ParticleWeaponType").ToArray();
        if (!guns.Select(g => g.Name).Order(StringComparer.Ordinal).SequenceEqual(Config.Ids.Order(StringComparer.Ordinal)))
            throw new InvalidDataException("原版武器列表不匹配。");

        // One small table per setting: which gun, which value. Every hook asks
        // the table, so no gun can pick up another gun's number.
        var table = new TypeDefinition("", TableType,
            TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object);
        game.Types.Add(table);
        // Lets the panel read back exactly what is installed.
        table.Fields.Add(new FieldDefinition(MarkField, FieldAttributes.Assembly | FieldAttributes.Static |
            FieldAttributes.Literal | FieldAttributes.HasDefault, game.TypeSystem.String) { Constant = s.Compact() });
        MethodDefinition Table<T>(string name, TypeReference type, Func<GunConfig, string, T> value, T other) where T : IEquatable<T>
        {
            var method = new MethodDefinition(name, MethodAttributes.Static | MethodAttributes.Assembly, type);
            method.Parameters.Add(new ParameterDefinition(game.GetType("WeaponType")));
            table.Methods.Add(method);
            var il = method.Body.GetILProcessor();
            void Load(T v)
            {
                if (v is float f) il.Emit(Ldc_R4, f);
                else il.Emit(Ldc_I4, Convert.ToInt32(v));
                il.Emit(Ret);
            }
            foreach (var gun in guns)
            {
                T v = value(s.Guns[gun.Name], gun.Name);
                if (v.Equals(other)) continue;
                var next = il.Create(Nop);
                il.Emit(Ldarg_0); il.Emit(Ldsfld, gun); il.Emit(Bne_Un, next);
                Load(v);
                il.Append(next);
            }
            Load(other);
            return method;
        }
        TypeReference real = game.TypeSystem.Single, whole = game.TypeSystem.Int32, flag = game.TypeSystem.Boolean;
        FieldReference[] Where(Func<GunConfig, bool> test) => guns.Where(g => test(s.Guns[g.Name])).ToArray();

        var edits = new List<MethodDefinition>();
        var opening = Where(g => g.Start);
        if (opening.Length > 0) edits.Add(Opening(game, opening, s.Common.Held, offline));
        // Always present: also holds the shared checks for a local single-player
        // level, a real campaign weapon and a valid enemy or destructible target.
        edits.AddRange(DamagePatch.Install(game, guns, offline, Table("Damage", real, (g, _) => (float)g.Damage, 1f)));
        if (Where(g => g.Ammo).Length > 0)
            edits.AddRange(Ammo(game, Table("Ammo", flag, (g, _) => g.Ammo, false)));
        var fed = Where(g => g.NoReload);
        if (fed.Length > 0) edits.AddRange(GunplayPatch.NoReload(game, fed));
        var sized = guns.Where(g => s.Guns[g.Name] is { NoReload: false } c && c.Clip != Config.StockClip(g.Name)).ToArray();
        if (sized.Length > 0)
            edits.AddRange(GunplayPatch.Clip(game, sized, sized.Where(g => Config.StockClip(g.Name) == 0).ToArray(),
                Table("Clip", whole, (g, id) => sized.Any(x => x.Name == id) ? g.Clip : 0, 0)));
        if (s.Horde is { On: true } horde) edits.AddRange(ModesPatch.Horde(game, horde));
        if (s.Streak is { On: true } streak) ModesPatch.StreakRules(game, streak, s.Horde is { On: true } ? (float)s.Horde.Health : 1f);
        var faster = Where(g => g.Rate != 1);
        bool quick = s.Streak is { On: true, Fast: > 0 };
        if (faster.Length > 0 || quick)
            edits.AddRange(GunplayPatch.Rate(game, faster,
                Table("Shots", whole, (g, id) => Config.Cadence(id, g.Rate).shots, 1),
                Table("Cycle", whole, (g, id) => Config.Cadence(id, g.Rate).ticks, 1), quick ? name => ModesPatch.Quick(game, name) : null));
        var piercing = Where(g => g.Pierce > 0);
        if (piercing.Length > 0)
            edits.AddRange(GunplayPatch.Penetration(game, piercing, Table("Pierce", whole, (g, _) => g.Pierce, 0)));
        if (Where(g => g.Push != 1).Length > 0)
            edits.AddRange(CombatPatch.Push(game, Table("Push", real, (g, _) => (float)g.Push, 1f)));
        if (s.Common.MeleeHeal > 0 || Where(g => g.Heal > 0).Length > 0)
            edits.AddRange(CombatPatch.Heal(game, Table("Heal", real, (g, _) => (float)g.Heal, (float)s.Common.MeleeHeal)));
        if (Where(g => g.Slow).Length > 0)
            edits.AddRange(SlowMotionPatch.Install(game, Table("Slow", flag, (g, _) => g.Slow, false),
                (float)s.Common.Speed, (float)s.Common.Duration, (float)s.Common.Cooldown));

        if (s.Streak is { On: true }) edits.AddRange(ModesPatch.Streak(game));

        if (Bullets.Mark(s) is { } pictures)
        {
            using var engine = ModuleDefinition.ReadModule(Path.Combine(managed,"UnityEngine.dll"), reader);
            edits.AddRange(BulletPatch.Install(game, engine, guns, id => s.Guns[id].Look, pictures));
            if (s.Guns["tommyGun"].Look == "vector") edits.Add(MagazinePatch.Install(game, engine, guns.Single(g => g.Name == "tommyGun")));
        }

        using var output = new MemoryStream();
        game.Write(output);
        var image = output.ToArray();
        using var cleanStream = new MemoryStream(source, writable: false);
        using var clean = ModuleDefinition.ReadModule(cleanStream, reader);
        using var builtStream = new MemoryStream(image, writable: false);
        using var built = ModuleDefinition.ReadModule(builtStream, reader);
        Verify(clean, game, built, edits);

        return image;
    }

    // The panel only replaces a program that came from this exact game build.
    // Every version of this mod keeps the module id of the original.
    // `mark` is the installed configuration, `pictures` the set of bullet pictures.
    public static (bool ours, string? mark, string? pictures) Inspect(byte[] image)
    {
        try
        {
            using var stream = new MemoryStream(image, writable: false);
            using var game = ModuleDefinition.ReadModule(stream);
            string? Mark(string type, string field) => game.GetType(type)?.Fields.SingleOrDefault(f => f.Name == field)?.Constant as string;
            return (game.Mvid == GameBuild && game.Name == "Assembly-CSharp.dll", Mark(TableType, MarkField), Mark(BulletPatch.TypeName, BulletPatch.MarkField));
        }
        catch (Exception ex) when (ex is BadImageFormatException or IOException or InvalidOperationException) { return (false, null, null); }
    }

    static MethodDefinition Method(ModuleDefinition game, string type, string name) =>
        game.GetType(type).Methods.Single(m => m.Name == name);

    static MethodDefinition Opening(ModuleDefinition game, FieldReference[] guns, string held, MethodReference offline)
    {
        FieldDefinition Field(string type, string name) => game.GetType(type).Fields.Single(f => f.Name == name);
        var spawn = Method(game,"Player","OnSpawnedUnit");
        var body = spawn.Body;
        var load = body.Instructions.Single(i => i.Operand is MethodReference mr &&
            mr.FullName == "System.Void Unit::LoadFromUnitSave(UnitSave)");
        var resume = load.Previous.Previous;
        if (resume.Offset != 0x156 || resume.OpCode != Ldarg_1 || resume.Next.OpCode != Ldloc_2 ||
            resume.Previous.OpCode != Stfld || resume.Previous.Operand != Field("Player", "unitSave") ||
            body.Variables[1].VariableType.Name != "LevelType" || body.Variables[2].VariableType.Name != "UnitSave" ||
            spawn.Parameters[1].Name != "checkpointId")
            throw new InvalidDataException("无法确认首关发枪位置。");
        var il = body.GetILProcessor();
        void Put(Instruction i) => il.InsertBefore(resume, i);
        // Only a direct load of the first warehouse from its very beginning.
        Instruction[] guards = [
            il.Create(Ldarg_2), il.Create(Brtrue, resume),
            il.Create(Ldloc_1), il.Create(Ldsfld, Field("LevelTypeData","warehousePart1")), il.Create(Bne_Un, resume),
            il.Create(Call, Method(game,"LevelGameState","get_Instance")),
            il.Create(Callvirt, Method(game,"LevelGameState","get_levelStartSource")),
            il.Create(Ldc_I4_2), il.Create(Bne_Un, resume),
            il.Create(Call, offline), il.Create(Brfalse, resume),
            il.Create(Call, Method(game,"LobbyManagerGGC","get_CurrentGameType")), il.Create(Brtrue, resume)
        ];
        foreach (var instruction in guards) Put(instruction);
        foreach (var gun in guns)
        {
            Put(il.Create(Ldloc_2));
            Put(il.Create(Ldarg_0));
            Put(il.Create(Ldfld, Field("Player","unitType")));
            Put(il.Create(Ldsfld, gun));
            Put(il.Create(Ldc_I4_1));
            Put(il.Create(Ldc_I4_1));
            if (gun.Name == "pistol") Put(il.Create(Ldc_I4_1));
            else
            {
                Put(il.Create(Ldsfld, gun));
                Put(il.Create(Callvirt, Method(game,"WeaponType","get_UsedAmmoType")));
                Put(il.Create(Callvirt, Method(game,"AmmoType","get_DefaultMaxAmmo")));
            }
            Put(il.Create(gun.Name == held ? Ldc_I4_1 : Ldc_I4_0));
            Put(il.Create(Callvirt, Method(game,"UnitSave","ModifyWeapon")));
            Put(il.Create(Pop));
        }
        return spawn;
    }

    static MethodDefinition[] Ammo(ModuleDefinition game, MethodDefinition isGun)
    {
        var solo = Method(game,"CampaignGunDamage","IsSolo");
        var unlock = Method(game,"InventoryWeapon","set_IsUnlocked");
        var tail = unlock.Body.Instructions.Last();
        if (tail.OpCode != Ret || tail.Offset != 7) throw new InvalidDataException("无法确认弹药初始化位置。");
        var ammoIL = unlock.Body.GetILProcessor();
        var disable = ammoIL.Create(Ldarg_0);
        var setInfinite = Method(game,"InventoryWeapon","EnableInfiniteAmmo");
        Instruction[] ammo = [
            ammoIL.Create(Ldarg_0), ammoIL.Create(Call, Method(game,"InventoryWeapon","get_WeaponType")),
            ammoIL.Create(Call, isGun), ammoIL.Create(Brfalse_S, tail),
            ammoIL.Create(Ldarg_0), ammoIL.Create(Call, Method(game,"InventoryWeapon","get_AffectedByCheats")), ammoIL.Create(Brfalse_S, tail),
            ammoIL.Create(Ldarg_1), ammoIL.Create(Brfalse_S, disable),
            ammoIL.Create(Call, solo), ammoIL.Create(Brfalse_S, disable),
            ammoIL.Create(Ldarg_0), ammoIL.Create(Ldc_I4_1), ammoIL.Create(Call, setInfinite),
            ammoIL.Create(Ldarg_0), ammoIL.Create(Call, Method(game,"InventoryWeapon","Reload")), ammoIL.Create(Ret),
            disable, ammoIL.Create(Ldc_I4_0), ammoIL.Create(Call, setInfinite)
        ];
        foreach (var instruction in ammo) ammoIL.InsertBefore(tail, instruction);

        var wheel = Method(game,"WeaponWheelSlot","UpdateUI");
        var label = wheel.Body.Instructions.Single(i => i.OpCode == Ldstr && (string)i.Operand == "∞");
        var outside = wheel.Body.Instructions.Single(i =>
            i.Operand == Method(game,"InventoryWeapon","get_HasInfiniteAmmoOutsideWeapon"));
        if (outside.Previous.OpCode != Ldarg_1 || outside.Offset != 0xcb)
            throw new InvalidDataException("无法确认武器轮盘显示位置。");
        var wheelIL = wheel.Body.GetILProcessor();
        var normal = wheelIL.Create(Ldarg_1);
        Instruction[] showInfinity = [
            wheelIL.Create(Callvirt, Method(game,"InventoryWeapon","get_WeaponType")),
            wheelIL.Create(Call, isGun), wheelIL.Create(Brfalse_S, normal),
            wheelIL.Create(Ldarg_1), wheelIL.Create(Callvirt, Method(game,"InventoryWeapon","get_HasInfiniteAmmoInsideWeapon")),
            wheelIL.Create(Brtrue_S, label), normal
        ];
        foreach (var instruction in showInfinity) wheelIL.InsertBefore(outside, instruction);
        return [unlock, wheel];
    }

    static void Verify(ModuleDefinition clean, ModuleDefinition planned, ModuleDefinition built,
        IEnumerable<MethodDefinition> edits)
    {
        static Dictionary<string, MethodDefinition> Methods(ModuleDefinition module) =>
            module.GetTypes().SelectMany(t => t.Methods).ToDictionary(m => m.FullName);
        static IEnumerable<string> Code(MethodDefinition method) =>
            method.HasBody ? method.Body.Instructions.Select(i => i.ToString()) : Array.Empty<string>();
        var before = Methods(clean);
        var intended = Methods(planned);
        var after = Methods(built);
        var expected = edits.Select(m => m.FullName).ToHashSet();
        if (before.Count != 11080 || !intended.Keys.ToHashSet().SetEquals(after.Keys) ||
            !before.Keys.All(after.ContainsKey) ||
            !clean.AssemblyReferences.Select(r => r.FullName).Order()
                .SequenceEqual(built.AssemblyReferences.Select(r => r.FullName).Order()))
            throw new InvalidDataException("程序文件结构或依赖校验失败。");
        if (!BulletPatch.Same(planned, built)) throw new InvalidDataException("子弹图片写入后校验失败。");

        foreach (var (name, candidate) in after)
        {
            if (before.TryGetValue(name, out var prior))
            {
                if (expected.Contains(name) == Code(prior).SequenceEqual(Code(candidate)))
                    throw new InvalidDataException("程序方法变更不匹配 " + name);
                if (!expected.Contains(name)) continue;
            }
            else if (candidate.DeclaringType.Name is not (TableType or "CampaignGunDamage" or "CampaignGunplay" or "CampaignHeadshotTime" or ModesPatch.HordeType or ModesPatch.StreakType or BulletPatch.TypeName or MagazinePatch.TypeName))
                throw new InvalidDataException("检测到意外的新方法 " + name);
            if (!Code(intended[name]).SequenceEqual(Code(candidate)) ||
                candidate.Name == "OnSpawnedUnit" && candidate.Body.MaxStackSize < 7)
                throw new InvalidDataException("重新读取配置时校验失败 " + name);
        }
    }
}
