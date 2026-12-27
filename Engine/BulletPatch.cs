using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

// Gives the player's shots and spent cases the pictures that belong to the look
// of the gun. Only pictures: speed, hits and damage stay with the original
// objects. Like the looks themselves this works in every mode.
internal static class BulletPatch
{
    public const string TypeName = "CampaignGunBullets", MarkField = "Pictures";
    const float Unit = 200;                                   // picture pixels per game unit for spent cases

    static MethodDefinition Method(ModuleDefinition game, string type, string name) =>
        game.GetType(type).Methods.Single(m => m.Name == name);

    public static MethodDefinition[] Install(ModuleDefinition game, ModuleDefinition engine, FieldReference[] guns, Func<string, string> look, string mark)
    {
        var rounds = guns.Select(g => Bullets.Of(look(g.Name))).OfType<Bullets.Round>().DistinctBy(r => r.Id).ToArray();
        TypeReference Engine(string name) => game.ImportReference(engine.GetType("UnityEngine." + name));
        MethodReference Call_(string type, string name, params string[] args) => game.ImportReference(engine.GetType("UnityEngine." + type).Methods
            .Single(m => m.Name == name && !m.HasGenericParameters && m.Parameters.Select(p => p.ParameterType.Name).SequenceEqual(args)));
        MethodReference Get(string holder, string type)
        {
            var open = game.GetMemberReferences().OfType<MethodReference>().First(m => m.DeclaringType.FullName == "UnityEngine." + holder &&
                m.Name == "GetComponent" && m.HasGenericParameters && m.Parameters.Count == 0);
            var made = new GenericInstanceMethod(open);
            made.GenericArguments.Add(Engine(type));
            return made;
        }
        TypeReference none = game.TypeSystem.Void, whole = game.TypeSystem.Int32, sprite = Engine("Sprite"), vector = Engine("Vector3");
        var bytes = new ArrayType(game.TypeSystem.Byte);
        var exists = Call_("Object", "op_Implicit", "Object");
        var place = Call_("Component", "get_transform");
        var scale = Call_("Transform", "set_localScale", "Vector3");
        var point = Call_("Vector3", ".ctor", "Single", "Single", "Single");
        var pair = Call_("Vector2", ".ctor", "Single", "Single");
        var show = Call_("SpriteRenderer", "set_sprite", "Sprite");
        var find = Call_("Transform", "Find", "String");
        FieldReference Axis(string name) => game.ImportReference(engine.GetType("UnityEngine.Vector3").Fields.Single(f => f.Name == name));

        var type = new TypeDefinition("", TypeName, TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object);
        game.Types.Add(type);
        type.Fields.Add(new FieldDefinition(MarkField, FieldAttributes.Assembly | FieldAttributes.Static |
            FieldAttributes.Literal | FieldAttributes.HasDefault, game.TypeSystem.String) { Constant = mark });
        var made_ = new FieldDefinition("made", FieldAttributes.Private | FieldAttributes.Static, new ArrayType(sprite));
        type.Fields.Add(made_);
        MethodDefinition Function(string name, TypeReference result, (string name, TypeReference type)[] args, params TypeReference[] locals)
        {
            var m = new MethodDefinition(name, MethodAttributes.Static | MethodAttributes.Assembly, result);
            foreach (var (n, t) in args) m.Parameters.Add(new ParameterDefinition(n, ParameterAttributes.None, t));
            foreach (var t in locals) m.Body.Variables.Add(new VariableDefinition(t));
            m.Body.InitLocals = locals.Length > 0;
            type.Methods.Add(m);
            return m;
        }

        // Which round this gun fires, or -1 for the original one. Enemies can carry
        // the same gun; only a player's inventory is marked as affected by cheats.
        var holder = game.GetType("ActiveWeapon");
        var which = Function("Which", whole, [("gun", holder)], game.GetType("InventoryWeapon"), game.GetType("WeaponType"));
        var il = which.Body.GetILProcessor();
        var no = il.Create(Ldc_I4_M1);
        il.Emit(Ldarg_0); il.Emit(Brfalse, no);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Method(game, "ActiveWeapon", "get_InventoryWeapon")); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Brfalse, no);
        il.Emit(Ldloc_0); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_AffectedByCheats")); il.Emit(Brfalse, no);
        il.Emit(Ldloc_0); il.Emit(Callvirt, Method(game, "InventoryWeapon", "get_WeaponType")); il.Emit(Stloc_1);
        foreach (var gun in guns)
        {
            if (Bullets.Of(look(gun.Name)) is not { } round) continue;
            var next = il.Create(Nop);
            il.Emit(Ldloc_1); il.Emit(Ldsfld, gun); il.Emit(Bne_Un, next);
            il.Emit(Ldc_I4, Array.IndexOf(rounds, round)); il.Emit(Ret);
            il.Append(next);
        }
        il.Append(no); il.Emit(Ret);

        // The PNG files, stored in the program the way the compiler stores array constants.
        var structure = game.GetType("<PrivateImplementationDetails>").NestedTypes.First().BaseType;
        var fill = game.GetMemberReferences().OfType<MethodReference>().First(m => m.Name == "InitializeArray" && m.DeclaringType.Name == "RuntimeHelpers");
        var file = Function("File", bytes, [("picture", whole)]);
        il = file.Body.GetILProcessor();
        for (int n = 0; n < rounds.Length * 2; n++)
        {
            var png = n % 2 == 0 ? rounds[n / 2].Shot : rounds[n / 2].Case;
            if (png.Length == 0) continue;
            var block = new TypeDefinition("", "File" + n, TypeAttributes.NestedPrivate | TypeAttributes.ExplicitLayout | TypeAttributes.Sealed, structure) { PackingSize = 1, ClassSize = png.Length };
            type.NestedTypes.Add(block);
            var stored = new FieldDefinition("file" + n, FieldAttributes.Private | FieldAttributes.Static | FieldAttributes.InitOnly | FieldAttributes.HasFieldRVA, block) { InitialValue = png };
            type.Fields.Add(stored);
            var next = il.Create(Nop);
            il.Emit(Ldarg_0); il.Emit(Ldc_I4, n); il.Emit(Bne_Un, next);
            il.Emit(Ldc_I4, png.Length); il.Emit(Newarr, game.TypeSystem.Byte); il.Emit(Dup); il.Emit(Ldtoken, stored); il.Emit(Call, fill); il.Emit(Ret);
            il.Append(next);
        }
        il.Emit(Ldnull); il.Emit(Ret);

        // Made at the first shot and kept. Unity may drop a picture between levels; then it is made again.
        var picture = Function("Picture", sprite, [("picture", whole), ("x", game.TypeSystem.Single), ("y", game.TypeSystem.Single), ("density", game.TypeSystem.Single)],
            bytes, Engine("Texture2D"), sprite);
        il = picture.Body.GetILProcessor();
        var ready = il.Create(Ldsfld, made_); var missing = il.Create(Ldnull); var give = il.Create(Ldloc_2);
        il.Emit(Ldsfld, made_); il.Emit(Brtrue, ready);
        il.Emit(Ldc_I4, rounds.Length * 2); il.Emit(Newarr, sprite); il.Emit(Stsfld, made_);
        il.Append(ready); il.Emit(Ldarg_0); il.Emit(Ldelem_Ref); il.Emit(Stloc_2);
        il.Emit(Ldloc_2); il.Emit(Call, exists); il.Emit(Brtrue, give);
        il.Emit(Ldarg_0); il.Emit(Call, file); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Brfalse, missing);
        // ARGB32 with smaller copies, like the game's own pictures.
        il.Emit(Ldc_I4_2); il.Emit(Ldc_I4_2); il.Emit(Ldc_I4_5); il.Emit(Ldc_I4_1);
        il.Emit(Newobj, Call_("Texture2D", ".ctor", "Int32", "Int32", "TextureFormat", "Boolean")); il.Emit(Stloc_1);
        il.Emit(Ldloc_1); il.Emit(Ldloc_0); il.Emit(Callvirt, Call_("Texture2D", "LoadImage", "Byte[]")); il.Emit(Brfalse, missing);
        il.Emit(Ldloc_1); il.Emit(Ldc_I4_1); il.Emit(Callvirt, Call_("Texture", "set_wrapMode", "TextureWrapMode"));
        il.Emit(Ldloc_1);
        il.Emit(Ldc_R4, 0f); il.Emit(Ldc_R4, 0f);
        il.Emit(Ldloc_1); il.Emit(Callvirt, Call_("Texture", "get_width")); il.Emit(Conv_R4);
        il.Emit(Ldloc_1); il.Emit(Callvirt, Call_("Texture", "get_height")); il.Emit(Conv_R4);
        il.Emit(Newobj, Call_("Rect", ".ctor", "Single", "Single", "Single", "Single"));
        il.Emit(Ldarg_1); il.Emit(Ldarg_2); il.Emit(Newobj, pair);
        il.Emit(Ldarg_3); il.Emit(Ldc_I4_0); il.Emit(Ldc_I4_0);     // no border, a plain rectangle
        il.Emit(Call, Call_("Sprite", "Create", "Texture2D", "Rect", "Vector2", "Single", "UInt32", "SpriteMeshType")); il.Emit(Stloc_2);
        il.Emit(Ldsfld, made_); il.Emit(Ldarg_0); il.Emit(Ldloc_2); il.Emit(Stelem_Ref);
        il.Append(give); il.Emit(Ret);
        il.Append(missing); il.Emit(Ret);

        // One switch per kind of picture: the pivot and density belong to the round.
        MethodDefinition Pick(string name, Func<int, (int index, float x, float y, float density)?> value)
        {
            var m = Function(name, sprite, [("round", whole)]);
            var code = m.Body.GetILProcessor();
            for (int n = 0; n < rounds.Length; n++)
            {
                if (value(n) is not { } v) continue;
                var next = code.Create(Nop);
                code.Emit(Ldarg_0); code.Emit(Ldc_I4, n); code.Emit(Bne_Un, next);
                code.Emit(Ldc_I4, v.index); code.Emit(Ldc_R4, v.x); code.Emit(Ldc_R4, v.y); code.Emit(Ldc_R4, v.density); code.Emit(Call, picture); code.Emit(Ret);
                code.Append(next);
            }
            code.Emit(Ldnull); code.Emit(Ret);
            return m;
        }
        var bullet = Pick("Bullet", n => (n * 2, rounds[n].PivotX, rounds[n].PivotY, rounds[n].Density));
        var spent = Pick("Case", n => rounds[n].Case.Length == 0 ? null : (n * 2 + 1, .5f, .5f, Unit));

        // A flying bullet: a root that moves and hits, and a child "Body" that is only seen.
        var projectile = game.GetType("Projectile");
        var transform = Engine("Transform"); var renderer = Engine("SpriteRenderer");
        var shot = Function("Shot", none, [("bullet", projectile), ("gun", holder)], sprite, transform, renderer, transform);
        il = shot.Body.GetILProcessor();
        var end = il.Create(Ret);
        il.Emit(Ldarg_1); il.Emit(Call, which); il.Emit(Call, bullet); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Call, exists); il.Emit(Brfalse, end);
        il.Emit(Ldarg_0); il.Emit(Callvirt, place); il.Emit(Stloc_3);
        il.Emit(Ldloc_3); il.Emit(Ldstr, "Body"); il.Emit(Callvirt, find); il.Emit(Stloc_1);
        il.Emit(Ldloc_1); il.Emit(Call, exists); il.Emit(Brfalse, end);
        il.Emit(Ldloc_1); il.Emit(Callvirt, Get("Component", "SpriteRenderer")); il.Emit(Stloc_2);
        il.Emit(Ldloc_2); il.Emit(Call, exists); il.Emit(Brfalse, end);
        il.Emit(Ldloc_2); il.Emit(Ldloc_0); il.Emit(Callvirt, show);
        il.Emit(Ldloc_1); il.Emit(Ldc_R4, 0f); il.Emit(Ldc_R4, 0f); il.Emit(Ldc_R4, 0f); il.Emit(Newobj, point); il.Emit(Callvirt, Call_("Transform", "set_localPosition", "Vector3"));
        // Shots to the left are turned half way round and would be upside down.
        // The game itself keeps the kinds that follow their path the right way up.
        var upright = il.Create(Ldc_R4, 1f); var scaled = il.Create(Ldc_R4, 1f);
        il.Emit(Ldloc_1); il.Emit(Ldc_R4, 1f);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Method(game, "Projectile", "get_ProjectileType")); il.Emit(Callvirt, Method(game, "ProjectileType", "get_FaceMovingDirection")); il.Emit(Brtrue, upright);
        il.Emit(Ldloc_3); il.Emit(Callvirt, Call_("Transform", "get_right")); il.Emit(Ldfld, Axis("x")); il.Emit(Ldc_R4, 0f); il.Emit(Bge_Un, upright);
        il.Emit(Ldc_R4, -1f); il.Emit(Br, scaled);
        il.Append(upright);
        il.Append(scaled); il.Emit(Newobj, point); il.Emit(Callvirt, scale);
        // The original rocket has its flame as a separate object; the new picture has its own.
        il.Emit(Ldloc_3); il.Emit(Ldstr, "Pistol_0"); il.Emit(Callvirt, find); il.Emit(Stloc_1);
        il.Emit(Ldloc_1); il.Emit(Call, exists); il.Emit(Brfalse, end);
        il.Emit(Ldloc_1); il.Emit(Callvirt, Call_("Component", "get_gameObject")); il.Emit(Ldc_I4_0); il.Emit(Callvirt, Call_("GameObject", "SetActive", "Boolean"));
        il.Append(end);

        // A spent case. The game shrinks it with the gun it leaves; the pictures are
        // already at their final size, so only keep the direction it faces.
        var thing = Engine("GameObject"); var box = Engine("BoxCollider2D"); var frame = Engine("Rect");
        var ejected = Function("Ejected", none, [("casing", thing), ("gun", holder)], sprite, renderer, transform, vector, box, frame);
        il = ejected.Body.GetILProcessor();
        end = il.Create(Ret);
        il.Emit(Ldarg_1); il.Emit(Call, which); il.Emit(Call, spent); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Call, exists); il.Emit(Brfalse, end);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Get("GameObject", "SpriteRenderer")); il.Emit(Stloc_1);
        il.Emit(Ldloc_1); il.Emit(Call, exists); il.Emit(Brfalse, end);
        il.Emit(Ldloc_1); il.Emit(Ldloc_0); il.Emit(Callvirt, show);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Call_("GameObject", "get_transform")); il.Emit(Stloc_2);
        il.Emit(Ldloc_2); il.Emit(Callvirt, Call_("Transform", "get_localScale")); il.Emit(Stloc_3);
        il.Emit(Ldloc_2);
        foreach (var axis in new[] { "x", "y" })
        {
            var plus = il.Create(Ldc_R4, 1f); var on = il.Create(Nop);
            il.Emit(Ldloc_3); il.Emit(Ldfld, Axis(axis)); il.Emit(Ldc_R4, 0f); il.Emit(Bge_Un, plus);
            il.Emit(Ldc_R4, -1f); il.Emit(Br, on);
            il.Append(plus); il.Append(on);
        }
        il.Emit(Ldc_R4, 1f); il.Emit(Newobj, point); il.Emit(Callvirt, scale);
        // It lies on the ground with its own outline, not with the old one.
        il.Emit(Ldarg_0); il.Emit(Callvirt, Get("GameObject", "BoxCollider2D")); il.Emit(Stloc_S, ejected.Body.Variables[4]);
        il.Emit(Ldloc_S, ejected.Body.Variables[4]); il.Emit(Call, exists); il.Emit(Brfalse, end);
        il.Emit(Ldloc_0); il.Emit(Callvirt, Call_("Sprite", "get_rect")); il.Emit(Stloc_S, ejected.Body.Variables[5]);
        il.Emit(Ldloc_S, ejected.Body.Variables[4]);
        foreach (var side in new[] { "get_width", "get_height" })
        {
            il.Emit(Ldloca_S, ejected.Body.Variables[5]); il.Emit(Call, Call_("Rect", side));
            il.Emit(Ldc_R4, 6f); il.Emit(Sub); il.Emit(Ldc_R4, Unit); il.Emit(Div);
        }
        il.Emit(Newobj, pair); il.Emit(Callvirt, Call_("BoxCollider2D", "set_size", "Vector2"));
        il.Append(end);

        // The bullet has its direction here, and one that already hit something
        // right at the muzzle never comes this far.
        var fire = holder.Methods.Single(m => m.Name == "DoProjectileEffect" && m.Parameters.Count == 9);
        var turn = fire.Body.Instructions.Single(i => i.Operand is MethodReference { Name: "get_AngularVelocity" }).Previous;
        if (turn.OpCode != Ldloc_0 || turn.Offset != 0x331 || fire.Body.Variables[2].VariableType != projectile || fire.Body.Instructions.Count(i => i.Operand == turn) != 2)
            throw new InvalidDataException("无法确认子弹生成位置。");
        il = fire.Body.GetILProcessor();
        turn.OpCode = Ldloc_2;                                // both paths jump here, so start with this instruction
        var last = turn;
        foreach (var i in new[] { il.Create(Ldarg_0), il.Create(Call, shot), il.Create(Ldloc_0) }) { il.InsertAfter(last, i); last = i; }

        var eject = holder.Methods.Single(m => m.Name == "AddBulletCasing" && m.Parameters.Count == 1);
        var body = eject.Body.Instructions.Single(i => i.Operand is GenericInstanceMethod { Name: "GetComponent" } g && g.GenericArguments[0].Name == "Rigidbody2D").Previous;
        if (body.Offset != 0xaf || body.Operand is not VariableDefinition { Index: 4 } object_ || object_.VariableType.Name != "GameObject")
            throw new InvalidDataException("无法确认弹壳生成位置。");
        il = eject.Body.GetILProcessor();
        last = body;
        foreach (var i in new[] { il.Create(Ldarg_0), il.Create(Call, ejected), il.Create(Ldloc_S, object_) }) { il.InsertAfter(last, i); last = i; }
        return [fire, eject];
    }

    // The picture data is not part of any method, so compare it separately.
    public static bool Same(ModuleDefinition planned, ModuleDefinition built)
    {
        static (string, string)[] Files(ModuleDefinition m) => m.GetType(TypeName)?.Fields.Where(f => f.InitialValue is { Length: > 0 })
            .Select(f => (f.Name, Convert.ToHexString(f.InitialValue))).ToArray() ?? [];
        return Files(planned).SequenceEqual(Files(built));
    }
}
