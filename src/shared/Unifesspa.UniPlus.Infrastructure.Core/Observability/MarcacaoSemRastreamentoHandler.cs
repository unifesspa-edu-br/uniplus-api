namespace Unifesspa.UniPlus.Infrastructure.Core.Observability;

/// <summary>Marca cada requisição do cliente HTTP para que o rastreamento das chamadas de saída a ignore.</summary>
internal sealed class MarcacaoSemRastreamentoHandler : DelegatingHandler
{
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequisicaoSemRastreamento.Marcar(request);
        return base.Send(request, cancellationToken);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequisicaoSemRastreamento.Marcar(request);
        return base.SendAsync(request, cancellationToken);
    }
}
