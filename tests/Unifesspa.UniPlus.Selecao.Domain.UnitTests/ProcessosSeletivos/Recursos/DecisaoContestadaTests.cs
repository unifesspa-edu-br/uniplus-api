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
}
