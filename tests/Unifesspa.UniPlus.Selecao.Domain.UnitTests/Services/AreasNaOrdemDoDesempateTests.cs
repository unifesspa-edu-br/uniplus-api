namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AreasNaOrdemDoDesempateTests
{
    [Fact]
    public void AreasNaOrdemDoDesempate_ComRepeticaoESemArea_RespeitaOrdemDoCriterio()
    {
        CriterioDesempateInformado[] criterios =
        [
            new(3, new ParametrosDesempateMaiorNotaAreaEnem(["REDACAO", "MATEMATICA"])),
            new(2, null),
            new(1, new ParametrosDesempateMaiorNotaAreaEnem(["MATEMATICA", "LINGUAGENS"])),
        ];
        RegrasDoDesempate.AreasNaOrdemDoDesempate(criterios).Should().Equal("MATEMATICA", "LINGUAGENS", "REDACAO");
    }
}
