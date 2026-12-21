namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Interfaces;

using DTOs;
using DTOs.NotasDoEnem;

/// <summary>Monta o lote com as ocorrências e os ausentes, para a consulta.</summary>
public sealed class DetalheDoLoteDeNotasMontador(ILoteDeNotasDoEnemRepository lotes,
    ContextoDaVersaoFixadaResolver contexto)
{
    /// <summary>
    /// O lote com as ocorrências e os ausentes. Todos os inscritos citados saem de uma só leitura das
    /// inscrições do lote, sem consulta por ocorrência nem por inscrito.
    /// </summary>
    public async Task<LoteDeNotasDoEnemDto> MontarAsync(
        LoteDeNotasDoEnem lote,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lote);

        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes = await lotes
            .ObterAusentesDoLoteAsync(lote.Id, cancellationToken)
            .ConfigureAwait(false);

        return await MontarComAusentesAsync(lote, ausentes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LoteDeNotasDoEnemDto> MontarComAusentesAsync(LoteDeNotasDoEnem lote,
        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes, CancellationToken cancellationToken)
    {
        Guid[] inscricaoIds = [.. lote.Ocorrencias.Where(static o => o.InscricaoId is not null)
            .Select(static o => o.InscricaoId!.Value).Concat(ausentes.Keys).Distinct()];
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = await lotes.ObterInscritosAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IdentificacaoDoInscrito> identificacoes = await lotes.ObterIdentificacoesAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> versoes = await contexto
            .OfertasDasVersoesAsync(inscritos.Values.Select(i => (lote.ProcessoSeletivoId, i.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = OfertasEscolhidas.DosInscritos(
            inscritos, versoes.ToDictionary(static v => v.Key.VersaoFormularioId, static v => v.Value));

        return LoteDeNotasDoEnemDto.De(lote, new DetalheDoLoteDeNotas(inscritos, ausentes, ofertas, identificacoes), ausentes.Count);
    }
}
