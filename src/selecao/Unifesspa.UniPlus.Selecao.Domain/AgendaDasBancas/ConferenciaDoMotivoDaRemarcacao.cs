namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Se o motivo da remarcação faltou ou não cabia, conforme as pessoas que o pedido tira de onde estão.</summary>
internal static class ConferenciaDoMotivoDaRemarcacao
{
    internal const string Campo = "motivoDaRemarcacao";

    /// <param name="pessoas">A situação de cada pessoa que o pedido remarca; nula quando não se sabe.</param>
    /// <param name="informado">Se o pedido traz o motivo.</param>
    internal static IEnumerable<FieldError> De(IReadOnlyCollection<SituacaoParaRemarcar?> pessoas, bool informado)
    {
        if (!informado && pessoas.Contains(SituacaoParaRemarcar.ExigeMotivo))
        {
            yield return new(Campo, SessaoDaBancaErrors.MotivoDaRemarcacaoAusente());
        }

        // Dizer que não cabe só se conhecidas todas as pessoas: a desconhecida ainda pode exigi-lo.
        if (informado && pessoas.All(static situacao => situacao == SituacaoParaRemarcar.Livre))
        {
            yield return new(Campo, SessaoDaBancaErrors.MotivoDaRemarcacaoIndevido());
        }
    }
}
