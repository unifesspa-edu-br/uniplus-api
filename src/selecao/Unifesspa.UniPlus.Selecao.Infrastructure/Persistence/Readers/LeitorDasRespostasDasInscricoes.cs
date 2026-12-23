namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// Lê das inscrições só as linhas das respostas pedidas e decifra só elas, pela mesma tradução da leitura da inscrição
/// inteira (ADR-0121); as ocorrências de grupo entram só dos grupos pedidos, cada uma só com os subitens pedidos do grupo dela, e os aceites não entram.
/// </summary>
internal sealed class LeitorDasRespostasDasInscricoes(
    UniPlusDbContext dbContext, IUniPlusEncryptionService encryption, RespostasCifradasLidas cifrasLidas) : ILeitorDasRespostasDasInscricoes
{
    public async Task<IReadOnlyList<RespostasLidas>> LerAsync(
        IReadOnlyCollection<Guid> inscricaoIds, RespostasPedidas pedidas, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        ArgumentNullException.ThrowIfNull(pedidas);
        Guid[] ids = [.. inscricaoIds.Distinct()];
        List<InscricaoRecord> inscricoes = await dbContext.Inscricoes.AsNoTracking().Where(r => ids.Contains(r.Id))
            .OrderBy(static r => r.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        LinhasDaInscricao linhas = await LinhasPedidasAsync(ids, pedidas, cancellationToken).ConfigureAwait(false);
        return await TraduzirAsync(inscricoes, linhas, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Decifra as respostas de todas as inscrições antes de traduzir, para a decifragem não correr uma a uma.</summary>
    private async Task<IReadOnlyList<RespostasLidas>> TraduzirAsync(
        List<InscricaoRecord> inscricoes, LinhasDaInscricao linhas, CancellationToken cancellationToken)
    {
        ValorGravadoDaResposta valores = new(encryption, cifrasLidas);
        await valores.DecifrarAntecipadamenteAsync(linhas.Respostas, cancellationToken).ConfigureAwait(false);
        TraducaoDaInscricao traducao = new(valores);
        IReadOnlyDictionary<Guid, LinhasDaInscricao> porInscricao = linhas.PorInscricao([.. inscricoes.Select(static inscricao => inscricao.Id)]);
        List<RespostasLidas> lidas = [];
        foreach (InscricaoRecord inscricao in inscricoes)
        {
            lidas.Add(new(inscricao.Id, inscricao.Revisao,
                await traducao.FormularioAsync(inscricao, porInscricao[inscricao.Id], cancellationToken).ConfigureAwait(false)));
        }
        return lidas;
    }

    private async Task<LinhasDaInscricao> LinhasPedidasAsync(Guid[] ids, RespostasPedidas pedidas, CancellationToken cancellationToken)
    {
        IQueryable<Guid> preenchimentos = LinhasDaInscricao.PreenchimentosParaLer(dbContext.PreenchimentosDoFormulario, ids);
        List<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias = await OcorrenciasPedidasAsync(ids, preenchimentos, pedidas, cancellationToken).ConfigureAwait(false);
        LinhasPedidas filtro = new(pedidas, ocorrencias);
        List<RespostaDaInscricaoRecord> respostas = await LinhasDaInscricao.RespostasParaLer(dbContext.RespostasDaInscricao.AsNoTracking(), ids, preenchimentos)
            .Where(r => (r.OcorrenciaId == null && filtro.Dados.Contains(r.DadoCodigo)) || (filtro.Pessoas.Contains(r.OcorrenciaId) && filtro.Subitens.Contains(r.DadoCodigo)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<EnderecoDaInscricaoRecord> enderecos = await LinhasDaInscricao.EnderecosParaLer(dbContext.EnderecosDaInscricao.AsNoTracking(), ids, preenchimentos)
            .Where(e => (e.OcorrenciaId == null && filtro.Dados.Contains(e.DadoCodigo)) || (filtro.Pessoas.Contains(e.OcorrenciaId) && filtro.Subitens.Contains(e.DadoCodigo)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<PreenchimentoDoFormularioRecord> registros = await dbContext.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => ids.Contains(p.InscricaoId)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new([.. respostas.Where(r => filtro.DoGrupoPedido(r.OcorrenciaId, r.DadoCodigo))],
            [.. enderecos.Where(e => filtro.DoGrupoPedido(e.OcorrenciaId, e.DadoCodigo))], ocorrencias, [], registros);
    }

    private Task<List<OcorrenciaDeGrupoDaInscricaoRecord>> OcorrenciasPedidasAsync(
        Guid[] ids, IQueryable<Guid> preenchimentos, RespostasPedidas pedidas, CancellationToken cancellationToken)
    {
        string[] grupos = [.. pedidas.SubitensPorGrupo.Keys];
        return LinhasDaInscricao.PessoasParaLer(dbContext.OcorrenciasDeGrupoDaInscricao.AsNoTracking(), ids, preenchimentos)
            .Where(o => grupos.Contains(o.GrupoCodigo)).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Os códigos e as pessoas que a consulta filtra; o subitem pedido num grupo e não no da pessoa se descarta antes de decifrar.
    /// </summary>
    private sealed class LinhasPedidas(RespostasPedidas pedidas, IEnumerable<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias)
    {
        private readonly Dictionary<Guid, string> _grupoDaPessoa = ocorrencias.ToDictionary(static o => o.Id, static o => o.GrupoCodigo);

        public string[] Dados { get; } = [.. pedidas.Dados];
        public string[] Subitens { get; } = [.. pedidas.SubitensPorGrupo.Values.SelectMany(static s => s).Distinct(StringComparer.Ordinal)];
        public Guid?[] Pessoas => [.. _grupoDaPessoa.Keys.Select(static id => (Guid?)id)];

        public bool DoGrupoPedido(Guid? pessoa, string dado) =>
            pessoa is not { } id || pedidas.SubitensPorGrupo[_grupoDaPessoa[id]].Contains(dado);
    }
}
