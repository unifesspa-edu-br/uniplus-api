namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Observability;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Events;

public sealed class RepublicarRecursosSemJulgamentoCommandHandlerTests : IDisposable
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly RecursoSemJulgamento MaisAntigo = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Agora.AddHours(-3));
    private static readonly RecursoSemJulgamento MaisNovo = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Agora.AddHours(-1));

    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();
    private readonly FakeTimeProvider _relogio = new(Agora);
    private readonly LoggerCapturadoDeTeste<RepublicarRecursosSemJulgamentoCommand> _log = new();
    private readonly MetricasDosRecursosSemJulgamento _metricas;

    public RepublicarRecursosSemJulgamentoCommandHandlerTests() => _metricas = new(_relogio);

    [Fact(DisplayName = "Procura os recursos que esperam há mais que a idade mínima, até o limite configurado")]
    public async Task Procura_UsaAIdadeMinimaEOLimite()
    {
        Achar();

        await ExecutarAsync(new() { IdadeMinima = TimeSpan.FromMinutes(20), Limite = 7 });

        await _julgamentos.Received(1).ListarRecursosSemJulgamentoAsync(Agora.AddMinutes(-20), 7, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Publica de novo o recebimento de cada recurso, com o instante em que ele passou a esperar")]
    public async Task RecursosSemJulgamento_PublicaUmaMensagemPorRecurso()
    {
        Achar(MaisAntigo, MaisNovo);

        (Result<int> resposta, IEnumerable<object> mensagens) = await ExecutarAsync();

        resposta.Value.Should().Be(2);
        mensagens.Cast<RecursoApresentadoEvent>()
            .Select(static mensagem => new RecursoSemJulgamento(mensagem.ProcessoSeletivoId, mensagem.RecursoId, mensagem.OccurredOn))
            .Should().Equal(MaisAntigo, MaisNovo);
    }

    [Fact(DisplayName = "Avisa uma vez, com a quantidade e o recurso que espera há mais tempo")]
    public async Task RecursosSemJulgamento_AvisaComOMaisAntigo()
    {
        Achar(MaisAntigo, MaisNovo);

        await ExecutarAsync();

        RegistroDeLog aviso = _log.Registros.Should().ContainSingle().Subject;
        aviso.Nivel.Should().Be(LogLevel.Warning);
        (aviso.Propriedades["Quantidade"], aviso.Propriedades["RecursoId"], aviso.Propriedades["RecebidoEm"])
            .Should().Be((2, MaisAntigo.RecursoId, MaisAntigo.RecebidoEm));
    }

    [Fact(DisplayName = "Sem recurso sem julgamento, não publica nem avisa")]
    public async Task NadaPendente_NaoPublicaNemAvisa()
    {
        Achar();

        (Result<int> resposta, IEnumerable<object> mensagens) = await ExecutarAsync();

        resposta.Value.Should().Be(0);
        mensagens.Should().BeEmpty();
        _log.Registros.Should().BeEmpty();
    }

    [Fact(DisplayName = "O que a procura achou fica na métrica")]
    public async Task RecursosSemJulgamento_FicamNaMetrica()
    {
        using ColetorDeMedidas coletor = new(_metricas.Medidor);
        Achar(MaisAntigo, MaisNovo);

        await ExecutarAsync();

        coletor.Ultima("uniplus.selecao.recursos_sem_julgamento").Should().Be(2);
        coletor.Ultima("uniplus.selecao.recursos_sem_julgamento.idade_mais_antigo").Should().Be(3 * 60 * 60);
    }

    public void Dispose() => _metricas.Dispose();

    private void Achar(params RecursoSemJulgamento[] recursos) => _julgamentos
        .ListarRecursosSemJulgamentoAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
        .Returns(recursos);

    private Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> ExecutarAsync(
        RepublicacaoDosRecursosSemJulgamentoOptions? opcoes = null) => RepublicarRecursosSemJulgamentoCommandHandler.Handle(
            new RepublicarRecursosSemJulgamentoCommand(), _julgamentos, Options.Create(opcoes ?? new()), _metricas, _relogio, _log,
            CancellationToken.None);
}
