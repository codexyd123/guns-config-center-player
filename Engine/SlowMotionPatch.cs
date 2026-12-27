using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

internal static class SlowMotionPatch
{
    public static MethodDefinition[] Install(ModuleDefinition game, MethodReference enabled, float Speed, float Duration, float Cooldown)
    {
        // Reuse the exact same firearm, alliance and campaign filters as damage.
        MethodDefinition Method(string type, string name) => game.GetType(type).Methods.Single(m => m.Name == name);
        var eligible = Method("CampaignGunDamage", "Eligible");
        var solo = Method("CampaignGunDamage", "IsSolo");
        var priority = Method("Master", "get_currentTimeScaleLevel");
        var instance = Method("LevelGameState", "get_Instance");
        var loaded = Method("LevelGameState", "get_SceneIsLoaded");
        var clock = game.GetMemberReferences().OfType<MethodReference>()
            .Where(m => m.DeclaringType.FullName == "UnityEngine.Time").ToArray();
        var now = clock.Single(m => m.Name == "get_realtimeSinceStartup");
        var speed = clock.Single(m => m.Name == "get_timeScale");
        var setSpeed = clock.Single(m => m.Name == "set_timeScale");

        var helper = new TypeDefinition("", "CampaignHeadshotTime",
            TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object);
        game.Types.Add(helper);
        FieldDefinition State(string name, TypeReference type)
        {
            var field = new FieldDefinition(name, FieldAttributes.Private | FieldAttributes.Static, type);
            helper.Fields.Add(field);
            return field;
        }
        MethodDefinition Function(string name)
        {
            var m = new MethodDefinition(name, MethodAttributes.Static | MethodAttributes.Assembly, game.TypeSystem.Void);
            helper.Methods.Add(m);
            return m;
        }
        var scene = State("scene", game.GetType("LevelGameState"));
        var until = State("until", game.TypeSystem.Single);
        var next = State("next", game.TypeSystem.Single);
        var hit = Function("OnHit");
        foreach (var type in new[] { "Player", "WeaponType", "Unit" })
            hit.Parameters.Add(new ParameterDefinition(game.GetType(type)));
        hit.Body.InitLocals = true;
        hit.Body.Variables.Add(new VariableDefinition(game.TypeSystem.Single));
        var il = hit.Body.GetILProcessor();
        var end = il.Create(Ret);
        il.Emit(Ldsfld, scene); il.Emit(Brtrue, end);
        il.Emit(Call, now); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Ldsfld, next); il.Emit(Blt_Un, end);
        il.Emit(Ldarg_0); il.Emit(Ldarg_1); il.Emit(Ldarg_2); il.Emit(Call, eligible); il.Emit(Brfalse, end);
        il.Emit(Ldarg_1); il.Emit(Call, enabled); il.Emit(Brfalse, end);
        il.Emit(Call, instance); il.Emit(Callvirt, loaded); il.Emit(Brfalse, end);
        // The game uses levels 2, 3, 4 for cutscenes, pause and loading.
        // Apply a transient Unity scale only at normal speed. Leave all of
        // Master's persistent scale settings and its priority stack untouched.
        il.Emit(Call, priority); il.Emit(Ldc_I4_2); il.Emit(Bge, end);
        il.Emit(Call, speed); il.Emit(Ldc_R4, 1f); il.Emit(Bne_Un, end);
        il.Emit(Call, instance); il.Emit(Stsfld, scene);
        il.Emit(Ldloc_0); il.Emit(Ldc_R4, Duration); il.Emit(Add); il.Emit(Stsfld, until);
        il.Emit(Ldloc_0); il.Emit(Ldc_R4, Cooldown); il.Emit(Add); il.Emit(Stsfld, next);
        il.Emit(Ldc_R4, Speed); il.Emit(Call, setSpeed);
        il.Append(end);

        var tick = Function("Update");
        il = tick.Body.GetILProcessor();
        end = il.Create(Ret);
        var restore = il.Create(Ldc_R4, 1f);
        var release = il.Create(Ldnull);
        il.Emit(Ldsfld, scene); il.Emit(Brfalse, end);
        // Pause, disconnection and loading may have replaced the scale.
        // Never force the game to resume if another system has taken over.
        il.Emit(Call, speed); il.Emit(Ldc_R4, Speed); il.Emit(Bne_Un, release);
        il.Emit(Call, priority); il.Emit(Ldc_I4_2); il.Emit(Bge, release);
        il.Emit(Call, now); il.Emit(Ldsfld, until); il.Emit(Bge_Un, restore);
        il.Emit(Call, instance); il.Emit(Ldsfld, scene); il.Emit(Bne_Un, restore);
        il.Emit(Ldsfld, scene); il.Emit(Callvirt, loaded); il.Emit(Brfalse, restore);
        il.Emit(Call, solo); il.Emit(Brtrue, end);
        il.Append(restore); il.Emit(Call, setSpeed);
        il.Append(release); il.Emit(Stsfld, scene);
        il.Append(end);

        // The 11-argument overload has already evaluated the game's actual
        // headshot flag and subtracted the damage at this point, before deaths.
        var damage = game.GetType("Unit").Methods.Single(m => m.Name == "TakeDamage" && m.Parameters.Count == 11);
        var resume = damage.Body.Instructions.Single(i => i.Offset == 0x332);
        var headshot = damage.Body.Instructions.Single(i => i.Offset == 0x5f);
        if (resume.Previous.Operand is not MethodReference { Name: "set_HitPoints" } ||
            headshot.OpCode != Stloc_1 || damage.Body.Variables[1].VariableType.MetadataType != MetadataType.Boolean ||
            damage.Parameters[0].Name != "amount" || damage.Parameters[1].Name != "weaponType" ||
            damage.Parameters[8].Name != "sourcePlayer")
            throw new InvalidDataException("Unexpected headshot decision or HP update.");
        il = damage.Body.GetILProcessor();
        Instruction[] hook = [
            il.Create(Ldloc_1), il.Create(Brfalse_S, resume),
            il.Create(Ldarg_1), il.Create(Ldc_R4, 0f), il.Create(Ble_Un_S, resume),
            il.Create(Ldarg_S, damage.Parameters[8]), il.Create(Ldarg_2), il.Create(Ldarg_0), il.Create(Call, hit)
        ];
        foreach (var i in hook) il.InsertBefore(resume, i);
        // Update still runs at timeScale=0, unlike FixedUpdate.
        var update = Method("Master", "Update");
        il = update.Body.GetILProcessor();
        il.InsertBefore(update.Body.Instructions[0], il.Create(Call, tick));
        return [damage, update];
    }
}
