namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O período de inscrição do edital: o que vem do pedido, quando o processo não tem fase que colete inscrição, e a janela da fase,
/// quando tem. Cada recusa do pedido aponta o campo dele; a da fase não aponta campo.
/// </summary>
public sealed class ResolucaoDoPeriodoDeInscricaoTests
{
    private const string SemFaseDeColeta = "ProcessoSeletivo.PeriodoInscricaoObrigatorioSemFaseDeColeta";
    private const string NaoInformavel = "ProcessoSeletivo.PeriodoInscricaoNaoInformavel";
    private const string Obrigatorio = "DadosEdital.PeriodoInscricaoObrigatorio";
    private const string Invalido = "DadosEdital.PeriodoInscricaoInvalido";

    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset Fim = new(2026, 2, 28, 23, 59, 59, TimeSpan.FromHours(-3));

    [Fact(DisplayName = "A fase que coleta inscrição sem janela não resolve o período, e não lança")]
    public void FaseSemJanela_NaoResolveOPeriodo()
    {
        ProcessoSeletivo processo = ProcessoComFaseDeInscricaoSemJanela();

        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(processo, null, null);

        resolvido.Should().BeNull();
    }

    [Fact(DisplayName = "O período informado onde a fase o define é recusado em cada campo informado, mesmo com a fase sem janela")]
    public void FaseSemJanela_PeriodoInformadoContinuaRecusado()
    {
        ProcessoSeletivo processo = ProcessoComFaseDeInscricaoSemJanela();

        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(processo, Inicio, Fim);

        Sequencia(resolvido).Should().Equal(
            (ResolucaoDoPeriodoDeInscricao.CampoDoInicio, NaoInformavel), (ResolucaoDoPeriodoDeInscricao.CampoDoFim, NaoInformavel));
        resolvido!.Error!.Code.Should().Be(NaoInformavel);
    }

    [Fact(DisplayName = "Só o campo informado onde a fase define o período é recusado")]
    public void FaseSemJanela_SoOFimInformado_RecusaSoOFim()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricaoSemJanela(), null, Fim);

        Sequencia(resolvido).Should().Equal((ResolucaoDoPeriodoDeInscricao.CampoDoFim, NaoInformavel));
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o período ausente é recusado em cada campo ausente")]
    public void SemFaseDeColeta_PeriodoAusente_RecusaOsDoisCampos()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), null, null);

        Sequencia(resolvido).Should().Equal(
            (ResolucaoDoPeriodoDeInscricao.CampoDoInicio, SemFaseDeColeta), (ResolucaoDoPeriodoDeInscricao.CampoDoFim, SemFaseDeColeta));
        resolvido!.Error!.Code.Should().Be(SemFaseDeColeta);
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o início ausente e o fim zerado são recusados cada um no seu campo")]
    public void SemFaseDeColeta_InicioAusenteEFimZerado_SomamAsDuasRecusas()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), null, default(DateTimeOffset));

        Sequencia(resolvido).Should().Equal(
            (ResolucaoDoPeriodoDeInscricao.CampoDoInicio, SemFaseDeColeta), (ResolucaoDoPeriodoDeInscricao.CampoDoFim, Obrigatorio));
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o início zerado é recusado no campo do início")]
    public void SemFaseDeColeta_InicioZerado_RecusaOInicio()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), default(DateTimeOffset), Fim);

        Sequencia(resolvido).Should().Equal((ResolucaoDoPeriodoDeInscricao.CampoDoInicio, Obrigatorio));
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o fim antes do início é recusado no campo do fim")]
    public void SemFaseDeColeta_FimAntesDoInicio_RecusaOFim()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), Fim, Inicio);

        Sequencia(resolvido).Should().Equal((ResolucaoDoPeriodoDeInscricao.CampoDoFim, Invalido));
        resolvido!.Error!.Code.Should().Be(Invalido);
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o período coerente do pedido é resolvido")]
    public void SemFaseDeColeta_PeriodoCoerente_Resolve()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), Inicio, Fim);

        resolvido!.Value.Should().Be(new PeriodoDeInscricaoResolvido(Inicio, Fim));
    }

    [Fact(DisplayName = "A janela da fase com o início zerado é recusada sem campo, porque o pedido não a informa")]
    public void JanelaDaFaseComInicioZerado_RecusaSemCampo()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricao(default(DateTimeOffset), Fim), null, null);

        Sequencia(resolvido).Should().Equal(((string?)null, Obrigatorio));
    }

    [Fact(DisplayName = "A janela coerente da fase é o período resolvido")]
    public void JanelaDaFase_Resolve()
    {
        Result<PeriodoDeInscricaoResolvido>? resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricao(Inicio, Fim), null, null);

        resolvido!.Value.Should().Be(new PeriodoDeInscricaoResolvido(Inicio, Fim));
    }

    private static IEnumerable<(string? Campo, string Codigo)> Sequencia(Result<PeriodoDeInscricaoResolvido>? resolvido) =>
        resolvido!.Errors.Select(static e => (e.Field, e.Error.Code));

    private static ProcessoSeletivo ProcessoSemFases() => NovoProcesso();

    private static ProcessoSeletivo ProcessoComFaseDeInscricaoSemJanela() => ProcessoComFaseDeInscricao(null, null);

    private static ProcessoSeletivo ProcessoComFaseDeInscricao(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirCronogramaFases([FaseDeInscricao(inicio, fim)], []).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS Inscrição", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

    private static FaseCronograma FaseDeInscricao(DateTimeOffset? inicio, DateTimeOffset? fim) => FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permiteComplementacao: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: inicio, Fim: fim, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], EmiteParecerIndividual: false, RegraRecurso: null),
        bancasRequeridas: []).Value!;
}
