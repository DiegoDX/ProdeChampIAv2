using System.Reflection;
using NetArchTest.Rules;

namespace Prode.ArchitectureTests;

// Reglas de dependencias entre capas de Clean Architecture definidas en CLAUDE.md.
public class LayerDependencyTests
{
    public static TheoryData<string> ProductionAssemblyNames => ProductionAssemblies.Names;

    // Control de cordura: si un ensamblado se cargara vacío, las reglas de NetArchTest
    // pasarían sin verificar nada.
    [Theory]
    [MemberData(nameof(ProductionAssemblyNames))]
    public void ProductionAssembly_IsLoaded_ContainsTypes(string assemblyName)
    {
        var assembly = ProductionAssemblies.ByName(assemblyName);

        Assert.NotEmpty(Types.InAssembly(assembly).GetTypes());
    }

    [Theory]
    [InlineData(ProductionAssemblies.ApplicationName)]
    [InlineData(ProductionAssemblies.InfrastructureName)]
    [InlineData(ProductionAssemblies.ApiName)]
    [InlineData(ProductionAssemblies.EntityFrameworkCoreName)]
    public void Domain_ForbiddenDependency_IsNotReferenced(string forbiddenNamespace)
    {
        AssertNoDependency(ProductionAssemblies.Domain, forbiddenNamespace);
    }

    [Theory]
    [InlineData(ProductionAssemblies.InfrastructureName)]
    [InlineData(ProductionAssemblies.ApiName)]
    public void Application_ForbiddenDependency_IsNotReferenced(string forbiddenNamespace)
    {
        AssertNoDependency(ProductionAssemblies.Application, forbiddenNamespace);
    }

    // Hoy la Api usa minimal APIs (carpeta Endpoints) y no tiene controladores: el conjunto
    // filtrado queda vacío y NetArchTest devuelve éxito. Es el resultado correcto, no un falso
    // verde: la regla protege a futuro cualquier clase "*Controller" o que herede de
    // ControllerBase. Que el ensamblado de la Api sí tiene tipos lo garantiza
    // ProductionAssembly_IsLoaded_ContainsTypes.
    [Fact]
    public void Controllers_InfrastructureDependency_IsNotReferenced()
    {
        var result = Types.InAssembly(ProductionAssemblies.Api)
            .That()
            .HaveNameEndingWith("Controller", StringComparison.Ordinal)
            .Or()
            .Inherit(typeof(Microsoft.AspNetCore.Mvc.ControllerBase))
            .ShouldNot()
            .HaveDependencyOn(ProductionAssemblies.InfrastructureName)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"Controladores que dependen de {ProductionAssemblies.InfrastructureName}: {FormatFailingTypes(result)}");
    }

    private static void AssertNoDependency(Assembly assembly, string forbiddenNamespace)
    {
        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOn(forbiddenNamespace)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{assembly.GetName().Name} no debe depender de {forbiddenNamespace}. Tipos infractores: {FormatFailingTypes(result)}");
    }

    private static string FormatFailingTypes(TestResult result) =>
        result.FailingTypeNames is null ? string.Empty : string.Join(", ", result.FailingTypeNames);
}
