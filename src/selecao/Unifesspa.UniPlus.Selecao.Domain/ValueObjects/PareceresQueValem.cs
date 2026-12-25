namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Quais pareceres sobre a classificação valem para um cálculo. É a única regra que diz se um parecer dado antes ainda serve: quem lista as
/// inscrições sem parecer, publica o resultado ou mostra o parecer à pessoa candidata pergunta aqui.
/// </summary>
public static class PareceresQueValem
{
    /// <param name="calculo">O cálculo, com as inscrições de que se quer saber carregadas.</param>
    /// <param name="vigentes">Os pareceres que nenhum outro substituiu, um por inscrição no máximo.</param>
    /// <returns>O parecer que vale para cada inscrição do cálculo; a que não tem nenhum fica de fora.</returns>
    public static IReadOnlyDictionary<Guid, ParecerDaClassificacao> Para(CalculoDaClassificacao calculo, IEnumerable<ParecerVigenteDaClassificacao> vigentes)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(vigentes);
        Dictionary<Guid, InscricaoNoCalculo> inscricoes = calculo.Inscricoes.ToDictionary(static inscricao => inscricao.InscricaoId);
        return vigentes
            .Where(vigente => inscricoes.TryGetValue(vigente.Parecer.InscricaoId, out InscricaoNoCalculo? atual) && Vale(vigente.Avaliada, atual))
            .ToDictionary(static vigente => vigente.Parecer.InscricaoId, static vigente => vigente.Parecer);
    }

    /// <summary>O parecer vale só para o cálculo em que foi dado: um cálculo novo pede parecer novo para todas as inscrições.</summary>
    /// <param name="avaliada">A inscrição no cálculo em que o parecer foi dado.</param>
    /// <param name="atual">A mesma inscrição no cálculo de que se quer saber.</param>
    public static bool Vale(InscricaoNoCalculo avaliada, InscricaoNoCalculo atual)
    {
        ArgumentNullException.ThrowIfNull(avaliada);
        ArgumentNullException.ThrowIfNull(atual);
        return avaliada.CalculoId == atual.CalculoId;
    }
}
