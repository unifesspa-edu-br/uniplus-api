namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O cálculo da classificação que um ato de resultado publicou (ADR-0196). Nasce com o ato e nunca é alterada: cada ato publica no máximo um
/// cálculo, e a correção do ato repete o cálculo da publicação que corrige.
/// </summary>
/// <remarks>
/// Quem publica já conferiu o ato e o cálculo; o vínculo incoerente é erro de programação e lança exceção.
/// </remarks>
public sealed class PublicacaoDoCalculo : IForensicEntity
{
    private PublicacaoDoCalculo() { }

    /// <summary>O ato que publicou o cálculo, que é também a identidade do registro.</summary>
    public Guid AtoDoProcessoId { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    public Guid CalculoId { get; private init; }

    Guid IIdentificavel.Id => AtoDoProcessoId;

    /// <summary>Liga a publicação original de um item do edital ao cálculo feito para o mesmo processo, item e ciclo.</summary>
    /// <param name="publicacaoOriginal">O ato que publica o item e não corrige outro.</param>
    /// <param name="calculoId">O cálculo publicado.</param>
    /// <param name="itemDoCalculo">O processo, o item e o ciclo para os quais o cálculo foi feito.</param>
    /// <exception cref="ArgumentException">O ato corrige outro, ou o cálculo é de outro processo, item ou ciclo.</exception>
    public static PublicacaoDoCalculo Registrar(AtoDoProcesso publicacaoOriginal, Guid calculoId, OcorrenciaDoItemDoEdital itemDoCalculo)
    {
        ArgumentNullException.ThrowIfNull(publicacaoOriginal);
        ArgumentOutOfRangeException.ThrowIfEqual(calculoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(itemDoCalculo);
        ExigirPublicacaoOriginal(publicacaoOriginal);
        ExigirMesmoItemECiclo(publicacaoOriginal, itemDoCalculo);

        return Ligar(publicacaoOriginal, calculoId);
    }

    /// <summary>Liga a correção ao mesmo cálculo do ato que ela corrige.</summary>
    /// <exception cref="ArgumentException">A correção é de outro ato ou de outro processo.</exception>
    public static PublicacaoDoCalculo Repetir(AtoDoProcesso correcao, PublicacaoDoCalculo doAtoCorrigido)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        ArgumentNullException.ThrowIfNull(doAtoCorrigido);
        if (correcao.AtoCorrigidoId != doAtoCorrigido.AtoDoProcessoId)
        {
            throw new ArgumentException("A correção só repete o cálculo publicado pelo ato que ela corrige.", nameof(correcao));
        }

        if (correcao.ProcessoSeletivoId != doAtoCorrigido.ProcessoSeletivoId)
        {
            throw new ArgumentException("A correção é de outro processo seletivo.", nameof(correcao));
        }

        return Ligar(correcao, doAtoCorrigido.CalculoId);
    }

    private static PublicacaoDoCalculo Ligar(AtoDoProcesso ato, Guid calculoId) =>
        new() { AtoDoProcessoId = ato.Id, ProcessoSeletivoId = ato.ProcessoSeletivoId, CalculoId = calculoId };

    private static void ExigirPublicacaoOriginal(AtoDoProcesso publicacaoOriginal)
    {
        if (publicacaoOriginal.AtoCorrigidoId is not null)
        {
            throw new ArgumentException("A correção não escolhe cálculo: ela repete o do ato corrigido.", nameof(publicacaoOriginal));
        }
    }

    private static void ExigirMesmoItemECiclo(AtoDoProcesso ato, OcorrenciaDoItemDoEdital itemDoCalculo)
    {
        if ((ato.ProcessoSeletivoId, ato.ItemDoEdital, ato.CicloDoItem)
            != (itemDoCalculo.ProcessoSeletivoId, itemDoCalculo.ItemDoEdital, itemDoCalculo.CicloDoItem))
        {
            throw new ArgumentException("O cálculo publicado é o do mesmo processo, item do edital e ciclo do ato.", nameof(itemDoCalculo));
        }
    }
}
