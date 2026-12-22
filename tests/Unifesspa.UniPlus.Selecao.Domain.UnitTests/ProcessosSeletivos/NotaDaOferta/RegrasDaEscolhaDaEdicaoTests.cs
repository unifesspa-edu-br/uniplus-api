namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RegrasDaEscolhaDaEdicaoTests
{
    private static readonly Guid Etapa = Guid.CreateVersion7();
    private static readonly PrecisaoDaNotaDoEdital DuasCasas = new(RegraDeArredondamentoDaNota.Truncar, 2);

    [Fact(DisplayName = "Com o Fator, a nota mínima na etapa do ENEM não tem cálculo, e a recusa vem antes de qualquer pessoa")]
    public void Criar_FatorComNotaMinimaNaEtapa_LancaExcecao()
    {
        ConfiguracaoDoFada fada = AcrescimoDeTeste.Com(1.15m);
        RegraEliminacao[] regras = [NotaMinimaNaEtapa()];
        Action criar = () => _ = new RegrasDaEscolhaDaEdicao(Etapa, DuasCasas, regras, [AreaDoEnem.Redacao], fada);

        RegrasDaEscolhaDaEdicao.PossuiPara(fada, regras, Etapa).Should().BeFalse();
        RegrasDaEscolhaDaEdicao.PossuiPara(null, regras, Etapa).Should().BeTrue();
        criar.Should().Throw<InvalidOperationException>().WithMessage("*nota mínima*Fator*");
    }

    [Fact(DisplayName = "As listas alteradas depois da criação não mudam as regras já conferidas")]
    public void Criar_ListasDeOrigemAlteradasDepois_MantemAsConferidas()
    {
        List<RegraEliminacao> eliminacoes = [];
        List<string> areas = [AreaDoEnem.Redacao];
        RegrasDaEscolhaDaEdicao regras = new(Etapa, DuasCasas, eliminacoes, areas, AcrescimoDeTeste.Com(1.15m));

        eliminacoes.Add(NotaMinimaNaEtapa());
        areas.Clear();

        regras.Eliminacoes.Should().BeEmpty();
        regras.AreasDeDesempateEmOrdem.Should().Equal(AreaDoEnem.Redacao);
    }

    private static RegraEliminacao NotaMinimaNaEtapa() => RegraEliminacao.Criar(
        ReferenciaRegra.De(RegraDeEliminacaoPorCalculo.NotaMinimaNaEtapa.Codigo(), "v1", new string('a', 64)),
        new ParametrosEliminacaoPorNotaMinimaNaEtapa(Etapa, 500m)).Value!;
}
