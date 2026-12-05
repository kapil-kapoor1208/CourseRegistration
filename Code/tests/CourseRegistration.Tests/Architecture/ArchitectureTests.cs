using System.Reflection;

namespace CourseRegistration.Tests.Architecture;

/// <summary>ARCH-01: the Onion dependency rules of DESIGN.md §3.2.1 (D-032, D-033).</summary>
public sealed class ArchitectureTests
{
    private const string Core = "CourseRegistration.Core";
    private const string Service = "CourseRegistration.Service";
    private const string Infrastructure = "CourseRegistration.Infrastructure";
    private const string Api = "CourseRegistration.Api";

    [Fact]
    public void Core_depends_on_nothing_in_the_solution_and_on_no_framework_beyond_the_BCL()
    {
        var references = ReferencedAssemblies(typeof(CourseRegistration.Core.Entities.Registration).Assembly);

        Assert.DoesNotContain(references, r => r.StartsWith("CourseRegistration.", StringComparison.Ordinal));
        AssertNoWebOrEf(references);
        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal));
    }

    [Fact]
    public void Service_depends_only_on_Core_and_never_on_EF_Core_or_ASP_NET()
    {
        var references = ReferencedAssemblies(typeof(CourseRegistration.Service.Registrations.RegistrationService).Assembly);

        Assert.Contains(Core, references);
        Assert.DoesNotContain(Infrastructure, references);
        Assert.DoesNotContain(Api, references);
        AssertNoWebOrEf(references);
    }

    [Fact]
    public void Infrastructure_depends_on_Core_but_not_on_Service_or_Api()
    {
        var references = ReferencedAssemblies(typeof(CourseRegistration.Infrastructure.Persistence.RegistrationDbContext).Assembly);

        Assert.Contains(Core, references);
        Assert.DoesNotContain(Service, references);
        Assert.DoesNotContain(Api, references);
        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Api_references_Service_and_Core_and_Infrastructure_only_for_composition()
    {
        var api = typeof(CourseRegistration.Api.Controllers.ApiControllerBase).Assembly;
        var references = ReferencedAssemblies(api);

        Assert.Contains(Service, references);
        Assert.Contains(Core, references);
        Assert.Contains(Infrastructure, references);

        // Controllers never touch persistence directly: no controller constructor takes an EF or repository type.
        var controllerDependencies = api.GetTypes()
            .Where(t => t.Namespace == "CourseRegistration.Api.Controllers" && !t.IsAbstract)
            .SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters()))
            .Select(p => p.ParameterType)
            .ToList();
        Assert.NotEmpty(controllerDependencies);
        Assert.DoesNotContain(controllerDependencies, t => t.Assembly.GetName().Name == Infrastructure);
        Assert.DoesNotContain(controllerDependencies, t => t.Name.EndsWith("Repository", StringComparison.Ordinal) || t.Name == "IUnitOfWork");
    }

    private static List<string> ReferencedAssemblies(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

    private static void AssertNoWebOrEf(List<string> references)
    {
        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }
}
