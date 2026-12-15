namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// As chaves locais que ligam uma etapa à pré-análise: a fase ou a etapa que produz os dados que uma etapa de conferência confere,
/// e a etapa de conferência que antecede a análise documental. Cada chave é declarada no mesmo processo e só é resolvida pela
/// conferência da configuração; ausente, a etapa segue o fluxo sem pré-análise.
/// </summary>
/// <param name="FaseProdutoraChave">Chave da fase produtora, na etapa de conferência.</param>
/// <param name="EtapaProdutoraChave">Chave da etapa produtora, na etapa de conferência; exclusiva com a fase produtora.</param>
/// <param name="EtapaDePreAnaliseChave">Chave da etapa de conferência que antecede a análise documental, na etapa de análise.</param>
public sealed record VinculosDaPreAnalise(string? FaseProdutoraChave, string? EtapaProdutoraChave, string? EtapaDePreAnaliseChave)
{
    public const string CampoDaFaseProdutora = "faseProdutoraChave";
    public const string CampoDaEtapaProdutora = "etapaProdutoraChave";
    public const string CampoDaEtapaDePreAnalise = "etapaDePreAnaliseChave";

    public static VinculosDaPreAnalise Nenhum { get; } = new(null, null, null);

    /// <summary>Se a etapa declara alguma das chaves.</summary>
    public bool Declara => TemProdutora || EtapaDePreAnaliseChave is not null;

    internal bool TemProdutora => FaseProdutoraChave is not null || EtapaProdutoraChave is not null;

    /// <summary>
    /// As recusas da própria declaração: a etapa que declara a fase produtora e a etapa produtora ao mesmo tempo não tem uma origem
    /// única, e cada chave declarada tem a forma de uma chave local.
    /// </summary>
    public IReadOnlyList<FieldError> Recusas() =>
    [
        .. new[] { RecusaDeProdutorasSimultaneas() }.OfType<FieldError>(),
        .. RecusaDoFormato(FaseProdutoraChave, CampoDaFaseProdutora),
        .. RecusaDoFormato(EtapaProdutoraChave, CampoDaEtapaProdutora),
        .. RecusaDoFormato(EtapaDePreAnaliseChave, CampoDaEtapaDePreAnalise),
    ];

    /// <summary>A etapa que declara a fase produtora e a etapa produtora ao mesmo tempo não tem uma origem única.</summary>
    public FieldError? RecusaDeProdutorasSimultaneas() =>
        FaseProdutoraChave is not null && EtapaProdutoraChave is not null
            ? new FieldError(CampoDaEtapaProdutora, new DomainError(
                EtapaProcessoErrorCodes.ProdutorasDeDadosSimultaneas,
                "Indique a fase produtora ou a etapa produtora."))
            : null;

    /// <summary>A recusa da chave declarada que não tem a forma de uma chave local; nula quando a chave falta ou é válida.</summary>
    public static IEnumerable<FieldError> RecusaDoFormato(string? chave, string campo)
    {
        ArgumentException.ThrowIfNullOrEmpty(campo);

        return chave is not null && ChaveLocal.Criar(chave) is { IsFailure: true } invalida
            ? [new FieldError(campo, invalida.Error!)]
            : [];
    }
}
