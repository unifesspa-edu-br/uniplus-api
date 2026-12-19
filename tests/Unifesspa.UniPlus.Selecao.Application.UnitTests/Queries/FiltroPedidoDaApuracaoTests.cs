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
    [InlineData("DEFERIR", SugestaoNaApuracao.Deferir)]
    [InlineData("NAO_DEFERIR", SugestaoNaApuracao.NaoDeferir)]
    [InlineData("SEM_SUGESTAO", SugestaoNaApuracao.SemSugestao)]
    public void Resolver_SugestaoValida_DevolveFiltro(string? texto, SugestaoNaApuracao? esperado) =>
        FiltroPedidoDaApuracao.Resolver(texto, null, null).Value!.Sugestao.Should().Be(esperado);

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("SEM_PARECER", SituacaoDoParecerNaApuracao.SemParecer)]
    [InlineData("COM_PARECER", SituacaoDoParecerNaApuracao.ComParecer)]
    public void Resolver_SituacaoValida_DevolveFiltro(string? texto, SituacaoDoParecerNaApuracao? esperado) =>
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
        SugestaoNaApuracao.Deferir.Codigo().Should().Be("DEFERIR");
        SugestaoNaApuracao.NaoDeferir.Codigo().Should().Be("NAO_DEFERIR");
        SugestaoNaApuracao.SemSugestao.Codigo().Should().Be("SEM_SUGESTAO");
        SituacaoDoParecerNaApuracao.SemParecer.Codigo().Should().Be("SEM_PARECER");
        SituacaoDoParecerNaApuracao.ComParecer.Codigo().Should().Be("COM_PARECER");
    }
}
