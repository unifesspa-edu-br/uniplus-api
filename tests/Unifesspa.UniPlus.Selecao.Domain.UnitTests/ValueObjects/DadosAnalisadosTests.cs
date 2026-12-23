namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Se um dado é analisado, na pessoa candidata ou no membro procurado no grupo que tem o dado.</summary>
public sealed class DadosAnalisadosTests
{
    private static readonly DadosAnalisados Analisados = new(
        new HashSet<string> { "TIPO_ESCOLA" },
        new Dictionary<(string, string), IReadOnlySet<string>>
        {
            [("COMPOSICAO_FAMILIAR", "1")] = new HashSet<string> { "PARENTESCO_MEMBRO_FAMILIA" },
            [("DEPENDENTES", "1")] = new HashSet<string> { "CPF_DEPENDENTE" },
            [("DEPENDENTES", "2")] = new HashSet<string> { "PARENTESCO_DEPENDENTE" },
        });

    [Theory(DisplayName = "O membro é procurado no grupo que tem o dado, mesmo com o identificador de uma pessoa de outro grupo")]
    [InlineData("PARENTESCO_MEMBRO_FAMILIA", "1", true)]
    [InlineData("CPF_DEPENDENTE", "1", true)]
    [InlineData("CPF_DEPENDENTE", "2", false)]
    [InlineData("CPF_DEPENDENTE", "3", false)]
    [InlineData("CPF_DEPENDENTE", null, false)]
    [InlineData("TIPO_ESCOLA", null, true)]
    [InlineData("TIPO_ESCOLA", "1", false)]
    public void Inclui(string dado, string? ocorrencia, bool analisado) => Analisados.Inclui(dado, ocorrencia).Should().Be(analisado);
}
