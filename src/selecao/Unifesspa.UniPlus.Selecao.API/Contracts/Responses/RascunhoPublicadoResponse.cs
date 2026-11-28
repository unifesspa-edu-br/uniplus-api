namespace Unifesspa.UniPlus.Selecao.API.Contracts.Responses;

/// <summary>O processo que a publicação do rascunho criou.</summary>
/// <param name="Id">O identificador do processo, o mesmo do rascunho que o originou.</param>
public sealed record RascunhoPublicadoResponse(Guid Id);
