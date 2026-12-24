namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class AgendaDasBancasRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes) : IAgendaDasBancasRepository
{
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    public Task TravarSessoesAsync(IReadOnlyCollection<Guid> sessaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.SessoesDaBanca, sessaoIds, bancaId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListarSessoesDasParticipacoesAsync(
        IReadOnlyCollection<Guid> participacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        await (from participante in contexto.ParticipantesDaSessao
               join sessao in contexto.SessoesDaBanca on participante.SessaoId equals sessao.Id
               where sessao.BancaId == bancaId && participacaoIds.Contains(participante.Id)
               select sessao.Id)
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarAvaliacoesAsync(
        IReadOnlyCollection<Guid> convocacaoIds, Guid bancaId, CancellationToken cancellationToken) =>
        await AvaliacaoNaBanca.Da(contexto, bancaId).Where(par => convocacaoIds.Contains(par.Encaminhamento.ConvocacaoId))
            .Select(par => par.AvaliacaoId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<LinksCifradosDaSessao?> ObterLinksAsync(Guid sessaoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.SessoesDaBanca.Where(sessao => sessao.Id == sessaoId && sessao.BancaId == bancaId)
            .Select(sessao => new LinksCifradosDaSessao(sessao.LinkDaEntrevista, sessao.LinkDaDiscussao))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<SessaoAgendada?> ObterNaBancaAsync(Guid sessaoId, Guid bancaId, CancellationToken cancellationToken) =>
        contexto.SessoesDaBanca.SingleOrDefaultAsync(sessao => sessao.Id == sessaoId && sessao.BancaId == bancaId, cancellationToken);

    public async Task<IReadOnlyList<AvaliacaoNaAgenda>> ListarAvaliacoesNaAgendaAsync(
        BancaNaChamada banca, IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        List<AvaliacaoComParticipacao> lidas = await NaAgenda(banca, convocacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(lida => new AvaliacaoNaAgenda(lida.AvaliacaoId, lida.ConvocacaoId, banca.BancaId, banca.ChamadaId,
            lida is { ParticipacaoId: { } participacaoId, Sessao: { } sessao } ? new(participacaoId, sessao) : null))];
    }

    public async Task<IReadOnlyList<Guid>> ListarConvocacoesQueJaParticiparamAsync(Guid sessaoId, CancellationToken cancellationToken) =>
        await (from participante in contexto.ParticipantesDaSessao
               join par in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals par.AvaliacaoId
               where participante.SessaoId == sessaoId
               select par.Encaminhamento.ConvocacaoId)
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<ChamadaNaBanca?> ObterChamadaAsync(BancaNaChamada banca, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(banca);
        return contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => encaminhamento.ProcessoSeletivoId == banca.ProcessoSeletivoId && encaminhamento.BancaId == banca.BancaId &&
                encaminhamento.ChamadaId == banca.ChamadaId)
            .OrderBy(encaminhamento => encaminhamento.Id)
            .Select(encaminhamento => new ChamadaNaBanca(encaminhamento.VersaoConfiguracaoId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public void Adicionar(SessaoAgendada sessao, IReadOnlyCollection<ParticipanteDaSessao> participantes)
    {
        ArgumentNullException.ThrowIfNull(sessao);
        contexto.SessoesDaBanca.Add(sessao);
        Adicionar(participantes);
    }

    public void Adicionar(AlteracaoDaSessao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        contexto.AlteracoesDaSessao.Add(alteracao);
    }

    public void Adicionar(IReadOnlyCollection<ParticipanteDaSessao> participantes)
    {
        ArgumentNullException.ThrowIfNull(participantes);
        contexto.ParticipantesDaSessao.AddRange(participantes);
    }

    internal IQueryable<AvaliacaoComParticipacao> NaAgenda(BancaNaChamada banca, IReadOnlyCollection<Guid> convocacaoIds)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        IQueryable<SessaoAgendada> sessoes = contexto.SessoesDaBanca;
        return from par in AvaliacaoNaBanca.Da(contexto, banca.BancaId)
               where par.Encaminhamento.ChamadaId == banca.ChamadaId && convocacaoIds.Contains(par.Encaminhamento.ConvocacaoId)
               from participante in vigentes.Where(vigente => vigente.AvaliacaoId == par.AvaliacaoId).DefaultIfEmpty()
               from sessao in sessoes.Where(dela => dela.Id == participante!.SessaoId).DefaultIfEmpty()
               select new AvaliacaoComParticipacao(par.AvaliacaoId, par.Encaminhamento.ConvocacaoId, (Guid?)participante!.Id, sessao);
    }

    internal sealed record AvaliacaoComParticipacao(Guid AvaliacaoId, Guid ConvocacaoId, Guid? ParticipacaoId, SessaoAgendada? Sessao);
}
