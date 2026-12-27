namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

/// <summary>O que muda, no documento do resultado, conforme a origem dos dados: as travas, o que se confere de novo e o que se lê.</summary>
/// <remarks>Não autoriza: quem chama decide a permissão antes de qualquer leitura (ADR-0078).</remarks>
internal interface IOrigemDoDocumento
{
    /// <summary>
    /// Trava a origem até o fim da transação, antes de o pedido ser registrado. De dois pedidos da mesma lista, o segundo só segue depois
    /// que o primeiro terminou.
    /// </summary>
    Task TravarPedidoAsync(Guid processoId, CancellationToken cancellationToken);

    /// <summary>Confere de novo, já com a trava, o que pode ter mudado desde a conferência do pedido.</summary>
    /// <param name="instante">Lido depois da trava.</param>
    /// <returns>Quem assina o documento, ou o que passou a impedir o pedido.</returns>
    Task<Result<AssinantesDaEmissao>> ReconferirAsync(PedidoConferido pedido, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>Lê os dados de um documento já pedido como estão agora, sem decifrar nome.</summary>
    Task<Result<DadosDaOrigem>> LerAsync(DocumentoDoResultado documento, CancellationToken cancellationToken);

    /// <summary>Trava a origem até o fim da transação, antes de a geração ser terminada com os arquivos.</summary>
    Task TravarFimAsync(Guid processoId, CancellationToken cancellationToken);

    /// <summary>
    /// Se aquilo de que o documento saiu ainda é o que vale, no que o resumo dos dados não mostra, como um cálculo mais novo do mesmo item.
    /// Quem chama travou a origem por <see cref="TravarFimAsync"/>, travou o processo em modo exclusivo ou lê tudo no mesmo instante.
    /// </summary>
    Task<bool> ContinuaAtualAsync(DocumentoDoResultado documento, CancellationToken cancellationToken);
}
