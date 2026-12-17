namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes.CondicoesDeHomologacaoParaTestes;

public sealed class ConfirmacaoDoInepNaHomologacaoTests
{
    private const string Resultado = "RESULTADO_HOMOLOGACAO";
    private const string Codigo = HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem;
    private static readonly EtapasDoProcesso SemNota = new([]);
    private static readonly EtapasDoProcesso ComNota = new([new ModeloDeEtapa("Nota do ENEM").DoEnem().Declarar()]);

    private static RegraDeHomologacaoDasInscricoes Regra(params AlternativaDeCondicoes[] alternativas) =>
        RegraDeHomologacaoDasInscricoes.Declarar(Resultado, alternativas);

    private static AlternativaDeCondicoes ComInep(int edicao = 2026) => Alternativa(ConfirmacaoDoInep(edicao, "SEM_RESULTADO_INEP"));

    private static ModeloDeFase Fase(int ordem, RegraDeHomologacaoDasInscricoes regra) =>
        new ModeloDeFase($"FASE_{ordem}", ordem).Homologando(regra);

    private static CronogramaDoProcesso Cronograma(params ModeloDeFase[] fases) =>
        CronogramaDoProcesso.Do([.. fases.Select(static fase => fase.Adotada())]);

    private static (string? Campo, string Codigo)[] Causas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas, OrigemCandidatos origem = OrigemCandidatos.InscricaoPropria) =>
        CenarioDeProcesso.Causas(ExigenciaDaHomologacaoPorOrigem.Causas(origem, cronograma, etapas));

    private static bool ItemConforme(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas) =>
        ExigenciaDaHomologacaoPorOrigem.Itens(OrigemCandidatos.InscricaoPropria, cronograma, etapas)[2].Ok;

    [Fact]
    public void SemNota_ComConfirmacao_RecusaNaCondicaoEPendeItem()
    {
        CronogramaDoProcesso cronograma = Cronograma(Fase(1, Regra(ComInep())));

        Causas(cronograma, SemNota).Should().Equal(("fases[0].regraDeHomologacao.alternativas[0].condicoes[0].tipo", Codigo));
        ItemConforme(cronograma, SemNota).Should().BeFalse();
    }

    [Fact]
    public void SemNota_ConfirmacoesEmAlternativas_RecusaNaOrdemDasCondicoes()
    {
        CronogramaDoProcesso cronograma = Cronograma(Fase(1, Regra(ComInep(), Alternativa(ConfirmacaoDoInep(2025, "MOTIVO"), ConfirmacaoDoInep(2024, "MOTIVO")))));

        Causas(cronograma, SemNota).Should().Equal(
            ("fases[0].regraDeHomologacao.alternativas[0].condicoes[0].tipo", Codigo),
            ("fases[0].regraDeHomologacao.alternativas[1].condicoes[0].tipo", Codigo),
            ("fases[0].regraDeHomologacao.alternativas[1].condicoes[1].tipo", Codigo));
    }

    [Fact]
    public void SemNota_ConfirmacoesEmDuasFases_RecusaNaOrdemDoCronograma()
    {
        CronogramaDoProcesso cronograma = Cronograma(Fase(2, Regra(ComInep())), Fase(1, Regra(ComInep())));

        Causas(cronograma, SemNota).Should().Equal(
            ("fases[0].regraDeHomologacao.alternativas[0].condicoes[0].tipo", Codigo),
            ("fases[1].regraDeHomologacao.alternativas[0].condicoes[0].tipo", Codigo));
    }

    [Fact]
    public void SemNota_RegraVazia_AceitaEItemConforme()
    {
        CronogramaDoProcesso cronograma = Cronograma(Fase(1, Regra()));

        Causas(cronograma, SemNota).Should().BeEmpty();
        ItemConforme(cronograma, SemNota).Should().BeTrue();
    }

    [Fact]
    public void ComNota_ComConfirmacao_Aceita()
    {
        CronogramaDoProcesso cronograma = Cronograma(Fase(1, Regra(ComInep())));

        Causas(cronograma, ComNota).Should().BeEmpty();
        ItemConforme(cronograma, ComNota).Should().BeTrue();
    }

    [Fact]
    public void ComNota_SemConfirmacao_RecusaSomenteAAusencia()
    {
        CronogramaDoProcesso cronograma = Cronograma(Fase(1, Regra()));

        Causas(cronograma, ComNota).Should().Equal(("fases[0].regraDeHomologacao.alternativas", HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepAusente));
    }

    [Fact]
    public void UsoDaNotaIndeterminado_ComConfirmacao_NaoJulgaEPendeItem()
    {
        CronogramaDoProcesso cronograma = Cronograma(Fase(1, Regra(ComInep())));
        EtapasDoProcesso etapas = new([], leituraRecusouEtapa: true);

        Causas(cronograma, etapas).Should().BeEmpty();
        ItemConforme(cronograma, etapas).Should().BeFalse();
    }

    [Fact]
    public void SemNota_RegraRecusadaNaLeitura_NaoJulga()
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(
            [Fase(1, Regra(ComInep())).Adotada()], ComPartesRecusadas("fases[0].regraDeHomologacao"));

        Causas(cronograma, SemNota).Should().BeEmpty();
        ItemConforme(cronograma, SemNota).Should().BeFalse();
    }

    [Fact]
    public void ImportacaoExterna_SemCicloEComConfirmacao_RecusaNaOrdem()
    {
        ModeloDeFase fase = Fase(1, Regra(ComInep())).Publicando(ModeloDeFase.Preliminar(Resultado));

        Causas(Cronograma(fase), SemNota, OrigemCandidatos.ImportacaoExterna).Should().Equal(
            ("fases[0].regraDeHomologacao", ProcessoSeletivoErrorCodes.ImportacaoExternaSemJanelaDeRecurso),
            ("fases[0].regraDeHomologacao.alternativas[0].condicoes[0].tipo", Codigo));
    }
}
