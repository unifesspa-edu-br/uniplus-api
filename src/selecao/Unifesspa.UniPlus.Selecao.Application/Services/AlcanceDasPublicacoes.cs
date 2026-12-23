namespace Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>
/// O que a pessoa alcança das publicações de um processo: todas, quando acompanha o processo na unidade dona, ou só as das
/// fases em cuja unidade pode publicar.
/// </summary>
/// <param name="AlcancaOProcessoInteiro">Se a pessoa acompanha o processo na unidade dona.</param>
/// <param name="FasesEmQuePublica">As fases da versão publicada vigente em cuja unidade a pessoa pode publicar.</param>
public sealed record AlcanceDasPublicacoes(bool AlcancaOProcessoInteiro, IReadOnlySet<Guid> FasesEmQuePublica)
{
    /// <summary>Se a pessoa lê as publicações da fase e das etapas dela.</summary>
    public bool AlcancaAFase(Guid faseId) => AlcancaOProcessoInteiro || PodePublicarNaFase(faseId);

    /// <summary>Se a pessoa publica os itens da fase e das etapas dela; acompanhar o processo não basta.</summary>
    public bool PodePublicarNaFase(Guid faseId) => FasesEmQuePublica.Contains(faseId);
}
