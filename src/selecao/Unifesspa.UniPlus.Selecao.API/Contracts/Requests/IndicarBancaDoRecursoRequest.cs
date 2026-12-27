namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Banca indicada para julgar o recurso.</summary>
public sealed record IndicarBancaDoRecursoRequest([property: ObrigatorioNoContrato] Guid? BancaId)
{
    public override string ToString() => nameof(IndicarBancaDoRecursoRequest);
}
