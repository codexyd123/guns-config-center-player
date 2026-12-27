using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

internal static class GunplayPatch
{
    static MethodDefinition Method(ModuleDefinition game, string type, string name) =>
        game.GetType(type).Methods.Single(m => m.Name == name);

    static MethodDefinition Helper(ModuleDefinition game, string name, TypeReference result, params TypeReference[] args)
    {
        var type = game.GetType("CampaignGunplay");
        if (type == null)
        {
            type = new TypeDefinition("", "CampaignGunplay",
                TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object);
            game.Types.Add(type);
        }
        var method = new MethodDefinition(name, MethodAttributes.Static | MethodAttributes.Assembly, result);
        foreach (var arg in args) method.Parameters.Add(new ParameterDefinition(arg));
        type.Methods.Add(method);
        return method;
    }

    // Match the player's inventory instance and the actual weapon singletons.
    // The AI can share a weapon definition, and other weapons can reuse an ID.
    static MethodDefinition Match(ModuleDefinition game, string name, FieldReference[] guns)
    {
        var method = Helper(game, name, game.TypeSystem.Boolean, game.GetType("InventoryWeapon"));
        method.Body.InitLocals = true;
        method.Body.Variables.Add(new VariableDefinition(game.GetType("WeaponType")));
        var il = method.Body.GetILProcessor();
        var no = il.Create(Ldc_I4_0);
        var solo = il.Create(Call, Method(game, "CampaignGunDamage", "IsSolo"));
        il.Emit(Ldarg_0); il.Emit(Brfalse, no);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_AffectedByCheats"));
        il.Emit(Brfalse, no);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_WeaponType")); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Brfalse, no);
        foreach (var gun in guns)
        {
            il.Emit(Ldloc_0); il.Emit(Ldsfld, gun); il.Emit(Beq, solo);
        }
        il.Append(no); il.Emit(Ret);
        il.Append(solo); il.Emit(Ret);
        return method;
    }

    // The game can already treat all ammunition as being inside the gun: the MG42
    // works that way. Say so for the listed guns. Supply still runs out unless
    // the gun also has infinite ammunition.
    public static MethodDefinition[] NoReload(ModuleDefinition game, FieldReference[] guns)
    {
        var match = Match(game, "NoReload", guns);
        var inventory = game.GetType("InventoryWeapon");
        var inside = Method(game, "InventoryWeapon", "get_AmmoIsAlwaysInsideWeapon");
        var il = inside.Body.GetILProcessor();
        var stock = inside.Body.Instructions[0];
        foreach (var i in new[] { il.Create(Ldarg_0), il.Create(Call, match), il.Create(Brfalse, stock), il.Create(Ldc_I4_1), il.Create(Ret) })
            il.InsertBefore(stock, i);
        if (!guns.Any(g => g.Name == "pistols")) return [inside];

        // The pair takes turns by counting down the rounds left. An endless
        // supply never counts down, so only one pistol would ever fire.
        var turn = new FieldDefinition("Turn", FieldAttributes.Assembly | FieldAttributes.Static, game.TypeSystem.Int32);
        var next = Helper(game, "NextHand", game.TypeSystem.Void, inventory);
        next.DeclaringType.Fields.Add(turn);
        il = next.Body.GetILProcessor();
        var end = il.Create(Ret);
        il.Emit(Ldarg_0); il.Emit(Call, match); il.Emit(Brfalse, end);
        il.Emit(Ldc_I4_1); il.Emit(Ldsfld, turn); il.Emit(Sub); il.Emit(Stsfld, turn);
        il.Append(end);
        var hand = Helper(game, "Hand", game.TypeSystem.Int32, game.TypeSystem.Int32, inventory);
        il = hand.Body.GetILProcessor();
        var original = il.Create(Ldarg_0);
        il.Emit(Ldarg_1); il.Emit(Call, match); il.Emit(Brfalse, original);
        il.Emit(Ldsfld, turn); il.Emit(Ret);
        il.Append(original); il.Emit(Ret);

        var used = Method(game, "InventoryWeapon", "OnWeaponUsed");
        il = used.Body.GetILProcessor();
        stock = used.Body.Instructions[0];
        il.InsertBefore(stock, il.Create(Ldarg_0));
        il.InsertBefore(stock, il.Create(Call, next));
        // Only read while the supply is endless; a finite one still counts down.
        var index = Method(game, "InventoryWeapon", "get_ActiveWeaponIndex");
        var outside = index.Body.Instructions.Single(i => i.Operand is MethodReference { Name: "get_FiniteAmmoOutsideWeapon" });
        if (outside.Offset != 0x30 || outside.Next.OpCode != Ldc_I4_2 || outside.Next.Next.OpCode != Rem)
            throw new InvalidDataException("Unexpected order of the paired pistols.");
        il = index.Body.GetILProcessor();
        var after = outside.Next;
        il.InsertBefore(after, il.Create(Ldarg_0));
        il.InsertBefore(after, il.Create(Call, hand));
        return [inside, used, index];
    }

