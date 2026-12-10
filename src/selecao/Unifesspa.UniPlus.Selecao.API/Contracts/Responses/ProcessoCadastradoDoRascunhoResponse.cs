namespace Unifesspa.UniPlus.Selecao.API.Contracts.Responses;

/// <summary>O processo cadastrado a partir do rascunho.</summary>
/// <param name="Id">O identificador do processo, o mesmo do rascunho que o originou.</param>
public sealed record ProcessoCadastradoDoRascunhoResponse(Guid Id);
