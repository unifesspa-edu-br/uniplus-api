namespace Unifesspa.UniPlus.Selecao.Application.Services;

using AcessoPelaBanca;

using Domain.Entities;
using Domain.Interfaces;

using DTOs;
using DTOs.NotasDoEnem;

/// <summary>Monta o lote com as ocorrências e os ausentes, para a consulta.</summary>
public sealed class DetalheDoLoteDeNotasMontador(ILoteDeNotasDoEnemRepository lotes,
    ContextoDaVersaoFixadaResolver contexto, AcessoAosIdentificadoresDoInscritoPeloInep acesso)
{
    /// <summary>
    /// O lote com as ocorrências e os ausentes. Os inscritos citados saem de leituras em conjunto das inscrições do
    /// lote, sem consulta por ocorrência nem por inscrito; nome e CPF só são lidos por quem pode vê-los.
    /// </summary>
    public async Task<LoteDeNotasDoEnemDto> MontarAsync(
        LoteDeNotasDoEnem lote,
        AcessoAosInscritosDoInep consulta,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lote);
        ArgumentNullException.ThrowIfNull(consulta);

        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes = await lotes
            .ObterAusentesDoLoteAsync(lote.Id, cancellationToken)
            .ConfigureAwait(false);

        return await MontarComAusentesAsync(lote, ausentes, consulta, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LoteDeNotasDoEnemDto> MontarComAusentesAsync(LoteDeNotasDoEnem lote,
        IReadOnlyDictionary<Guid, IReadOnlyList<string>> ausentes, AcessoAosInscritosDoInep consulta, CancellationToken cancellationToken)
    {
        Guid[] inscricaoIds = [.. lote.Ocorrencias.Where(static o => o.InscricaoId is not null)
            .Select(static o => o.InscricaoId!.Value).Concat(ausentes.Keys).Distinct()];
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = await lotes.ObterInscritosAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IdentificacaoDoInscrito> identificacoes = await RegistrarELerIdentificacoesAsync(inscricaoIds, consulta, cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> versoes = await contexto
            .OfertasDasVersoesAsync(inscritos.Values.Select(i => (lote.ProcessoSeletivoId, i.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = OfertasEscolhidas.DosInscritos(
            inscritos, versoes.ToDictionary(static v => v.Key.VersaoFormularioId, static v => v.Value));

        return LoteDeNotasDoEnemDto.De(lote, new DetalheDoLoteDeNotas(inscritos, ausentes, ofertas, identificacoes, consulta.VeIdentificadores), ausentes.Count);
    }

    private async Task<IReadOnlyDictionary<Guid, IdentificacaoDoInscrito>> RegistrarELerIdentificacoesAsync(
        Guid[] inscricaoIds, AcessoAosInscritosDoInep consulta, CancellationToken cancellationToken)
    {
        await acesso.RegistrarAcessosAsync(consulta, inscricaoIds, cancellationToken).ConfigureAwait(false);
        return consulta.VeIdentificadores
            ? await lotes.ObterIdentificacoesAsync(inscricaoIds, cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, IdentificacaoDoInscrito>();
    }
}
