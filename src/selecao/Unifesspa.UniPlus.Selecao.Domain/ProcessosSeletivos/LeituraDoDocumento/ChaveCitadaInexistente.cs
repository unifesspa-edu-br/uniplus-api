namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// A recusa da chave citada que nenhuma parte do documento tem: o código é o mesmo para todas as partes, e o campo apontado
/// distingue qual parte falta. A mensagem descreve a regra e não repete a chave digitada.
/// </summary>
internal static class ChaveCitadaInexistente
{
    /// <summary>A chave citada não é de nenhuma fase do cronograma do documento.</summary>
    public static DomainError DaFase() =>
        Recusa("A chave citada não é de nenhuma fase do cronograma deste documento.");

    /// <summary>A chave citada não é de nenhuma etapa do documento.</summary>
    public static DomainError DaEtapa() =>
        Recusa("A chave citada não é de nenhuma etapa deste documento.");

    /// <summary>A chave citada não é de nenhum item de avaliação da etapa ou da fase do procedimento.</summary>
    public static DomainError DoItemDeAvaliacao() =>
        Recusa("A chave citada não é de nenhum item de avaliação da etapa ou da fase do procedimento.");

    /// <summary>A chave citada não é de nenhuma exigência documental do documento.</summary>
    public static DomainError DaExigencia() =>
        Recusa("A chave citada não é de nenhuma exigência documental deste documento.");

    private static DomainError Recusa(string mensagem) => new(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente, mensagem);
}
