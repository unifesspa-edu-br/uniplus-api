namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para passar o recurso a uma pessoa designada à banca, onde uma só pessoa decide.</summary>
/// <param name="DesignacaoId">A designação de quem vai receber o recurso.</param>
/// <param name="AtribuicaoVistaId">
/// A atribuição que a consulta mostrava; nula quando o recurso aparecia livre. Se mudou desde então, o pedido é recusado.
/// </param>
/// <param name="Justificativa">O motivo da atribuição, de 1 a 500 caracteres. É guardado cifrado e não volta na resposta.</param>
public sealed record AtribuirRecursoDoJulgamentoRequest(
    [property: ObrigatorioNoContrato] Guid? DesignacaoId,
    Guid? AtribuicaoVistaId,
    [property: ObrigatorioNoContrato] string? Justificativa)
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(AtribuirRecursoDoJulgamentoRequest);
}
