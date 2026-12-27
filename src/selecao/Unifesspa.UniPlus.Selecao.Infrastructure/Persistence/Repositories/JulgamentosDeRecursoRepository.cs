namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class JulgamentosDeRecursoRepository(
    UniPlusDbContext context, IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex) : IJulgamentosDeRecurso
{
    private readonly ResultadoGuardadoDoJulgamento _resultado = new(encryption, blindIndex);

    public Task AdicionarAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        context.JulgamentosDeRecurso.Add(julgamento);
        return PrepararGravacaoAsync(julgamento, cancellationToken);
    }

    // A leitura é rastreada para que o EF inclua sozinho o que cada ato acrescenta, sem alterar nenhuma linha lida.
    public async Task<JulgamentoDeRecurso?> ObterAsync(
        Guid processoSeletivoId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken = default)
    {
        JulgamentoDeRecurso? julgamento = await CompletosDaBanca(processoSeletivoId, bancaId)
            .SingleOrDefaultAsync(julgamento => julgamento.Id == julgamentoId, cancellationToken)
            .ConfigureAwait(false);
        if (julgamento is not null)
        {
            await _resultado.RestaurarAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }

        return julgamento;
    }

    public async Task<IReadOnlyList<DecisaoContestadaNoRecurso>> ListarDecisoesSemJulgamentoAsync(
        Guid processoSeletivoId, Guid recursoId, CancellationToken cancellationToken = default)
    {
        return await DecisoesForaDeJulgamento()
            .Where(decisao => decisao.RecursoId == recursoId && decisao.ProcessoSeletivoId == processoSeletivoId)
            .OrderBy(static decisao => decisao.VersaoEmQueEntrou).ThenBy(static decisao => decisao.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RecursoSemJulgamento>> ListarRecursosSemJulgamentoAsync(
        DateTimeOffset recebidosAntesDe, int limite, CancellationToken cancellationToken = default)
    {
        var porRecurso =
            from decisao in DecisoesForaDeJulgamento()
            join versao in context.VersoesDoRecurso
                on new { decisao.RecursoId, Numero = decisao.VersaoEmQueEntrou } equals new { versao.RecursoId, versao.Numero }
            where versao.ApresentadaEm < recebidosAntesDe
            group versao.ApresentadaEm by new { decisao.ProcessoSeletivoId, decisao.RecursoId } into doRecurso
            select new { doRecurso.Key.ProcessoSeletivoId, doRecurso.Key.RecursoId, RecebidoEm = doRecurso.Min() };
        return await porRecurso
            .OrderBy(static recurso => recurso.RecebidoEm).ThenBy(static recurso => recurso.RecursoId)
            .Take(limite)
            .Select(static recurso => new RecursoSemJulgamento(recurso.ProcessoSeletivoId, recurso.RecursoId, recurso.RecebidoEm))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    // Cada julgamento tem no máximo um seguinte, então só o último não é o anterior de nenhum outro. Uma só consulta traz os
    // recursos, os encaminhamentos e as propostas do mesmo instante: em duas, outro recurso poderia gravar os seus entre uma e outra.
    public Task<JulgamentoDeRecurso?> ObterUltimoSemResultadoAsync(
        Guid processoSeletivoId, Guid inscricaoId, DecisaoContestada contestada, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contestada);
        IQueryable<JulgamentoDeRecurso> julgamentos = context.JulgamentosDeRecurso;
        return DaDecisaoContestada(contestada)
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.InscricaoId == inscricaoId)
            .Where(julgamento => !julgamentos.Any(seguinte => seguinte.AnteriorId == julgamento.Id))
            .Include(static julgamento => julgamento.Recursos)
            .Include(static julgamento => julgamento.Encaminhamentos)
            .Include(static julgamento => julgamento.Propostas)
            .Include(static julgamento => julgamento.Decisao)
            .AsSingleQuery()
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlySet<Guid>> ListarBancasComRecursoPendenteAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        IQueryable<EncaminhamentoDoRecurso> queValem = EncaminhamentosQueValem();
        return await context.JulgamentosDeRecurso.AsNoTracking()
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.Decisao == null)
            .SelectMany(julgamento => queValem.Where(encaminhamento => encaminhamento.JulgamentoId == julgamento.Id))
            .Select(static encaminhamento => encaminhamento.BancaId)
            .ToHashSetAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<JulgamentoDeRecurso> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarDaBancaAsync(
        Guid processoSeletivoId, Guid bancaId, string? afterSortKey, Guid? afterId, int limit, PaginationDirection direction,
        CancellationToken cancellationToken = default)
    {
        OrderedKeysetPage<JulgamentoDeRecurso> pagina = await CursorKeyset
            .ApplyAsync(DaBanca(processoSeletivoId, bancaId), CondicoesDoFiltro.Nenhuma, afterSortKey, afterId, limit, direction, cancellationToken)
            .ConfigureAwait(false);
        return (pagina.Items, pagina.Previous, pagina.Next);
    }

    public async Task PrepararGravacaoAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        context.ChangeTracker.DetectChanges();
        if (context.Entry(julgamento).State == EntityState.Detached)
        {
            throw new InvalidOperationException($"O julgamento {julgamento.Id} não foi obtido nem adicionado por este contexto, e nada dele seria gravado.");
        }

        await _resultado
            .GuardarAsync(julgamento, registro => context.Entry((object)registro).State == EntityState.Added, cancellationToken)
            .ConfigureAwait(false);
    }

    // Uma só regra diz o que ainda está fora de julgamento, para a abertura e para a procura dos recursos esquecidos.
    private IQueryable<DecisaoContestadaNoRecurso> DecisoesForaDeJulgamento()
    {
        IQueryable<RecursoDoJulgamento> jaReunidas = context.RecursosDoJulgamento;
        return context.DecisoesRecorridas
            .AsNoTracking()
            .Where(decisao => !jaReunidas.Any(recurso => recurso.DecisaoRecorridaId == decisao.Id));
    }

    private IQueryable<JulgamentoDeRecurso> DaDecisaoContestada(DecisaoContestada contestada)
    {
        (Guid? fase, Guid? etapa) = (contestada.Lugar.TipoFaseOrigemId, contestada.Lugar.EtapaProcessoId);
        (TipoDeAlvoDoProcedimentoDeRecurso? tipoDoAlvo, string? alvo) = (contestada.Alvo?.Tipo, contestada.Alvo?.Valor);
        return context.JulgamentosDeRecurso
            .AsTracking()
            .Where(julgamento => julgamento.TipoFaseOrigemId == fase && julgamento.EtapaProcessoId == etapa)
            .Where(julgamento => julgamento.TipoDeDecisao == contestada.TipoDeDecisao && julgamento.ChamadaId == contestada.ChamadaId)
            .Where(julgamento => julgamento.TipoDoAlvo == tipoDoAlvo && julgamento.Alvo == alvo);
    }

    // Em cada julgamento vale o encaminhamento de maior número.
    private IQueryable<EncaminhamentoDoRecurso> EncaminhamentosQueValem()
    {
        IQueryable<EncaminhamentoDoRecurso> encaminhamentos = context.EncaminhamentosDoRecurso;
        return encaminhamentos.Where(encaminhamento => !encaminhamentos.Any(seguinte =>
            seguinte.JulgamentoId == encaminhamento.JulgamentoId && seguinte.Numero > encaminhamento.Numero));
    }

    // Uma só consulta traz os recursos e os encaminhamentos do mesmo instante.
    private IQueryable<JulgamentoDeRecurso> DaBanca(Guid processoSeletivoId, Guid bancaId) =>
        EncaminhadosABanca(processoSeletivoId, bancaId).AsNoTracking()
            .Include(static julgamento => julgamento.Recursos)
            .Include(static julgamento => julgamento.Encaminhamentos)
            .Include(static julgamento => julgamento.Decisao)
            .AsSingleQuery();

    private IQueryable<JulgamentoDeRecurso> EncaminhadosABanca(Guid processoSeletivoId, Guid bancaId)
    {
        IQueryable<EncaminhamentoDoRecurso> daBanca = EncaminhamentosQueValem().Where(encaminhamento => encaminhamento.BancaId == bancaId);
        return context.JulgamentosDeRecurso
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId
                && daBanca.Any(encaminhamento => encaminhamento.JulgamentoId == julgamento.Id));
    }

    // Uma só consulta, porque quem só lê não trava o processo: em várias, um voto poderia entrar entre uma e outra.
    private IQueryable<JulgamentoDeRecurso> CompletosDaBanca(Guid processoSeletivoId, Guid bancaId) => EncaminhadosABanca(processoSeletivoId, bancaId)
        .AsTracking()
        .Include(static julgamento => julgamento.Recursos)
        .Include(static julgamento => julgamento.Encaminhamentos)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Votos)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Votacao)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Devolucao)
        .Include(static julgamento => julgamento.Atribuicoes)
        .Include(static julgamento => julgamento.Decisao)
        .AsSingleQuery();
}
