using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

internal static class CombatPatch
{
    // The 10-argument override forwards the raw hit to the internal 11-argument
    // overload. Only scale the push vector. Projectiles, blast force on props,
    // hit position, impact speed and the original resistance rules stay intact.
    public static MethodDefinition[] Push(ModuleDefinition game, MethodReference factor)
    {
        var hit = game.GetType("Unit").Methods.Single(m => m.Name == "TakeDamage" && m.Parameters.Count == 10);
        var push = hit.Parameters[5];
        var source = hit.Parameters[7];
        if (push.Name != "pushVelocity" || source.Name != "sourcePlayer" ||
            hit.Parameters[1].Name != "weaponType" || hit.Body.Instructions[0].OpCode != Ldarg_0)
            throw new InvalidDataException("Unexpected Unit.TakeDamage forwarding method.");
        var allowed = game.GetType("CampaignGunDamage").Methods.Single(m => m.Name == "Eligible");
        var multiply = game.GetMemberReferences().OfType<MethodReference>().Single(m =>
            m.FullName == "UnityEngine.Vector2 UnityEngine.Vector2::op_Multiply(UnityEngine.Vector2,System.Single)");
        var il = hit.Body.GetILProcessor();
        var resume = hit.Body.Instructions[0];
        Instruction[] scale = [
            il.Create(Ldarg_S,source), il.Create(Ldarg_2), il.Create(Ldarg_0), il.Create(Call,allowed),
            il.Create(Brfalse_S,resume), il.Create(Ldarg_S,push), il.Create(Ldarg_2), il.Create(Call,factor),
            il.Create(Call,multiply), il.Create(Starg_S,push)
        ];
        foreach (var ins in scale) il.InsertBefore(resume,ins);
        return [hit];
    }

    // Unit.OnDeath covers enemy deaths credited to a player, including melee.
    // Its entrance runs before the game's IsDead flag is set. Use the normal
    // health setter for HUD notifications without playing a pickup quote.
    public static MethodDefinition[] Heal(ModuleDefinition game, MethodReference amount)
    {
        var unit = game.GetType("Unit");
        MethodDefinition Member(string name) => unit.Methods.Single(m => m.Name == name);
        var death = Member("OnDeath");
        var source = death.Parameters.Single(p => p.Name == "sourcePlayer");
        var weapon = death.Parameters.Single(p => p.Name == "weaponType");
        var resume = death.Body.Instructions[0];
        if (source.ParameterType.Name != "Player" || weapon.ParameterType.Name != "WeaponType" || resume.OpCode != Ldarg_0 ||
            resume.Next.Operand is not MethodReference {Name:"get_UnitController"})
            throw new InvalidDataException("Unexpected death handling.");
        var solo = game.GetType("CampaignGunDamage").Methods.Single(m => m.Name == "IsSolo");
        var getUnit = game.GetType("Player").Methods.Single(m => m.Name == "get_Unit");
        var enemy = unit.Methods.Single(m => m.Name == "IsEnemy" && m.Parameters[0].ParameterType == unit);
        var min = game.GetMemberReferences().OfType<MethodReference>().Single(m =>
            m.FullName == "System.Single UnityEngine.Mathf::Min(System.Single,System.Single)");
        var killer = new VariableDefinition(unit);
        death.Body.Variables.Add(killer);
        var il = death.Body.GetILProcessor();
        Instruction[] heal = [
            il.Create(Ldarg_S,source), il.Create(Brfalse,resume),
            il.Create(Call,solo), il.Create(Brfalse,resume),
            // The killing weapon decides the amount. Melee and everything else share one value.
            il.Create(Ldarg_S,weapon), il.Create(Call,amount), il.Create(Ldc_R4,0f), il.Create(Ble_Un,resume),
            il.Create(Ldarg_0), il.Create(Call,Member("get_IsDead")), il.Create(Brtrue,resume),
            il.Create(Ldarg_S,source), il.Create(Callvirt,getUnit), il.Create(Stloc,killer),
            il.Create(Ldloc,killer), il.Create(Brfalse,resume),
            il.Create(Ldloc,killer), il.Create(Ldarg_0), il.Create(Beq,resume),
            il.Create(Ldloc,killer), il.Create(Callvirt,Member("get_IsAlive")), il.Create(Brfalse,resume),
            il.Create(Ldloc,killer), il.Create(Callvirt,Member("get_HitPoints")), il.Create(Ldc_R4,0f),
            il.Create(Ble_Un,resume),
            il.Create(Ldarg_0), il.Create(Call,Member("get_UnitType")), il.Create(Brfalse,resume),
            il.Create(Ldloc,killer), il.Create(Callvirt,Member("get_UnitType")), il.Create(Brfalse,resume),
            il.Create(Ldloc,killer), il.Create(Ldarg_0), il.Create(Callvirt,enemy), il.Create(Brfalse,resume),
            il.Create(Ldloc,killer), il.Create(Callvirt,Member("get_HitPoints")),
            il.Create(Ldloc,killer), il.Create(Callvirt,Member("get_StartHitPoints")), il.Create(Bge_Un,resume),
            il.Create(Ldloc,killer), il.Create(Dup), il.Create(Callvirt,Member("get_HitPoints")),
            il.Create(Ldarg_S,weapon), il.Create(Call,amount), il.Create(Add),
            il.Create(Ldloc,killer), il.Create(Callvirt,Member("get_StartHitPoints")), il.Create(Call,min),
            il.Create(Callvirt,Member("set_HitPoints"))
        ];
        foreach (var ins in heal) il.InsertBefore(resume,ins);
        return [death];
    }
}
