using Mono.Cecil;
using Mono.Cecil.Cil;
using static Mono.Cecil.Cil.OpCodes;

// The Thompson's drum hangs in front of the gun. The Vector has a box magazine
// that goes up into the gun, so whoever holds it gets the magazine drawn behind
// the gun instead. A unit moves all its layers together, so once is enough.
internal static class MagazinePatch
{
    public const string TypeName = "CampaignGunMagazine";

    public static MethodDefinition Install(ModuleDefinition game, ModuleDefinition engine, FieldReference gun)
    {
        TypeReference Engine(string name) => game.ImportReference(engine.GetType("UnityEngine." + name));
        MethodReference Of(string type, string name, params string[] args) => game.ImportReference(engine.GetType("UnityEngine." + type).Methods
            .Single(m => m.Name == name && !m.HasGenericParameters && m.Parameters.Select(p => p.ParameterType.Name).SequenceEqual(args)));
        var open = game.GetMemberReferences().OfType<MethodReference>().First(m => m.DeclaringType.FullName == "UnityEngine.Component" &&
            m.Name == "GetComponent" && m.HasGenericParameters && m.Parameters.Count == 0);
        var picture = new GenericInstanceMethod(open);
        picture.GenericArguments.Add(Engine("SpriteRenderer"));
        var exists = Of("Object", "op_Implicit", "Object");
        MethodReference order = Of("Renderer", "get_sortingOrder"), sort = Of("Renderer", "set_sortingOrder", "Int32");
        var holder = game.GetType("ActiveWeapon");
        MethodDefinition Get(string type, string name) => game.GetType(type).Methods.Single(m => m.Name == name);
        FieldDefinition Field(string type, string name) => game.GetType(type).Fields.Single(f => f.Name == name);

        var models = Field("ActiveWeapon", "weaponInfos");
        var type = new TypeDefinition("", TypeName, TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object);
        game.Types.Add(type);
        var seat = new MethodDefinition("Seat", MethodAttributes.Static | MethodAttributes.Assembly, game.TypeSystem.Void);
        seat.Parameters.Add(new ParameterDefinition("weapon", ParameterAttributes.None, game.GetType("InventoryWeapon")));
        seat.Parameters.Add(new ParameterDefinition("models", ParameterAttributes.None, models.FieldType));
        foreach (var t in new[] { game.GetType("WeaponInfo"), Engine("Transform"), Engine("Transform"), Engine("SpriteRenderer"), Engine("SpriteRenderer") })
            seat.Body.Variables.Add(new VariableDefinition(t));
        seat.Body.InitLocals = true;
        type.Methods.Add(seat);
        var il = seat.Body.GetILProcessor();
        var end = il.Create(Ret);
        var drum = seat.Body.Variables[4];
        void Need(Action load) { load(); il.Emit(Call, exists); il.Emit(Brfalse, end); }
        il.Emit(Ldarg_0); il.Emit(Brfalse, end);
        il.Emit(Ldarg_0); il.Emit(Callvirt, Get("InventoryWeapon", "get_WeaponType"));
        il.Emit(Ldsfld, gun); il.Emit(Bne_Un, end);
        il.Emit(Ldarg_1); il.Emit(Ldc_I4_0); il.Emit(Ldelem_Ref); il.Emit(Stloc_0);
        il.Emit(Ldloc_0); il.Emit(Brfalse, end);
        il.Emit(Ldloc_0); il.Emit(Ldfld, Field("WeaponInfo", "weaponRoot")); il.Emit(Stloc_1);
        Need(() => il.Emit(Ldloc_1));
        il.Emit(Ldloc_1); il.Emit(Ldstr, "TommyGunDrum"); il.Emit(Callvirt, Of("Transform", "Find", "String")); il.Emit(Stloc_2);
        Need(() => il.Emit(Ldloc_2));
        il.Emit(Ldloc_1); il.Emit(Callvirt, picture); il.Emit(Stloc_3);
        Need(() => il.Emit(Ldloc_3));
        il.Emit(Ldloc_2); il.Emit(Callvirt, picture); il.Emit(Stloc_S, drum);
        Need(() => il.Emit(Ldloc_S, drum));
        // Already behind: the same model is taken into the hand again and again.
        il.Emit(Ldloc_S, drum); il.Emit(Callvirt, order); il.Emit(Ldloc_3); il.Emit(Callvirt, order); il.Emit(Ble, end);
        il.Emit(Ldloc_S, drum); il.Emit(Ldloc_3); il.Emit(Callvirt, order); il.Emit(Callvirt, sort);
        il.Emit(Ldloc_3); il.Emit(Ldloc_3); il.Emit(Callvirt, order); il.Emit(Ldc_I4_1); il.Emit(Add); il.Emit(Callvirt, sort);
        il.Append(end);

        var made = holder.Methods.Single(m => m.IsConstructor && !m.IsStatic);
        var last = made.Body.Instructions[^1];
        if (last.OpCode != Ret || last.Offset != 0xb6 || made.Body.Instructions.Any(i => i.Operand == last) || made.Body.Instructions.Count(i => i.OpCode == Ret) != 1)
            throw new InvalidDataException("无法确认拿枪位置。");
        il = made.Body.GetILProcessor();
        il.InsertBefore(last, il.Create(Ldarg_1));
        il.InsertBefore(last, il.Create(Ldarg_0));
        il.InsertBefore(last, il.Create(Ldfld, models));
        il.InsertBefore(last, il.Create(Call, seat));
        return made;
    }
}
