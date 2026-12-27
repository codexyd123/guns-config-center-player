using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

// 尸潮模式 and 连杀奖励. Their rules are written in 玩法/Modes.cs and come precompiled; this puts a mode that is
// switched on into the game's program, with the player's numbers as constants, and calls it from the right places.
internal static class ModesPatch
{
    public const string HordeType = "CampaignHorde", StreakType = "CampaignStreak";

    static MethodDefinition Method(ModuleDefinition game, string type, string name, int parameters = -1) =>
        game.GetType(type).Methods.Single(m => m.Name == name && (parameters < 0 || m.Parameters.Count == parameters));

    static TypeDefinition Copy(ModuleDefinition game, string name, params (string field, object value)[] settings)
    {
        using var stream = typeof(ModesPatch).Assembly.GetManifestResourceStream("Data.Modes.dll") ?? throw new InvalidDataException("缺少玩法数据。");
        using var modes = ModuleDefinition.ReadModule(stream);
        var source = modes.GetType(name);
        var copy = new TypeDefinition("", name, TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object);
        game.Types.Add(copy);
        // Classes of the game, and the checks this mod shares, are the ones in the program itself.
        TypeReference Type(TypeReference t)
        {
            if (t is GenericInstanceType or ArrayType or PointerType or GenericParameter) throw new InvalidDataException("Unexpected type " + t.FullName);
            if (t is ByReferenceType r) return new ByReferenceType(Type(r.ElementType));
            if (t == source) return copy;
            if (t.Scope is ModuleDefinition || t.Scope.Name == "Assembly-CSharp") return game.GetType(t.FullName) ?? throw new InvalidDataException("Missing class " + t.FullName);
            return game.ImportReference(t);
        }
        var fields = new Dictionary<string, FieldDefinition>();
        foreach (var f in source.Fields.Where(f => !f.IsLiteral && settings.All(s => s.field != f.Name)))
            copy.Fields.Add(fields[f.Name] = new FieldDefinition(f.Name, FieldAttributes.Private | FieldAttributes.Static, Type(f.FieldType)));
        var methods = new Dictionary<string, MethodDefinition>();
        foreach (var m in source.Methods)
        {
            var made = new MethodDefinition(m.Name, m.IsPrivate ? MethodAttributes.Private | MethodAttributes.Static : MethodAttributes.Assembly | MethodAttributes.Static, Type(m.ReturnType));
            foreach (var p in m.Parameters) made.Parameters.Add(new ParameterDefinition(p.Name, ParameterAttributes.None, Type(p.ParameterType)));
            copy.Methods.Add(methods[m.FullName] = made);
        }
        var known = game.GetMemberReferences().OfType<MethodReference>().Where(m => m.DeclaringType is GenericInstanceType).ToLookup(m => m.FullName);
        MethodReference Call(MethodReference m)
        {
            if (m.DeclaringType == source) return methods[m.FullName];
            if (m is GenericInstanceMethod) throw new InvalidDataException("Unexpected call " + m.FullName);
            if (m.DeclaringType is GenericInstanceType) return known[m.FullName].FirstOrDefault() ?? throw new InvalidDataException("Unexpected call " + m.FullName);
            if (Type(m.DeclaringType) is not TypeDefinition t) return game.ImportReference(m);
            var found = t.Methods.Single(x => x.FullName == m.FullName);
            // The engine refuses these to other classes and would stop the game.
            if (!(found.IsPublic || found.IsAssembly || found.IsFamilyOrAssembly)) throw new InvalidDataException("Not accessible " + m.FullName);
            return found;
        }
        FieldReference Field(FieldReference f)
        {
            if (f.DeclaringType == source) return fields[f.Name];
            if (Type(f.DeclaringType) is not TypeDefinition t) return game.ImportReference(f);
            var found = t.Fields.Single(x => x.FullName == f.FullName);
            if (!(found.IsPublic || found.IsAssembly || found.IsFamilyOrAssembly)) throw new InvalidDataException("Not accessible " + f.FullName);
            return found;
        }
        int used = 0;
        foreach (var m in source.Methods)
        {
            var body = methods[m.FullName].Body;
            if (m.Body.HasExceptionHandlers) throw new InvalidDataException("Unexpected handler in " + m.Name);
            body.InitLocals = m.Body.InitLocals;
            foreach (var v in m.Body.Variables) body.Variables.Add(new VariableDefinition(Type(v.VariableType)));
            var place = new Dictionary<Instruction, Instruction>();
            foreach (var i in m.Body.Instructions)
            {
                var made = Instruction.Create(Nop);
                if (i.OpCode == Ldsfld && i.Operand is FieldReference setting && setting.DeclaringType == source &&
                    settings.FirstOrDefault(s => s.field == setting.Name) is { field: not null } s)
                {
                    made = s.value is float f ? Instruction.Create(Ldc_R4, f) : Instruction.Create(Ldc_I4, (int)s.value);
                    used++;
                }
                else
                {
                    made.OpCode = i.OpCode;
                    made.Operand = i.Operand switch
                    {
                        MethodReference x => Call(x), FieldReference x => Field(x), TypeReference x => Type(x),
                        VariableDefinition v => body.Variables[v.Index], ParameterDefinition p => methods[m.FullName].Parameters[p.Index], var other => other
                    };
                }
                place[i] = made; body.Instructions.Add(made);
            }
            foreach (var i in body.Instructions)
                i.Operand = i.Operand switch { Instruction to => place[to], Instruction[] to => to.Select(x => place[x]).ToArray(), var other => other };
        }
        if (used < settings.Length) throw new InvalidDataException("Unused settings of " + name);
        return copy;
    }

