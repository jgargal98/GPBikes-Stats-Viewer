using System.Reflection;
using System.Text;

namespace GpbStats.Api.Tests;

/// <summary>
/// Keeps web/src/app/api/types.ts, the TypeScript side of the API contract, generated from
/// the C# records in Dtos.cs. Run the tests with GPBSTATS_UPDATE_API_TYPES=1 to rewrite it.
/// </summary>
public sealed class ApiTypesTests
{
    private static readonly Type[] Contract = [typeof(SessionDto)];

    [Fact]
    public void The_typescript_types_match_the_csharp_records()
    {
        var path = Path.Combine(RepositoryRoot(), "web", "src", "app", "api", "types.ts");
        var generated = Generate();

        if (Environment.GetEnvironmentVariable("GPBSTATS_UPDATE_API_TYPES") == "1")
        {
            File.WriteAllText(path, generated);
        }

        Assert.True(File.Exists(path) && File.ReadAllText(path) == generated,
            "web/src/app/api/types.ts is out of date: run the tests with GPBSTATS_UPDATE_API_TYPES=1");
    }

    private static string Generate()
    {
        var nullability = new NullabilityInfoContext();
        var text = new StringBuilder()
            .Append("// Generated from app/src/GpbStats.Api/Dtos.cs by ApiTypesTests: do not edit by hand.\n");
        foreach (var type in Contract)
        {
            text.Append('\n').Append("export interface ").Append(type.Name).Append(" {\n");
            foreach (var parameter in type.GetConstructors().Single().GetParameters())
            {
                var nullable = nullability.Create(parameter).WriteState == NullabilityState.Nullable;
                text.Append("  ").Append(char.ToLowerInvariant(parameter.Name![0])).Append(parameter.Name[1..])
                    .Append(": ").Append(TypeScriptOf(parameter.ParameterType)).Append(nullable ? " | null" : "").Append(";\n");
            }

            text.Append("}\n");
        }

        return text.ToString();
    }

    private static string TypeScriptOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return Type.GetTypeCode(type) switch
        {
            TypeCode.String => "string",
            TypeCode.Boolean => "boolean",
            TypeCode.Int32 or TypeCode.Int64 or TypeCode.Double => "number",
            _ => Contract.Contains(type) ? type.Name : throw new NotSupportedException($"No TypeScript type for {type}"),
        };
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "web")) && Directory.Exists(Path.Combine(dir.FullName, "app")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("Repository root not found above the test output folder");
    }
}
