namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LinhaEmConflitoTests
{
    [Fact]
    public void De_LinhaDeRetorno_CopiaApenasOsDadosDoConflito()
    {
        ResultadoDaAreaNoRetorno[] areas = [.. AreaDoEnem.Todas.Select(area => new ResultadoDaAreaNoRetorno(area, 600m, SituacaoDaProvaNoEnem.Presente))];
        LinhaDeRetorno origem = new(2, "00000000000", "Pessoa fictícia", "F", "240000000001", areas);

        LinhaEmConflito linha = LinhaEmConflito.De(origem);

        linha.NumeroDaLinha.Should().Be(2);
        linha.NumeroDeInscricaoNoEnem.Should().Be("240000000001");
        linha.Areas.Should().Equal(areas).And.HaveCount(5);
        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(linha));
        json.RootElement.EnumerateObject().Select(propriedade => propriedade.Name)
            .Should().BeEquivalentTo("NumeroDaLinha", "NumeroDeInscricaoNoEnem", "Areas");
    }

    [Fact]
    public void De_LinhaNula_Recusa()
    {
        Action converter = () => LinhaEmConflito.De(null!);
        converter.Should().Throw<ArgumentNullException>();
    }
}
