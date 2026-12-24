using System.Reflection;
using Shouldly;
using Xunit;

namespace Qpi.Architecture.Tests;

/// <summary>
/// The dependency rules from docs/architecture.md, checked on the assembly references each project actually uses.
/// A broken rule fails CI.
/// </summary>
public sealed class DependencyRulesTests
{
    private static readonly string[] Modules = ["Identity", "Tenants", "Permissions"];

    public static TheoryData<string, string[]> AllowedReferences()
    {
        var data = new TheoryData<string, string[]>
        {
            { "Qpi.Facade.Contracts", [] },
            { "Qpi.Facade.Controllers", ["Qpi.Facade.Contracts"] },
            { "Qpi.Facade.Services", ["Qpi.Facade.Contracts", .. Modules.Select(m => $"Qpi.{m}.Contracts")] },
            { "Qpi.Facade.DI", ["Qpi.Facade.Contracts", "Qpi.Facade.Services", "Qpi.Facade.Controllers"] },
            { "Qpi.Events.Contracts", [] },
            { "Qpi.Events", ["Qpi.Events.Contracts"] },
            { "Qpi.MigrationsRunner", [.. Modules.Select(m => $"Qpi.{m}.DI"), "Qpi.Facade.DI"] },
        };

        foreach (var m in Modules)
        {
            var others = Modules.Where(o => o != m).Select(o => $"Qpi.{o}.Events.Contracts");
            data.Add($"Qpi.{m}.Contracts", []);
            data.Add($"Qpi.{m}.DataAccess", []);
            data.Add($"Qpi.{m}.Events.Contracts", ["Qpi.Events.Contracts"]);
            data.Add($"Qpi.{m}.Services", [$"Qpi.{m}.Contracts", $"Qpi.{m}.DataAccess", $"Qpi.{m}.Events.Contracts", "Qpi.Events.Contracts"]);
            // .Events may see other modules' .Events.Contracts: the one exception to isolation (architecture Q19).
            data.Add($"Qpi.{m}.Events", [$"Qpi.{m}.Contracts", $"Qpi.{m}.DataAccess", $"Qpi.{m}.Events.Contracts", "Qpi.Events.Contracts", .. others]);
            data.Add($"Qpi.{m}.DI", [$"Qpi.{m}.Contracts", $"Qpi.{m}.DataAccess", $"Qpi.{m}.Events.Contracts", $"Qpi.{m}.Services", $"Qpi.{m}.Events", "Qpi.Events.Contracts", "Qpi.Events"]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllowedReferences))]
    public void Project_only_references_what_the_architecture_allows(string project, string[] allowed)
    {
        if (TryLoad(project) is not { } assembly)
            return;  // a module without this project (for example no .Events yet)

        var solutionReferences = assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("Qpi.", StringComparison.Ordinal));

        solutionReferences.Except(allowed).ShouldBeEmpty($"{project} references projects the architecture doesn't allow");
    }

    private static Assembly? TryLoad(string name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }
}
