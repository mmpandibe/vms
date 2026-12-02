using System.Reflection;
using Vms.Api;
using Xunit;

namespace Vms.ArchitectureTests;

public class ModuleTests
{
    private static readonly string[] Allowed = ["Vms.Shared", "Vms.Contracts", "Vms.Security"];

    public static TheoryData<string> ModuleAssemblies() =>
        [.. Modules.All.Select(m => m.GetType().Assembly.GetName().Name!)];

    [Fact]
    public void There_are_fifteen_modules_with_their_own_schema()
    {
        Assert.Equal(15, Modules.All.Count);
        Assert.Equal(15, Modules.All.Select(m => m.Schema).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(ModuleAssemblies))]
    public void A_module_project_references_only_the_shared_projects(string assembly)
    {
        var file = Path.Combine(Root(), "src", "Modules", assembly, assembly + ".csproj");
        var references = System.Xml.Linq.XDocument.Load(file).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')));
        Assert.Empty(references.Except(Allowed));
    }

    [Theory]
    [MemberData(nameof(ModuleAssemblies))]
    public void A_compiled_module_uses_no_other_module(string assembly)
    {
        var used = Assembly.Load(assembly).GetReferencedAssemblies().Select(a => a.Name!).Where(n => n.StartsWith("Vms.", StringComparison.Ordinal));
        Assert.Empty(used.Except(Allowed));
    }

    internal static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Vms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Solution folder not found");
    }
}
