namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Faz os pedidos da mesma inscrição esperarem um pelo outro até o fim da transação. O recurso e os documentos dele dependem disso: o
/// primeiro que chega decide o identificador que o outro usa.
/// </summary>
public interface ITravaDaInscricao
{
    Task TravarAsync(Guid inscricaoId, CancellationToken cancellationToken = default);
}
