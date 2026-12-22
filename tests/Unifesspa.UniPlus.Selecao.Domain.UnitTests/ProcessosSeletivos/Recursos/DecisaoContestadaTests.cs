namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DecisaoContestadaTests
{
    private static readonly Guid Fase = Guid.CreateVersion7();
    private static readonly Guid Chamada = Guid.CreateVersion7();

    private static DecisaoContestada Criar(string area = "MATEMATICA", TipoMotivoDeDecisao tipo = TipoMotivoDeDecisao.Classificacao, Guid? chamadaId = null) =>
        DecisaoContestada.Criar(LugarDaDecisao.DaFase(Fase), tipo, AlvoDoProcedimentoDeRecurso.DaArea(area), chamadaId);

    [Fact]
    public void Criar_MesmosValores_SaoIguais() => Criar(chamadaId: Chamada).Should().Be(Criar(chamadaId: Chamada));

    [Fact]
    public void Criar_AlvoTipoOuChamadaDiferente_SaoDiferentes()
    {
        Criar(area: "REDACAO").Should().NotBe(Criar());
        Criar(tipo: TipoMotivoDeDecisao.NotaDaEtapa).Should().NotBe(Criar());
        Criar(chamadaId: Chamada).Should().NotBe(Criar());
    }

    [Fact]
    public void Criar_SemAlvoNemChamada_Aceita()
    {
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(Fase), TipoMotivoDeDecisao.NotaDaEtapa, null, null);

        contestada.Alvo.Should().BeNull();
        contestada.ChamadaId.Should().BeNull();
    }

    [Fact]
    public void Criar_TipoInexistenteOuChamadaVazia_Lanca()
    {
        FluentActions.Invoking(() => Criar(tipo: (TipoMotivoDeDecisao)99)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => Criar(chamadaId: Guid.Empty)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Reidratar_ValoresGravados_DevolveADecisaoIgual()
    {
        DecisaoContestada daFase = Criar(chamadaId: Chamada);
        DecisaoContestada doItem = DecisaoContestada.Criar(
            LugarDaDecisao.DaEtapa(Fase), TipoMotivoDeDecisao.NotaDaEtapa, AlvoDoProcedimentoDeRecurso.DoItem(Chamada), null);
        DecisaoContestada semAlvo = DecisaoContestada.Criar(LugarDaDecisao.DaFase(Fase), TipoMotivoDeDecisao.AnaliseDocumental, null, null);

        new[] { daFase, doItem, semAlvo }.Select(Remontada).Should().Equal(daFase, doItem, semAlvo);
    }

    [Fact]
    public void Reidratar_TipoDeAlvoInexistente_Lanca() =>
        FluentActions.Invoking(() => DecisaoContestada.Reidratar(
            Fase, null, TipoMotivoDeDecisao.Classificacao, (TipoDeAlvoDoProcedimentoDeRecurso)99, "valor", null))
            .Should().Throw<InvalidOperationException>();

    private static DecisaoContestada Remontada(DecisaoContestada decisao) => DecisaoContestada.Reidratar(
        decisao.Lugar.TipoFaseOrigemId, decisao.Lugar.EtapaProcessoId, decisao.TipoDeDecisao, decisao.Alvo?.Tipo, decisao.Alvo?.Valor, decisao.ChamadaId);
}
