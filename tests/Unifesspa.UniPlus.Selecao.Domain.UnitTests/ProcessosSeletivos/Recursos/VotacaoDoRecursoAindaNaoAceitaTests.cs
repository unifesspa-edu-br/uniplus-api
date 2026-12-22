namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.RecursosParaQuemJulga;

/// <summary>A votação que o julgamento do recurso ainda não aplica é recusada; a mesma votação em banca que não julga recurso, não.</summary>
public sealed class VotacaoDoRecursoAindaNaoAceitaTests
{
    private const string Fase = "AVALIACAO";
    private const string Codigo = "Banca.VotacaoDoRecursoAindaNaoAceita";

    private static readonly ProcedimentoDeRecursoDeclarado[] DaHeteroidentificacao = [Procedimento(TipoMotivoDeDecisao.Heteroidentificacao)];

    private static RegraDeDeliberacao Regra(
        CriterioDeVotacao criterio = CriterioDeVotacao.MaioriaSimples,
        DesempateDaVotacao? desempate = DesempateDaVotacao.VotoDaPresidencia,
        EncerramentoDaVotacao encerramento = EncerramentoDaVotacao.PresidenciaNoQuorum,
        int quorum = 2) =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, Suplentes: 0, new(
                quorum, criterio.Codigo(), desempate?.Codigo(), encerramento.Codigo(),
                criterio == CriterioDeVotacao.Unanimidade ? ResultadoSemUnanimidade.Desfavoravel.Codigo() : null))).Value!;

    // A forma declarada nos processos de 2027 pelas bancas de heteroidentificação e biopsicossocial, também as de recurso.
    private static RegraDeDeliberacao TodosComNovaVotacao() => Regra(
        CriterioDeVotacao.MaioriaAbsoluta, DesempateDaVotacao.NovaVotacao, EncerramentoDaVotacao.TodosOsTitulares, quorum: 3);

    private static RegraDeDeliberacao PorUnanimidade() => Regra(CriterioDeVotacao.Unanimidade, desempate: null);

    private static BancaDaEtapa QueAvalia(RegraDeDeliberacao regra) => BancaDaEtapa.Criar(
        ChaveLocal.Criar("avaliadora").Value, Avaliadora(TipoDeBanca.Heteroidentificacao, false, TipoMotivoDeDecisao.Heteroidentificacao), regra);

    private static ModeloDeEtapa EtapaRecorrida(params BancaDaEtapa[] bancas) =>
        EtapaComRecurso("Heteroidentificação", Fase, DaHeteroidentificacao, false, bancas);

    private static IReadOnlyList<FieldError> Causas(params ModeloDeEtapa[] etapas) =>
        VotacaoDoRecursoAindaNaoAceita.Causas(Fases(new ModeloDeFase(Fase, 1)), Etapas(etapas));

    private static IReadOnlyList<FieldError> CausasDaBancaDeRecursos(RegraDeDeliberacao regra) =>
        Causas(EtapaRecorrida(QueAvalia(Regra()), BancasDeTeste.DeRecursosDaEtapa(regra)));

    [Fact(DisplayName = "A banca que julga recurso é recusada com unanimidade, apontando a banca")]
    public void BancaDeRecursos_PorUnanimidade_Recusa()
    {
        FieldError recusa = CausasDaBancaDeRecursos(PorUnanimidade()).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("etapas[0].bancas[1]");
        recusa.Error.Code.Should().Be(Codigo);
        recusa.Error.Message.Should().Contain("julga recurso").And.Contain("unanimidade").And.Contain("Declare");
    }

    [Fact(DisplayName = "A banca que julga o recurso por ter avaliado o item também é recusada")]
    public void AvaliadoraQueJulga_PorUnanimidade_Recusa() =>
        Causas(EtapaRecorrida(QueAvalia(PorUnanimidade()))).Should().ContainSingle()
            .Which.Field.Should().Be("etapas[0].bancas[0]");

    [Fact(DisplayName = "A avaliadora por unanimidade é aceita quando outra banca julga o recurso")]
    public void AvaliadoraPorUnanimidade_ComBancaDeRecursos_Aceita() =>
        Causas(EtapaRecorrida(QueAvalia(PorUnanimidade()), BancasDeTeste.DeRecursosDaEtapa())).Should().BeEmpty();

    [Fact(DisplayName = "A banca de recurso com três votos, maioria absoluta, nova votação e todos os titulares é aceita")]
    public void BancaDeRecursos_DosProcessosDe2027_ComNovaVotacao_Aceita() =>
        CausasDaBancaDeRecursos(TodosComNovaVotacao()).Should().BeEmpty();

    [Theory(DisplayName = "São aceitas as formas de recurso com três titulares, maioria e voto da presidência, inclusive a publicada hoje nos processos de 2027")]
    [InlineData(CriterioDeVotacao.MaioriaSimples, EncerramentoDaVotacao.PresidenciaNoQuorum, 2)]
    [InlineData(CriterioDeVotacao.MaioriaSimples, EncerramentoDaVotacao.TodosOsTitulares, 3)]
    [InlineData(CriterioDeVotacao.MaioriaAbsoluta, EncerramentoDaVotacao.TodosOsTitulares, 3)]
    public void BancaDeRecursos_FormaAplicada_Aceita(CriterioDeVotacao criterio, EncerramentoDaVotacao encerramento, int quorum) =>
        CausasDaBancaDeRecursos(Regra(criterio, encerramento: encerramento, quorum: quorum)).Should().BeEmpty();

    [Fact(DisplayName = "A banca de recursos da fase é recusada no campo dela")]
    public void BancaDeRecursosDaFase_PorUnanimidade_RecusaNaFase()
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.DeSegundaInstancia(), [], PorUnanimidade());
        ModeloDeFase fase = new ModeloDeFase(Fase, 1) with { Bancas = [banca] };

        VotacaoDoRecursoAindaNaoAceita.Causas(Fases(fase), Etapas()).Should().ContainSingle()
            .Which.Field.Should().Be("fases[0].bancasRequeridas[0]");
    }

    [Fact(DisplayName = "O recurso contra o gabarito da prova é recusado, porque o julgamento não vota questão por questão")]
    public void RecursoContraOGabarito_Recusa()
    {
        ModeloDeEtapa etapa = EtapaComRecurso(
            "Prova", Fase, [Procedimento(TipoMotivoDeDecisao.GabaritoDaProva)], false, BancasDeTeste.DeRecursosDaEtapa());

        FieldError recusa = Causas(etapa).Should().ContainSingle().Subject;

        recusa.Error.Code.Should().Be(Codigo);
        recusa.Error.Message.Should().Contain("gabarito da prova").And.Contain("Retire");
    }

    [Theory(DisplayName = "O item do painel acompanha a recusa")]
    [InlineData(CriterioDeVotacao.Unanimidade, null, false)]
    [InlineData(CriterioDeVotacao.MaioriaSimples, DesempateDaVotacao.VotoDaPresidencia, true)]
    public void ItemDoPainel_AcompanhaARecusa(CriterioDeVotacao criterio, DesempateDaVotacao? desempate, bool atendido)
    {
        ItemConformidade item = ConferenciaDasBancas.Itens(
            OrigemCandidatos.InscricaoPropria,
            Fases(new ModeloDeFase(Fase, 1)),
            Etapas(EtapaRecorrida(QueAvalia(Regra()), BancasDeTeste.DeRecursosDaEtapa(Regra(criterio, desempate)))),
            new CorretoresDasEtapas(new Dictionary<ReferenciaRegra, CorretoresDaRegra>()))
            .Single(i => i.Codigo == "cronograma_votacao_do_recurso_aceita");

        item.Ok.Should().Be(atendido);
    }
}
