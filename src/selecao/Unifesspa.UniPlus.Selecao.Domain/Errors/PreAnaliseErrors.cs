namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Recusas próprias da banca que confere os documentos e pede o reenvio, sem decidir.</summary>
public static class PreAnaliseErrors
{
    public static DomainError PrazoEncerrado() =>
        new(PreAnaliseErrorCodes.PrazoEncerrado,
            "O prazo do formulário terminou, e não é mais possível pedir ou rever reenvio.");

    // A devolução olha o prazo de todos os formulários conferidos, e não o de um só: o texto dela diz isso.
    public static DomainError PrazoEncerradoParaDevolver() => new(PreAnaliseErrorCodes.PrazoEncerrado,
        "O prazo de envio terminou em todos os formulários que a pré-análise confere, e ela não pode mais ser devolvida.");

    public static DomainError JaConcluida() =>
        new(PreAnaliseErrorCodes.JaConcluida, "A pré-análise deste cadastro já foi concluída.");

    public static DomainError NaoConcluida() =>
        new(PreAnaliseErrorCodes.NaoConcluida, "A pré-análise deste cadastro não está concluída.");

    public static DomainError SemReenvioParaRever() => new(PreAnaliseErrorCodes.SemReenvioParaRever,
        "A pessoa candidata não enviou nada depois da conclusão. Não há reenvio para rever.");

    public static DomainError QuemConcluiuForaDeExercicio() => new(PreAnaliseErrorCodes.QuemConcluiuForaDeExercicio,
        "Quem concluiu esta pré-análise não está mais em exercício na banca com a designação que tinha, e ela não pode ser devolvida.");

    public static DomainError MotivoNaoInformado() => new(PreAnaliseErrorCodes.MotivoNaoInformado, "Escolha o motivo.");

    public static DomainError MotivoNaoSeAplica() =>
        new(PreAnaliseErrorCodes.MotivoNaoSeAplica, "Este motivo não está entre os que a pré-análise oferece. Escolha um da lista.");
}