    static void After(MethodDefinition method, Instruction at, params Instruction[] put)
    {
        var il = method.Body.GetILProcessor();
        foreach (var i in put.Reverse()) il.InsertAfter(at, i);
    }
    static void First(MethodDefinition method, params Instruction[] put)
    {
        var il = method.Body.GetILProcessor(); var resume = method.Body.Instructions[0];
        foreach (var i in put) il.InsertBefore(resume, i);
    }

    public static MethodDefinition[] Horde(ModuleDefinition game, HordeConfig s)
    {
        var rules = Copy(game, HordeType, ("Count", (float)s.Count), ("Speed", (float)s.Speed), ("Health", (float)s.Health), ("Limit", s.Limit));
        Instruction Rule(string name) => Instruction.Create(OpCodes.Call, rules.Methods.Single(m => m.Name == name));
        MethodDefinition Director(string name, int parameters) => Method(game, "AIDirector", name, parameters);
        static Instruction[] Where(MethodDefinition m, int count, Func<Instruction, bool> test)
        {
            var found = m.Body.Instructions.Where(test).ToArray();
            return found.Length == count ? found : throw new InvalidDataException("无法确认刷怪位置 " + m.Name);
        }
        static bool Field(Instruction i, OpCode code, string name) => i.OpCode == code && i.Operand is FieldReference f && f.Name == name;
        MethodDefinition placed = Director("OnLevelSpawn", 1), allow = Director("AllowSpawn", 1), update = Director("Update", 0), check = Director("CheckForSpawns", 0),
            bring = Director("SpawnUnit", 5), life = Method(game, "UnitType", "get_StartHitpoints"), pace = Method(game, "UnitType", "get_MaxSpeed");
        var edits = new List<MethodDefinition> { placed, allow, update, check, bring };

        After(placed, Where(placed, 1, i => Field(i, Stfld, "toSpawnWeight"))[0].Previous,
            Instruction.Create(Ldarg_1), Instruction.Create(Callvirt, Method(game, "Unit", "get_UnitType")), Rule("More"));
        foreach (var i in Where(allow, 2, i => Field(i, Stfld, "toSpawnWeight"))) After(allow, i.Previous, Instruction.Create(Ldarg_1), Rule("More"));
        foreach (var i in Where(allow, 2, i => i.OpCode == Ldc_I4_S && (sbyte)i.Operand == 28)) After(allow, i, Rule("Room"));
        After(update, Where(update, 1, i => i.OpCode == Ldc_I4_S && (sbyte)i.Operand == 28)[0], Rule("Room"));

        After(check, Where(check, 1, i => i.Operand is MethodReference { Name: "get_value", DeclaringType.Name: "Random" })[0], Rule("Draw"));
        var tried = check.Body.Instructions.First(i => Field(i, Ldfld, "lastSpawnWeight"));
        if (tried.Offset != 0x11) throw new InvalidDataException("无法确认刷怪间隔位置。");
        After(check, tried, Rule("Tried"));

        var closer = bring.Body.Instructions.Single(i => i.Offset == 0x13);
        if (closer.OpCode != Ldarg_3 || closer.Next.OpCode.FlowControl != FlowControl.Cond_Branch || bring.Parameters[2].Name != "isCloserToGoal")
            throw new InvalidDataException("无法确认敌人状态位置。");
        After(bring, closer, Rule("Calm"));

        foreach (var (getter, rule, on) in new[] { (life, "Life", s.Health != 1), (pace, "Pace", s.Speed != 1) })
        {
            if (!on) continue;
            var end = getter.Body.Instructions.Last();
            if (getter.Body.Instructions.Count != 3 || end.OpCode != Ret) throw new InvalidDataException("无法确认敌人属性位置。");
            After(getter, end.Previous, Instruction.Create(Ldarg_0), Rule(rule));
            edits.Add(getter);
        }
        return [.. edits];
    }

    // The rules come first: shooting faster is built into the fire rate of the guns, see GunplayPatch.Rate.
    public static void StreakRules(ModuleDefinition game, StreakConfig s, float health) =>
        Copy(game, StreakType, ("Window", (float)s.Window), ("Fast", s.Fast), ("Slow", s.Slow), ("Blast", s.Blast), ("Damage", health));
    // Last of all, in front of what the other settings put into the same places.
    public static MethodDefinition[] Streak(ModuleDefinition game)
    {
        var rules = game.GetType(StreakType);
        Instruction Rule(string name) => Instruction.Create(OpCodes.Call, rules.Methods.Single(m => m.Name == name));
        MethodDefinition death = Method(game, "Unit", "OnDeath"), update = Method(game, "Master", "Update"), hud = Method(game, "GameHud", "Update");
        var killer = death.Parameters.Single(p => p.Name == "sourcePlayer");
        if (killer.ParameterType.Name != "Player" || hud.Body.Instructions[0].OpCode != Ldarg_0) throw new InvalidDataException("无法确认连杀位置。");
        First(death, Instruction.Create(Ldarg_0), Instruction.Create(Ldarg_S, killer), Rule("Kill"));
        First(update, Rule("Tick"));
        First(hud, Instruction.Create(Ldarg_0), Rule("Show"));
        return [death, update, hud];
    }
    public static MethodReference Quick(ModuleDefinition game, string name) => Method(game, StreakType, name);
}
