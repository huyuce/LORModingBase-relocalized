using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;

public sealed class GameApiCatalog
{
    public string AssemblyHash;
    public List<GameApiBase> Bases = new List<GameApiBase>();
    public List<string> Keywords = new List<string>();
    public List<GameApiBuff> Buffs = new List<GameApiBuff>();
}
public sealed class GameApiBase
{
    public string Name;
    public List<GameApiMember> Members = new List<GameApiMember>();
}
public sealed class GameApiMember
{
    public string Name;
    public string Kind;
    public string ReturnType;
    public string Declaration;
    public string BaseCall;
    public string Signature;
    public string UnavailableReason = "";
    public List<string> Parameters = new List<string>();
}
public sealed class GameApiBuff
{
    public string Name;
    public string CSharpType;
    public string Keyword = "";
    public string TextId = "";
    public string ChineseName = "";
    public string Description = "";
    public bool CanConstruct;
    public string UnavailableReason = "";
}

public static class GameApiInspector
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly string[] Reserved = { "event", "object", "string", "ref", "out", "params", "base", "this", "operator", "in", "is", "as", "new", "default" };

    public static string TypeName(Type type)
    {
        if (type.IsByRef) return TypeName(type.GetElementType());
        if (type.IsArray) return TypeName(type.GetElementType()) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
        var aliases = new Dictionary<Type, string> { {typeof(void),"void"},{typeof(bool),"bool"},{typeof(int),"int"},{typeof(float),"float"},
            {typeof(double),"double"},{typeof(string),"string"},{typeof(object),"object"},{typeof(long),"long"},{typeof(byte),"byte"} };
        string alias;
        if (aliases.TryGetValue(type, out alias)) return alias;
        if (type.IsGenericParameter) return type.Name;
        string name = (type.FullName ?? type.Name).Replace('+', '.');
        if (!type.IsGenericType) return "global::" + name;
        name = name.Substring(0, name.IndexOf('`'));
        return "global::" + name + "<" + string.Join(", ", type.GetGenericArguments().Select(TypeName)) + ">";
    }

    private static bool Visible(Type type)
    {
        if (type.IsByRef || type.IsArray) return Visible(type.GetElementType());
        return type.IsVisible && (!type.IsGenericType || type.GetGenericArguments().All(Visible));
    }

    private static bool Overridable(MethodInfo method)
    {
        return method != null && method.IsVirtual && !method.IsFinal
            && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);
    }

    private static string Identifier(string name) { return Reserved.Contains(name) ? "@" + name : name; }

    private static GameApiMember Method(MethodInfo method)
    {
        var result = new GameApiMember { Name = method.Name, Kind = "method", ReturnType = TypeName(method.ReturnType) };
        var declarations = new List<string>();
        var calls = new List<string>();
        foreach (ParameterInfo parameter in method.GetParameters())
        {
            string name = Identifier(parameter.Name);
            // 骰子回调统一为behavior，便于同一套子块跨时机使用；不改变参数类型或顺序。
            if (parameter.ParameterType.Name == "BattleDiceBehavior" && method.GetParameters().Count(x => x.ParameterType.Name == "BattleDiceBehavior") == 1) name = "behavior";
            if (parameter.Name == "targetUnit") name = "target";
            string direction = parameter.IsOut ? "out " : parameter.ParameterType.IsByRef ? "ref " : "";
            declarations.Add(direction + TypeName(parameter.ParameterType) + " " + name);
            calls.Add(direction + name);
            result.Parameters.Add(parameter.Name + ": " + TypeName(parameter.ParameterType));
        }
        result.Declaration = (method.IsPublic ? "public" : "protected") + " override " + result.ReturnType + " " + method.Name + "(" + string.Join(", ", declarations) + ")";
        result.BaseCall = "base." + method.Name + "(" + string.Join(", ", calls) + ")";
        result.Signature = method.Name + "(" + string.Join(",", method.GetParameters().Select(x => TypeName(x.ParameterType))) + ")";
        if (method.ContainsGenericParameters || !Visible(method.ReturnType) || method.GetParameters().Any(x => !Visible(x.ParameterType)))
            result.UnavailableReason = "签名包含泛型方法或外部模组不可访问的类型；仅列出参考，不生成不安全的代码块。";
        if (method.ReturnType.IsByRef) result.UnavailableReason = "引用返回值接口需要手写C#，仅列出参考。";
        return result;
    }

    // 只读取简单常量getter的IL，不创建状态实例，也不执行其构造或游戏逻辑。
    private static object Constant(PropertyInfo property)
    {
        if (property == null) return null;
        MethodInfo getter = property.GetGetMethod(true);
        if (getter == null || getter.GetMethodBody() == null) return null;
        byte[] code = getter.GetMethodBody().GetILAsByteArray();
        if (code.Length == 2 && code[1] == 0x2a && code[0] >= 0x16 && code[0] <= 0x1e) return (int)code[0] - 0x16;
        if (code.Length == 3 && code[0] == 0x1f && code[2] == 0x2a) return (int)(sbyte)code[1];
        if (code.Length == 6 && code[5] == 0x2a)
        {
            if (code[0] == 0x20) return BitConverter.ToInt32(code, 1);
            if (code[0] == 0x72) return getter.Module.ResolveString(BitConverter.ToInt32(code, 1));
        }
        return null;
    }

    public static GameApiCatalog Read(string path)
    {
        string managed = Path.GetDirectoryName(path);
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs args)
        {
            string dependency = Path.Combine(managed, new AssemblyName(args.Name).Name + ".dll");
            return File.Exists(dependency) ? Assembly.LoadFrom(dependency) : null;
        };
        Assembly assembly = Assembly.LoadFrom(path);
        var catalog = new GameApiCatalog();
        using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create())
            catalog.AssemblyHash = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
        foreach (string name in new[] { "PassiveAbilityBase", "BattleUnitBuf", "DiceCardAbilityBase", "DiceCardSelfAbilityBase", "ModInitializer", "BehaviourActionBase", "MapManager", "EnemyTeamStageManager" })
        {
            Type type = assembly.GetType(name);
            if (type == null) continue;
            var entry = new GameApiBase { Name = name };
            foreach (MethodInfo method in type.GetMethods(Members | BindingFlags.DeclaredOnly).Where(x => !x.IsSpecialName && Overridable(x))) entry.Members.Add(Method(method));
            foreach (PropertyInfo property in type.GetProperties(Members | BindingFlags.DeclaredOnly))
            {
                MethodInfo getter = property.GetGetMethod(true);
                MethodInfo setter = property.GetSetMethod(true);
                if (!Overridable(getter) && !Overridable(setter)) continue;
                MethodInfo accessor = Overridable(getter) ? getter : setter;
                var member = new GameApiMember { Name = property.Name, Kind = "property", ReturnType = TypeName(property.PropertyType),
                    Declaration = (accessor.IsPublic ? "public" : "protected") + " override " + TypeName(property.PropertyType) + " " + property.Name,
                    BaseCall = "base." + property.Name, Signature = property.Name + "{" + (Overridable(getter) ? "get;" : "") + (Overridable(setter) ? "set;" : "") + "}" };
                if (property.GetIndexParameters().Length > 0 || Overridable(setter)) member.UnavailableReason = "索引器或含虚拟setter的属性需手写C#，保留完整接口记录。";
                if (!Visible(property.PropertyType)) member.UnavailableReason = "返回类型不可被外部模组访问。";
                entry.Members.Add(member);
            }
            entry.Members = entry.Members.OrderBy(x => x.Name).ThenBy(x => x.Signature).ToList();
            catalog.Bases.Add(entry);
        }
        Type keyword = assembly.GetType("KeywordBuf", true);
        catalog.Keywords.AddRange(Enum.GetNames(keyword));
        Type buf = assembly.GetType("BattleUnitBuf", true);
        foreach (Type type in assembly.GetTypes().Where(x => x.IsSubclassOf(buf)).OrderBy(x => x.FullName))
        {
            var entry = new GameApiBuff { Name = type.FullName, CSharpType = TypeName(type),
                CanConstruct = type.IsVisible && !type.IsAbstract && !type.ContainsGenericParameters && type.GetConstructor(Type.EmptyTypes) != null };
            if (!entry.CanConstruct) entry.UnavailableReason = !type.IsVisible ? "非公开类型" : type.IsAbstract ? "抽象类型" : "需要构造参数或类型参数";
            object value = Constant(type.GetProperty("bufType", Members));
            if (value is int) entry.Keyword = Enum.GetName(keyword, (int)value) ?? "";
            value = Constant(type.GetProperty("keywordId", Members));
            if (value is string) entry.TextId = (string)value;
            catalog.Buffs.Add(entry);
        }
        return catalog;
    }
}