    // Another magazine size for the player's own guns. `belts` are the guns that have no
    // magazine at all in the original game: they get one, so they have to reload too.
    public static MethodDefinition[] Clip(ModuleDefinition game, FieldReference[] guns, FieldReference[] belts, MethodReference count)
    {
        var match = Match(game, "Sized", guns);
        var inventory = game.GetType("InventoryWeapon");
        var size = Helper(game, "Size", game.TypeSystem.Int32, game.TypeSystem.Int32, inventory);
        var il = size.Body.GetILProcessor();
        var original = il.Create(Ldarg_0);
        il.Emit(Ldarg_1); il.Emit(Call, match); il.Emit(Brfalse, original);
        il.Emit(Ldarg_1); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_WeaponType")); il.Emit(Call, count); il.Emit(Ret);
        il.Append(original); il.Emit(Ret);

        // Everything that asks how much fits: filling, reloading by hand, picking up ammunition.
        var edits = new List<MethodDefinition>();
        int asked = 0;
        foreach (var method in inventory.Methods.Where(m => m.HasBody))
        {
            var reads = method.Body.Instructions.Where(i => i.Operand is MethodReference { Name: "get_MaxClipAmmo" }).ToArray();
            if (reads.Length == 0) continue;
            il = method.Body.GetILProcessor();
            foreach (var read in reads)
            {
                var after = read.Next;
                il.InsertBefore(after, il.Create(Ldarg_0));
                il.InsertBefore(after, il.Create(Call, size));
                asked++;
            }
            edits.Add(method);
        }
        if (asked != 6 || edits.Count != 5) throw new InvalidDataException("无法确认弹夹容量的位置。");
        if (belts.Length == 0) return edits.ToArray();

        var belt = Match(game, "Belted", belts);
        var endless = Helper(game, "Endless", game.TypeSystem.Boolean, game.TypeSystem.Boolean, inventory);
        il = endless.Body.GetILProcessor();
        original = il.Create(Ldarg_0);
        il.Emit(Ldarg_1); il.Emit(Call, belt); il.Emit(Brfalse, original);
        il.Emit(Ldc_I4_0); il.Emit(Ret);
        il.Append(original); il.Emit(Ret);
        var inside = Method(game, "InventoryWeapon", "get_AmmoIsAlwaysInsideWeapon");
        var next = inside.Body.Instructions.Single(i => i.Operand is MethodReference { Name: "get_HasInfiniteClipAmmo" }).Next;
        il = inside.Body.GetILProcessor();
        il.InsertBefore(next, il.Create(Ldarg_0));
        il.InsertBefore(next, il.Create(Call, endless));
        edits.Add(inside);

        // The machine gun has a reload of its own that the game never uses. The flamethrower
        // has none, so it is taken up again, as when switching to it, instead of just going quiet.
        var flame = belts.SingleOrDefault(g => g.Name == "flamethrower");
        if (flame == null) return edits.ToArray();
        var state = Method(game, "UnitWeaponUser", "ChangeAttackingState");
        var reload = state.Body.Instructions.Where(i => i.Operand is FieldReference { Name: "reload" }).ToArray();
        var play = (MethodReference)Method(game, "UnitWeaponUser", "SwitchWeapon").Body.Instructions
            .Single(i => i.Operand is MethodReference { Name: "Play" }).Operand;
        FieldDefinition Field(string name) => game.GetType("UnitWeaponUser").Fields.Single(f => f.Name == name);
        if (reload.Length != 2 || reload[1].Next.OpCode != Ldc_I4_1 || reload[1].Next.Next.Operand is not MethodReference { Name: "SetBool" })
            throw new InvalidDataException("无法确认换弹动作的位置。");
        var burns = Match(game, "Flames", [flame]);
        var raise = Helper(game, "Raise", game.TypeSystem.Void, play.DeclaringType, inventory);
        il = raise.Body.GetILProcessor();
        var end = il.Create(Ret);
        il.Emit(Ldarg_1); il.Emit(Call, burns); il.Emit(Brfalse, end);
        il.Emit(Ldarg_0); il.Emit(Ldarg_1); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_AnimatorTakeStateNameHash"));
        il.Emit(Ldc_I4_1); il.Emit(Callvirt, play);
        il.Append(end);
        next = reload[1].Next.Next.Next;
        il = state.Body.GetILProcessor();
        il.InsertBefore(next, il.Create(Ldarg_0)); il.InsertBefore(next, il.Create(Ldfld, Field("animator")));
        il.InsertBefore(next, il.Create(Ldarg_0)); il.InsertBefore(next, il.Create(Ldfld, Field("inventoryWeapon")));
        il.InsertBefore(next, il.Create(Call, raise));
        edits.Add(state);
        return edits.ToArray();
    }

