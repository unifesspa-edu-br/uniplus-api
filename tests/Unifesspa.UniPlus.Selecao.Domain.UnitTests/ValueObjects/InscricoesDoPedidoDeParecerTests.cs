namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InscricoesDoPedidoDeParecerTests
{
    private static readonly Guid Repetida = Guid.CreateVersion7();

    [Fact(DisplayName = "O pedido sem lista de inscrições é recusado")]
    public void Recusas_SemLista_RecusaALista() =>
        new InscricoesDoPedidoDeParecer(null).Recusas().Should().Equal(
            Recusa("inscricaoIds", ParecerDaInscricaoErrorCodes.SemInscricoes, "Informe ao menos uma inscrição."));

    [Fact(DisplayName = "Mil inscrições num pedido são aceitas")]
    public void Recusas_NoLimite_Aceita() => new InscricoesDoPedidoDeParecer(Distintas(1000)).Recusas().Should().BeEmpty();

    [Fact(DisplayName = "Mais de mil inscrições e uma repetida são duas recusas, a do limite primeiro")]
    public void Recusas_AcimaDoLimiteERepetida_AcumulaNaOrdem() =>
        new InscricoesDoPedidoDeParecer([.. Distintas(1000), Repetida, Repetida]).Recusas().Should().Equal(
            Recusa("inscricaoIds", ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite, "O pedido aceita no máximo 1.000 inscrições."),
            Recusa("inscricaoIds[1001]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas, "A inscrição aparece mais de uma vez no pedido."));

    private static Guid[] Distintas(int quantidade) => [.. Enumerable.Range(0, quantidade).Select(static _ => Guid.CreateVersion7())];

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
