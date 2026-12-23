namespace Unifesspa.UniPlus.Authorization.UnitTests.Decisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;

using static Unifesspa.UniPlus.Authorization.UnitTests.Decisao.CenariosDeDecisao;

public sealed class ConducaoDaBancaCheckTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly VinculosDaBanca Banca = VinculosDaBanca.From(Guid.CreateVersion7(), Guid.CreateVersion7()).Value!;
    private readonly DesignacoesEmMemoria _porta = new();
    private readonly TimeProvider _relogio = new RelogioFixo();

    [Fact]
    public async Task Conducao_PortaConfirma_Aprova()
    {
        _porta.ConducaoDosTrabalhos = true;
        CheckResult resultado = await Verificar(Check(), Recurso());
        resultado.Passou.Should().BeTrue();
    }

    [Fact]
    public async Task Conducao_PortaRecusa_Recusa()
    {
        _porta.ExercicioDaPresidencia = true;
        CheckResult resultado = await Verificar(Check(), Recurso());
        resultado.Motivo.Should().Be(MotivoNegativa.ForaDaDesignacao);
    }

    [Fact]
    public async Task Conducao_SemContexto_Recusa()
    {
        CheckResult resultado = await Verificar(Check(), Resource());
        resultado.Motivo.Should().Be(MotivoNegativa.ContextoObrigatorioAusente);
    }

    [Fact]
    public async Task Conducao_ContextoCompleto_EnviaContextoDoSujeitoERecursoAPorta()
    {
        AuthorizationSubject sujeito = Sujeito();
        using CancellationTokenSource cancelamento = new();

        await Check().CheckAsync(sujeito, Requisito(), Recurso(), Requisicao(), cancelamento.Token);

        _porta.Consultas.Should().Be(1);
        _porta.ConsultaDaFuncao.Should().Be((
            nameof(IDesignacaoDeBanca.ConduzOsTrabalhosAsync),
            sujeito.Usuario.Emissor, sujeito.Usuario.ContaId, Processo, Banca, Agora, cancelamento.Token));
    }

    [Fact]
    public async Task Conducao_SomenteProcessoAusente_RecusaSemConsultarPorta()
    {
        CheckResult resultado = await Verificar(Check(), Resource().ComVinculosDaBanca(Banca));

        resultado.Motivo.Should().Be(MotivoNegativa.ContextoObrigatorioAusente);
        _porta.Consultas.Should().Be(0);
    }

    [Fact]
    public async Task Conducao_SomenteBancaAusente_RecusaSemConsultarPorta()
    {
        CheckResult resultado = await Verificar(Check(), Resource(processoId: Processo));

        resultado.Motivo.Should().Be(MotivoNegativa.ContextoObrigatorioAusente);
        _porta.Consultas.Should().Be(0);
    }

    private ConducaoDaBancaCheck Check() => new(_porta, _relogio);

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private static ResourceContext Recurso() => Resource(processoId: Processo).ComVinculosDaBanca(Banca);

    private static Task<CheckResult> Verificar(ConducaoDaBancaCheck check, ResourceContext recurso) =>
        check.CheckAsync(Sujeito(), Requisito(), recurso, Requisicao(), CancellationToken.None);
}
