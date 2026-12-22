namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Eliminacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoDasEliminacoesTests
{
    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public void Apurar_CorteEZeroNaRedacaoPresente_DevolveAmbasEmOrdem(string versao)
    {
        RegraEliminacao zero = Criar(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, versao, new ParametrosEliminacaoPorZeroEmAreaDoEnem());
        RegraEliminacao corte = Criar(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, versao, new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400));
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 0, SituacaoDaProvaNoEnem.Presente));
        ApuracaoDasEliminacoes.Apurar([zero, corte], avaliacao).Should().Equal(new EliminacaoAtingida(0, zero.Regra, zero.Parametros), new EliminacaoAtingida(1, corte.Regra, corte.Parametros));
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public void Apurar_RedacaoAbaixoDoCorte_Atinge(string versao)
    {
        RegraEliminacao corte = Criar(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, versao, new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400));
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 399.9m, SituacaoDaProvaNoEnem.Presente));
        ApuracaoDasEliminacoes.Apurar([corte], avaliacao).Should().Equal(new EliminacaoAtingida(0, corte.Regra, corte.Parametros));
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public void Apurar_RedacaoIgualAoCorte_NaoAtinge(string versao)
    {
        RegraEliminacao corte = Criar(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, versao, new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400));
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 400m, SituacaoDaProvaNoEnem.Presente));
        ApuracaoDasEliminacoes.Apurar([corte], avaliacao).Should().BeEmpty();
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public void Apurar_ZeroComPresenca_Atinge(string versao)
    {
        RegraEliminacao zero = Criar(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, versao, new ParametrosEliminacaoPorZeroEmAreaDoEnem());
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 0m, SituacaoDaProvaNoEnem.Presente));
        ApuracaoDasEliminacoes.Apurar([zero], avaliacao).Should().Equal(new EliminacaoAtingida(0, zero.Regra, zero.Parametros));
    }

    [Fact]
    public void Apurar_RedacaoAusenteAtingeCorteEFalta_DevolveAmbasEmOrdem()
    {
        RegraEliminacao corte = Criar(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, "v1", new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400));
        RegraEliminacao falta = Criar(RegraDeEliminacaoPorCalculo.FaltaEmDiaDeProvaDoEnem, "v1", new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem());
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 0, SituacaoDaProvaNoEnem.Ausente));
        ApuracaoDasEliminacoes.Apurar([corte, falta], avaliacao).Should().Equal(new EliminacaoAtingida(0, corte.Regra, corte.Parametros), new EliminacaoAtingida(1, falta.Regra, falta.Parametros));
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public void Apurar_ZeroPorAusencia_DevolveSomenteFalta(string versao)
    {
        RegraEliminacao zero = Criar(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, versao, new ParametrosEliminacaoPorZeroEmAreaDoEnem());
        RegraEliminacao falta = Criar(RegraDeEliminacaoPorCalculo.FaltaEmDiaDeProvaDoEnem, "v1", new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem());
        AvaliacaoParaEliminacao avaliacao = AvaliacaoParaEliminacaoDeTeste.ComAreas(new AreaDaAvaliacao(AreaDoEnem.Redacao, 0, SituacaoDaProvaNoEnem.Ausente));
        ApuracaoDasEliminacoes.Apurar([zero, falta], avaliacao).Should().Equal(new EliminacaoAtingida(1, falta.Regra, falta.Parametros));
    }

    [Fact]
    public void Apurar_NenhumaRegraAtinge_DevolveListaVazia()
    {
        RegraEliminacao zero = Criar(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, "v1", new ParametrosEliminacaoPorZeroEmAreaDoEnem());
        ApuracaoDasEliminacoes.Apurar([zero], AvaliacaoParaEliminacaoDeTeste.ComAreas()).Should().BeEmpty();
    }

    [Fact]
    public void Apurar_VersaoSemFuncao_LancaExcecao()
    {
        RegraEliminacao zero = Criar(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, "v3", new ParametrosEliminacaoPorZeroEmAreaDoEnem());
        Action apurar = () => ApuracaoDasEliminacoes.Apurar([zero], AvaliacaoParaEliminacaoDeTeste.ComAreas());
        apurar.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Apurar_SemResultado_AtingeSomenteFalta()
    {
        RegraEliminacao zero = Criar(RegraDeEliminacaoPorCalculo.ZeroEmAreaDoEnem, "v1", new ParametrosEliminacaoPorZeroEmAreaDoEnem());
        RegraEliminacao corte = Criar(RegraDeEliminacaoPorCalculo.CorteEmAreaDoEnem, "v1", new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400));
        RegraEliminacao falta = Criar(RegraDeEliminacaoPorCalculo.FaltaEmDiaDeProvaDoEnem, "v1", new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem());
        ApuracaoDasEliminacoes.Apurar([zero, corte, falta], AvaliacaoParaEliminacaoDeTeste.SemResultado()).Should().Equal(new EliminacaoAtingida(2, falta.Regra, falta.Parametros));
    }

    private static RegraEliminacao Criar(RegraDeEliminacaoPorCalculo codigo, string versao, ParametrosRegraEliminacao parametros) =>
        RegraEliminacao.Criar(ReferenciaRegra.De(codigo.Codigo(), versao, new string('a', 64)), parametros).Value!;
}
