using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

internal static class DamagePatch
{
    public static MethodDefinition[] Install(ModuleDefinition game, FieldReference[] guns, MethodReference offline, MethodReference factor)
    {
        var ruleType = new TypeDefinition("", "CampaignGunDamage",
            TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object);
        game.Types.Add(ruleType);
        MethodDefinition Helper(string name, TypeReference result, params TypeReference[] inputs)
        {
            var method = new MethodDefinition(name,MethodAttributes.Static | MethodAttributes.Assembly,result);
            foreach (var t in inputs) method.Parameters.Add(new ParameterDefinition(t));
            ruleType.Methods.Add(method);
            return method;
        }
        MethodDefinition Method(string type, string name) => game.GetType(type).Methods.Single(x => x.Name == name);
        FieldDefinition Field(string type, string name) => game.GetType(type).Fields.Single(x => x.Name == name);
        var unit = game.GetType("Unit");
        var target = game.GetType("DamageableMonoBehaviour");
        var player = game.GetType("Player");
        var weapon = game.GetType("WeaponType");
        var solo = Helper("IsSolo",game.TypeSystem.Boolean);
        var isGun = Helper("IsGun",game.TypeSystem.Boolean,weapon);
        var eligible = Helper("Eligible",game.TypeSystem.Boolean,player,weapon,target);
        var rule = Helper("Apply",game.TypeSystem.Single,game.TypeSystem.Single,player,weapon,target);
        solo.Body.InitLocals = true;
        solo.Body.Variables.Add(new VariableDefinition(game.GetType("LevelGameState")));
        var il = solo.Body.GetILProcessor();
        var no = il.Create(Ldc_I4_0);
        il.Emit(Call, offline); il.Emit(Brfalse, no);
        il.Emit(Call, Method("LevelGameState","get_Instance")); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Brfalse, no);
        il.Emit(Ldloc_0); il.Emit(Ldfld, Field("LevelGameState","levelType")); il.Emit(Brfalse, no);
        il.Emit(Ldloc_0); il.Emit(Ldfld, Field("LevelGameState","levelType"));
        il.Emit(Callvirt, Method("LevelType","get_SceneType")); il.Emit(Brtrue, no);
        il.Emit(Call, Method("LobbyManagerGGC","get_CurrentGameType")); il.Emit(Brtrue, no);
        il.Emit(Ldc_I4_1); il.Emit(Ret);
        il.Append(no); il.Emit(Ret);

