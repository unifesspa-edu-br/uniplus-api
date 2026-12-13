namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class ComposicaoNaEntradaDoPreliminarTests
{
    [Fact]
    public void DaDeliberacao_FaixaEViceDeclarados_IncluiOsValores()
    {
        RegraDeDeliberacao regra = Regra(new(1, 100), true);

        IEnumerable<string> linhas = LinhasDaEntradaDoPreliminar.DaDeliberacao("banca", regra);

        linhas.Should().Contain("banca.faixaDeIntegrantes.minimo=1");
        linhas.Should().Contain("banca.faixaDeIntegrantes.maximo=100");
        linhas.Should().Contain("banca.temVicePresidente=true");
    }

    [Fact]
    public void DaDeliberacao_CamposAusentes_NaoAcrescentaLinhas()
    {
        RegraDeDeliberacao regra = Regra(null, null);

        IEnumerable<string> linhas = LinhasDaEntradaDoPreliminar.DaDeliberacao("banca", regra);

        linhas.Should().NotContain(linha => linha.Contains("faixaDeIntegrantes", StringComparison.Ordinal));
        linhas.Should().NotContain(linha => linha.Contains("temVicePresidente", StringComparison.Ordinal));
        linhas.Should().Contain("banca.integrantes=3");
    }

    private static RegraDeDeliberacao Regra(FaixaDeIntegrantes? faixa, bool? vice) =>
        RegraDeDeliberacao.Criar(new(ModoDeDeliberacao.AtoIndividual.Codigo(), faixa is null ? 3 : null, 0,
            new(null, null, null, null, null), faixa, vice)).Value!;
}
