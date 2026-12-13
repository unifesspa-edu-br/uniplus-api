namespace Unifesspa.UniPlus.Selecao.Infrastructure.Geo;

using System.Net;

using Microsoft.Extensions.Logging;

using Polly.CircuitBreaker;
using Polly.Timeout;

using Refit;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Implementação de <see cref="IConferenciaEnderecoGeo"/> contra a API real do Geo (issue #1865).
/// Qualquer falha de rede, timeout ou status 5xx — depois de a política de resiliência já ter
/// esgotado as retentativas —, resposta de sucesso sem corpo utilizável e autenticação impossível
/// (inclusive endpoint OAuth não configurado) são FALHA FECHADA: <see cref="ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel"/>,
/// nunca "aceito".
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via DI em GeoClientRegistration.")]
internal sealed partial class ConferenciaEnderecoGeo : IConferenciaEnderecoGeo
{
    private readonly IGeoApi _geo;
    private readonly ILogger<ConferenciaEnderecoGeo> _logger;

    public ConferenciaEnderecoGeo(IGeoApi geo, ILogger<ConferenciaEnderecoGeo> logger)
    {
        ArgumentNullException.ThrowIfNull(geo);
        ArgumentNullException.ThrowIfNull(logger);

        _geo = geo;
        _logger = logger;
    }

    public async Task<Result<string>> ConferirCepAsync(
        string cep, string cidadeCodigoIbgeDeclarada, string ufDeclarada, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cidadeCodigoIbgeDeclarada);
        ArgumentException.ThrowIfNullOrWhiteSpace(ufDeclarada);

        Result<CepResolvido> resolvido = await ResolverCepAsync(cep, cancellationToken).ConfigureAwait(false);
        if (resolvido.IsFailure)
        {
            return Result<string>.Failure(resolvido.Error!);
        }

        return ConferirCepResolvido(resolvido.Value!, cidadeCodigoIbgeDeclarada, ufDeclarada);
    }

    private static Result<string> ConferirCepResolvido(CepResolvido resolvido, string cidadeCodigoIbgeDeclarada, string ufDeclarada)
    {
        bool bate = string.Equals(resolvido.CodigoIbge, cidadeCodigoIbgeDeclarada, StringComparison.Ordinal)
            && string.Equals(resolvido.Uf, ufDeclarada, StringComparison.OrdinalIgnoreCase);
        return bate
            ? Result<string>.Success(resolvido.Cidade)
            : Result<string>.Failure(new DomainError(
                ConferenciaEnderecoGeoErrorCodes.CidadeDivergente,
                "O CEP informado resolve para uma cidade diferente da declarada."));
    }

    public async Task<Result<CepResolvido>> ResolverCepAsync(string cep, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cep);

        ApiResponse<CepResolvidoResponse> resposta;
        try
        {
            resposta = await _geo.ResolverCepAsync(cep, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception excecao) when (excecao is HttpRequestException or TaskCanceledException or TimeoutException
            or TimeoutRejectedException or BrokenCircuitException or GeoAutenticacaoException)
        {
            LogGeoIndisponivel(_logger, "cep", excecao);
            return Result<CepResolvido>.Failure(ErroIndisponivel());
        }
        using (resposta) return InterpretarCep(resposta);
    }

    private Result<CepResolvido> InterpretarCep(ApiResponse<CepResolvidoResponse> resposta)
    {
        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return Result<CepResolvido>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.CepNaoResolve, "O CEP informado não tem cobertura no Geo."));
        if (!resposta.IsSuccessStatusCode)
        {
            RegistrarRespostaSemSucesso(resposta, "cep");
            return Result<CepResolvido>.Failure(ErroIndisponivel());
        }
        if (resposta.Content is not { } corpo || string.IsNullOrWhiteSpace(corpo.Cidade))
        {
            LogRespostaSemCorpo(_logger, "cep", (int)resposta.StatusCode);
            return Result<CepResolvido>.Failure(ErroIndisponivel());
        }
        return Result<CepResolvido>.Success(new CepResolvido(corpo.CodigoIbge, corpo.Cidade, corpo.Uf, corpo.Origem ?? string.Empty));
    }

    public async Task<Result<string>> ConferirMunicipioAsync(
        string cidadeCodigoIbgeDeclarado, string ufDeclarada, CancellationToken cancellationToken = default)
    {
        ValidarMunicipio(cidadeCodigoIbgeDeclarado, ufDeclarada);
        ApiResponse<CidadeDetalheResponse> resposta;
        try
        {
            resposta = await _geo.ObterCidadeAsync(cidadeCodigoIbgeDeclarado, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception excecao) when (excecao is HttpRequestException or TaskCanceledException or TimeoutException
            or TimeoutRejectedException or BrokenCircuitException or GeoAutenticacaoException)
        {
            LogGeoIndisponivel(_logger, "cidade", excecao);
            return Result<string>.Failure(ErroIndisponivel());
        }
        using (resposta) return InterpretarMunicipio(resposta, ufDeclarada);
    }

    private static void ValidarMunicipio(string cidadeCodigoIbgeDeclarado, string ufDeclarada)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cidadeCodigoIbgeDeclarado);
        ArgumentException.ThrowIfNullOrWhiteSpace(ufDeclarada);
    }

    private Result<string> InterpretarMunicipio(ApiResponse<CidadeDetalheResponse> resposta, string ufDeclarada)
    {
        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.MunicipioNaoEncontrado, "O município informado não existe no Geo."));
        if (!resposta.IsSuccessStatusCode)
        {
            RegistrarRespostaSemSucesso(resposta, "cidade");
            return Result<string>.Failure(ErroIndisponivel());
        }
        if (resposta.Content is not { } corpo || string.IsNullOrWhiteSpace(corpo.Nome))
        {
            LogRespostaSemCorpo(_logger, "cidade", (int)resposta.StatusCode);
            return Result<string>.Failure(ErroIndisponivel());
        }
        return CompararMunicipio(corpo, ufDeclarada);
    }

    private static Result<string> CompararMunicipio(CidadeDetalheResponse corpo, string ufDeclarada) =>
        string.Equals(corpo.Uf, ufDeclarada, StringComparison.OrdinalIgnoreCase)
            ? Result<string>.Success(corpo.Nome)
            : Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.MunicipioDivergente,
                "O município informado não pertence à UF declarada."));

    // Sem StatusCode não houve resposta HTTP: o Refit guardou a causa (rede, timeout, autenticação)
    // em Error. O envelope do Refit carrega a requisição — a URI com o CEP ou o município e o header
    // do token —, então só a causa interna vai ao log, nunca o envelope.
    private void RegistrarRespostaSemSucesso(IApiResponse resposta, string recurso)
    {
        if (resposta.StatusCode is null && resposta.Error is { } erro)
        {
            Exception causa = erro is ApiExceptionBase envelope
                ? envelope.InnerException ?? new InvalidOperationException(envelope.Message)
                : erro;
            LogGeoIndisponivel(_logger, recurso, causa);
            return;
        }

        LogRespostaInesperada(_logger, recurso, (int)(resposta.StatusCode ?? default));
    }

    private static DomainError ErroIndisponivel() => new(
        ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel,
        "O serviço de conferência de municípios e endereços não respondeu. Tente de novo em alguns minutos.");

    [LoggerMessage(Level = LogLevel.Warning, Message = "O Geo não respondeu à conferência de {Recurso}.")]
    private static partial void LogGeoIndisponivel(ILogger logger, string recurso, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "O Geo respondeu à conferência de {Recurso} com sucesso ({Status}), mas sem corpo utilizável.")]
    private static partial void LogRespostaSemCorpo(ILogger logger, string recurso, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "O Geo respondeu à conferência de {Recurso} com status inesperado {Status}.")]
    private static partial void LogRespostaInesperada(ILogger logger, string recurso, int status);
}