    // Stock cycles last a whole number of 60 Hz ticks. A gun with rate/10 times
    // the stock speed owes `shots` attacks every `cycle` ticks, so spread them
    // over that period from the last real attack. Nothing is stored, a pause
    // cannot bank extra shots, and the average is exact at any rate.
    // A 5-tick cycle at 3x gives 2,2,1, the pattern the MG42 has used since V06.
    public static MethodDefinition[] Rate(ModuleDefinition game, FieldReference[] guns, MethodReference shots, MethodReference cycle, Func<string, MethodReference>? streak = null)
    {
        var boosted = Match(game, "Boosted", guns);
        var inventory = game.GetType("InventoryWeapon");
        var tickTime = Method(game, "NetworkTimeManager", "get_ServerTickTime");
        var interval = Helper(game, "Interval", game.TypeSystem.Single, game.TypeSystem.Single, inventory);
        interval.Body.InitLocals = true;
        for (int n = 0; n < 4; n++) interval.Body.Variables.Add(new VariableDefinition(game.TypeSystem.Int32));
        var il = interval.Body.GetILProcessor();
        // A kill streak may speed up any gun for a while, also one that keeps its usual rate.
        void Only(ILProcessor il, Instruction otherwise)
        {
            il.Emit(Ldarg_1); il.Emit(Call, boosted);
            if (streak == null) { il.Emit(Brfalse, otherwise); return; }
            var on = il.Create(Nop);
            il.Emit(Brtrue, on);
            il.Emit(Ldarg_1); il.Emit(Call, streak("Quick")); il.Emit(Brfalse, otherwise);
            il.Append(on);
        }
        var original = il.Create(Ldarg_0);
        Only(il, original);
        foreach (var (table, slot) in new[] { (shots, Stloc_0), (cycle, Stloc_1) })
        {
            il.Emit(Ldarg_1); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_WeaponType"));
            il.Emit(Call, table); il.Emit(slot);
        }
        if (streak != null)
        {
            foreach (var name in new[] { "Shots", "Steps" })
            { il.Emit(Ldloc_0); il.Emit(Ldloc_1); il.Emit(Ldarg_1); il.Emit(Call, streak(name)); }
            il.Emit(Stloc_1); il.Emit(Stloc_0);
        }
        il.Emit(Ldarg_1); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_LastAttackCycleStart"));
        il.Emit(Ldloc_1); il.Emit(Rem_Un); il.Emit(Stloc_2);
        // Wait the longer step unless that would skip a due shot.
        il.Emit(Ldloc_1); il.Emit(Ldloc_0); il.Emit(Add); il.Emit(Ldc_I4_1); il.Emit(Sub);
        il.Emit(Ldloc_0); il.Emit(Div); il.Emit(Stloc_3);
        void Due(params OpCode[] offset)
        {
            il.Emit(Ldloc_2); foreach (var op in offset) il.Emit(op);
            il.Emit(Ldc_I4_1); il.Emit(Add); il.Emit(Ldloc_0); il.Emit(Mul);
            il.Emit(Ldc_I4_1); il.Emit(Sub); il.Emit(Ldloc_1); il.Emit(Div);
        }
        var wait = il.Create(Call, tickTime);
        Due(Ldloc_3, Add); Due(); il.Emit(Sub); il.Emit(Ldc_I4_1); il.Emit(Ble, wait);
        il.Emit(Ldloc_3); il.Emit(Ldc_I4_1); il.Emit(Sub); il.Emit(Stloc_3);
        il.Append(wait); il.Emit(Ldloc_3); il.Emit(Conv_R4); il.Emit(Mul); il.Emit(Ret);
        il.Append(original); il.Emit(Ret);

        var timings = new[] { "get_MustStartNewAttackCycle", "get_CanStopAttackingNow", "WillStopAttacking" }
            .Select(name => Method(game, "InventoryWeapon", name)).ToArray();
        foreach (var method in timings)
        {
            var after = method.Body.Instructions.Single(i =>
                i.Operand is MethodReference { Name: "get_TimeBetweenAttacks" }).Next;
            il = method.Body.GetILProcessor();
            il.InsertBefore(after, il.Create(Ldarg_0));
            il.InsertBefore(after, il.Create(Call, interval));
        }

        // Unity may run more than one physics tick in a render frame. Keep
        // the duplicate-effect guard, using the tick only for boosted guns.
        var key = Helper(game, "EffectKey", game.TypeSystem.Int32,
            game.TypeSystem.Int32, inventory, game.TypeSystem.Int32);
        il = key.Body.GetILProcessor();
        original = il.Create(Ldarg_0);
        Only(il, original);
        il.Emit(Ldarg_2); il.Emit(Ldc_I4, int.MinValue); il.Emit(Or); il.Emit(Ret);
        il.Append(original); il.Emit(Ret);

        var effect = Method(game, "ActiveWeapon", "DoEffect");
        var frames = effect.Body.Instructions.Where(i =>
            i.Operand is MethodReference { Name: "get_frameCount" }).ToArray();
        if (frames.Length != 2 || effect.Parameters[3].Name != "tick" ||
            frames[1].Next.Operand is not FieldReference { Name: "lastEffectFrame" })
            throw new InvalidDataException("Unexpected effect timing guard.");
        il = effect.Body.GetILProcessor();
        foreach (var frame in frames)
        {
            var after = frame.Next;
            il.InsertBefore(after, il.Create(Ldarg_0));
            il.InsertBefore(after, il.Create(Call, Method(game, "ActiveWeapon", "get_InventoryWeapon")));
            il.InsertBefore(after, il.Create(Ldarg_S, effect.Parameters[3]));
            il.InsertBefore(after, il.Create(Call, key));
        }
        return [.. timings, effect];
    }

