namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;

using DTOs;
using DTOs.NotasDoEnem;

/// <summary>Monta o lote com as ocorrências e os ausentes, para a importação e para a consulta.</summary>
public sealed class DetalheDoLoteDeNotasMontador(ILoteDeNotasDoEnemRepository lotes,
    ContextoDaVersaoFixadaResolver contexto)
{
    /// <summary>
    /// O lote com as ocorrências e os ausentes. Todos os inscritos citados saem de uma só leitura das
    /// inscrições do lote, sem consulta por ocorrência nem por inscrito.
    /// </summary>
    public async Task<LoteDeNotasDoEnemDto> MontarAsync(
        LoteDeNotasDoEnem lote,
        bool vigente,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lote);

        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes = await lotes
            .ObterAusentesDoLoteAsync(lote.Id, cancellationToken)
            .ConfigureAwait(false);

        return await MontarComAusentesAsync(lote, vigente, ausentes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LoteDeNotasDoEnemDto> MontarComAusentesAsync(LoteDeNotasDoEnem lote, bool vigente,
        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes, CancellationToken cancellationToken)
    {
        Guid[] inscricaoIds = [.. lote.Ocorrencias.Where(static o => o.InscricaoId is not null)
            .Select(static o => o.InscricaoId!.Value).Concat(ausentes.Keys).Distinct()];
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = await lotes.ObterInscritosAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> ofertasPorProcessoEVersao = await contexto
            .OfertasDasVersoesAsync(inscritos.Values.Select(i => (lote.ProcessoSeletivoId, i.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = OfertasEscolhidas.DosInscritos(inscritos, ofertasPorProcessoEVersao.ToDictionary(static oferta => oferta.Key.VersaoFormularioId, static oferta => oferta.Value));

        return LoteDeNotasDoEnemDto.De(lote, vigente, new DetalheDoLoteDeNotas(inscritos, ausentes, ofertas), ausentes.Count);
    }
}
