namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed class FiltroPedidoDaApuracaoTests
{
    [Theory]
    [InlineData(null, SugestaoPedida.Todas)]
    [InlineData("todas", SugestaoPedida.Todas)]
    [InlineData("deferir", SugestaoPedida.Deferir)]
    [InlineData("nao-deferir", SugestaoPedida.NaoDeferir)]
    [InlineData("sem-sugestao", SugestaoPedida.SemSugestao)]
    public void Ler_SugestaoConhecida_DevolveSugestao(string? texto, SugestaoPedida esperado) =>
        FiltroPedidoDaApuracao.Resolver(texto, null, null).Value!.Sugestao.Should().Be(esperado);

    [Fact]
    public void Ler_SugestaoDesconhecida_Recusa() =>
        FiltroPedidoDaApuracao.Resolver("desconhecida", null, null).IsFailure.Should().BeTrue();

    [Fact]
    public void Ler_NumeroVazio_ConsideraAusente() =>
        FiltroPedidoDaApuracao.Resolver(null, null, "").Value!.NumeroDaInscricao.Should().BeNull();

    [Fact]
    public void Ler_NumeroLongo_Recusa() =>
        FiltroPedidoDaApuracao.Resolver(null, null, new string('1', 21)).IsFailure.Should().BeTrue();

    [Fact]
    public void Ler_SugestaoENumeroInvalidos_SomaAsRecusasDeCadaCampo()
    {
        Result<FiltroDaApuracao> resultado = FiltroPedidoDaApuracao.Resolver("desconhecida", null, new string('1', 21));
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sugestao", CodigosDeValidacao.Formato), ("numeroDaInscricao", CodigosDeValidacao.Tamanho));
    }

    [Fact]
    public void Resolver_TresFiltrosInvalidos_RetornaRecusasNaOrdemDosCampos()
    {
        Result<FiltroDaApuracao> resultado = FiltroPedidoDaApuracao.Resolver("inválida", "inválida", new string('1', 21));
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sugestao", CodigosDeValidacao.Formato),
            ("situacaoDoParecer", CodigosDeValidacao.Formato),
            ("numeroDaInscricao", CodigosDeValidacao.Tamanho));
    }
}
