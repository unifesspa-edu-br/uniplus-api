namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class ReconciliacaoDosConvitesDaAgenda(UniPlusDbContext contexto, IComposicaoDaBancaRepository composicoes,
    IAgendaDasBancasRepository agenda, TimeProvider relogio) : IReconciliacaoDosConvitesDaAgenda
{
    private DbSet<RevisaoDosConvitesDaSessao> Revisoes => contexto.Set<RevisaoDosConvitesDaSessao>();

    public async Task<IReadOnlyList<SessaoParaReconciliarConvites>> ListarSobTravaAsync(Guid processoId, Guid bancaId,
        IReadOnlyCollection<Guid> sessoesConhecidas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessoesConhecidas);
        await TravarBancaAsync(processoId, bancaId, cancellationToken).ConfigureAwait(false);
        List<Guid> ids = await IdentificarSessoes(processoId, bancaId, sessoesConhecidas, relogio.GetUtcNow())
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (ids.Count == 0) return [];
        await agenda.TravarSessoesAsync(ids, bancaId, cancellationToken).ConfigureAwait(false);
        return await LerSelecionadas(processoId, bancaId, ids, relogio.GetUtcNow())
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<long> ObterRevisaoAsync(Guid processoId, Guid bancaId, Guid sessaoId, FinalidadeDosConvitesDaSessao finalidade,
        CancellationToken cancellationToken) =>
        (from sessao in SessoesPorVideo(processoId, bancaId)
         join revisao in Revisoes on sessao.Id equals revisao.SessaoId
         where sessao.Id == sessaoId && revisao.Finalidade == finalidade
         select revisao.Numero).SingleOrDefaultAsync(cancellationToken);

    public async Task<long?> AtualizarRevisaoAsync(Guid processoId, Guid bancaId, RevisaoDeConvitesPedida pedido,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Guid sessaoId = pedido.Sessao.SessaoId;
        await TravarBancaAsync(processoId, bancaId, cancellationToken).ConfigureAwait(false);
        IQueryable<SessaoAgendada> selecionada = SessoesPorVideo(processoId, bancaId).Where(sessao => sessao.Id == sessaoId);
        if (!await selecionada.AnyAsync(cancellationToken).ConfigureAwait(false)) return null;
        await agenda.TravarSessoesAsync([sessaoId], bancaId, cancellationToken).ConfigureAwait(false);
        SessaoParaReconciliarConvites? atual = await LerSelecionadas(processoId, bancaId, [sessaoId], relogio.GetUtcNow())
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return atual is not null && atual == pedido.Sessao
            ? await AtualizarSobTravaAsync(atual, pedido, cancellationToken).ConfigureAwait(false) : null;
    }

    private async Task<long?> AtualizarSobTravaAsync(SessaoParaReconciliarConvites sessao, RevisaoDeConvitesPedida pedido,
        CancellationToken cancellationToken)
    {
        RevisaoDosConvitesDaSessao? anterior = await Revisoes.FindAsync([sessao.SessaoId, pedido.Finalidade], cancellationToken)
            .ConfigureAwait(false);
        RevisaoDosConvitesDaSessao revisao = anterior ?? RevisaoDosConvitesDaSessao.Iniciar(sessao.SessaoId, pedido.Finalidade);
        Guid? participacao = sessao.Situacao == SituacaoDaSessaoParaConvites.Agendada &&
            pedido.Finalidade == FinalidadeDosConvitesDaSessao.Entrevista ? sessao.ParticipacaoVigenteId : null;
        long? numero = revisao.Atualizar(pedido.RevisaoEsperada,
            new(pedido.RevisaoDosConvidados, sessao.NumeroDaRemarcacao, sessao.Situacao, participacao));
        if (anterior is null && numero.HasValue) Revisoes.Add(revisao);
        return numero;
    }

    private Task TravarBancaAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        if (contexto.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A reconciliação da agenda exige uma transação aberta.");

        return composicoes.TravarParaDecidirAsync(processoId, bancaId, cancellationToken);
    }

    internal IQueryable<Guid> IdentificarSessoes(Guid processoId, Guid bancaId, IReadOnlyCollection<Guid> sessoesConhecidas,
        DateTimeOffset instante)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        IQueryable<RevisaoDosConvitesDaSessao> registradas = Revisoes;
        return SessoesPorVideo(processoId, bancaId)
            .Where(sessao => sessoesConhecidas.Contains(sessao.Id) || registradas.Any(revisao => revisao.SessaoId == sessao.Id)
                || (sessao.TerminaEm > instante && vigentes.Any(vigente => vigente.SessaoId == sessao.Id)))
            .Select(sessao => sessao.Id);
    }

    private IQueryable<SessaoAgendada> SessoesPorVideo(Guid processoId, Guid bancaId) =>
        contexto.SessoesDaBanca.AsNoTracking().Where(sessao => sessao.ProcessoSeletivoId == processoId &&
            sessao.BancaId == bancaId && sessao.Forma == FormaDaSessao.Videoconferencia);

    internal IQueryable<SessaoParaReconciliarConvites> LerSelecionadas(Guid processoId, Guid bancaId, IReadOnlyCollection<Guid> ids,
        DateTimeOffset instante)
    {
        IQueryable<ParticipanteDaSessao> vigentes = ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);
        return from sessao in SessoesPorVideo(processoId, bancaId)
               where ids.Contains(sessao.Id)
               orderby sessao.IniciaEm, sessao.Id
               let participacaoId = vigentes.Where(vigente => vigente.SessaoId == sessao.Id).Select(vigente => (Guid?)vigente.Id).FirstOrDefault()
               select new SessaoParaReconciliarConvites(sessao.Id, sessao.IniciaEm, sessao.TerminaEm,
                   sessao.VersaoDaSessao, sessao.NumeroDaRemarcacao, participacaoId,
                   participacaoId == null ? SituacaoDaSessaoParaConvites.SemParticipantes
                       : sessao.TerminaEm > instante ? SituacaoDaSessaoParaConvites.Agendada : SituacaoDaSessaoParaConvites.Encerrada);
    }
}
