using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;

namespace GeDeals.Api.Tests;

/// <summary>Keeps web/src/api/types.ts in step with the C# contract: member names, member types, nullability, enum values.</summary>
public class ContractTests
{
    private static readonly string Ts = File.ReadAllText(Path.Combine(ProjectPaths.Root, "web", "src", "api", "types.ts"));

    private static readonly Type[] Contract = typeof(StatusDto).Assembly.GetTypes()
        .Where(t => t is { IsPublic: true, IsClass: true, IsAbstract: false }
                    && (t.Namespace == typeof(StatusDto).Namespace || t.Namespace == typeof(AppSettings).Namespace))
        .ToArray();

    public static TheoryData<string> TypeNames => [.. Contract.Select(t => t.Name)];
    public static TheoryData<string> EnumNames => [.. Enums().Select(t => t.Name)];

    [Theory]
    [MemberData(nameof(TypeNames))]
    public void Interface_matches_record(string name)
    {
        var type = Contract.Single(t => t.Name == name);
        var tsName = name.Split('`')[0];
        var body = Regex.Match(Ts, $@"export interface {tsName}(<T>)? \{{(.*?)\n\}}", RegexOptions.Singleline);
        Assert.True(body.Success, $"types.ts has no interface {tsName}");
        var actual = Regex.Matches(body.Groups[2].Value, @"^  (\w+)\??: (.+?)\r?$", RegexOptions.Multiline)
            .Select(m => $"{m.Groups[1].Value}: {m.Groups[2].Value}").Order();

        var nullability = new NullabilityInfoContext();
        var expected = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => Camel(p.Name) + ": " + TsType(p.PropertyType)
                         + (nullability.Create(p).ReadState == NullabilityState.Nullable && !p.PropertyType.IsGenericParameter ? " | null" : ""))
            .Order();
        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(EnumNames))]
    public void Union_matches_enum(string name)
    {
        var type = Enums().Single(t => t.Name == name);
        var union = Regex.Match(Ts, $@"export type {name} =(.*?)(?=\nexport|\n\n)", RegexOptions.Singleline);
        Assert.True(union.Success, $"types.ts has no type {name}");
        Assert.Equal(Enum.GetNames(type).Select(Camel), Regex.Matches(union.Groups[1].Value, "'(.+?)'").Select(m => m.Groups[1].Value));
    }

    private static IEnumerable<Type> Enums() => Contract.SelectMany(t => t.GetProperties())
        .Select(p => p.PropertyType)
        .SelectMany(t => t.IsGenericType ? t.GetGenericArguments() : [t])
        .Where(t => t.IsEnum).Distinct();

    private static string TsType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string)) return "string";
        if (type == typeof(bool)) return "boolean";
        if (type == typeof(int) || type == typeof(long) || type == typeof(decimal)) return "number";
        if (type == typeof(DateTimeOffset)) return "DateTime";
        if (type == typeof(DateOnly)) return "DateOnly";
        if (type.IsArray) return TsType(type.GetElementType()!) + "[]";
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))
            return $"Record<string, {TsType(type.GetGenericArguments()[1])}>";
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
            return TsType(type.GetGenericArguments()[0]) + "[]";
        return type.Name;
    }

    private static string Camel(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);
}
