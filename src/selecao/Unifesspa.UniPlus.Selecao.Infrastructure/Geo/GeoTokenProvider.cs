namespace Unifesspa.UniPlus.Selecao.Infrastructure.Geo;

using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

/// <summary>
/// Guarda o token de acesso M2M ao Geo (client_credentials, Keycloak) e o renova antes de vencer.
/// </summary>
/// <remarks>
/// Mesmo desenho de <c>OAuthBearerAuthenticationHeaderValueProvider</c> (Schema Registry): a
/// validade vem de <c>expires_in</c> da própria resposta do token endpoint — Keycloak sempre o
/// devolve —, não de decodificar o JWT (diferente do <c>SigaaTokenProvider</c>, cuja origem não
/// declara validade e por isso lê o <c>exp</c> do token). Renovações concorrentes são serializadas
/// por <see cref="SemaphoreSlim"/>: a primeira requisição que encontra o token vencido renova, as
/// demais aguardam e reaproveitam.
/// </remarks>
internal sealed partial class GeoTokenProvider : IDisposable
{
    /// <summary>Nome do cliente HTTP que fala com o endpoint de token — à parte do cliente de consulta ao Geo.</summary>
    internal const string NomeDoClienteHttp = "geo-autenticacao";

    private readonly IHttpClientFactory _clientes;
    private readonly GeoOptions _opcoes;
    private readonly ILogger<GeoTokenProvider> _logger;
    private readonly TimeProvider _relogio;
    private readonly SemaphoreSlim _trava = new(initialCount: 1, maxCount: 1);

    private TokenGuardado? _guardado;
    private bool _descartado;

    public GeoTokenProvider(
        IHttpClientFactory clientes, IOptions<GeoOptions> opcoes, ILogger<GeoTokenProvider> logger, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(clientes);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(relogio);

        _clientes = clientes;
        _opcoes = opcoes.Value;
        _logger = logger;
        _relogio = relogio;
    }

    public async Task<string> ObterAsync(CancellationToken cancellationToken)
    {
        if (TentarReaproveitar(out string? vigente))
        {
            return vigente;
        }

        await _trava.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (TentarReaproveitar(out string? renovadoPorOutra))
            {
                return renovadoPorOutra;
            }

            TokenEndpointResponse resposta = await AutenticarAsync(cancellationToken).ConfigureAwait(false);

            Volatile.Write(
                ref _guardado,
                new TokenGuardado(resposta.AccessToken, _relogio.GetUtcNow().AddSeconds(resposta.ExpiresInSeconds)));

            LogTokenRenovado(_logger, _opcoes.OAuth.ClientId, resposta.ExpiresInSeconds);

            return resposta.AccessToken;
        }
        finally
        {
            _trava.Release();
        }
    }

    /// <summary>Descarta o token que o Geo recusou, para que a próxima requisição renove. Só descarta se ainda for o guardado.</summary>
    public void Descartar(string tokenRecusado)
    {
        _trava.Wait();
        try
        {
            if (string.Equals(_guardado?.Valor, tokenRecusado, StringComparison.Ordinal))
            {
                Volatile.Write(ref _guardado, null);
            }
        }
        finally
        {
            _trava.Release();
        }
    }

    private bool TentarReaproveitar([NotNullWhen(true)] out string? token)
    {
        // Leitura fora da trava: token e validade vêm do mesmo registro, publicado de uma vez só.
        TokenGuardado? guardado = Volatile.Read(ref _guardado);
        TimeSpan margem = TimeSpan.FromSeconds(_opcoes.OAuth.MargemDeRenovacaoEmSegundos);

        if (guardado is not null && _relogio.GetUtcNow() < guardado.ExpiraEm - margem)
        {
            token = guardado.Valor;
            return true;
        }

        token = null;
        return false;
    }

    private async Task<TokenEndpointResponse> AutenticarAsync(CancellationToken cancellationToken)
    {
        Uri endpoint = ValidarConfiguracao();

        using HttpClient cliente = _clientes.CreateClient(NomeDoClienteHttp);

        List<KeyValuePair<string, string>> formulario =
        [
            new("grant_type", "client_credentials"),
            new("client_id", _opcoes.OAuth.ClientId),
            new("client_secret", _opcoes.OAuth.ClientSecret),
        ];
        if (!string.IsNullOrWhiteSpace(_opcoes.OAuth.Scope))
        {
            formulario.Add(new("scope", _opcoes.OAuth.Scope));
        }

        using FormUrlEncodedContent corpo = new(formulario);
        using HttpResponseMessage resposta = await cliente
            .PostAsync(endpoint, corpo, cancellationToken)
            .ConfigureAwait(false);

        if (!resposta.IsSuccessStatusCode)
        {
            int status = (int)resposta.StatusCode;
            LogAutenticacaoRecusada(_logger, _opcoes.OAuth.ClientId, status);

            throw new GeoAutenticacaoException(
                $"O Keycloak recusou a autenticação client_credentials do cliente do Geo com status {status}.");
        }

        TokenEndpointResponse? conteudo;
        try
        {
            conteudo = await resposta.Content
                .ReadFromJsonAsync<TokenEndpointResponse>(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception excecao) when (excecao is JsonException or NotSupportedException)
        {
            throw new GeoAutenticacaoException(
                "O Keycloak respondeu à autenticação do cliente do Geo com um corpo fora do contrato.", excecao);
        }

        if (conteudo is null || string.IsNullOrWhiteSpace(conteudo.AccessToken) || conteudo.ExpiresInSeconds <= 0)
        {
            throw new GeoAutenticacaoException("O Keycloak respondeu à autenticação do cliente do Geo sem um access_token válido.");
        }

        return conteudo;
    }

    /// <summary>
    /// A seção <c>Geo:OAuth</c> é opcional na configuração (ver <see cref="GeoOAuthOptions"/>): a
    /// ausência de endpoint ou de credencial só aparece aqui, quando alguém chama o Geo, e vira
    /// <see cref="GeoAutenticacaoException"/> — que a conferência traduz em falha fechada.
    /// </summary>
    private Uri ValidarConfiguracao()
    {
        GeoOAuthOptions oauth = _opcoes.OAuth;

        if (!Uri.TryCreate(oauth.TokenEndpoint, UriKind.Absolute, out Uri? endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new GeoAutenticacaoException(
                "Geo:OAuth:TokenEndpoint não está configurado com uma URL HTTP/HTTPS absoluta válida.");
        }

        if (string.IsNullOrWhiteSpace(oauth.ClientId) || string.IsNullOrWhiteSpace(oauth.ClientSecret))
        {
            throw new GeoAutenticacaoException("Geo:OAuth:ClientId e Geo:OAuth:ClientSecret são obrigatórios para autenticar no Geo.");
        }

        return endpoint;
    }

    public void Dispose()
    {
        if (_descartado)
        {
            return;
        }

        _trava.Dispose();
        _descartado = true;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Token de acesso ao Geo renovado. ClientId={ClientId} ExpiresInSeconds={ExpiresInSeconds}")]
    private static partial void LogTokenRenovado(ILogger logger, string clientId, int expiresInSeconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "O Keycloak recusou a autenticação client_credentials do cliente do Geo. ClientId={ClientId} Status={Status}")]
    private static partial void LogAutenticacaoRecusada(ILogger logger, string clientId, int status);

    private sealed record TokenGuardado(string Valor, DateTimeOffset ExpiraEm)
    {
        public override string ToString() => nameof(TokenGuardado);
    }

    private sealed record TokenEndpointResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresInSeconds { get; init; }
    }
}
