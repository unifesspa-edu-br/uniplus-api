namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>
/// Vault de teste em 127.0.0.1, com o que os testes do login precisam controlar e um Vault real não permite:
/// o código de cada resposta, a demora do login e uma operação presa em curso. Enquanto não é ligado, a
/// conexão é recusada.
/// </summary>
internal sealed class VaultSimulado : IDisposable
{
    public const string PrefixoDoToken = "token-de-teste-";
    public const string MensagemDeRecusa = "recusado pelo teste";

    private readonly HttpListener _servidor = new();
    private readonly TaskCompletionSource _liberacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _operacaoRetida = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _logins;
    private int _operacoes;
    private int _tokensVencidos;
    private int _retencoes;
    private int _ultimoLoginVencido;

    public VaultSimulado()
    {
        Endereco = $"http://127.0.0.1:{PortaLivre()}";
        _servidor.Prefixes.Add($"{Endereco}/");
    }

    public string Endereco { get; }

    public int StatusDoLogin { get; set; } = 200;

    public int StatusDaOperacao { get; set; } = 200;

    public TimeSpan DemoraDoLogin { get; set; }

    /// <summary>Token de configuração que este Vault aceita sem login, até <see cref="VencerToken"/>.</summary>
    public const string TokenFixo = "token-fixo-de-teste";

    // A operação que falha antes de chegar ao Vault derruba o teste em vez de deixá-lo parado.
    private static readonly TimeSpan PrazoDaEspera = TimeSpan.FromSeconds(30);

    public int Logins => Volatile.Read(ref _logins);

    public int Operacoes => Volatile.Read(ref _operacoes);

    /// <summary>Completa quando chegam todas as operações marcadas por <see cref="ReterProximasOperacoes"/>.</summary>
    public Task OperacaoRetida => _operacaoRetida.Task.WaitAsync(PrazoDaEspera);

    public void Ligar()
    {
        _servidor.Start();
        _ = AceitarAsync();
    }

    /// <summary>A próxima operação recebe 403, como acontece quando o token vence.</summary>
    public void VencerToken() => Interlocked.Exchange(ref _tokensVencidos, 1);

    /// <summary>Todo token emitido até aqui passa a ser recusado com 403; só o de um login novo é aceito.</summary>
    public void VencerTokensEmitidos() => Volatile.Write(ref _ultimoLoginVencido, Logins);

    /// <summary>A próxima operação só é respondida depois de <see cref="Liberar"/>.</summary>
    public void ReterProximaOperacao() => ReterProximasOperacoes(1);

    /// <summary>As próximas operações só são respondidas depois de <see cref="Liberar"/>.</summary>
    public void ReterProximasOperacoes(int quantidade) => Interlocked.Exchange(ref _retencoes, quantidade);

    public void Liberar() => _liberacao.TrySetResult();

    public void Dispose()
    {
        Liberar();
        _servidor.Close();
    }

    private static int PortaLivre()
    {
        using TcpListener sonda = new(IPAddress.Loopback, 0);
        sonda.Start();
        return ((IPEndPoint)sonda.LocalEndpoint).Port;
    }

    private async Task AceitarAsync()
    {
        while (_servidor.IsListening)
        {
            HttpListenerContext contexto;
            try
            {
                contexto = await _servidor.GetContextAsync();
            }
            catch (Exception excecao) when (excecao is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            _ = AtenderAsync(contexto);
        }
    }

    private async Task AtenderAsync(HttpListenerContext contexto)
    {
        string caminho = contexto.Request.Url!.AbsolutePath;
        (int status, string corpo) = caminho.EndsWith("/login", StringComparison.Ordinal)
            ? await ResponderLoginAsync()
            : await ResponderOperacaoAsync(caminho, contexto.Request.Headers["Authorization"]);

        contexto.Response.StatusCode = status;
        contexto.Response.ContentType = "application/json";
        await contexto.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(corpo));
        contexto.Response.Close();
    }

    private async Task<(int Status, string Corpo)> ResponderLoginAsync()
    {
        int numero = Interlocked.Increment(ref _logins);
        int status = StatusDoLogin;
        await Task.Delay(DemoraDoLogin);
        return status == 200
            ? (200, $$$"""{"auth":{"client_token":"{{{PrefixoDoToken}}}{{{numero}}}","lease_duration":3600}}""")
            : (status, $$"""{"errors":["{{MensagemDeRecusa}}"]}""");
    }

    private async Task<(int Status, string Corpo)> ResponderOperacaoAsync(string caminho, string? autorizacao)
    {
        Interlocked.Increment(ref _operacoes);
        await AguardarSeRetidaAsync();
        int status = TokenVencido(autorizacao) ? 403 : StatusDaOperacao;
        if (status != 200)
        {
            return (status, $$"""{"errors":["{{MensagemDeRecusa}}"]}""");
        }

        return caminho.Contains("/hmac/", StringComparison.Ordinal)
            ? (200, """{"data":{"hmac":"vault:v1:AAAA"}}""")
            : (200, """{"data":{"ciphertext":"vault:v1:AAAA"}}""");
    }

    private async Task AguardarSeRetidaAsync()
    {
        int aindaPorChegar = Interlocked.Decrement(ref _retencoes);
        if (aindaPorChegar < 0)
        {
            return;
        }

        if (aindaPorChegar == 0)
        {
            _operacaoRetida.TrySetResult();
        }

        await _liberacao.Task;
    }

    private bool TokenVencido(string? autorizacao) =>
        Interlocked.Exchange(ref _tokensVencidos, 0) == 1
        || (autorizacao != $"Bearer {TokenFixo}" && LoginQueEmitiu(autorizacao) <= Volatile.Read(ref _ultimoLoginVencido));

    // Operação sem token emitido por este Vault conta como vencida: login 0 é sempre recusado.
    private static int LoginQueEmitiu(string? autorizacao) =>
        autorizacao?.Split(PrefixoDoToken) is ["Bearer ", string numero]
            ? int.Parse(numero, CultureInfo.InvariantCulture)
            : 0;
}
