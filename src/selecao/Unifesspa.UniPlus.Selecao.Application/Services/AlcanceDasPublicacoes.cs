namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// O que a pessoa alcança das publicações de um processo: todas, quando acompanha o processo na unidade dona; as das fases em
/// cuja unidade pode publicar; e, na lista dos itens previstos, os que decidem a classificação nas fases em cuja unidade a consulta.
/// </summary>
/// <param name="AlcancaOProcessoInteiro">Se a pessoa acompanha o processo na unidade dona.</param>
/// <param name="FasesEmQuePublica">As fases da versão publicada vigente em cuja unidade a pessoa pode publicar.</param>
/// <param name="FasesEmQueConsultaAClassificacao">
/// As fases da versão publicada vigente em cuja unidade a pessoa consulta a classificação; vazia fora da lista dos itens previstos.
/// </param>
public sealed record AlcanceDasPublicacoes(
    bool AlcancaOProcessoInteiro, IReadOnlyList<FaseDaVersaoPublicada> FasesEmQuePublica,
    IReadOnlyList<FaseDaVersaoPublicada> FasesEmQueConsultaAClassificacao)
{
    /// <summary>Se a pessoa lê todas as publicações da fase e das etapas dela.</summary>
    public bool AlcancaAFase(Guid faseId) => AlcancaOProcessoInteiro || PodePublicarNaFase(faseId);

    /// <summary>Se a pessoa publica os itens da fase e das etapas dela; acompanhar o processo não basta.</summary>
    public bool PodePublicarNaFase(Guid faseId) => FasesEmQuePublica.Any(f => f.Id == faseId);

    /// <summary>
    /// Se a pessoa lê as publicações do item do edital, pela chave que vale de uma versão para outra. O que ela lê do item
    /// inclui a cadeia inteira dele, também a correção que não guarda o item.
    /// </summary>
    private bool AlcancaOItem(string itemDoEdital) =>
        AlcancaOProcessoInteiro || FasesEmQuePublica.Any(f => f.ContemOLugarDe(itemDoEdital));

    /// <summary>
    /// Se a pessoa vê o item da fase, ou de uma etapa dela, na lista dos itens previstos: consultar a classificação na unidade
    /// da fase só mostra os itens que a decidem.
    /// </summary>
    public bool VeOItemPrevisto(Guid faseId, bool decideClassificacao) =>
        AlcancaAFase(faseId) || (decideClassificacao && FasesEmQueConsultaAClassificacao.Any(f => f.Id == faseId));

    /// <summary>
    /// Se a pessoa lê o ato. O edital, o ato avulso e o ato de fase ou etapa que saiu da versão vigente não são de fase
    /// alguma, e só quem acompanha o processo os lê.
    /// </summary>
    public bool AlcancaOAto(AtoDoProcesso ato)
    {
        ArgumentNullException.ThrowIfNull(ato);

        return AlcancaOProcessoInteiro
            || (ato.OcorrenciaDaPublicacao is { } ocorrencia && AlcancaOItem(ocorrencia.ItemDoEdital));
    }
}
