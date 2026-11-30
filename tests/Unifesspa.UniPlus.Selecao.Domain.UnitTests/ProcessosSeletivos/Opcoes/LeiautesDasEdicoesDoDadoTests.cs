namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Opcoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeiautesDasEdicoesDoDadoTests
{
    private static OpcoesDoDado Edicao(string ano) => new(
        EdicoesDoEnem.Dado, [OpcaoDoDado.Criar(EdicoesDoEnem.Dado, ano, ano, 0).Value!], null, 1);

    [Fact]
    public void EdicoesComAnoELeiaute_RetornoDesativado_RecusaEdicao()
    {
        LeiauteDeRetornoDoInep retorno = CatalogoDeLeiautesDoInep.EnemRetornoV1;
        CatalogoDeLeiautesDoInep ativo = new([retorno]);
        CatalogoDeLeiautesDoInep desativado = new([retorno.ComAtivo(false)]);

        RegrasDasOpcoesDoDado.EdicoesComAnoELeiaute(Edicao("2024"), ativo).Should().BeEmpty();
        FieldError erro = RegrasDasOpcoesDoDado.EdicoesComAnoELeiaute(Edicao("2024"), desativado).Should().ContainSingle().Subject;
        erro.Field.Should().Be("opcoes[0].codigo");
        erro.Error.Code.Should().Be(EdicoesDoEnemErrorCodes.EdicaoSemLeiaute);
    }

    [Fact]
    public void EdicoesComAnoELeiaute_SomenteEnvio_RecusaEdicao()
    {
        CatalogoDeLeiautesDoInep catalogo = new([CatalogoDeLeiautesDoInep.EnemEnvioV1]);

        FieldError erro = RegrasDasOpcoesDoDado.EdicoesComAnoELeiaute(Edicao("2024"), catalogo).Should().ContainSingle().Subject;

        erro.Field.Should().Be("opcoes[0].codigo");
        erro.Error.Code.Should().Be(EdicoesDoEnemErrorCodes.EdicaoSemLeiaute);
    }

    [Theory]
    [InlineData("2024")]
    [InlineData("9999")]
    public void EdicoesComAnoELeiaute_RetornoSemLimiteFinal_AceitaAnoCoberto(string ano)
    {
        CatalogoDeLeiautesDoInep catalogo = new([CatalogoDeLeiautesDoInep.EnemRetornoV1]);

        RegrasDasOpcoesDoDado.EdicoesComAnoELeiaute(Edicao(ano), catalogo).Should().BeEmpty();
    }
}
