namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

internal sealed class AgendaDasBancasReader(UniPlusDbContext contexto) : IAgendaDasBancasReader
{
    private IQueryable<ParticipanteDaSessao> Vigentes => ParticipacaoVigente.Entre(contexto.ParticipantesDaSessao);

    public async Task<PaginaDaAgenda<SessaoNaAgenda>> ListarSessoesAsync(PedidoDaAgenda pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        PaginaPedida pagina = pedido.Pagina;
        OrderedKeysetPage<SessaoAgendada> lida = await OrderedKeysetCursor.ApplyAsync(Sessoes(pedido), PorInicio(pedido),
            pagina.AfterSortKey, pagina.AfterId, pagina.Limit, pagina.Direction, cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. lida.Items.Select(static sessao => sessao.Id)];
        ILookup<Guid, ParticipacaoNaSessao> participacoes = (await Participacoes(ids).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToLookup(static participacao => participacao.SessaoId);
        return new([.. lida.Items.Select(sessao => new SessaoNaAgenda(sessao, [.. participacoes[sessao.Id]]))], lida.Previous, lida.Next);
    }

    public async Task<PaginaDaAgenda<ConvocacaoSemSessao>> ListarConvocacoesSemSessaoAsync(PedidoDaAgenda pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        PaginaPedida pagina = pedido.Pagina;
        OrderedKeysetPage<ConvocacaoSemSessao> lida = await OrderedKeysetCursor.ApplyAsync(SemSessao(pedido), PorNumeroDaInscricao(pedido),
            pagina.AfterSortKey, pagina.AfterId, pagina.Limit, pagina.Direction, cancellationToken).ConfigureAwait(false);
        return new(lida.Items, lida.Previous, lida.Next);
    }

    public async Task<IReadOnlyList<SessaoDaPessoaConvocada>> ListarDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        await DaInscricao(inscricaoId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, string>> LerNumerosAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        if (inscricaoIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await contexto.Inscricoes.AsNoTracking().Where(inscricao => inscricaoIds.Contains(inscricao.Id))
            .ToDictionaryAsync(inscricao => inscricao.Id, inscricao => inscricao.NumeroInscricao!, cancellationToken).ConfigureAwait(false);
    }
    public async Task<IReadOnlyList<PresencaNaAgenda>> ListarPresencasAsync(
        IReadOnlyCollection<Guid> participacaoIds, CancellationToken cancellationToken) =>
        await Presencas(participacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ListarImpedidasDeRemarcarAsync(
        IReadOnlyCollection<Guid> participacaoIds, CancellationToken cancellationToken) =>
        await ImpedidasDeRemarcar(participacaoIds).ToListAsync(cancellationToken).ConfigureAwait(false);

    // Só a correção tem justificativa. A consulta verifica se há uma, sem trazer o texto cifrado.
    internal IQueryable<PresencaNaAgenda> Presencas(IReadOnlyCollection<Guid> participacaoIds) =>
        from presenca in PresencasVigentes.Todas(contexto)
        where participacaoIds.Contains(presenca.ParticipacaoId)
        select new PresencaNaAgenda(presenca.ParticipacaoId, presenca.Situacao, presenca.MotivoId, presenca.RegistradaEm, presenca.Justificativa != null);

    internal IQueryable<Guid> ImpedidasDeRemarcar(IReadOnlyCollection<Guid> participacaoIds) =>
        PresencasVigentes.Faltas(contexto).Where(falta => participacaoIds.Contains(falta.ParticipacaoId)).Select(falta => falta.ParticipacaoId);

    internal IQueryable<ParticipacaoNaSessao> Participacoes(IReadOnlyCollection<Guid> sessaoIds)
    {
        IQueryable<ParticipanteDaSessao> vigentes = Vigentes;
        return from participante in contexto.ParticipantesDaSessao
               where sessaoIds.Contains(participante.SessaoId)
               join avaliada in AvaliacaoNaBanca.Todas(contexto) on participante.AvaliacaoId equals avaliada.AvaliacaoId
               select new ParticipacaoNaSessao(participante.SessaoId, participante.Id, avaliada.Encaminhamento.ConvocacaoId,
                   avaliada.Encaminhamento.InscricaoId, vigentes.Any(vigente => vigente.Id == participante.Id));
    }

    internal IQueryable<ConvocacaoSemSessao> SemSessao(PedidoDaAgenda pedido) =>
        from avaliada in AvaliadasSemSessao(pedido)
        join inscricao in contexto.Inscricoes on avaliada.Encaminhamento.InscricaoId equals inscricao.Id
        select new ConvocacaoSemSessao
        {
            Id = avaliada.Encaminhamento.ConvocacaoId,
            ChamadaId = avaliada.Encaminhamento.ChamadaId,
            InscricaoId = inscricao.Id,
            NumeroInscricao = inscricao.NumeroInscricao!,
        };

    private IQueryable<AvaliacaoNaBanca> AvaliadasSemSessao(PedidoDaAgenda pedido)
    {
        IQueryable<ParticipanteDaSessao> vigentes = Vigentes;
        IQueryable<AvaliacaoNaBanca> semSessao = AvaliacaoNaBanca.Da(contexto, pedido.BancaId)
            .Where(avaliada => !vigentes.Any(vigente => vigente.AvaliacaoId == avaliada.AvaliacaoId));
        return pedido.ChamadaId is { } chamadaId
            ? semSessao.Where(avaliada => avaliada.Encaminhamento.ChamadaId == chamadaId)
            : semSessao;
    }

    // A consulta não lê a coluna do link da discussão: o que não sai do banco não pode chegar à pessoa.
    internal IQueryable<SessaoDaPessoaConvocada> DaInscricao(Guid inscricaoId) =>
        from vigente in Vigentes
        join avaliada in AvaliacaoNaBanca.Todas(contexto) on vigente.AvaliacaoId equals avaliada.AvaliacaoId
        join sessao in contexto.SessoesDaBanca on vigente.SessaoId equals sessao.Id
        where avaliada.Encaminhamento.InscricaoId == inscricaoId
        orderby sessao.IniciaEm, sessao.Id
        select new SessaoDaPessoaConvocada(
            sessao.IniciaEm, sessao.TerminaEm, sessao.Forma, sessao.Local, sessao.LinkDaEntrevista, sessao.BancaId, sessao.VersaoConfiguracaoId)
        {
            AgendadaEm = sessao.AgendadaEm,
        };

    private IQueryable<SessaoAgendada> Sessoes(PedidoDaAgenda pedido)
    {
        IQueryable<SessaoAgendada> daBanca = contexto.SessoesDaBanca.AsNoTracking().Where(sessao => sessao.BancaId == pedido.BancaId);
        return pedido.ChamadaId is { } chamadaId ? daBanca.Where(sessao => sessao.ChamadaId == chamadaId) : daBanca;
    }

    private static KeysetSort<SessaoAgendada> PorInicio(PedidoDaAgenda pedido) => new(
        [KeysetSortColumn<SessaoAgendada>.For("inicio", sessao => sessao.IniciaEm, static sessao => InstanteDoCursor.Escrever(sessao.IniciaEm))],
        static (partes, id) => new { IniciaEm = InstanteDoCursor.Ler(partes[0]), Id = id },
        CondicoesDe(pedido));

    private static KeysetSort<ConvocacaoSemSessao> PorNumeroDaInscricao(PedidoDaAgenda pedido) => new(
        [KeysetSortColumn<ConvocacaoSemSessao>.For("numero_inscricao", convocacao => convocacao.NumeroInscricao, static convocacao => convocacao.NumeroInscricao)],
        static (partes, id) => new { NumeroInscricao = partes[0], Id = id },
        CondicoesDe(pedido));

    private static CondicoesDoFiltro CondicoesDe(PedidoDaAgenda pedido) => CondicoesDoFiltro.De(ParteDoFiltro.De(pedido.ChamadaId));
}
