namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Procura a conta pelo CPF na operação de leitura do Keycloak institucional. O CPF viaja só no corpo de um POST, nunca
/// no endereço, e nenhuma falha deixa o CPF, o endereço ou o corpo da resposta na exceção, no registro de execução ou no
/// rastreamento.
/// </summary>
/// <remarks>
/// Contrato esperado da operação do Keycloak: recebe <c>{ "cpf": "&lt;11 dígitos&gt;" }</c>. Só devolve conta habilitada:
/// responde 200 com um único objeto <c>{ "contaId", "nome", "email" }</c>, em que a chave <c>email</c> vem sempre, nula
/// quando a conta não tem, ou 404 para conta ausente, desativada ou ambígua (duas
/// contas para o mesmo CPF). Qualquer outra resposta, o tempo esgotado ou um JSON fora do formato é falha da consulta.
/// </remarks>
internal sealed partial class ContasPorCpfNoKeycloak : IContasPorCpf
{
    internal const string NomeDoClienteHttp = "contas-por-cpf";

    private readonly IHttpClientFactory _clientes;
    private readonly TokenDeServicoDasContas _token;
    private readonly IEmissorDasContas _emissor;
    private readonly ContasPorCpfOptions _opcoes;
    private readonly ILogger<ContasPorCpfNoKeycloak> _logger;

    public ContasPorCpfNoKeycloak(
        IHttpClientFactory clientes,
        TokenDeServicoDasContas token,
        IEmissorDasContas emissor,
        IOptions<ContasPorCpfOptions> opcoes,
        ILogger<ContasPorCpfNoKeycloak> logger)
    {
        ArgumentNullException.ThrowIfNull(clientes);
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(emissor);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(logger);

        _clientes = clientes;
        _token = token;
        _emissor = emissor;
        _opcoes = opcoes.Value;
        _logger = logger;
    }

    public async Task<ContaEncontrada?> ObterAsync(Cpf cpf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cpf);

        try
        {
            return await ConsultarAsync(cpf, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception falha) when (EhFalhaDaConsulta(falha, cancellationToken))
        {
            LogFalhaNaConsulta(_logger, falha.GetType().Name);
            throw new ContasIndisponiveisException();
        }
    }

    // O cancelamento pedido por quem chamou segue como cancelamento; o tempo esgotado do cliente HTTP também chega como
    // cancelamento, mas sem que o pedido de quem chamou tenha sido cancelado.
    private static bool EhFalhaDaConsulta(Exception falha, CancellationToken cancellationToken) =>
        falha switch
        {
            OperationCanceledException => !cancellationToken.IsCancellationRequested,
            HttpRequestException or JsonException or NotSupportedException or IOException or InvalidOperationException
                or EmissorDasContasIndisponivelException => true,
            _ => false,
        };

    private async Task<ContaEncontrada?> ConsultarAsync(Cpf cpf, CancellationToken cancellationToken)
    {
        string token = await _token.ObterAsync(cancellationToken).ConfigureAwait(false);
        using HttpResponseMessage resposta = await EnviarAsync(cpf, token, cancellationToken).ConfigureAwait(false);

        if (resposta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        ConferirSucesso(resposta, token);
        ContaDoKeycloak conta = await LerContaAsync(resposta, cancellationToken).ConfigureAwait(false);
        return await MontarContaAsync(conta, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> EnviarAsync(Cpf cpf, string token, CancellationToken cancellationToken)
    {
        using HttpClient cliente = _clientes.CreateClient(NomeDoClienteHttp);
        using HttpRequestMessage requisicao = CriarRequisicao(cpf, token);
        return await cliente.SendAsync(requisicao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ContaDoKeycloak> LerContaAsync(HttpResponseMessage resposta, CancellationToken cancellationToken) =>
        await resposta.Content.ReadFromJsonAsync<ContaDoKeycloak>(cancellationToken).ConfigureAwait(false)
        ?? throw new ContasIndisponiveisException();

    private HttpRequestMessage CriarRequisicao(Cpf cpf, string token)
    {
        HttpRequestMessage requisicao = new(HttpMethod.Post, _opcoes.CaminhoDaConsulta)
        {
            Content = JsonContent.Create(new PedidoDaConsulta(cpf.Valor)),
        };
        requisicao.Headers.Authorization = new("Bearer", token);
        RequisicaoSemRastreamento.Marcar(requisicao);
        return requisicao;
    }

    private void ConferirSucesso(HttpResponseMessage resposta, string token)
    {
        if (resposta.IsSuccessStatusCode)
        {
            return;
        }

        if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _token.Descartar(token);
        }

        LogRespostaRecusada(_logger, (int)resposta.StatusCode);
        throw new ContasIndisponiveisException();
    }

    private async Task<ContaEncontrada> MontarContaAsync(ContaDoKeycloak conta, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(conta.ContaId) || string.IsNullOrWhiteSpace(conta.Nome))
        {
            throw new ContasIndisponiveisException();
        }

        string emissor = await _emissor.ObterAsync(cancellationToken).ConfigureAwait(false);
        string? email = string.IsNullOrWhiteSpace(conta.Email) ? null : conta.Email.Trim();
        return new ContaEncontrada(emissor, conta.ContaId, conta.Nome.Trim(), email);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A consulta de conta pelo CPF falhou. Falha={Falha}")]
    private static partial void LogFalhaNaConsulta(ILogger logger, string falha);

    [LoggerMessage(Level = LogLevel.Error, Message = "O Keycloak recusou a consulta de conta pelo CPF. Status={Status}")]
    private static partial void LogRespostaRecusada(ILogger logger, int status);

    /// <summary>O corpo enviado ao Keycloak, com o CPF; o texto do objeto não o imprime.</summary>
    internal sealed record PedidoDaConsulta([property: JsonPropertyName("cpf")] string Numero)
    {
        public override string ToString() => nameof(PedidoDaConsulta);
    }

    /// <summary>A conta como o Keycloak a devolve; o texto do objeto não imprime o identificador nem o nome.</summary>
    internal sealed record ContaDoKeycloak
    {
        [JsonPropertyName("contaId")]
        public string? ContaId { get; init; }

        [JsonPropertyName("nome")]
        public string? Nome { get; init; }

        // Obrigatória e anulável: a resposta sem a chave é de uma operação que não devolve o e-mail, e não de uma conta sem ele.
        [JsonRequired]
        [JsonPropertyName("email")]
        public string? Email { get; init; }

        public override string ToString() => nameof(ContaDoKeycloak);
    }
}
