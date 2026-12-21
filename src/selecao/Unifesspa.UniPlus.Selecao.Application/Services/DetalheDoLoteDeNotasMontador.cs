namespace Unifesspa.UniPlus.Selecao.Application.Services;

using AcessoPelaBanca;

using Domain.Entities;
using Domain.Interfaces;

using DTOs;
using DTOs.NotasDoEnem;

using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Monta o lote com as ocorrências e os ausentes, para a consulta.</summary>
public sealed class DetalheDoLoteDeNotasMontador(ILoteDeNotasDoEnemRepository lotes,
    ContextoDaVersaoFixadaResolver contexto, AcessoAosIdentificadoresDoInscritoPeloInep acesso)
{
    /// <summary>
    /// O lote com as ocorrências e os ausentes. Os inscritos citados saem de leituras em conjunto das inscrições do
    /// lote, sem consulta por ocorrência nem por inscrito; nome e CPF só são lidos com a decisão de acesso.
    /// </summary>
    public async Task<LoteDeNotasDoEnemDto> MontarAsync(
        LoteDeNotasDoEnem lote,
        DecisaoPermitida? decisao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lote);

        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes = await lotes
            .ObterAusentesDoLoteAsync(lote.Id, cancellationToken)
            .ConfigureAwait(false);

        return await MontarComAusentesAsync(lote, ausentes, decisao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LoteDeNotasDoEnemDto> MontarComAusentesAsync(LoteDeNotasDoEnem lote,
        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes, DecisaoPermitida? decisao, CancellationToken cancellationToken)
    {
        Guid[] inscricaoIds = [.. lote.Ocorrencias.Where(static o => o.InscricaoId is not null)
            .Select(static o => o.InscricaoId!.Value).Concat(ausentes.Keys).Distinct()];
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = await lotes.ObterInscritosAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IdentificacaoDoInscrito> identificacoes = await LerIdentificacoesAsync(inscricaoIds, decisao, cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> versoes = await contexto
            .OfertasDasVersoesAsync(inscritos.Values.Select(i => (lote.ProcessoSeletivoId, i.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = OfertasEscolhidas.DosInscritos(
            inscritos, versoes.ToDictionary(static v => v.Key.VersaoFormularioId, static v => v.Value));

        return LoteDeNotasDoEnemDto.De(lote, new DetalheDoLoteDeNotas(inscritos, ausentes, ofertas, identificacoes, decisao is not null), ausentes.Count);
    }
    private async Task<IReadOnlyDictionary<Guid, IdentificacaoDoInscrito>> LerIdentificacoesAsync(
        Guid[] inscricaoIds, DecisaoPermitida? decisao, CancellationToken cancellationToken)
    {
        if (decisao is null) return new Dictionary<Guid, IdentificacaoDoInscrito>();
        await acesso.RegistrarAcessosAsync(decisao, inscricaoIds, cancellationToken).ConfigureAwait(false);
        return await lotes.ObterIdentificacoesAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
    }
}
