namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A conferência completa de um pedido do documento do resultado, feita antes de qualquer trava.</summary>
/// <typeparam name="TPedido">O que identifica o pedido numa origem.</typeparam>
internal interface IConferenciaDoPedido<in TPedido>
{
    /// <returns>O pedido conferido, ou tudo o que impede gerar o documento.</returns>
    Task<Result<PedidoConferido>> ConferirAsync(TPedido pedido, DateTimeOffset instante, CancellationToken cancellationToken);
}
