namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using System.Net.Http.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;

/// <summary>
/// Obtém o token do cliente de serviço da consulta de contas (<c>client_credentials</c>) e o guarda em memória até perto
/// de vencer. Renovações simultâneas são serializadas: quem chega depois reaproveita o token recém-obtido.
/// </summary>
internal sealed partial class TokenDeServicoDasContas : IDisposable
{
    internal const string NomeDoClienteHttp = "contas-por-cpf-token";

    private readonly IHttpClientFactory _clientes;
    private readonly ContasPorCpfOptions _opcoes;
    private readonly TimeProvider _relogio;
    private readonly ILogger<TokenDeServicoDasContas> _logger;
    private readonly SemaphoreSlim _trava = new(initialCount: 1, maxCount: 1);

    private TokenGuardado? _guardado;

    public TokenDeServicoDasContas(
        IHttpClientFactory clientes,
        IOptions<ContasPorCpfOptions> opcoes,
        TimeProvider relogio,
        ILogger<TokenDeServicoDasContas> logger)
    {
        ArgumentNullException.ThrowIfNull(clientes);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(logger);

        _clientes = clientes;
        _opcoes = opcoes.Value;
        _relogio = relogio;
        _logger = logger;
    }

    /// <exception cref="ContasIndisponiveisException">O Keycloak recusou a autenticação ou não devolveu um token válido.</exception>
    public async Task<string> ObterAsync(CancellationToken cancellationToken) =>
        Reaproveitar() ?? await RenovarComExclusividadeAsync(cancellationToken).ConfigureAwait(false);

    private async Task<string> RenovarComExclusividadeAsync(CancellationToken cancellationToken)
    {
        await _trava.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return Reaproveitar() ?? await RenovarAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _trava.Release();
        }
    }

    /// <summary>Esquece o token que o Keycloak recusou, para a próxima chamada pedir outro. Só esquece se ainda for o guardado.</summary>
    public void Descartar(string tokenRecusado)
    {
        TokenGuardado? atual = Volatile.Read(ref _guardado);
        if (atual is not null && string.Equals(atual.Valor, tokenRecusado, StringComparison.Ordinal))
        {
            Interlocked.CompareExchange(ref _guardado, null, atual);
        }
    }

    public void Dispose() => _trava.Dispose();

    private string? Reaproveitar()
    {
        TokenGuardado? atual = Volatile.Read(ref _guardado);
        TimeSpan margem = TimeSpan.FromSeconds(_opcoes.MargemDeRenovacaoDoTokenEmSegundos);

        return atual is not null && _relogio.GetUtcNow() < atual.ExpiraEm - margem ? atual.Valor : null;
    }

    private async Task<string> RenovarAsync(CancellationToken cancellationToken)
    {
        RespostaDoToken resposta = await PedirTokenAsync(cancellationToken).ConfigureAwait(false);

        Volatile.Write(
            ref _guardado,
            new TokenGuardado(resposta.AccessToken, _relogio.GetUtcNow().AddSeconds(resposta.ExpiresInSeconds)));

        return resposta.AccessToken;
    }

    private async Task<RespostaDoToken> PedirTokenAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage resposta = await EnviarPedidoAsync(cancellationToken).ConfigureAwait(false);

        if (!resposta.IsSuccessStatusCode)
        {
            LogAutenticacaoRecusada(_logger, (int)resposta.StatusCode);
            throw new ContasIndisponiveisException();
        }

        RespostaDoToken? conteudo = await resposta.Content
            .ReadFromJsonAsync<RespostaDoToken>(cancellationToken)
            .ConfigureAwait(false);

        return ConferirToken(conteudo);
    }

    private async Task<HttpResponseMessage> EnviarPedidoAsync(CancellationToken cancellationToken)
    {
        using HttpClient cliente = _clientes.CreateClient(NomeDoClienteHttp);
        using HttpRequestMessage requisicao = CriarRequisicao();
        return await cliente.SendAsync(requisicao, cancellationToken).ConfigureAwait(false);
    }

    private RespostaDoToken ConferirToken(RespostaDoToken? conteudo)
    {
        if (conteudo is null || string.IsNullOrWhiteSpace(conteudo.AccessToken) || conteudo.ExpiresInSeconds <= 0)
        {
            LogTokenInvalido(_logger);
            throw new ContasIndisponiveisException();
        }

        return conteudo;
    }

    private HttpRequestMessage CriarRequisicao()
    {
        HttpRequestMessage requisicao = new(HttpMethod.Post, _opcoes.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("grant_type", "client_credentials"),
                new KeyValuePair<string, string>("client_id", _opcoes.ClientId),
                new KeyValuePair<string, string>("client_secret", _opcoes.ClientSecret),
            ]),
        };
        RequisicaoSemRastreamento.Marcar(requisicao);
        return requisicao;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "O Keycloak recusou a autenticação do cliente de serviço da consulta de contas. Status={Status}")]
    private static partial void LogAutenticacaoRecusada(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Error, Message = "O Keycloak respondeu à autenticação do cliente de serviço da consulta de contas sem um token válido.")]
    private static partial void LogTokenInvalido(ILogger logger);

    /// <summary>O token guardado para reaproveitar; o texto do objeto não imprime o valor.</summary>
    internal sealed record TokenGuardado(string Valor, DateTimeOffset ExpiraEm)
    {
        public override string ToString() => nameof(TokenGuardado);
    }

    /// <summary>A resposta do pedido de token; o texto do objeto não imprime o token.</summary>
    internal sealed record RespostaDoToken
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;

        [JsonPropertyName("expires_in")]
        public int ExpiresInSeconds { get; init; }

        public override string ToString() => nameof(RespostaDoToken);
    }
}
