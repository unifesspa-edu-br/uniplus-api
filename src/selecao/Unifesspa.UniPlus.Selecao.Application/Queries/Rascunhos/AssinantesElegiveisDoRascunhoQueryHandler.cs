namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using Unifesspa.UniPlus.Kernel.Results;

using Wolverine.Attributes;

/// <summary>
/// Consulta a lista de quem pode assinar uma fase do rascunho. A consulta registra quem consultou no Kafka, então
/// roda fora da transação do banco, para não segurar a conexão enquanto o broker confirma.
/// </summary>
public static class AssinantesElegiveisDoRascunhoQueryHandler
{
    [NonTransactional]
    public static Task<Result<IReadOnlyList<AssinanteElegivelDto>>> Handle(
        AssinantesElegiveisDoRascunhoQuery query, ConsultaDosAssinantesElegiveisDoRascunho consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ConsultarAsync(query, cancellationToken);
    }
}
