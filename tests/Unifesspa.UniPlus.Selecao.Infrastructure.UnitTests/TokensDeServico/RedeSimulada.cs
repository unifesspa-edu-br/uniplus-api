namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using System.Collections.Concurrent;
using System.Text;

/// <summary>Substitui só a rede: guarda cada requisição recebida e responde como o teste pedir.</summary>
internal sealed class RedeSimulada(Func<RequisicaoRecebida, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
{
    private readonly ConcurrentQueue<RequisicaoRecebida> _recebidas = new();

    public RedeSimulada(Func<RequisicaoRecebida, Task<HttpResponseMessage>> responder)
        : this((recebida, _) => responder(recebida))
    {
    }

    public RedeSimulada(Func<RequisicaoRecebida, HttpResponseMessage> responder)
        : this(recebida => Task.FromResult(responder(recebida)))
    {
    }

    /// <summary>Recebe cada requisição original assim que ela chega, antes da resposta.</summary>
    public Action<HttpRequestMessage>? AoReceber { get; set; }

    public IReadOnlyList<RequisicaoRecebida> Recebidas => [.. _recebidas];

    public IReadOnlyList<RequisicaoRecebida> RecebidasEm(string servidor) =>
        [.. _recebidas.Where(recebida => recebida.Endereco.Host == servidor)];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string corpo = await LerCorpoAsync(request.Content, cancellationToken);
        RequisicaoRecebida recebida = new(request.RequestUri!, request.Headers.Authorization?.Parameter, corpo);
        _recebidas.Enqueue(recebida);
        AoReceber?.Invoke(request);

        HttpResponseMessage resposta = await responder(recebida, cancellationToken);
        resposta.RequestMessage = request;
        return resposta;
    }

    // Copia o corpo como a rede real faz. ReadAsStringAsync o guardaria em memória e esconderia
    // a falta dessa providência no código testado.
    private static async Task<string> LerCorpoAsync(HttpContent? corpo, CancellationToken cancellationToken)
    {
        if (corpo is null)
        {
            return string.Empty;
        }

        using MemoryStream copia = new();
        await corpo.CopyToAsync(copia, cancellationToken);
        return Encoding.UTF8.GetString(copia.ToArray());
    }
}