    public static MethodDefinition[] Penetration(ModuleDefinition game, FieldReference[] guns, MethodReference count)
    {
        var match = Match(game, "BulletGun", guns);
        var active = game.GetType("ActiveWeapon");
        var inventory = Method(game, "ActiveWeapon", "get_InventoryWeapon");
        var passes = Helper(game, "Passes", game.TypeSystem.Int32, game.TypeSystem.Int32, active);
        var il = passes.Body.GetILProcessor();
        var original = il.Create(Ldarg_0);
        il.Emit(Ldarg_1); il.Emit(Brfalse, original);
        il.Emit(Ldarg_1); il.Emit(Callvirt, inventory); il.Emit(Call, match); il.Emit(Brfalse, original);
        il.Emit(Ldarg_1); il.Emit(Callvirt, inventory); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_WeaponType"));
        il.Emit(Call, count); il.Emit(Ret);
        il.Append(original); il.Emit(Ret);

        // The Mauser normally trades all remaining passes for extra damage
        // on a surviving target. Keep its doubled hit and let the shot travel.
        var gate = Helper(game, "KillGate", game.TypeSystem.Boolean, game.TypeSystem.Boolean, active);
        il = gate.Body.GetILProcessor();
        original = il.Create(Ldarg_0);
        il.Emit(Ldarg_0); il.Emit(Brfalse, original);
        il.Emit(Ldarg_1); il.Emit(Brfalse, original);
        il.Emit(Ldarg_1); il.Emit(Callvirt, inventory); il.Emit(Call, match); il.Emit(Brfalse, original);
        il.Emit(Ldc_I4_0); il.Emit(Ret);
        il.Append(original); il.Emit(Ret);

        // Alter each projectile's own budget, including on pooled reuse. The
        // original hit code handles walls, decrement, range and damage falloff.
        var projectile = game.GetType("Projectile");
        var init = projectile.Methods.Single(m => m.Name == "Init" && m.Parameters.Count == 4 &&
            m.Parameters[1].ParameterType.Name == "ProjectileType" && m.Parameters[2].ParameterType == active);
        var store = init.Body.Instructions.Single(i => i.OpCode == Stfld &&
            i.Operand is FieldReference { Name: "remainingPenetration" });
        if (store.Previous.Operand is not MethodReference { Name: "get_Penetration" })
            throw new InvalidDataException("Unexpected projectile initialization.");
        il = init.Body.GetILProcessor();
        il.InsertBefore(store, il.Create(Ldarg_3));
        il.InsertBefore(store, il.Create(Call, passes));

        var hit = Method(game, "Projectile", "OnHit");
        var branch = hit.Body.Instructions.Single(i =>
            i.Operand is MethodReference { Name: "get_PenetrationOnlyAfterKill" }).Next;
        if (branch.OpCode != Brfalse) throw new InvalidDataException("Unexpected penetration gate.");
        il = hit.Body.GetILProcessor();
        il.InsertBefore(branch, il.Create(Ldarg_0));
        il.InsertBefore(branch, il.Create(Ldfld, projectile.Fields.Single(f => f.Name == "activeWeapon")));
        il.InsertBefore(branch, il.Create(Call, gate));
        return [init, hit];
    }
}
