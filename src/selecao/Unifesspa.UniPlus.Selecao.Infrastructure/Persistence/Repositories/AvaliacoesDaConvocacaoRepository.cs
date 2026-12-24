namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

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
               select new CadastroNaBanca(avaliacao, encaminhamento.VersaoConfiguracaoId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<CadastroDaInscricao>> ListarDaInscricaoAsync(
        Guid processoSeletivoId, Guid bancaId, Guid inscricaoId, CancellationToken cancellationToken) =>
        await (from avaliacao in contexto.AvaliacoesDaConvocacao
               join encaminhamento in contexto.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
               where encaminhamento.ProcessoSeletivoId == processoSeletivoId && encaminhamento.BancaId == bancaId && encaminhamento.InscricaoId == inscricaoId
               select new CadastroDaInscricao(
                   encaminhamento.ConvocacaoId, encaminhamento.VersaoConfiguracaoId, encaminhamento.ModalidadeDeOrigemCodigo))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<int> ContarDaDesignacaoAsync(Guid designacaoId, CancellationToken cancellationToken) =>
        contexto.AvaliacoesDaConvocacao
            .Where(AvaliacaoDaConvocacao.NaSituacao(SituacaoDoCadastroNaBanca.EmAnalise))
            .CountAsync(avaliacao => avaliacao.DesignacaoId == designacaoId, cancellationToken);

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

    public uint ObterVersaoDaLinha(AvaliacaoDaConvocacao avaliacao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        return contexto.Entry(avaliacao).Property<uint>("Version").CurrentValue;
    }
}
