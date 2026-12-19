namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed class FiltroPedidoDaApuracaoTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("DEFERIR", SugestaoPedida.Deferir)]
    [InlineData("NAO_DEFERIR", SugestaoPedida.NaoDeferir)]
    [InlineData("SEM_SUGESTAO", SugestaoPedida.SemSugestao)]
    public void Resolver_SugestaoValida_DevolveFiltro(string? texto, SugestaoPedida? esperado) =>
        FiltroPedidoDaApuracao.Resolver(texto, null, null).Value!.Sugestao.Should().Be(esperado);

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("SEM_PARECER", SituacaoDoParecerPedida.SemParecer)]
    [InlineData("COM_PARECER", SituacaoDoParecerPedida.ComParecer)]
    public void Resolver_SituacaoValida_DevolveFiltro(string? texto, SituacaoDoParecerPedida? esperado) =>
        FiltroPedidoDaApuracao.Resolver(null, texto, null).Value!.SituacaoDoParecer.Should().Be(esperado);

    [Theory]
    [InlineData("todas")]
    [InlineData("deferir")]
    [InlineData("desconhecido")]
    public void Resolver_CodigosInvalidos_RecusaSemRepetirValor(string texto)
    {
        Result<FiltroDaApuracao> resultado = FiltroPedidoDaApuracao.Resolver(texto, texto, null);
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sugestao", FiltroPedidoDaApuracao.SugestaoInvalida),
            ("situacaoDoParecer", FiltroPedidoDaApuracao.SituacaoDoParecerInvalida));
        resultado.Errors.Should().OnlyContain(erro => !erro.Error.Message.Contains(texto, StringComparison.Ordinal));
    }

    [Fact]
    public void Resolver_TresFiltrosInvalidos_RetornaRecusasNaOrdemDosCampos()
    {
        Result<FiltroDaApuracao> resultado = FiltroPedidoDaApuracao.Resolver("inválida", "inválida", new string('1', 21));
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("sugestao", FiltroPedidoDaApuracao.SugestaoInvalida),
            ("situacaoDoParecer", FiltroPedidoDaApuracao.SituacaoDoParecerInvalida),
            ("numeroDaInscricao", CodigosDeValidacao.Tamanho));
    }

    [Fact]
    public void Resolver_NumeroVazio_ConsideraAusente() =>
        FiltroPedidoDaApuracao.Resolver(null, null, "").Value!.NumeroDaInscricao.Should().BeNull();

    [Fact]
    public void Codigos_ValoresDosFiltros_CorrespondemAoContrato()
    {
        SugestaoPedida.Deferir.Codigo().Should().Be("DEFERIR");
        SugestaoPedida.NaoDeferir.Codigo().Should().Be("NAO_DEFERIR");
        SugestaoPedida.SemSugestao.Codigo().Should().Be("SEM_SUGESTAO");
        SituacaoDoParecerPedida.SemParecer.Codigo().Should().Be("SEM_PARECER");
        SituacaoDoParecerPedida.ComParecer.Codigo().Should().Be("COM_PARECER");
    }
}
