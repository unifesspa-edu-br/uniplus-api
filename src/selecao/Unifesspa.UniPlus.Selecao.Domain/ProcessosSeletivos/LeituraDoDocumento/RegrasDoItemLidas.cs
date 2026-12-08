namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// As regras do item como o documento as escreve, lidas pela forma da tela: a exibição, a obrigatoriedade, as restrições de valor e o
/// impedimento. A parte recusada fica nula, e as recusas de todas saem juntas, no campo do item e na forma do documento.
/// </summary>
internal sealed record RegrasDoItemLidas(RegrasLidasDoCampo Lidas, IReadOnlyList<FieldError> Recusas)
{
    /// <summary>As regras completas, para criar o item; nulas quando alguma parte foi recusada.</summary>
    internal RegrasDoCampo? Montadas =>
        Recusas.Count == 0 && Lidas.Obrigatoriedade is { } obrigatoriedade
            ? new RegrasDoCampo(Lidas.Exibicao, obrigatoriedade, [.. Lidas.Restricoes.OfType<RestricaoValor>()], Lidas.Impedimento)
            : null;

    internal static RegrasDoItemLidas Ler(ItemNoDocumento item)
    {
        ParteLida<PredicadoDnf> exibicao = CondicoesDoDocumento.Predicado(item.Exibicao, "exibicao");
        (Obrigatoriedade? obrigatoriedade, IReadOnlyList<FieldError> daObrigatoriedade, _) =
            CondicoesDoDocumento.Obrigatoriedade(item.Obrigatoriedade, "obrigatoriedade", DadoColetadoErrorCodes.ObrigatoriedadeInvalida);
        (IReadOnlyList<RestricaoValor?> restricoes, IReadOnlyList<FieldError> dasRestricoes) = LeituraDasRestricoesDoItem.Ler(item.Restricoes);
        (Impedimento? impedimento, IReadOnlyList<FieldError> doImpedimento) = ImpedimentoDoItem(item.Impedimento);

        return new(
            new RegrasLidasDoCampo(exibicao.Valor, obrigatoriedade, restricoes, impedimento),
            [.. exibicao.Recusas, .. daObrigatoriedade, .. dasRestricoes, .. doImpedimento]);
    }

    private static (Impedimento? Impedimento, IReadOnlyList<FieldError> Recusas) ImpedimentoDoItem(ImpedimentoNoDocumento? impedimento)
    {
        Result<Impedimento?> lido = EntradaDeRegras.Impedimento(EntradasDoItemNoDocumento.Impedimento(impedimento));

        return (
            lido.IsSuccess ? lido.Value : null,
            [.. NomesNoDocumento.DoDocumento(lido.Errors.Select(static recusa => recusa.NoCaminhoDoItem("impedimento.quando")))]);
    }
}
