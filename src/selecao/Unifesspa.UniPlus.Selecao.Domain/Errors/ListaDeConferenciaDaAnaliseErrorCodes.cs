namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas da escolha da lista de conferência de uma análise.</summary>
public static class ListaDeConferenciaDaAnaliseErrorCodes
{
    /// <summary>A lista não foi informada, não existe ou está desativada.</summary>
    public const string Indisponivel = "ListaDeConferenciaDaAnalise.Indisponivel";

    /// <summary>A lista tem item que só vale para parte das pessoas.</summary>
    public const string ComCondicao = "ListaDeConferenciaDaAnalise.ComCondicao";
}
