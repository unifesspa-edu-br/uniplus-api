namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As recusas da escolha da lista de conferência, com o campo do pedido e o texto que a pessoa lê.</summary>
public static class ListaDeConferenciaDaAnaliseErrors
{
    private const string Campo = "listaDeConferenciaId";

    public static FieldError Indisponivel() => new(Campo, new DomainError(
        ListaDeConferenciaDaAnaliseErrorCodes.Indisponivel, "Escolha uma lista de conferência ativa."));

    public static FieldError ComCondicao() => new(Campo, new DomainError(
        ListaDeConferenciaDaAnaliseErrorCodes.ComCondicao,
        "A lista tem item que só vale para parte das pessoas. Escolha uma lista sem condição nos itens."));
}
