using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Prode.ArchitectureTests;

// CLAUDE.md: la hora actual se obtiene con TimeProvider inyectado, nunca con DateTime.Now/UtcNow.
// NetArchTest solo ve dependencias de tipos (y DateTime es un tipo legítimo), así que se
// inspecciona el IL de cada método buscando llamadas a los getters prohibidos.
public class SystemClockUsageTests
{
    private const string DateTimeTypeName = "System.DateTime";
    private static readonly string[] ForbiddenGetters = ["get_Now", "get_UtcNow"];

    public static TheoryData<string> ProductionAssemblyNames => ProductionAssemblies.Names;

    [Theory]
    [MemberData(nameof(ProductionAssemblyNames))]
    public void ProductionAssembly_DateTimeNowOrUtcNow_IsNotUsed(string assemblyName)
    {
        var assembly = ProductionAssemblies.ByName(assemblyName);

        var violations = FindDateTimeClockUsages(assembly);

        Assert.True(
            violations.Count == 0,
            $"{assemblyName} usa DateTime.Now/UtcNow en lugar de TimeProvider:{Environment.NewLine}"
            + string.Join(Environment.NewLine, violations));
    }

    // Comprueba que el detector realmente encuentra violaciones; si no, el test anterior
    // podría quedar en verde sin revisar nada. Usa los tipos de muestra de este mismo
    // ensamblado de tests, que llaman a DateTime a propósito.
    [Fact]
    public void FindDateTimeClockUsages_AssemblyWithViolations_ReportsTypeAndMethod()
    {
        var violations = FindDateTimeClockUsages(typeof(SystemClockUsageTests).Assembly);

        Assert.Contains(violations, v => v.Contains(nameof(ClockViolationSamples), StringComparison.Ordinal)
            && v.Contains(nameof(ClockViolationSamples.UsesUtcNow), StringComparison.Ordinal)
            && v.Contains("get_UtcNow", StringComparison.Ordinal));
        Assert.Contains(violations, v => v.Contains(nameof(ClockViolationSamples), StringComparison.Ordinal)
            && v.Contains(nameof(ClockViolationSamples.UsesNow), StringComparison.Ordinal)
            && v.Contains("get_Now", StringComparison.Ordinal));
        // Un lambda se compila en un tipo anidado generado por el compilador; también debe detectarse.
        Assert.Contains(violations, v => v.Contains(nameof(ClockViolationSamples), StringComparison.Ordinal)
            && v.Contains(nameof(ClockViolationSamples.UsesUtcNowInLambda), StringComparison.Ordinal));
        Assert.DoesNotContain(violations, v => v.Contains(nameof(ClockViolationSamples.UsesTimeProvider), StringComparison.Ordinal));
    }

    private static List<string> FindDateTimeClockUsages(Assembly assembly)
    {
        var violations = new List<string>();
        using var module = ModuleDefinition.ReadModule(assembly.Location);

        // GetTypes incluye los tipos anidados, entre ellos los que genera el compilador
        // para lambdas, métodos async e iteradores.
        foreach (var type in module.GetTypes())
        {
            foreach (var method in type.Methods.Where(m => m.HasBody))
            {
                foreach (var instruction in method.Body.Instructions)
                {
                    if (IsForbiddenClockCall(instruction, out var getterName))
                    {
                        violations.Add($"{type.FullName}::{method.Name} llama a {DateTimeTypeName}::{getterName}");
                    }
                }
            }
        }

        return violations;
    }

    private static bool IsForbiddenClockCall(Instruction instruction, out string getterName)
    {
        getterName = string.Empty;

        if (instruction.OpCode.Code is not (Code.Call or Code.Callvirt or Code.Ldftn)
            || instruction.Operand is not MethodReference calledMethod
            || calledMethod.DeclaringType.FullName != DateTimeTypeName
            || !ForbiddenGetters.Contains(calledMethod.Name))
        {
            return false;
        }

        getterName = calledMethod.Name;
        return true;
    }
}

// Tipos de muestra con violaciones intencionales, usados solo para comprobar el detector.
// Viven en el ensamblado de tests, que no está entre los ensamblados de producción revisados.
internal static class ClockViolationSamples
{
    public static DateTime UsesUtcNow() => DateTime.UtcNow;

    public static DateTime UsesNow() => DateTime.Now;

    public static Func<DateTime> UsesUtcNowInLambda() => () => DateTime.UtcNow;

    public static DateTimeOffset UsesTimeProvider(TimeProvider timeProvider) => timeProvider.GetUtcNow();
}
