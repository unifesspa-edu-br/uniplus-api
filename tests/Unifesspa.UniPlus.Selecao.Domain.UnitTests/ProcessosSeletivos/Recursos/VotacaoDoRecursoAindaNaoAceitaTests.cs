namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

/// <summary>O recurso contra o gabarito da prova é recusado; a decisão por unanimidade é aceita em qualquer banca.</summary>
public sealed class VotacaoDoRecursoAindaNaoAceitaTests
{
    private const string Fase = "AVALIACAO";
    private const string Codigo = "Banca.VotacaoDoRecursoAindaNaoAceita";

    private static readonly ProcedimentoDeRecursoDeclarado[] DaHeteroidentificacao = [Procedimento(TipoMotivoDeDecisao.Heteroidentificacao)];

    private static readonly ProcedimentoDeRecursoDeclarado[] DoGabarito = [Procedimento(TipoMotivoDeDecisao.GabaritoDaProva)];

    private static RegraDeDeliberacao PorUnanimidade() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, Suplentes: 0, new(
            2, CriterioDeVotacao.Unanimidade.Codigo(), Desempate: null, EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(),
            ResultadoSemUnanimidade.Desfavoravel.Codigo()))).Value!;

    private static BancaDaEtapa QueAvalia(RegraDeDeliberacao regra) => BancaDaEtapa.Criar(
        ChaveLocal.Criar("avaliadora").Value, Avaliadora(TipoDeBanca.Heteroidentificacao, false, TipoMotivoDeDecisao.Heteroidentificacao), regra);

    private static ModeloDeEtapa EtapaRecorrida(params BancaDaEtapa[] bancas) =>
        EtapaComRecurso("Heteroidentificação", Fase, DaHeteroidentificacao, false, bancas);

    private static ModeloDeEtapa ProvaComRecursoContraOGabarito(params BancaDaEtapa[] bancas) =>
        EtapaComRecurso("Prova", Fase, DoGabarito, false, bancas);

    private static IReadOnlyList<FieldError> Causas(params ModeloDeEtapa[] etapas) =>
        VotacaoDoRecursoAindaNaoAceita.Causas(Fases(new ModeloDeFase(Fase, 1)), Etapas(etapas));

    [Fact(DisplayName = "A banca de recursos que decide por unanimidade é aceita")]
    public void BancaDeRecursos_PorUnanimidade_Aceita() =>
        Causas(EtapaRecorrida(QueAvalia(PorUnanimidade()), BancasDeTeste.DeRecursosDaEtapa(PorUnanimidade()))).Should().BeEmpty();

    [Fact(DisplayName = "A avaliadora que julga o recurso por unanimidade, sem banca de recursos, é aceita")]
    public void AvaliadoraQueJulga_PorUnanimidade_Aceita() =>
        Causas(EtapaRecorrida(QueAvalia(PorUnanimidade()))).Should().BeEmpty();

    [Fact(DisplayName = "O recurso contra o gabarito da prova é recusado, citando o lugar, a banca que o julga e o que retirar")]
    public void RecursoContraOGabarito_Recusa()
    {
        FieldError recusa = Causas(ProvaComRecursoContraOGabarito(BancasDeTeste.DeRecursosDaEtapa())).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("etapas[0].bancas");
        recusa.Error.Code.Should().Be(Codigo);
        recusa.Error.Message.Should().Be(
            $"O recurso contra o gabarito da prova, na etapa na posição 1, julgado pela banca '{TipoDeBanca.AnaliseDeRecursos.Rotulo()} 1', ainda não é aceito. Retire o gabarito da prova dos tipos de decisão que o recurso contesta.");
    }

    [Fact(DisplayName = "Com duas bancas julgando o recurso contra o gabarito, sai uma recusa citando cada uma")]
    public void RecursoContraOGabarito_ComDuasBancas_CitaCadaUma() =>
        Causas(ProvaComRecursoContraOGabarito(BancasDeTeste.DeRecursosDaEtapa(), BancasDeTeste.DeRecursosDaEtapa()))
            .Select(static recusa => recusa.Error.Message)
            .Should().SatisfyRespectively(
                static primeira => primeira.Should().Contain($"'{TipoDeBanca.AnaliseDeRecursos.Rotulo()} 1'"),
                static segunda => segunda.Should().Contain($"'{TipoDeBanca.AnaliseDeRecursos.Rotulo()} 2'"));

    [Fact(DisplayName = "O recurso contra o gabarito sem banca que o julgue é recusado sem citar banca")]
    public void RecursoContraOGabarito_SemBanca_RecusaSemCitarBanca() =>
        Causas(ProvaComRecursoContraOGabarito()).Should().ContainSingle()
            .Which.Error.Message.Should().Contain("na etapa na posição 1 ainda não é aceito").And.NotContain("julgado pela banca");

    [Fact(DisplayName = "As recusas do gabarito em vários lugares saem todas juntas, a da fase antes da etapa")]
    public void GabaritoEmVariosLugares_SaemTodasNaOrdem()
    {
        IReadOnlyList<FieldError> recusas = VotacaoDoRecursoAindaNaoAceita.Causas(
            Fases(FaseComRecurso(Fase, DoGabarito, false, BancasDeTeste.DeRecursosDaFase())),
            Etapas(ProvaComRecursoContraOGabarito(BancasDeTeste.DeRecursosDaEtapa())));

        CenarioDeProcesso.Causas(recusas).Should().Equal(("fases[0].bancasRequeridas", Codigo), ("etapas[0].bancas", Codigo));
    }

    [Theory(DisplayName = "O item do painel acompanha a recusa")]
    [InlineData(TipoMotivoDeDecisao.GabaritoDaProva, false)]
    [InlineData(TipoMotivoDeDecisao.Heteroidentificacao, true)]
    public void ItemDoPainel_AcompanhaARecusa(TipoMotivoDeDecisao contestado, bool atendido)
    {
        ItemConformidade item = ConferenciaDasBancas.Itens(
            OrigemCandidatos.InscricaoPropria,
            Fases(new ModeloDeFase(Fase, 1)),
            Etapas(EtapaComRecurso("Prova", Fase, [Procedimento(contestado)], false, BancasDeTeste.DeRecursosDaEtapa())),
            new CorretoresDasEtapas(new Dictionary<ReferenciaRegra, CorretoresDaRegra>()))
            .Single(i => i.Codigo == "cronograma_votacao_do_recurso_aceita");

        item.Ok.Should().Be(atendido);
    }
}
