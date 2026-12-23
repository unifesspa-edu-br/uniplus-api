namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// O ato de julgar recurso é o da banca que a configuração aponta para julgar o recurso de algum item: a dedicada ao recurso ou,
/// sem ela, a que avaliou.
/// </summary>
public sealed class AtoDoRecursoDaBancaTests
{
    private static ConfiguracaoVigente Vigente(FaseCronograma fase, params EtapaProcesso[] etapas) => new(
        Guid.CreateVersion7(), 1, Configuracao([fase], etapas),
        DadosEdital.Criar("001/2026", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
        new Dictionary<string, TipoDeAtoCongelado>(), Calendario: null);

    private static FaseCronograma FaseQueHomologaComRecurso() => HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1);

    private static BancaRequerida Do(FaseCronograma fase, TipoDeBanca tipo) => fase.BancasRequeridas.Single(banca => banca.Tipo.Codigo == tipo);

    private static FaseCronograma FaseComRecurso(IReadOnlyList<BancaRequerida> bancas, UnidadeResponsavelSnapshot? unidade) =>
        FaseCronograma.Criar(
            Chave("fase_recurso"),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HOMOLOGACAO_DAS_INSCRICOES", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: unidade),
            HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(),
            bancas).Value!;

    [Fact(DisplayName = "A banca dedicada ao recurso na fase dá o ato, com a versão, a unidade da fase e sem etapa")]
    public void BancaDedicadaDaFase_DaOAto()
    {
        FaseCronograma fase = FaseQueHomologaComRecurso();
        BancaRequerida recurso = Do(fase, TipoDeBanca.AnaliseDeRecursos);
        ConfiguracaoVigente vigente = Vigente(fase);

        AtoAutorizadoDaBanca ato = AtoAutorizadoDaBanca.DoRecurso(vigente, fase.Id, recurso.Id)!;

        ato.VersaoConfiguracaoId.Should().Be(vigente.VersaoConfiguracaoId);
        ato.Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
        ato.Vinculos.BancaId.Should().Be(recurso.Id);
        ato.Vinculos.EtapaId.Should().BeNull();
    }

    [Theory(DisplayName = "Com a banca dedicada ao recurso, as outras bancas da fase não julgam")]
    [InlineData(TipoDeBanca.HomologacaoDasInscricoes)]
    [InlineData(TipoDeBanca.ImportacaoDeCandidatos)]
    public void BancaQueNaoJulgaRecurso_NaoTemAto(TipoDeBanca tipo)
    {
        FaseCronograma fase = FaseQueHomologaComRecurso();

        AtoAutorizadoDaBanca.DoRecurso(Vigente(fase), fase.Id, Do(fase, tipo).Id).Should().BeNull();
    }

    [Fact(DisplayName = "Sem banca dedicada ao recurso, a banca que avaliou a decisão recorrida dá o ato")]
    public void SemDedicada_AAvaliadoraDaOAto()
    {
        BancaRequerida homologacao = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseComRecurso([homologacao], UnidadesDeTeste.Ceps);

        AtoAutorizadoDaBanca.ContextosDoRecurso(Vigente(fase)).Should().ContainSingle()
            .Which.Vinculos.BancaId.Should().Be(homologacao.Id);
    }

    [Fact(DisplayName = "A banca dedicada ao recurso na etapa leva a etapa nos vínculos")]
    public void BancaDedicadaDaEtapa_LevaAEtapa()
    {
        BancaDaEtapa recursoDaEtapa = BancaDaEtapa.Criar(Chave("recurso_da_etapa"), TiposDeBancaCopiadosDeTeste.DeRecursos(), BancasDeTeste.Regra());
        FaseCronograma fase = FaseQueHomologaComRecurso();
        EtapaProcesso etapa = EtapaDaNota(fase.Codigo, BancaDeHomologacaoNaEtapa("homologacao_da_etapa"), recursoDaEtapa);

        AtoAutorizadoDaBanca ato = AtoAutorizadoDaBanca.DoRecurso(Vigente(fase, etapa), fase.Id, recursoDaEtapa.Id)!;

        ato.Vinculos.BancaId.Should().Be(recursoDaEtapa.Id);
        ato.Vinculos.EtapaId.Should().Be(etapa.Id);
    }

    [Fact(DisplayName = "A fase sem unidade responsável não tem ato de julgar recurso")]
    public void FaseSemUnidade_NaoTemAto()
    {
        FaseCronograma fase = FaseComRecurso([BancasDeTeste.DeRecursosDaFase()], unidade: null);

        AtoAutorizadoDaBanca.ContextosDoRecurso(Vigente(fase)).Should().BeEmpty();
    }
}
