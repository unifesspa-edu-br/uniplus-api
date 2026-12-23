namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido de apontamento de um erro no cálculo da classificação. Sem inscrição nem curso, o erro é do cálculo inteiro.</summary>
/// <param name="CalculoId">O cálculo da classificação que a banca consultou.</param>
/// <param name="TextoDoErro">
/// O erro visto, com até 500 caracteres. Descreva só o erro no cálculo. Não escreva CPF, dado de saúde nem outra informação pessoal que não
/// seja necessária.
/// </param>
/// <param name="InscricaoId">A inscrição em que está o erro; informada junto com o curso.</param>
/// <param name="OfertaCursoOrigemId">O curso da inscrição em que está o erro; informado junto com a inscrição.</param>
public sealed record ApontarErroNaClassificacaoRequest(
    [property: ObrigatorioNoContrato] Guid CalculoId,
    [property: ObrigatorioNoContrato] string? TextoDoErro,
    Guid? InscricaoId = null,
    Guid? OfertaCursoOrigemId = null)
{
    // O texto é dado sensível e não entra na representação em texto do pedido.
    public override string ToString() => nameof(ApontarErroNaClassificacaoRequest);
}
