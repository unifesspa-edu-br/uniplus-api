namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface ILeitorDaEvidenciaDoRetornoDoInep
{
    Task<IReadOnlyList<EvidenciasDaInscricaoDoInep>> LerAsync(
        PedidoDaEvidenciaDoRetornoDoInep pedido, CancellationToken cancellationToken = default);
}
