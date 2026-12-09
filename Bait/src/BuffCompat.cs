using System;
using System.Linq;
using System.Reflection;

// EntityBuffs.AddBuff changed between game versions: V3.5 added a last parameter (string _instigatorItemName)
// to both overloads. A direct call compiled against one version throws MissingMethodException on the other,
// so Bait finds the overload at runtime and fills any parameters it doesn't know with their defaults.
// One build then runs on V3.4 and V3.5.
public static class BuffCompat
{
    static MethodInfo add;          // AddBuff(string _name, int _instigatorId, bool _netSync, bool _fromElectrical, float _buffDuration, ...)
    static object[] defaults;

    static void Find()
    {
        if (add != null) return;
        add = typeof(EntityBuffs).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name == "AddBuff")
            .Where(m => { var p = m.GetParameters(); return p.Length >= 5 && p[0].ParameterType == typeof(string) && p[1].ParameterType == typeof(int); })
            .OrderBy(m => m.GetParameters().Length)
            .FirstOrDefault();
        if (add == null) throw new MissingMethodException("EntityBuffs", "AddBuff(string, int, ...)");
        defaults = add.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue
            : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
    }

    public static EntityBuffs.BuffStatus Add(EntityBuffs _buffs, string _name, int _instigatorId = -1, bool _netSync = true,
                                             bool _fromElectrical = false, float _buffDuration = -1f)
    {
        Find();
        var args = (object[])defaults.Clone();
        args[0] = _name; args[1] = _instigatorId; args[2] = _netSync; args[3] = _fromElectrical; args[4] = _buffDuration;
        return (EntityBuffs.BuffStatus)add.Invoke(_buffs, args);
    }

    // The overload that does the work: AddBuff(string _name, Vector3i _instigatorPos, int _instigatorId, ...).
    public static MethodInfo PositionOverload() =>
        typeof(EntityBuffs).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name == "AddBuff")
            .Where(m => { var p = m.GetParameters(); return p.Length >= 2 && p[0].ParameterType == typeof(string) && p[1].ParameterType == typeof(Vector3i); })
            .OrderByDescending(m => m.GetParameters().Length)
            .FirstOrDefault();
}
