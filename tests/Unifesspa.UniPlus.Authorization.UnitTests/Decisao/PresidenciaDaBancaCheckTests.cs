namespace Unifesspa.UniPlus.Authorization.UnitTests.Decisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Enums;

using static Unifesspa.UniPlus.Authorization.UnitTests.Decisao.CenariosDeDecisao;

public sealed class PresidenciaDaBancaCheckTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly VinculosDaBanca Banca = VinculosDaBanca.From(Guid.CreateVersion7(), Guid.CreateVersion7()).Value!;
    private readonly DesignacoesEmMemoria _porta = new();
    private readonly TimeProvider _relogio = new RelogioFixo();

    [Fact]
    public async Task Presidencia_PessoaComDesignacaoDePresidencia_Aprova()
    {
        _porta.DesignacaoDePresidencia = true;
        CheckResult resultado = await Verificar(new PresidenciaDaBancaCheck(_porta, _relogio), Recurso());
        resultado.Passou.Should().BeTrue();
    }

    [Fact]
    public async Task Presidencia_IntegranteSemDesignacaoDePresidencia_Recusa()
    {
        CheckResult resultado = await Verificar(new PresidenciaDaBancaCheck(_porta, _relogio), Recurso());
        resultado.Motivo.Should().Be(MotivoNegativa.ForaDaDesignacao);
    }

    [Fact]
    public async Task Presidencia_SemContexto_Recusa()
    {
        CheckResult resultado = await Verificar(new PresidenciaDaBancaCheck(_porta, _relogio), Resource());
        resultado.Motivo.Should().Be(MotivoNegativa.ContextoObrigatorioAusente);
    }

    [Fact]
    public async Task Exercicio_PortaConfirmaExercicio_Aprova()
    {
        _porta.ExercicioDaPresidencia = true;
        CheckResult resultado = await Verificar(new ExercicioDaPresidenciaDaBancaCheck(_porta, _relogio), Recurso());
        resultado.Passou.Should().BeTrue();
    }

    [Fact]
    public async Task Exercicio_PortaRecusaExercicio_Recusa()
    {
        CheckResult resultado = await Verificar(new ExercicioDaPresidenciaDaBancaCheck(_porta, _relogio), Recurso());
        resultado.Motivo.Should().Be(MotivoNegativa.ForaDaDesignacao);
    }

    [Fact]
    public async Task Exercicio_SemContexto_Recusa()
    {
        CheckResult resultado = await Verificar(new ExercicioDaPresidenciaDaBancaCheck(_porta, _relogio), Resource());
        resultado.Motivo.Should().Be(MotivoNegativa.ContextoObrigatorioAusente);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Check_ContextoCompleto_EnviaContextoDoSujeitoERecursoAPorta(bool exercicio)
    {
        AuthorizationSubject sujeito = Sujeito();
        using CancellationTokenSource cancelamento = new();
        IPermissaoCheck check = CriarCheck(exercicio);

        await check.CheckAsync(sujeito, Requisito(), Recurso(), Requisicao(), cancelamento.Token);

        _porta.Consultas.Should().Be(1);
        _porta.ConsultaDePresidencia.Should().Be((
            exercicio ? nameof(IDesignacaoDeBanca.ExercePresidenciaAsync) : nameof(IDesignacaoDeBanca.TemDesignacaoDePresidenciaVigenteAsync),
            sujeito.Usuario.Emissor, sujeito.Usuario.ContaId, Processo, Banca, Agora, cancelamento.Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Check_SomenteProcessoAusente_RecusaSemConsultarPorta(bool exercicio)
    {
        CheckResult resultado = await Verificar(CriarCheck(exercicio), Resource().ComVinculosDaBanca(Banca));

        resultado.Motivo.Should().Be(MotivoNegativa.ContextoObrigatorioAusente);
        _porta.Consultas.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Check_SomenteBancaAusente_RecusaSemConsultarPorta(bool exercicio)
    {
        CheckResult resultado = await Verificar(CriarCheck(exercicio), Resource(processoId: Processo));

        resultado.Motivo.Should().Be(MotivoNegativa.ContextoObrigatorioAusente);
        _porta.Consultas.Should().Be(0);
    }

    private IPermissaoCheck CriarCheck(bool exercicio) => exercicio
        ? new ExercicioDaPresidenciaDaBancaCheck(_porta, _relogio)
        : new PresidenciaDaBancaCheck(_porta, _relogio);

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private static ResourceContext Recurso() => Resource(processoId: Processo).ComVinculosDaBanca(Banca);

    private static Task<CheckResult> Verificar(IPermissaoCheck check, ResourceContext recurso) =>
        check.CheckAsync(Sujeito(), Requisito(), recurso, Requisicao(), CancellationToken.None);
}
