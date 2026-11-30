using System.Reflection;

namespace Prode.ArchitectureTests;

// Ensamblados de producción que verifican los tests de arquitectura.
// Se obtienen a partir de un tipo público conocido de cada proyecto.
internal static class ProductionAssemblies
{
    public const string DomainName = "Prode.Domain";
    public const string ApplicationName = "Prode.Application";
    public const string InfrastructureName = "Prode.Infrastructure";
    public const string ApiName = "Prode.Api";
    public const string EntityFrameworkCoreName = "Microsoft.EntityFrameworkCore";

    public static Assembly Domain => typeof(Prode.Domain.Entities.User).Assembly;

    public static Assembly Application => typeof(Prode.Application.DependencyInjection).Assembly;

    public static Assembly Infrastructure => typeof(Prode.Infrastructure.DependencyInjection).Assembly;

    public static Assembly Api => typeof(Prode.Api.AuthorizationPolicies).Assembly;

    public static IReadOnlyList<Assembly> All => [Domain, Application, Infrastructure, Api];

    public static Assembly ByName(string assemblyName) =>
        All.Single(a => a.GetName().Name == assemblyName);

    public static TheoryData<string> Names =>
    [
        DomainName,
        ApplicationName,
        InfrastructureName,
        ApiName,
    ];
}
