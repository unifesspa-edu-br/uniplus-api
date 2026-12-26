namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O motivo da remarcação do pedido, sem cifra quando o pedido não o traz ou tem recusa.</summary>
internal sealed record MotivoDaRemarcacaoPreparado(bool Informado, TextoSensivelCifrado? Cifrado)
{
    public override string ToString() => nameof(MotivoDaRemarcacaoPreparado);
}

/// <summary>O que se faz antes dos bloqueios: a cifra depende de outro serviço e não deve prender as linhas.</summary>
public sealed class PreparoDoMotivoDaRemarcacao(ICifradorDeTextoSensivel cifrador)
{
    internal static IEnumerable<FieldError> Recusas(string? motivo) =>
        TextoDigitadoNoPedido.Recusas(motivo, "motivoDaRemarcacao", "o motivo da remarcação");

    /// <param name="motivo">O motivo como foi digitado.</param>
    /// <param name="recusasDoPedido">As recusas que o pedido tem por si, inclusive as do motivo.</param>
    /// <param name="cancellationToken">Interrompe a cifra.</param>
    internal async Task<MotivoDaRemarcacaoPreparado> PrepararAsync(
        string? motivo, IReadOnlyList<FieldError> recusasDoPedido, CancellationToken cancellationToken)
    {
        bool informado = !string.IsNullOrWhiteSpace(motivo);
        TextoSensivelCifrado? cifrado = informado && recusasDoPedido.Count == 0
            ? await cifrador.CifrarAsync(TextoSensivel.Criar(motivo), cancellationToken).ConfigureAwait(false) : null;
        return new(informado, cifrado);
    }
}