        il = isGun.Body.GetILProcessor();
        no = il.Create(Ldc_I4_0);
        var yes = il.Create(Ldc_I4_1);
        il.Emit(Ldarg_0); il.Emit(Brfalse,no);
        foreach (var gun in guns)
        {
            il.Emit(Ldarg_0); il.Emit(Ldsfld, gun); il.Emit(Beq, yes);
        }
        il.Append(no); il.Emit(Ret);
        il.Append(yes); il.Emit(Ret);
        // Skip self and friendly units. A breakable object has no unit alliance.
        eligible.Body.InitLocals = true;
        eligible.Body.Variables.Add(new VariableDefinition(unit));
        eligible.Body.Variables.Add(new VariableDefinition(unit));
        il = eligible.Body.GetILProcessor();
        no = il.Create(Ldc_I4_0);
        yes = il.Create(Ldc_I4_1);
        il.Emit(Ldarg_0); il.Emit(Brfalse, no);
        il.Emit(Ldarg_2); il.Emit(Brfalse, no);
        il.Emit(Ldarg_1); il.Emit(Call,isGun); il.Emit(Brfalse,no);
        il.Emit(Call,solo); il.Emit(Brfalse,no);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Method("Player","get_Unit")); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Brfalse, no);
        il.Emit(Ldloc_0); il.Emit(Ldarg_2); il.Emit(Beq, no);
        il.Emit(Ldarg_2); il.Emit(Isinst, unit); il.Emit(Stloc_1);
        il.Emit(Ldloc_1); il.Emit(Brfalse, yes);
        il.Emit(Ldloc_0); il.Emit(Callvirt, Method("Unit","get_UnitType")); il.Emit(Brfalse, no);
        il.Emit(Ldloc_1); il.Emit(Callvirt, Method("Unit","get_UnitType")); il.Emit(Brfalse, no);
        il.Emit(Ldloc_0); il.Emit(Ldloc_1);
        il.Emit(Callvirt, unit.Methods.Single(x => x.Name == "IsEnemy" && x.Parameters[0].ParameterType == unit));
        il.Emit(Ret);
        il.Append(yes); il.Emit(Ret);
        il.Append(no); il.Emit(Ret);

        il = rule.Body.GetILProcessor();
        var unchanged = il.Create(Ldarg_0);
        il.Emit(Ldarg_0); il.Emit(Ldc_R4, 0f); il.Emit(Ble_Un, unchanged);
        il.Emit(Ldarg_1); il.Emit(Ldarg_2); il.Emit(Ldarg_3); il.Emit(Call,eligible);
        il.Emit(Brfalse, unchanged);
        il.Emit(Ldarg_0); il.Emit(Ldarg_2); il.Emit(Call, factor); il.Emit(Mul); il.Emit(Ret);
        il.Append(unchanged); il.Emit(Ret);

        // Apply once per damage component. The direct hit amount is also used
        // by the Mauser's pre-hit penetration check. Leave impulse unchanged.
        var bullet = Method("Projectile","OnHit");
        var flame = game.GetType("ParticleDamage").Methods.Single(m =>
            m.Name == "OnHit" && m.Parameters[0].ParameterType == target);
        var explosion = Method("ExplosionType","DealDamage");
        Instruction At(MethodDefinition m, int offset) => m.Body.Instructions.Single(i => i.Offset == offset);
        var store = At(bullet,0x23c);
        var flameWeapon = At(flame,0x97);
        var explosionWeapon = At(explosion,0x4f2);
        if (store.Previous.OpCode != Mul || store.Previous.Previous.Operand is not MethodReference { Name:"get_DamageGivenFactor" } ||
            store.Operand != bullet.Body.Variables[12] || bullet.Body.Variables[9].VariableType.Name != "Player" ||
            bullet.Body.Variables[2].VariableType != target || flameWeapon.Previous.OpCode != Ldloc_0 ||
            flameWeapon.Next.Operand != Field("ParticleDamage","weaponType") || flame.Body.Variables[1].VariableType.Name != "Player" ||
            explosionWeapon.Previous.OpCode != Mul || explosionWeapon.Operand != explosion.Parameters[4] ||
            explosion.Parameters[6].Name != "sourcePlayer" || explosion.Body.Variables[25].VariableType != target)
            throw new InvalidDataException("Unrecognized damage sites.");
        var b = bullet.Body.GetILProcessor();
        Instruction[] direct = [
            b.Create(Ldarg_0), b.Create(Ldfld, Field("Projectile","activeWeapon")), b.Create(Brfalse_S,store),
            b.Create(Ldloc_S,bullet.Body.Variables[9]), b.Create(Ldarg_0), b.Create(Ldfld, Field("Projectile","activeWeapon")),
            b.Create(Callvirt,Method("ActiveWeapon","get_WeaponType")), b.Create(Ldloc_2), b.Create(Call,rule)
        ];
        foreach (var ins in direct) b.InsertBefore(store,ins);
        var f = flame.Body.GetILProcessor();
        foreach (var ins in new[]{ f.Create(Ldloc_1), f.Create(Ldarg_0), f.Create(Ldfld,Field("ParticleDamage","weaponType")),
                                   f.Create(Ldarg_1), f.Create(Call,rule) }) f.InsertBefore(flameWeapon,ins);
        var e = explosion.Body.GetILProcessor();
        foreach (var ins in new[]{ e.Create(Ldarg_S,explosion.Parameters[6]), e.Create(Ldarg_S,explosion.Parameters[4]),
                                   e.Create(Ldloc_S,explosion.Body.Variables[25]), e.Create(Call,rule) })
            e.InsertBefore(explosionWeapon,ins);
        return [bullet,flame,explosion];
    }
}
