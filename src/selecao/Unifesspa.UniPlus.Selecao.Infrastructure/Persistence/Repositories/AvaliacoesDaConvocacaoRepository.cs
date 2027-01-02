namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class AvaliacoesDaConvocacaoRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes)
    : IAvaliacoesDaConvocacaoRepository
{
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    public Task TravarAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken) =>
        TravarAsync([avaliacaoId], bancaId, cancellationToken);

    public Task TravarAsync(IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.AvaliacoesDaBanca, avaliacaoIds, bancaId, cancellationToken);

    public Task TravarDaInscricaoParaLeituraAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.AvaliacoesDaInscricaoCompartilhadas, inscricaoId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Guid?>> ObterAtribuicoesVigentesAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        await (from avaliacao in contexto.AvaliacoesDaConvocacao
               join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
               where avaliacaoIds.Contains(avaliacao.Id) && encaminhamento.BancaId == bancaId
               select new { avaliacao.Id, avaliacao.AtribuicaoVigenteId })
            .ToDictionaryAsync(avaliacao => avaliacao.Id, avaliacao => avaliacao.AtribuicaoVigenteId, cancellationToken).ConfigureAwait(false);

    public async Task<CadastroNaBanca?> ObterNaBancaAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken) =>
        (await ListarNaBancaAsync([avaliacaoId], bancaId, cancellationToken).ConfigureAwait(false)).SingleOrDefault();

    public async Task<IReadOnlyList<CadastroNaBanca>> ListarNaBancaAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        await (from avaliacao in contexto.AvaliacoesDaConvocacao
               join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
               where avaliacaoIds.Contains(avaliacao.Id) && encaminhamento.BancaId == bancaId
               select new CadastroNaBanca(avaliacao, encaminhamento.VersaoConfiguracaoId, encaminhamento.ChamadaId,
                   encaminhamento.ConvocacaoId, encaminhamento.InscricaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarBancasComCadastroEmAnaliseAsync(
        Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken) =>
        await (from avaliacao in contexto.AvaliacoesDaConvocacao
                   .Where(AvaliacaoDaConvocacao.NaSituacao(SituacaoDoCadastroNaBanca.EmAnalise))
               join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
               where encaminhamento.InscricaoId == inscricaoId && encaminhamento.ConvocacaoId == convocacaoId
               select encaminhamento.BancaId)
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<BancaNaChamada>> ListarBancasEChamadasComCadastroEmAnaliseAsync(CancellationToken cancellationToken)
    {
        var linhas = await (from avaliacao in contexto.AvaliacoesDaConvocacao
                                .Where(AvaliacaoDaConvocacao.NaSituacao(SituacaoDoCadastroNaBanca.EmAnalise))
                            join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
                            select new { encaminhamento.ProcessoSeletivoId, encaminhamento.BancaId, encaminhamento.ChamadaId })
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. linhas.Select(static linha => new BancaNaChamada(linha.ProcessoSeletivoId, linha.BancaId, linha.ChamadaId))];
    }

    public async Task<IReadOnlyList<CadastroNaBanca>> ListarEmAnaliseNaChamadaAsync(
        BancaNaChamada banca, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return await (from avaliacao in contexto.AvaliacoesDaConvocacao.AsNoTracking()
                          .Where(AvaliacaoDaConvocacao.NaSituacao(SituacaoDoCadastroNaBanca.EmAnalise))
                      join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
                      where encaminhamento.ProcessoSeletivoId == banca.ProcessoSeletivoId && encaminhamento.BancaId == banca.BancaId
                          && encaminhamento.ChamadaId == banca.ChamadaId
                      select new CadastroNaBanca(avaliacao, encaminhamento.VersaoConfiguracaoId, encaminhamento.ChamadaId,
                          encaminhamento.ConvocacaoId, encaminhamento.InscricaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ConclusaoDaConvocacao>> ListarConclusoesDaConvocacaoAsync(
        Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid> daConvocacao = await (from encaminhamento in contexto.EncaminhamentosDaConvocacao
                                                     join avaliacao in contexto.AvaliacoesDaConvocacao on encaminhamento.Id equals avaliacao.EncaminhamentoId
                                                     join conclusao in contexto.ConclusoesDaPreAnalise on avaliacao.Id equals conclusao.AvaliacaoId
                                                     where encaminhamento.InscricaoId == inscricaoId && encaminhamento.ConvocacaoId == convocacaoId
                                                     select new { conclusao.Id, encaminhamento.BancaId })
            .ToDictionaryAsync(static linha => linha.Id, static linha => linha.BancaId, cancellationToken).ConfigureAwait(false);
        List<ConclusaoDaPreAnalise> conclusoes = daConvocacao.Count == 0 ? [] : await contexto.ConclusoesDaPreAnalise.AsNoTracking()
            .Include(static conclusao => conclusao.Pedidos).ThenInclude(static pedido => pedido.Itens)
            .Where(conclusao => daConvocacao.Keys.Contains(conclusao.Id))
            .OrderBy(static conclusao => conclusao.ConcluidaEm).ThenBy(static conclusao => conclusao.Id)
            .AsSplitQuery().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. conclusoes.Select(conclusao => new ConclusaoDaConvocacao(conclusao, daConvocacao[conclusao.Id]))];
    }

    public Task<int> ContarDaDesignacaoAsync(Guid designacaoId, CancellationToken cancellationToken) =>
        contexto.AvaliacoesDaConvocacao
            .Where(AvaliacaoDaConvocacao.NaSituacao(SituacaoDoCadastroNaBanca.EmAnalise))
            .CountAsync(avaliacao => avaliacao.DesignacaoId == designacaoId && avaliacao.SituacaoDaPreAnalise == null, cancellationToken);

    public async Task<IReadOnlyList<AvaliacoesDaBanca>> ContarPorBancaAsync(ChamadaAvaliada chamada, CancellationToken cancellationToken) =>
        await (from encaminhamento in EncaminhadosDa(chamada)
               join avaliacao in contexto.AvaliacoesDaConvocacao on encaminhamento.Id equals avaliacao.EncaminhamentoId
               group avaliacao by encaminhamento.BancaId into daBanca
               select new AvaliacoesDaBanca(
                   daBanca.Key, daBanca.Count(), daBanca.Count(avaliacao => avaliacao.ParecerVigenteId != null)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<AvaliacaoNaAnalise>> ListarDasInscricoesAsync(
        ChamadaAvaliada chamada, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken) =>
        await (from encaminhamento in EncaminhadosDa(chamada)
               join avaliacao in contexto.AvaliacoesDaConvocacao on encaminhamento.Id equals avaliacao.EncaminhamentoId
               where inscricaoIds.Contains(encaminhamento.InscricaoId)
               select new AvaliacaoNaAnalise(encaminhamento.ConvocacaoId, encaminhamento.PrimeiraBancaDaAnaliseId, avaliacao.Id,
                   avaliacao.ParecerVigenteId, encaminhamento.InscricaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    // As duas leituras projetam só a conta: nenhum conteúdo de parecer ou de votação sai do banco.
    public async Task<ILookup<Guid, PessoaDaBanca>> ListarQuemAvaliouAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(avaliacaoIds);
        List<ContaQueAvaliou> assinaram = await QuemAssinouParecer(avaliacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);
        List<ContaQueAvaliou> integraram = await QuemIntegrouVotacao(avaliacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);
        return assinaram.Concat(integraram).Distinct().ToLookup(
            static conta => conta.AvaliacaoId, static conta => new PessoaDaBanca(conta.Emissor, conta.ContaId));
    }

    private IQueryable<ContaQueAvaliou> QuemAssinouParecer(IReadOnlyCollection<Guid> avaliacaoIds) =>
        contexto.PareceresDaBanca.Where(parecer => avaliacaoIds.Contains(parecer.AvaliacaoId))
            .Select(static parecer => new ContaQueAvaliou(parecer.AvaliacaoId, parecer.RegistradoPorEmissor, parecer.RegistradoPorContaId));

    private IQueryable<ContaQueAvaliou> QuemIntegrouVotacao(IReadOnlyCollection<Guid> avaliacaoIds) =>
        from votacao in contexto.VotacoesDaAvaliacao
        where avaliacaoIds.Contains(votacao.AvaliacaoId)
        from integrante in votacao.Integrantes
        join designacao in contexto.Set<DesignacaoNaBanca>() on integrante.DesignacaoId equals designacao.Id
        select new ContaQueAvaliou(votacao.AvaliacaoId, designacao.Pessoa.Emissor, designacao.Pessoa.ContaId);

    public async Task<IReadOnlyList<ParecerDaBanca>> ListarPareceresAsync(
        IReadOnlyCollection<Guid> parecerIds, CancellationToken cancellationToken) =>
        await contexto.PareceresDaBanca.AsNoTracking().Include(parecer => parecer.Itens)
            .Where(parecer => parecerIds.Contains(parecer.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<int> ContarSemResultadoNaBancaAsync(Guid bancaId, CancellationToken cancellationToken) =>
        (from avaliacao in contexto.AvaliacoesDaConvocacao.Where(AvaliacaoDaConvocacao.SemResultado)
         join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
         where encaminhamento.BancaId == bancaId
         select avaliacao.Id).CountAsync(cancellationToken);

    public void Adicionar(AtribuicaoDaAvaliacao atribuicao)
    {
        ArgumentNullException.ThrowIfNull(atribuicao);
        contexto.AtribuicoesDaAvaliacao.Add(atribuicao);
    }

    public Task<ParecerDaBanca?> ObterUltimoParecerAsync(Guid avaliacaoId, CancellationToken cancellationToken) =>
        contexto.PareceresDaBanca.AsNoTracking().Include(parecer => parecer.Itens)
            .Where(parecer => parecer.AvaliacaoId == avaliacaoId)
            .OrderByDescending(parecer => parecer.Numero)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<UltimoParecer?> ObterUltimoRegistradoAsync(IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken) =>
        (from parecer in contexto.PareceresDaBanca
         join designacao in contexto.Set<DesignacaoNaBanca>() on parecer.DesignacaoId equals designacao.Id
         where avaliacaoIds.Contains(parecer.AvaliacaoId)
         orderby parecer.RegistradoEm descending, parecer.Numero descending, parecer.Id descending
         select new UltimoParecer(parecer.Id, parecer.AvaliacaoId, parecer.DesignacaoId, designacao.BancaId, parecer.RegistradoEm))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<ParecerDaBanca> ObterParecerAsync(Guid parecerId, CancellationToken cancellationToken) =>
        contexto.PareceresDaBanca.AsNoTracking().Include(parecer => parecer.Itens)
            .SingleAsync(parecer => parecer.Id == parecerId, cancellationToken);

    public void AdicionarParecer(ParecerDaBanca parecer)
    {
        ArgumentNullException.ThrowIfNull(parecer);
        contexto.PareceresDaBanca.Add(parecer);
    }

    public Task<DevolucaoDaAvaliacao?> ObterUltimaDevolucaoAsync(Guid avaliacaoId, CancellationToken cancellationToken) =>
        contexto.DevolucoesDaAvaliacao.AsNoTracking()
            .Where(devolucao => devolucao.AvaliacaoId == avaliacaoId)
            .OrderByDescending(devolucao => devolucao.DevolvidaEm).ThenByDescending(devolucao => devolucao.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public void AdicionarDevolucao(DevolucaoDaAvaliacao devolucao)
    {
        ArgumentNullException.ThrowIfNull(devolucao);
        contexto.DevolucoesDaAvaliacao.Add(devolucao);
    }

    public void AdicionarConclusao(ConclusaoDaPreAnalise conclusao)
    {
        ArgumentNullException.ThrowIfNull(conclusao);
        contexto.ConclusoesDaPreAnalise.Add(conclusao);
    }

    public Task<ConclusaoDaPreAnalise?> ObterUltimaConclusaoAsync(Guid avaliacaoId, CancellationToken cancellationToken) =>
        contexto.ConclusoesDaPreAnalise.AsNoTracking()
            .Where(conclusao => conclusao.AvaliacaoId == avaliacaoId)
            .OrderByDescending(static conclusao => conclusao.Numero)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<ReaberturaDaPreAnalise?> ObterReaberturaDaUltimaConclusaoAsync(Guid avaliacaoId, CancellationToken cancellationToken)
    {
        IQueryable<ReaberturaDaPreAnalise> reaberturas = contexto.ReaberturasDaPreAnalise.AsNoTracking();
        return contexto.ConclusoesDaPreAnalise
            .Where(conclusao => conclusao.AvaliacaoId == avaliacaoId)
            .OrderByDescending(static conclusao => conclusao.Numero)
            .Take(1)
            .Join(reaberturas, static conclusao => conclusao.Id, static reabertura => reabertura.ConclusaoId,
                static (_, reabertura) => reabertura)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public void AdicionarReabertura(ReaberturaDaPreAnalise reabertura)
    {
        ArgumentNullException.ThrowIfNull(reabertura);
        contexto.ReaberturasDaPreAnalise.Add(reabertura);
    }

    // O índice é o da versão com o processo; a chamada sozinha não tem índice.
    private IQueryable<EncaminhamentoDaConvocacao> EncaminhadosDa(ChamadaAvaliada chamada) =>
        contexto.EncaminhamentosDaConvocacao.Where(encaminhamento =>
            encaminhamento.VersaoConfiguracaoId == chamada.VersaoConfiguracaoId
            && encaminhamento.ProcessoSeletivoId == chamada.ProcessoSeletivoId && encaminhamento.ChamadaId == chamada.ChamadaId);

    public uint ObterVersaoDaLinha(AvaliacaoDaConvocacao avaliacao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        return contexto.Entry(avaliacao).Property<uint>("Version").CurrentValue;
    }

    // Uma coluna marcada como alterada basta para o banco trocar o xmin, mesmo que ela receba o valor que já tinha.
    public void RenovarVersaoDaLinha(AvaliacaoDaConvocacao avaliacao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        contexto.Entry(avaliacao).Property(a => a.ParecerVigenteId).IsModified = true;
    }

    private sealed record ContaQueAvaliou(Guid AvaliacaoId, string Emissor, string ContaId);
}
