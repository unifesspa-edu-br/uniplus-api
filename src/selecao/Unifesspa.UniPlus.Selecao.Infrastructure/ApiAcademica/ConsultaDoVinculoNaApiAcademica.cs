namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Polly.CircuitBreaker;
using Polly.Timeout;

using Refit;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Consulta o vínculo ativo na API acadêmica. Nenhuma falha deixa CPF, token ou corpo no registro de execução: só o status
/// ou o tipo da causa.
/// </summary>
internal sealed partial class ConsultaDoVinculoNaApiAcademica : IConsultaDoVinculoAtivo
{
    private static readonly JsonSerializerOptions Leitura = new() { AllowDuplicateProperties = false };

    private readonly IVinculoAcademicoApi _api;
    private readonly TimeSpan _tempoTotal;
    private readonly TimeProvider _relogio;
    private readonly ILogger<ConsultaDoVinculoNaApiAcademica> _logger;

    public ConsultaDoVinculoNaApiAcademica(
        IVinculoAcademicoApi api,
        IOptions<ApiAcademicaOptions> opcoes,
        TimeProvider relogio,
        ILogger<ConsultaDoVinculoNaApiAcademica> logger)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(logger);

        _api = api;
        _tempoTotal = TimeSpan.FromSeconds(opcoes.Value.TimeoutTotalEmSegundos);
        _relogio = relogio;
        _logger = logger;
    }

    public async Task<ResultadoDaConsultaDoVinculo> ConsultarAsync(IReadOnlyCollection<Cpf> cpfs, CancellationToken cancellationToken)
    {
        QuantidadeDeCpfs.Conferir(cpfs);

        try
        {
            return await ConsultarNoPrazoAsync([.. cpfs.Distinct()], cancellationToken).ConfigureAwait(false);
        }
        catch (Exception falha) when (MotivoDaFalha(CausaDa(falha)) is { } motivo)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LogFalhaNaConsulta(_logger, motivo, CausaDa(falha).GetType().Name);
            return new VinculosNaoObtidos(motivo);
        }
    }

    // Os limites do cliente HTTP terminam quando chega o cabeçalho da resposta. Este prazo cobre também a leitura do
    // corpo, que sem ele poderia esperar para sempre.
    private async Task<ResultadoDaConsultaDoVinculo> ConsultarNoPrazoAsync(Cpf[] cpfs, CancellationToken cancellationToken)
    {
        using CancellationTokenSource prazo = new(_tempoTotal, _relogio);
        using CancellationTokenSource limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, prazo.Token);

        ConsultaDeVinculoRequest pedido = new([.. cpfs.Select(static cpf => cpf.Valor)]);
        using HttpResponseMessage resposta = await _api.ConsultarAsync(pedido, limite.Token).ConfigureAwait(false);

        return resposta.StatusCode == HttpStatusCode.OK
            ? await LerVinculosAsync(resposta, cpfs, limite.Token).ConfigureAwait(false)
            : RecusarPeloStatus(resposta.StatusCode);
    }

    private async Task<ResultadoDaConsultaDoVinculo> LerVinculosAsync(
        HttpResponseMessage resposta, Cpf[] cpfs, CancellationToken cancellationToken)
    {
        using Stream corpo = await resposta.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        ConsultaDeVinculoResponse? conteudo = await JsonSerializer
            .DeserializeAsync<ConsultaDeVinculoResponse>(corpo, Leitura, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<VinculoNaPosicao?> vinculos = conteudo?.Resultados ?? [];
        if (!UmPorPosicao(vinculos, cpfs.Length))
        {
            LogPosicoesForaDoPedido(_logger, cpfs.Length, vinculos.Count);
            return new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.RespostaInesperada);
        }

        return new VinculosObtidos(vinculos.OfType<VinculoNaPosicao>().ToDictionary(
            vinculo => cpfs[vinculo.Posicao], static vinculo => vinculo.PossuiVinculoAtivoDeGraduacao));
    }

    private static bool UmPorPosicao(IReadOnlyList<VinculoNaPosicao?> vinculos, int quantidade) =>
        vinculos.Select(static vinculo => vinculo?.Posicao).Order()
            .SequenceEqual(Enumerable.Range(0, quantidade).Select(static posicao => (int?)posicao));

    private VinculosNaoObtidos RecusarPeloStatus(HttpStatusCode status)
    {
        MotivoDaConsultaNaoObtida motivo = status switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => MotivoDaConsultaNaoObtida.AcessoRecusado,
            >= HttpStatusCode.InternalServerError => MotivoDaConsultaNaoObtida.Indisponivel,
            _ => MotivoDaConsultaNaoObtida.RespostaInesperada,
        };

        LogRespostaRecusada(_logger, motivo, (int)status);
        return new VinculosNaoObtidos(motivo);
    }

    // A exceção do Refit carrega a requisição com os CPFs: só a causa interessa.
    private static Exception CausaDa(Exception falha) =>
        falha is ApiExceptionBase { InnerException: { } causa } ? causa : falha;

    // Sem motivo reconhecido, a exceção é defeito do próprio código e segue para quem chamou.
    private static MotivoDaConsultaNaoObtida? MotivoDaFalha(Exception causa) => causa switch
    {
        OperationCanceledException or TimeoutRejectedException => MotivoDaConsultaNaoObtida.TempoEsgotado,
        ApiAcademicaAutenticacaoException => MotivoDaConsultaNaoObtida.AcessoRecusado,
        HttpRequestException or BrokenCircuitException or IOException => MotivoDaConsultaNaoObtida.Indisponivel,
        JsonException => MotivoDaConsultaNaoObtida.RespostaInesperada,
        _ => null,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "A consulta do vínculo ativo na API acadêmica falhou. Motivo={Motivo} Causa={Causa}")]
    private static partial void LogFalhaNaConsulta(ILogger logger, MotivoDaConsultaNaoObtida motivo, string causa);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A API acadêmica não atendeu à consulta do vínculo ativo. Motivo={Motivo} Status={Status}")]
    private static partial void LogRespostaRecusada(ILogger logger, MotivoDaConsultaNaoObtida motivo, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A API acadêmica não respondeu uma vez por CPF na consulta do vínculo ativo. Enviados={Enviados} Respondidos={Respondidos}")]
    private static partial void LogPosicoesForaDoPedido(ILogger logger, int enviados, int respondidos);
}
