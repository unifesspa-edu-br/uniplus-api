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

    public async Task<IReadOnlyList<Guid>> ListarAvaliacoesDaSessaoAsync(Guid sessaoId, CancellationToken cancellationToken) =>
        await ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao).Where(participante => participante.SessaoId == sessaoId)
            .Select(participante => participante.AvaliacaoId).ToListAsync(cancellationToken).ConfigureAwait(false);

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
        Dictionary<Guid, SituacaoParaRemarcar> situacoes = await LerSituacoesAsync(lidas, cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(lida => new AvaliacaoNaAgenda(lida.AvaliacaoId, lida.ConvocacaoId, banca.BancaId, banca.ChamadaId,
            lida is { ParticipacaoId: { } participacaoId, Sessao: { } sessao }
                ? new(participacaoId, sessao) { ParaRemarcar = situacoes.GetValueOrDefault(participacaoId) } : null))];
    }

    public async Task<IReadOnlyList<Guid>> ListarConvocacoesQueJaParticiparamAsync(Guid sessaoId, CancellationToken cancellationToken) =>
        await (from participante in contexto.ParticipantesDaSessao
               join par in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals par.AvaliacaoId
               where participante.SessaoId == sessaoId
               select par.Encaminhamento.ConvocacaoId)
            .Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<PresencaDaParticipacao>> ListarPresencasAsync(
        Guid sessaoId, IReadOnlyCollection<Guid> participacaoIds, CancellationToken cancellationToken)
    {
        List<ParticipacaoComPresenca> lidas = await Presencas(sessaoId, participacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. lidas.Select(static lida => new PresencaDaParticipacao(
            lida.ParticipacaoId, lida.UltimoNumero ?? 0, lida.Vigente, lida.TemVotoVigente, lida.TemParecerVigente))];
    }

    public Task<int> ContarSessoesMarcadasAsync(Guid bancaId, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        return contexto.SessoesDaBanca
            .Where(sessao => sessao.BancaId == bancaId && sessao.TerminaEm > agora && vigentes.Any(vigente => vigente.SessaoId == sessao.Id))
            .CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RegistroDaBancaNaParticipacao>> ListarRegistrosDaSessaoAsync(Guid sessaoId, CancellationToken cancellationToken) =>
        await RegistrosDaSessao(sessaoId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> TemFaltaVigenteAsync(Guid avaliacaoId, CancellationToken cancellationToken) =>
        FaltasDaAvaliacao(avaliacaoId).AnyAsync(cancellationToken);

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

    public void Adicionar(IReadOnlyCollection<PresencaNaSessao> presencas)
    {
        ArgumentNullException.ThrowIfNull(presencas);
        contexto.PresencasNaSessao.AddRange(presencas);
    }

    internal IQueryable<ParticipacaoComPresenca> Presencas(Guid sessaoId, IReadOnlyCollection<Guid> participacaoIds)
    {
        IQueryable<PresencaNaSessao> todas = contexto.PresencasNaSessao;
        IQueryable<PresencaNaSessao> vigentes = PresencasVigentes.Todas(contexto);
        IQueryable<Guid> comVoto = RegistrosDaBanca.AvaliacoesComVoto(contexto);
        IQueryable<Guid> comParecer = RegistrosDaBanca.AvaliacoesComParecer(contexto);
        return from participante in ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
               where participante.SessaoId == sessaoId && participacaoIds.Contains(participante.Id)
               from vigente in vigentes.Where(dela => dela.ParticipacaoId == participante.Id).DefaultIfEmpty()
               select new ParticipacaoComPresenca(participante.Id,
                   todas.Where(dela => dela.ParticipacaoId == participante.Id).Max(dela => (int?)dela.Numero), vigente,
                   comVoto.Contains(participante.AvaliacaoId), comParecer.Contains(participante.AvaliacaoId));
    }

    internal IQueryable<RegistroDaBancaNaParticipacao> RegistrosDaSessao(Guid sessaoId) =>
        RegistrosDaBanca.De(contexto,
            ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao).Where(participante => participante.SessaoId == sessaoId));

    internal IQueryable<RegistroDaBancaNaParticipacao> RegistrosDasParticipacoes(IReadOnlyCollection<Guid> participacaoIds) =>
        RegistrosDaBanca.DasParticipacoes(contexto, participacaoIds);

    internal IQueryable<ParticipanteDaSessao> FaltasDaAvaliacao(Guid avaliacaoId)
    {
        IQueryable<PresencaNaSessao> faltas = PresencasVigentes.Faltas(contexto);
        return ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao)
            .Where(participante => participante.AvaliacaoId == avaliacaoId && faltas.Any(falta => falta.ParticipacaoId == participante.Id));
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

    private async Task<Dictionary<Guid, SituacaoParaRemarcar>> LerSituacoesAsync(
        IReadOnlyList<AvaliacaoComParticipacao> lidas, CancellationToken cancellationToken)
    {
        Guid[] participacaoIds = [.. lidas.Select(static lida => lida.ParticipacaoId).OfType<Guid>()];
        return await RegistrosDasParticipacoes(participacaoIds)
            .ToDictionaryAsync(static registro => registro.ParticipacaoId, static registro => registro.ParaRemarcar, cancellationToken)
            .ConfigureAwait(false);
    }

    internal sealed record AvaliacaoComParticipacao(Guid AvaliacaoId, Guid ConvocacaoId, Guid? ParticipacaoId, SessaoAgendada? Sessao);

    internal sealed record ParticipacaoComPresenca(
        Guid ParticipacaoId, int? UltimoNumero, PresencaNaSessao? Vigente, bool TemVotoVigente, bool TemParecerVigente);
}
