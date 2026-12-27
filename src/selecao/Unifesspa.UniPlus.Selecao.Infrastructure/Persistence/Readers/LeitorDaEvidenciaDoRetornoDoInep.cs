namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class LeitorDaEvidenciaDoRetornoDoInep(UniPlusDbContext context, ILeitorDasEdicoesDoEnem leitorDasEdicoes)
    : ILeitorDaEvidenciaDoRetornoDoInep
{
    public async Task<IReadOnlyList<EvidenciasDaInscricaoDoInep>> LerAsync(
        PedidoDaEvidenciaDoRetornoDoInep pedido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(pedido.PeriodoDaInscricao, nameof(pedido));
        ArgumentNullException.ThrowIfNull(pedido.EdicoesCodigo, nameof(pedido));
        IQueryable<InscricaoRecord> inscricoes = context.Inscricoes.AsNoTracking().Where(i => i.ProcessoSeletivoId == pedido.ProcessoSeletivoId && i.Situacao == SituacaoInscricao.Enviada);
        Guid[]? filtro = pedido.InscricaoIds?.Distinct().ToArray();
        if (filtro is not null) inscricoes = inscricoes.Where(i => filtro.Contains(i.Id));
        List<Guid> ids = await inscricoes.OrderBy(i => i.Id).Select(i => i.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<(Guid InscricaoId, EvidenciaDoRetornoDoInep Evidencia)> apuradas = [];
        IReadOnlyList<ResumoDaEdicaoDoEnem> resumos = await leitorDasEdicoes.ResumirAsync(
            pedido.ProcessoSeletivoId, pedido.EtapaProcessoId, pedido.EdicoesCodigo.Distinct(StringComparer.Ordinal).ToArray(), cancellationToken).ConfigureAwait(false);
        foreach (ResumoDaEdicaoDoEnem resumo in resumos)
            apuradas.AddRange(await EvidenciasDaEdicaoAsync(pedido, resumo, ids, cancellationToken).ConfigureAwait(false));
        ILookup<Guid, EvidenciaDoRetornoDoInep> porInscricao = apuradas.ToLookup(static item => item.InscricaoId, static item => item.Evidencia);
        return [.. ids.Select(id => new EvidenciasDaInscricaoDoInep(id, [.. porInscricao[id]]))];
    }

    private async Task<List<(Guid InscricaoId, EvidenciaDoRetornoDoInep Evidencia)>> EvidenciasDaEdicaoAsync(
        PedidoDaEvidenciaDoRetornoDoInep pedido, ResumoDaEdicaoDoEnem resumo, IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        int edicao = EdicaoDoEnemDaNota.De(resumo.EdicaoCodigo).Ano;
        SituacaoDaConsultaDaEdicao situacao = ConsultaDoInepDaEdicao.Situar(resumo, pedido.PeriodoDaInscricao);
        IQueryable<Guid> daEdicao = InscritosDaEdicaoDoEnem.DaEdicao(context, pedido.ProcessoSeletivoId, resumo.EdicaoCodigo).Select(i => i.Id);
        HashSet<Guid> indicadas = await SoAsPedidasAsync(daEdicao, pedido, cancellationToken).ConfigureAwait(false);
        Guid? envioId = resumo.UltimoEnvio?.Id;
        IQueryable<Guid> doEnvio = context.Set<InscricaoNaParteDoEnvio>().AsNoTracking().Where(i => i.GeracaoDeEnvioId == envioId).Select(i => i.InscricaoId);
        HashSet<Guid> enviadas = await SoAsPedidasAsync(doEnvio, pedido, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, bool> presencas = await PresencasAsync(envioId, pedido.InscricaoIds, cancellationToken).ConfigureAwait(false);
        var dados = new DadosDaEdicao(edicao, pedido.PeriodoDaInscricao.Encerrou(pedido.Instante), resumo, situacao, indicadas, enviadas, presencas);
        return [.. ids.Select(id => (id, dados.EvidenciaDe(id)))];
    }

    // Quem pede poucas inscrições não carrega as do processo inteiro.
    private static async Task<HashSet<Guid>> SoAsPedidasAsync(
        IQueryable<Guid> inscricoes, PedidoDaEvidenciaDoRetornoDoInep pedido, CancellationToken cancellationToken)
    {
        if (pedido.InscricaoIds is { } pedidas) inscricoes = inscricoes.Where(id => pedidas.Contains(id));
        return await inscricoes.ToHashSetAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Dictionary<Guid, bool>> PresencasAsync(Guid? envioId, IReadOnlyCollection<Guid>? pedidas, CancellationToken cancellationToken)
    {
        IQueryable<Guid> importacoes = context.RecebimentosDePartesDoEnvio.AsNoTracking().Where(r => r.GeracaoDeEnvioId == envioId).Select(r => r.ImportacaoId);
        IQueryable<LoteDeNotasDoEnem> lotes = context.LotesDeNotasDoEnem.AsNoTracking().Where(l => importacoes.Contains(l.Id));
        IQueryable<PresencaNoLote> vigentes = VigenciaDasNotasDoEnem.InscricoesVigentes(context, lotes);
        if (pedidas is not null) vigentes = vigentes.Where(p => pedidas.Contains(p.InscricaoId));
        List<PresencaNoLote> presencas = await vigentes.ToListAsync(cancellationToken).ConfigureAwait(false);
        return presencas.ToDictionary(static p => p.InscricaoId, static p => p.Conflito);
    }

    private sealed record DadosDaEdicao(int Edicao, bool Encerrado, ResumoDaEdicaoDoEnem Resumo,
        SituacaoDaConsultaDaEdicao Situacao, HashSet<Guid> Indicadas, HashSet<Guid> Enviadas, Dictionary<Guid, bool> Presencas)
    {
        public EvidenciaDoRetornoDoInep EvidenciaDe(Guid id)
        {
            if (!Encerrado) return EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(Edicao);
            if (!Situacao.UltimoEnvioDepoisDoEncerramento) return EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(Edicao);
            if (!Indicadas.Contains(id)) return EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(Edicao);
            if (!Enviadas.Contains(id)) return EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(Edicao);
            if (Situacao.Situacao != SituacaoDaConsultaAoInep.Concluida)
                return EvidenciaDoRetornoDoInep.ConsultaIncompleta(Edicao, Resumo.PartesRecebidas, Resumo.UltimoEnvio!.TotalDePartes);
            if (!Presencas.TryGetValue(id, out bool conflito)) return EvidenciaDoRetornoDoInep.SemResultado(Edicao);
            // A aplicação confirma se ainda há curso pendente.
            return conflito ? EvidenciaDoRetornoDoInep.ConflitoPendente(Edicao) : EvidenciaDoRetornoDoInep.ComResultado(Edicao);
        }
    }
}
