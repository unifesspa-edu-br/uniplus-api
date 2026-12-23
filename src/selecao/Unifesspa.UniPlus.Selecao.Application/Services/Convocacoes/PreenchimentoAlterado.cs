namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Errors;

using Kernel.Results;

/// <summary>A recusa de quem grava o formulário de convocação depois de outra gravação da mesma inscrição.</summary>
internal static class PreenchimentoAlterado
{
    public static DomainError PorOutraOperacao { get; } = new(InscricaoErrorCodes.ConflitoDeConcorrencia,
        "Esta inscrição foi alterada por outra operação. Recarregue o formulário e tente de novo.");
}
