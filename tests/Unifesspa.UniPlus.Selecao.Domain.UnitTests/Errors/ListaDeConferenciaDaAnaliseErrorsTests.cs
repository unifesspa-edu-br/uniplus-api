namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ListaDeConferenciaDaAnaliseErrorsTests
{
    [Fact(DisplayName = "A lista indisponível é recusada no campo da lista")]
    public void Indisponivel_CampoETexto() => Conferir(
        ListaDeConferenciaDaAnaliseErrors.Indisponivel(), ListaDeConferenciaDaAnaliseErrorCodes.Indisponivel,
        "Escolha uma lista de conferência ativa.");

    [Fact(DisplayName = "A lista com item condicional é recusada no campo da lista")]
    public void ComCondicao_CampoETexto() => Conferir(
        ListaDeConferenciaDaAnaliseErrors.ComCondicao(), ListaDeConferenciaDaAnaliseErrorCodes.ComCondicao,
        "A lista tem item que só vale para parte das pessoas. Escolha uma lista sem condição nos itens.");

    private static void Conferir(FieldError recusa, string codigo, string texto) =>
        (recusa.Field, recusa.Error).Should().Be(("listaDeConferenciaId", new DomainError(codigo, texto)));
}
