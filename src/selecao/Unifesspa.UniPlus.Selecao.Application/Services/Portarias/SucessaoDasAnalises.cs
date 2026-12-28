namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// De cada análise publicada, qual a continua depois da mudança: a que conserva uma das bancas dela. As pessoas de uma
/// análise que acaba passam a outra análise da mesma portaria e da mesma unidade.
/// </summary>
internal sealed class SucessaoDasAnalises(IReadOnlyList<AnaliseDoProcesso> antes, IReadOnlyList<AnaliseDoProcesso> depois)
{
    /// <summary>A sucessão que a retirada das bancas produz.</summary>
    internal static SucessaoDasAnalises SemAsBancas(IReadOnlyList<AnaliseDoProcesso> antes, IReadOnlyCollection<Guid> retiradas)
    {
        HashSet<Guid> saindo = [.. retiradas];
        return new(antes,
        [
            .. antes.Select(a => a with { Bancas = [.. a.Bancas.Where(banca => !saindo.Contains(banca))] })
                .Where(static a => a.Bancas.Count > 0)
                .Select(static a => a with { AnaliseId = a.Bancas[0] }),
        ]);
    }

    internal bool Muda(PortariaDeDesignacao portaria) =>
        antes.Any(a => portaria.AplicaSeA(a.AnaliseId) && Sucessora(a) != a.AnaliseId);

    /// <summary>As análises com que a portaria fica e para onde vão as pessoas das que mudam.</summary>
    internal (IReadOnlyList<Guid> Analises, IReadOnlyDictionary<Guid, Guid> Substitutas) VinculosDepoisDaMudanca(PortariaDeDesignacao portaria)
    {
        AnaliseDoProcesso[] daPortaria = [.. antes.Where(a => portaria.AplicaSeA(a.AnaliseId))];
        Dictionary<Guid, Guid> substitutas = [];
        foreach (AnaliseDoProcesso analise in daPortaria)
        {
            if (Destino(daPortaria, analise) is Guid destino && destino != analise.AnaliseId)
            {
                substitutas[analise.AnaliseId] = destino;
            }
        }

        return ([.. daPortaria.Select(Sucessora).OfType<Guid>().Distinct()], substitutas);
    }

    /// <summary>Por banca de análise que acaba, os números das portarias cujas pessoas dela não têm para onde ir.</summary>
    internal IReadOnlyDictionary<Guid, IReadOnlyList<string>> SemDestino(IReadOnlyList<PortariaDeDesignacao> portarias) =>
        antes.Where(a => Sucessora(a) is null)
            .SelectMany(a => a.Bancas.Select(banca => (Banca: banca, Numeros: NumerosSemDestino(portarias, a))))
            .Where(static par => par.Numeros.Count > 0)
            .ToDictionary(static par => par.Banca, static par => par.Numeros);

    private IReadOnlyList<string> NumerosSemDestino(IReadOnlyList<PortariaDeDesignacao> portarias, AnaliseDoProcesso analise) =>
        [.. portarias
            .Where(p => p.Pessoas.Any(pessoa => !pessoa.Retirada && pessoa.AnaliseId == analise.AnaliseId))
            .Where(p => Destino([.. antes.Where(a => p.AplicaSeA(a.AnaliseId))], analise) is null)
            .Select(static p => p.Numero)];

    private Guid? Sucessora(AnaliseDoProcesso analise) =>
        (depois.FirstOrDefault(d => d.TemABanca(analise.AnaliseId)) ?? depois.FirstOrDefault(d => analise.Bancas.Any(d.TemABanca)))
            ?.AnaliseId;

    private Guid? Destino(IReadOnlyList<AnaliseDoProcesso> daPortaria, AnaliseDoProcesso analise) =>
        Sucessora(analise) ?? daPortaria.Where(analise.EhDaMesmaUnidadeQue).Select(Sucessora).FirstOrDefault(static id => id is not null);
}
