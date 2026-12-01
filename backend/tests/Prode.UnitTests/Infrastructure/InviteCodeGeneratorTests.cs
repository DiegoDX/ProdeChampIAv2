using Prode.Infrastructure.Leagues;

namespace Prode.UnitTests.Infrastructure;

// Prueba el generador aleatorio de códigos de invitación.
public sealed class InviteCodeGeneratorTests
{
    // Mayúsculas y dígitos sin los caracteres ambiguos 0, O, 1, I y L.
    private const string AllowedCharacters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int Samples = 1000;

    private readonly InviteCodeGenerator _generator = new();

    [Fact]
    public void Generate_ReturnsCodeOfLength8()
    {
        var code = _generator.Generate();

        Assert.Equal(8, code.Length);
    }

    [Fact]
    public void Generate_ManyCodes_AllHaveLength8AndOnlyAllowedCharacters()
    {
        for (var i = 0; i < Samples; i++)
        {
            var code = _generator.Generate();

            Assert.Equal(8, code.Length);
            Assert.All(code, c => Assert.Contains(c, AllowedCharacters));
        }
    }

    [Theory]
    [InlineData('0')]
    [InlineData('O')]
    [InlineData('1')]
    [InlineData('I')]
    [InlineData('L')]
    public void Generate_ManyCodes_NeverContainAmbiguousCharacter(char ambiguous)
    {
        for (var i = 0; i < Samples; i++)
            Assert.DoesNotContain(ambiguous, _generator.Generate());
    }

    [Fact]
    public void Generate_ManyCodes_NeverContainLowercase()
    {
        for (var i = 0; i < Samples; i++)
        {
            var code = _generator.Generate();
            Assert.Equal(code.ToUpperInvariant(), code);
        }
    }

    // Con 31 caracteres posibles y 8000 caracteres generados, que falte alguno es prácticamente imposible
    // si el generador es aleatorio; detecta alfabetos recortados o generadores fijos.
    [Fact]
    public void Generate_ManyCodes_UseWholeAllowedAlphabet()
    {
        var used = new HashSet<char>();
        for (var i = 0; i < Samples; i++)
            used.UnionWith(_generator.Generate());

        Assert.Equal(AllowedCharacters.ToHashSet(), used);
    }

    // La probabilidad de una colisión entre 1000 códigos de 31^8 combinaciones es despreciable.
    [Fact]
    public void Generate_ManyCodes_AreRandom()
    {
        var codes = Enumerable.Range(0, Samples).Select(_ => _generator.Generate()).ToList();

        Assert.Equal(Samples, codes.Distinct().Count());
    }
}
