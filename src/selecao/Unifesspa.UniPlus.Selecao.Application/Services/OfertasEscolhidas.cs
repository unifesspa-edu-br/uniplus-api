namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Interfaces;

using DTOs;
using DTOs.NotasDoEnem;

/// <summary>
/// As ofertas que cada inscrito escolheu, nomeadas pela versão do formulário a que a inscrição está presa (curso e grau,
/// unidade e turnos, como o portal as mostra). É a única montagem do nome e da ordem, usada pelo lote de notas do ENEM e
/// pelas duas consultas da inscrição.
/// </summary>
public static class OfertasEscolhidas
{
    /// <summary>
    /// As ofertas escolhidas, na ordem da escolha, a partir de 1 e sem lacuna. A oferta que a versão não nomeia sai com o
    /// nome nulo: a escolha nunca é descartada.
    /// </summary>
    public static IReadOnlyList<OfertaEscolhidaDto> Montar(
        Guid? primeiraOpcao, Guid? segundaOpcao, IReadOnlyDictionary<Guid, string> nomes)
    {
        ArgumentNullException.ThrowIfNull(nomes);

        return
        [
            .. new[] { primeiraOpcao, segundaOpcao }
                .OfType<Guid>()
                .Select((id, indice) => new OfertaEscolhidaDto(id, nomes.GetValueOrDefault(id), indice + 1)),
        ];
    }

    /// <summary>O nome de cada oferta da versão, pelo id da oferta de origem.</summary>
    public static Dictionary<Guid, string> NomesDe(IEnumerable<OfertaDeCursoCertameDto> ofertas)
    {
        ArgumentNullException.ThrowIfNull(ofertas);

        return ofertas.ToDictionary(static o => o.OfertaCursoOrigemId, static o => o.Nome);
    }

    /// <summary>Os inscritos e suas ofertas escolhidas, nomeadas pela versão fixada.</summary>
    public static async Task<(IReadOnlyDictionary<Guid, InscritoDoLote> Inscritos,
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> Ofertas)> ObterDosInscritosAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, ILoteDeNotasDoEnemRepository lotes,
        ContextoDaVersaoFixadaResolver contexto, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        ArgumentNullException.ThrowIfNull(lotes);
        ArgumentNullException.ThrowIfNull(contexto);

        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = await lotes.ObterInscritosAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> versoes = await contexto
            .OfertasDasVersoesAsync(inscritos.Values.Select(i => (processoSeletivoId, i.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        return (inscritos, DosInscritos(inscritos, versoes.ToDictionary(static v => v.Key.VersaoFormularioId, static v => v.Value)));
    }

    /// <summary>As ofertas de cada inscrito do lote, pelo nome congelado na versão dele.</summary>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> DosInscritos(
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos,
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaDeCursoCertameDto>> ofertasPorVersao)
    {
        ArgumentNullException.ThrowIfNull(inscritos);
        ArgumentNullException.ThrowIfNull(ofertasPorVersao);
        Dictionary<Guid, Dictionary<Guid, string>> nomesPorVersao = ofertasPorVersao.ToDictionary(static v => v.Key, static v => NomesDe(v.Value));
        Dictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> resultado = [];
        foreach ((Guid inscricaoId, InscritoDoLote inscrito) in inscritos)
        {
            IReadOnlyDictionary<Guid, string> nomes = nomesPorVersao.TryGetValue(inscrito.VersaoFormularioId, out Dictionary<Guid, string>? daVersao)
                ? daVersao : new Dictionary<Guid, string>();
            resultado[inscricaoId] = Montar(inscrito.PrimeiraOpcao, inscrito.SegundaOpcao, nomes);
        }
        return resultado;
    }

}
