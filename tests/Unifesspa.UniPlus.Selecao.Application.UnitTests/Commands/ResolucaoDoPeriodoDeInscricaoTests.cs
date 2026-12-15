namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O período de inscrição do edital: o que vem do pedido, quando o processo não tem fase que colete inscrição, e o período da fase,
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

    [Fact(DisplayName = "A fase que coleta inscrição sem período não resolve o período nem o recusa, e não lança")]
    public void FaseSemPeriodo_NaoResolveNemRecusaOPeriodo()
    {
        ProcessoSeletivo processo = ProcessoComFaseDeInscricaoSemPeriodo();

        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(processo, null, null);

        resolvido.Recusas.Should().BeEmpty();
        resolvido.Periodo.Should().BeNull();
    }

    [Fact(DisplayName = "O período informado onde a fase o define é recusado em cada campo informado, mesmo com a fase sem período")]
    public void FaseSemPeriodo_PeriodoInformadoContinuaRecusado()
    {
        ProcessoSeletivo processo = ProcessoComFaseDeInscricaoSemPeriodo();

        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(processo, Inicio, Fim);

        Sequencia(resolvido).Should().Equal(
            (ResolucaoDoPeriodoDeInscricao.CampoDoInicio, NaoInformavel), (ResolucaoDoPeriodoDeInscricao.CampoDoFim, NaoInformavel));
        resolvido.Periodo.Should().BeNull();
    }

    [Fact(DisplayName = "Só o campo informado onde a fase define o período é recusado")]
    public void FaseSemPeriodo_SoOFimInformado_RecusaSoOFim()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricaoSemPeriodo(), null, Fim);

        Sequencia(resolvido).Should().Equal((ResolucaoDoPeriodoDeInscricao.CampoDoFim, NaoInformavel));
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o período ausente é recusado em cada campo ausente")]
    public void SemFaseDeColeta_PeriodoAusente_RecusaOsDoisCampos()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), null, null);

        Sequencia(resolvido).Should().Equal(
            (ResolucaoDoPeriodoDeInscricao.CampoDoInicio, SemFaseDeColeta), (ResolucaoDoPeriodoDeInscricao.CampoDoFim, SemFaseDeColeta));
        resolvido.Periodo.Should().BeNull();
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o início ausente e o fim zerado são recusados cada um no seu campo")]
    public void SemFaseDeColeta_InicioAusenteEFimZerado_SomamAsDuasRecusas()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), null, default(DateTimeOffset));

        Sequencia(resolvido).Should().Equal(
            (ResolucaoDoPeriodoDeInscricao.CampoDoInicio, SemFaseDeColeta), (ResolucaoDoPeriodoDeInscricao.CampoDoFim, Obrigatorio));
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o início zerado é recusado no campo do início")]
    public void SemFaseDeColeta_InicioZerado_RecusaOInicio()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), default(DateTimeOffset), Fim);

        Sequencia(resolvido).Should().Equal((ResolucaoDoPeriodoDeInscricao.CampoDoInicio, Obrigatorio));
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o fim antes do início é recusado no campo do fim")]
    public void SemFaseDeColeta_FimAntesDoInicio_RecusaOFim()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), Fim, Inicio);

        Sequencia(resolvido).Should().Equal((ResolucaoDoPeriodoDeInscricao.CampoDoFim, Invalido));
        resolvido.Periodo.Should().BeNull();
    }

    [Fact(DisplayName = "Sem fase que colete inscrição, o período coerente do pedido é resolvido")]
    public void SemFaseDeColeta_PeriodoCoerente_Resolve()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoSemFases(), Inicio, Fim);

        resolvido.Recusas.Should().BeEmpty();
        resolvido.Periodo.Should().Be(new PeriodoDeInscricaoResolvido(Inicio, Fim));
    }

    [Fact(DisplayName = "O período da fase com o início zerado é recusado sem campo, porque o pedido não o informa")]
    public void PeriodoDaFaseComInicioZerado_RecusaSemCampo()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricao(default(DateTimeOffset), Fim), null, null);

        Sequencia(resolvido).Should().Equal(((string?)null, Obrigatorio));
        resolvido.Periodo.Should().BeNull();
    }

    [Fact(DisplayName = "O período coerente da fase é o período resolvido")]
    public void PeriodoDaFase_Resolve()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricao(Inicio, Fim), null, null);

        resolvido.Recusas.Should().BeEmpty();
        resolvido.Periodo.Should().Be(new PeriodoDeInscricaoResolvido(Inicio, Fim));
    }

    [Fact(DisplayName = "O início informado onde a fase define o período é recusado, e o período válido da fase continua resolvido")]
    public void PeriodoDaFaseValido_InicioInformado_RecusaOInicioEResolveOPeriodoDaFase()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricao(Inicio, Fim), Inicio, null);

        Sequencia(resolvido).Should().Equal((ResolucaoDoPeriodoDeInscricao.CampoDoInicio, NaoInformavel));
        resolvido.Periodo.Should().Be(new PeriodoDeInscricaoResolvido(Inicio, Fim));
    }

    [Fact(DisplayName = "O fim informado onde a fase define o período e o período inválido da fase são recusados juntos, nessa ordem")]
    public void PeriodoDaFaseInvalido_FimInformado_SomaAsDuasRecusas()
    {
        PeriodoDeInscricaoConferido resolvido = ResolucaoDoPeriodoDeInscricao.Resolver(ProcessoComFaseDeInscricao(default(DateTimeOffset), Fim), null, Fim);

        Sequencia(resolvido).Should().Equal(
            (ResolucaoDoPeriodoDeInscricao.CampoDoFim, NaoInformavel), ((string?)null, Obrigatorio));
        resolvido.Periodo.Should().BeNull();
    }

    private static IEnumerable<(string? Campo, string Codigo)> Sequencia(PeriodoDeInscricaoConferido resolvido) =>
        resolvido.Recusas.Select(static e => (e.Field, e.Error.Code));

    private static ProcessoSeletivo ProcessoSemFases() => NovoProcesso();

    private static ProcessoSeletivo ProcessoComFaseDeInscricaoSemPeriodo() => ProcessoComFaseDeInscricao(null, null);

    private static ProcessoSeletivo ProcessoComFaseDeInscricao(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirCronogramaFases([FaseDeInscricao(inicio, fim)], [], new([])).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "PS Inscrição", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());

    private static FaseCronograma FaseDeInscricao(DateTimeOffset? inicio, DateTimeOffset? fim) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: inicio, Fim: fim, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;
}
