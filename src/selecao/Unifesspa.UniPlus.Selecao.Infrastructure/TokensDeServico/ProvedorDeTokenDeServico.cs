namespace Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;

/// <summary>
/// Guarda o token de acesso com que o Uni+ consulta outro serviço (<c>client_credentials</c>, Keycloak) e o renova
/// antes de vencer. Cada serviço consultado tem a sua classe concreta, com token, credencial e exceção próprios.
/// </summary>
/// <remarks>
/// A validade vem de <c>expires_in</c>, que o Keycloak sempre devolve, sem decodificar o token. Quando vários pedidos
/// encontram o token vencido, o primeiro renova e os demais aguardam e reaproveitam.
/// </remarks>
internal abstract partial class ProvedorDeTokenDeServico : IDisposable
{
    private readonly IHttpClientFactory _clientes;
    private readonly string _nomeDoClienteHttp;
    private readonly CredencialDeServico _credencial;
    private readonly ILogger _logger;
    private readonly TimeProvider _relogio;
    private readonly SemaphoreSlim _trava = new(initialCount: 1, maxCount: 1);

    private TokenGuardado? _guardado;

    protected ProvedorDeTokenDeServico(
        IHttpClientFactory clientes, string nomeDoClienteHttp, CredencialDeServico credencial, ILogger logger, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(clientes);
        ArgumentException.ThrowIfNullOrWhiteSpace(nomeDoClienteHttp);
        ArgumentNullException.ThrowIfNull(credencial);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(relogio);

        _clientes = clientes;
        _nomeDoClienteHttp = nomeDoClienteHttp;
        _credencial = credencial;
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
            return await RenovarSeAindaPrecisarAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _trava.Release();
        }
    }

    /// <summary>Descarta o token que o serviço recusou, para que o próximo pedido renove. Só descarta se ainda for o guardado.</summary>
    public async Task DescartarAsync(string tokenRecusado, CancellationToken cancellationToken)
    {
        await _trava.WaitAsync(cancellationToken).ConfigureAwait(false);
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

    public void Dispose() => _trava.Dispose();

    /// <summary>A exceção que quem consulta este serviço reconhece como falha de autenticação.</summary>
    protected abstract Exception CriarFalha(string mensagem, Exception? causa);

    private bool TentarReaproveitar([NotNullWhen(true)] out string? token)
    {
        // Leitura fora da trava: token e validade vêm do mesmo registro, publicado de uma vez só.
        TokenGuardado? guardado = Volatile.Read(ref _guardado);

        if (guardado is not null && _relogio.GetUtcNow() < guardado.ExpiraEm - _credencial.MargemDeRenovacao)
        {
            token = guardado.Valor;
            return true;
        }

        token = null;
        return false;
    }

    // Enquanto este pedido aguardava, outro pode ter renovado o token.
    private async Task<string> RenovarSeAindaPrecisarAsync(CancellationToken cancellationToken) =>
        TentarReaproveitar(out string? renovadoPorOutro)
            ? renovadoPorOutro
            : await RenovarAsync(cancellationToken).ConfigureAwait(false);

    private async Task<string> RenovarAsync(CancellationToken cancellationToken)
    {
        TokenEndpointResponse resposta = await AutenticarAsync(cancellationToken).ConfigureAwait(false);

        Volatile.Write(
            ref _guardado,
            new TokenGuardado(resposta.AccessToken, _relogio.GetUtcNow().AddSeconds(resposta.ExpiresInSeconds)));

        LogTokenRenovado(_logger, _credencial.Servico, _credencial.ClientId, resposta.ExpiresInSeconds);

        return resposta.AccessToken;
    }

    private async Task<TokenEndpointResponse> AutenticarAsync(CancellationToken cancellationToken)
    {
        Uri endereco = ConferirEnderecoDoToken();
        ConferirClienteESegredo();

        using HttpClient cliente = _clientes.CreateClient(_nomeDoClienteHttp);
        using FormUrlEncodedContent pedido = MontarPedidoDeToken();
        using HttpResponseMessage resposta = await cliente
            .PostAsync(endereco, pedido, cancellationToken)
            .ConfigureAwait(false);

        ConferirAceite(resposta);
        TokenEndpointResponse? conteudo = await LerConteudoAsync(resposta.Content, cancellationToken).ConfigureAwait(false);

        return ConferirToken(conteudo);
    }

    // A configuração ausente não impede a aplicação de subir: só vira falha aqui, quando alguém pede o token.
    private Uri ConferirEnderecoDoToken()
    {
        if (!Uri.TryCreate(_credencial.EnderecoDoToken, UriKind.Absolute, out Uri? endereco)
            || (endereco.Scheme != Uri.UriSchemeHttp && endereco.Scheme != Uri.UriSchemeHttps))
        {
            throw CriarFalha(
                $"{_credencial.Secao}:TokenEndpoint não está configurado com uma URL HTTP/HTTPS absoluta válida.", causa: null);
        }

        return endereco;
    }

    private void ConferirClienteESegredo()
    {
        if (string.IsNullOrWhiteSpace(_credencial.ClientId) || string.IsNullOrWhiteSpace(_credencial.Segredo))
        {
            throw CriarFalha(
                $"{_credencial.Secao}:ClientId e {_credencial.Secao}:ClientSecret são obrigatórios para autenticar no {_credencial.Servico}.",
                causa: null);
        }
    }

    private FormUrlEncodedContent MontarPedidoDeToken()
    {
        List<KeyValuePair<string, string>> campos =
        [
            new("grant_type", "client_credentials"),
            new("client_id", _credencial.ClientId),
            new("client_secret", _credencial.Segredo),
        ];
        if (!string.IsNullOrWhiteSpace(_credencial.Escopo))
        {
            campos.Add(new("scope", _credencial.Escopo));
        }

        return new FormUrlEncodedContent(campos);
    }

    private void ConferirAceite(HttpResponseMessage resposta)
    {
        if (resposta.IsSuccessStatusCode)
        {
            return;
        }

        int status = (int)resposta.StatusCode;
        LogAutenticacaoRecusada(_logger, _credencial.Servico, _credencial.ClientId, status);

        throw CriarFalha(
            $"O Keycloak recusou a autenticação client_credentials do cliente do {_credencial.Servico} com status {status}.",
            causa: null);
    }

    private async Task<TokenEndpointResponse?> LerConteudoAsync(HttpContent corpo, CancellationToken cancellationToken)
    {
        try
        {
            return await corpo.ReadFromJsonAsync<TokenEndpointResponse>(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception excecao) when (excecao is JsonException or NotSupportedException)
        {
            throw CriarFalha(
                $"O Keycloak respondeu à autenticação do cliente do {_credencial.Servico} com um corpo fora do contrato.", excecao);
        }
    }

    private TokenEndpointResponse ConferirToken(TokenEndpointResponse? conteudo)
    {
        if (conteudo is null || string.IsNullOrWhiteSpace(conteudo.AccessToken) || conteudo.ExpiresInSeconds <= 0)
        {
            throw CriarFalha(
                $"O Keycloak respondeu à autenticação do cliente do {_credencial.Servico} sem um access_token válido.", causa: null);
        }

        return conteudo;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Token de acesso ao {Servico} renovado. ClientId={ClientId} ExpiresInSeconds={ExpiresInSeconds}")]
    private static partial void LogTokenRenovado(ILogger logger, string servico, string clientId, int expiresInSeconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "O Keycloak recusou a autenticação client_credentials do cliente do {Servico}. ClientId={ClientId} Status={Status}")]
    private static partial void LogAutenticacaoRecusada(ILogger logger, string servico, string clientId, int status);

    private sealed record TokenGuardado(string Valor, DateTimeOffset ExpiraEm)
    {
        public override string ToString() => nameof(TokenGuardado);
    }

    // Classe, e não record: o texto gerado para o record incluiria o token.
    private sealed class TokenEndpointResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresInSeconds { get; init; }
    }
}
