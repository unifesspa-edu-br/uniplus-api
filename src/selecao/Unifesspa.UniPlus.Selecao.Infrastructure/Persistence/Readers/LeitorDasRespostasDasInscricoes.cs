namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// Lê das inscrições só as linhas das respostas pedidas e decifra só elas, pela mesma tradução da leitura da inscrição
/// inteira (ADR-0121); as ocorrências de grupo entram só dos grupos pedidos, cada uma só com os subitens pedidos do grupo dela, e os aceites não entram.
/// </summary>
internal sealed class LeitorDasRespostasDasInscricoes(
    UniPlusDbContext dbContext, ValorGravadoDaResposta valores) : ILeitorDasRespostasDasInscricoes
{
    public async Task<IReadOnlyList<RespostasLidas>> LerAsync(
        IReadOnlyCollection<Guid> inscricaoIds, RespostasPedidas pedidas, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        ArgumentNullException.ThrowIfNull(pedidas);
        Guid[] ids = [.. inscricaoIds.Distinct()];
        List<InscricaoRecord> inscricoes = await InscricoesAsync(ids, cancellationToken).ConfigureAwait(false);
        LinhasDaInscricao linhas = await LinhasPedidasAsync(
            ids, dbContext.PreenchimentosDoFormulario.DaInscricao(), pedidas, cancellationToken).ConfigureAwait(false);
        TraducaoDaInscricao traducao = await TraducaoDecifradaAsync(linhas, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, LinhasDaInscricao> porInscricao = linhas.PorInscricao([.. inscricoes.Select(static inscricao => inscricao.Id)]);
        List<RespostasLidas> lidas = [];
        foreach (InscricaoRecord inscricao in inscricoes)
        {
            lidas.Add(await TraduzirAsync(traducao, inscricao, porInscricao[inscricao.Id], cancellationToken).ConfigureAwait(false));
        }
        return lidas;
    }

    public async Task<IReadOnlyDictionary<Guid, RespostasLidas>> LerDosEnviosAsync(
        IReadOnlyCollection<RespostasDeEnvios> envios, RespostasPedidas pedidas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envios);
        ArgumentNullException.ThrowIfNull(pedidas);
        Guid[] ids = [.. envios.Select(static envio => envio.InscricaoId).Distinct()];
        Dictionary<Guid, InscricaoRecord> inscricoes = (await InscricoesAsync(ids, cancellationToken).ConfigureAwait(false)).ToDictionary(static r => r.Id);
        LinhasDaInscricao linhas = await LinhasDosEnviosAsync(ids, envios, pedidas, cancellationToken).ConfigureAwait(false);
        TraducaoDaInscricao traducao = await TraducaoDecifradaAsync(linhas, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, RespostasLidas> lidas = [];
        foreach (RespostasDeEnvios envio in envios.Where(envio => inscricoes.ContainsKey(envio.InscricaoId)))
        {
            lidas[envio.Chave] = await TraduzirAsync(
                traducao, inscricoes[envio.InscricaoId], linhas.DosPreenchimentos(envio.PreenchimentoIds), cancellationToken).ConfigureAwait(false);
        }
        return lidas;
    }

    private Task<List<InscricaoRecord>> InscricoesAsync(Guid[] ids, CancellationToken cancellationToken) =>
        dbContext.Inscricoes.AsNoTracking().Where(r => ids.Contains(r.Id)).OrderBy(static r => r.Id).ToListAsync(cancellationToken);

    /// <summary>Decifra as respostas de todas as inscrições antes de traduzir, para a decifragem não correr uma a uma.</summary>
    private async Task<TraducaoDaInscricao> TraducaoDecifradaAsync(LinhasDaInscricao linhas, CancellationToken cancellationToken)
    {
        await valores.DecifrarAntecipadamenteAsync(linhas.Respostas, cancellationToken).ConfigureAwait(false);
        return new(valores);
    }

    private static async Task<RespostasLidas> TraduzirAsync(
        TraducaoDaInscricao traducao, InscricaoRecord inscricao, LinhasDaInscricao linhas, CancellationToken cancellationToken) =>
        new(inscricao.Id, inscricao.Revisao, await traducao.FormularioAsync(inscricao, linhas, cancellationToken).ConfigureAwait(false));

    private Task<LinhasDaInscricao> LinhasDosEnviosAsync(
        Guid[] ids, IReadOnlyCollection<RespostasDeEnvios> envios, RespostasPedidas pedidas, CancellationToken cancellationToken)
    {
        Guid[] preenchimentos = [.. envios.SelectMany(static envio => envio.PreenchimentoIds).Distinct()];
        return LinhasPedidasAsync(ids, dbContext.PreenchimentosDoFormulario.Where(p => preenchimentos.Contains(p.Id)), pedidas, cancellationToken);
    }

    private async Task<LinhasDaInscricao> LinhasPedidasAsync(
        Guid[] ids, IQueryable<PreenchimentoDoFormularioRecord> dosEnvios, RespostasPedidas pedidas, CancellationToken cancellationToken)
    {
        IQueryable<PreenchimentoDoFormularioRecord> daInscricao = dosEnvios.Where(p => ids.Contains(p.InscricaoId));
        IQueryable<Guid> preenchimentos = daInscricao.Select(static p => p.Id);
        List<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias = await OcorrenciasPedidasAsync(ids, preenchimentos, pedidas, cancellationToken).ConfigureAwait(false);
        LinhasPedidas filtro = new(pedidas, ocorrencias);
        List<RespostaDaInscricaoRecord> respostas = await LinhasDaInscricao.RespostasParaLer(dbContext.RespostasDaInscricao.AsNoTracking(), ids, preenchimentos)
            .Where(r => (r.OcorrenciaId == null && filtro.Dados.Contains(r.DadoCodigo)) || (filtro.Pessoas.Contains(r.OcorrenciaId) && filtro.Subitens.Contains(r.DadoCodigo)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<EnderecoDaInscricaoRecord> enderecos = await LinhasDaInscricao.EnderecosParaLer(dbContext.EnderecosDaInscricao.AsNoTracking(), ids, preenchimentos)
            .Where(e => (e.OcorrenciaId == null && filtro.Dados.Contains(e.DadoCodigo)) || (filtro.Pessoas.Contains(e.OcorrenciaId) && filtro.Subitens.Contains(e.DadoCodigo)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        List<PreenchimentoDoFormularioRecord> registros = await daInscricao.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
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
