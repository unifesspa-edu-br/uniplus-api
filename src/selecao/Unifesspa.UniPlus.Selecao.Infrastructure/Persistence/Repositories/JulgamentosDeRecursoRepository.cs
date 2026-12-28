namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class JulgamentosDeRecursoRepository(
    UniPlusDbContext context, IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex) : IJulgamentosDeRecurso
{
    private readonly ResultadoGuardadoDoJulgamento _resultado = new(encryption, blindIndex);

    public async Task<IReadOnlyList<RecursoQueAguardaBanca>> ListarQueAguardamBancaAsync(
        Guid processoSeletivoId, IReadOnlyCollection<LugarDaDecisao> lugares, CancellationToken cancellationToken = default)
    {
        if (lugares.Count == 0) { return []; }
        Guid?[] fases = lugares.Where(static lugar => lugar.TipoFaseOrigemId != null).Select(static lugar => lugar.TipoFaseOrigemId).ToArray();
        Guid?[] etapas = lugares.Where(static lugar => lugar.EtapaProcessoId != null).Select(static lugar => lugar.EtapaProcessoId).ToArray();
        IQueryable<JulgamentoDeRecurso> filtrados = context.JulgamentosDeRecurso.AsNoTracking()
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.Decisao == null && !julgamento.Encaminhamentos.Any())
            .Where(julgamento => fases.Contains(julgamento.TipoFaseOrigemId) || etapas.Contains(julgamento.EtapaProcessoId));
        return await filtrados.Select(DadosDoRecurso()).OrderBy(static item => item.JulgamentoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed record ApresentacaoReunida
    {
        public required Guid JulgamentoId { get; init; }

        public required DateTimeOffset ApresentadoEm { get; init; }
    }

    private Expression<Func<JulgamentoDeRecurso, RecursoQueAguardaBanca>> DadosDoRecurso()
    {
        IQueryable<ApresentacaoReunida> apresentacoes =
            from reunido in context.RecursosDoJulgamento
            join decisao in context.DecisoesRecorridas on reunido.DecisaoRecorridaId equals decisao.Id
            join recurso in context.RecursosApresentados on decisao.RecursoId equals recurso.Id
            select new ApresentacaoReunida { JulgamentoId = reunido.JulgamentoId, ApresentadoEm = recurso.ApresentadoEm };
        return julgamento => new RecursoQueAguardaBanca
        {
            JulgamentoId = julgamento.Id,
            InscricaoId = julgamento.InscricaoId,
            ChamadaId = julgamento.ChamadaId,
            TipoFaseOrigemId = julgamento.TipoFaseOrigemId,
            EtapaProcessoId = julgamento.EtapaProcessoId,
            TipoDeDecisao = julgamento.TipoDeDecisao,
            ApresentadoEm = apresentacoes.Where(apresentacao => apresentacao.JulgamentoId == julgamento.Id)
                .Select(static apresentacao => (DateTimeOffset?)apresentacao.ApresentadoEm).Min() ?? julgamento.AbertoEm,
        };
    }

    public async Task<IReadOnlyList<RecursoSemBanca>> ListarSemBancaAsync(Guid? depoisDe, int limite, CancellationToken cancellationToken = default) =>
        await context.JulgamentosDeRecurso.AsNoTracking()
            .Where(julgamento => julgamento.ChamadaId != null && julgamento.Decisao == null && !julgamento.Encaminhamentos.Any())
            .Where(julgamento => depoisDe == null || julgamento.Id.CompareTo(depoisDe.Value) > 0)
            .OrderBy(static julgamento => julgamento.Id).Take(limite)
            .Select(static julgamento => new RecursoSemBanca(julgamento.ProcessoSeletivoId, julgamento.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> TentarExclusividadeDosRecursosSemBancaAsync(CancellationToken cancellationToken) => context.Database
        .SqlQueryRaw<bool>("SELECT pg_try_advisory_xact_lock(hashtext('selecao.recursos_sem_banca')) AS \"Value\"")
        .SingleAsync(cancellationToken);

    public Task<EnderecoDoJulgamento?> ObterEnderecoAsync(Guid processoSeletivoId, Guid julgamentoId, CancellationToken cancellationToken = default) =>
        context.JulgamentosDeRecurso.AsNoTracking()
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.Id == julgamentoId)
            .Select(julgamento => new EnderecoDoJulgamento(processoSeletivoId, julgamento.EtapaProcessoId != null
                ? LugarDaDecisao.DaEtapa(julgamento.EtapaProcessoId!.Value) : LugarDaDecisao.DaFase(julgamento.TipoFaseOrigemId!.Value)))
            .SingleOrDefaultAsync(cancellationToken);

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

    public Task<JulgamentoDeRecurso?> ObterDaBancaSemResultadoAsync(
        Guid processoSeletivoId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken = default) =>
        DaBanca(processoSeletivoId, bancaId).SingleOrDefaultAsync(julgamento => julgamento.Id == julgamentoId, cancellationToken);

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

    public async Task<IReadOnlyDictionary<Guid, int>> ContarRecursosSemDecisaoPorPrazoAsync(
        Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        IQueryable<Guid> concluidas = DecisoesComJulgamentoConcluido();
        var porPrazo =
            from decisao in context.DecisoesRecorridas.AsNoTracking()
            join recurso in context.RecursosApresentados on decisao.RecursoId equals recurso.Id
            where decisao.ProcessoSeletivoId == processoSeletivoId && !concluidas.Contains(decisao.Id)
            group recurso.Id by recurso.PrazoDeRecursoId into doPrazo
            select new { PrazoId = doPrazo.Key, Quantidade = doPrazo.Distinct().Count() };

        return await porPrazo
            .ToDictionaryAsync(static linha => linha.PrazoId, static linha => linha.Quantidade, cancellationToken)
            .ConfigureAwait(false);
    }

    private IQueryable<Guid> DecisoesComJulgamentoConcluido() =>
        from reunido in context.RecursosDoJulgamento
        join julgamento in context.JulgamentosDeRecurso on reunido.JulgamentoId equals julgamento.Id
        where julgamento.Decisao != null
        select reunido.DecisaoRecorridaId;

    // Cada julgamento tem no máximo um seguinte, então só o último não é o anterior de nenhum outro. Uma só consulta traz os
    // recursos, os encaminhamentos e as propostas do mesmo instante: em duas, outro recurso poderia gravar os seus entre uma e outra.
    public Task<JulgamentoDeRecurso?> ObterUltimoSemResultadoAsync(
        Guid processoSeletivoId, Guid inscricaoId, DecisaoContestada contestada, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contestada);
        IQueryable<JulgamentoDeRecurso> julgamentos = context.JulgamentosDeRecurso;
        return ComDadosParaEncaminhar(DaDecisaoContestada(contestada))
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.InscricaoId == inscricaoId)
            .Where(julgamento => !julgamentos.Any(seguinte => seguinte.AnteriorId == julgamento.Id))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<JulgamentoDeRecurso?> ObterParaEncaminharAsync(
        Guid processoSeletivoId, Guid julgamentoId, CancellationToken cancellationToken = default) =>
        ComDadosParaEncaminhar(context.JulgamentosDeRecurso.AsTracking())
            .SingleOrDefaultAsync(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.Id == julgamentoId, cancellationToken);

    public async Task<IReadOnlyList<JulgamentoDeRecurso>> ListarParaEncaminharAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> julgamentoIds, CancellationToken cancellationToken = default)
    {
        if (julgamentoIds.Count == 0) { return []; }
        return await ComDadosParaEncaminhar(context.JulgamentosDeRecurso.AsNoTracking())
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamentoIds.Contains(julgamento.Id))
            .Where(static julgamento => julgamento.Decisao == null && !julgamento.Encaminhamentos.Any())
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private static IQueryable<JulgamentoDeRecurso> ComDadosParaEncaminhar(IQueryable<JulgamentoDeRecurso> julgamentos) =>
        julgamentos.Include(static julgamento => julgamento.Recursos)
            .Include(static julgamento => julgamento.Encaminhamentos)
            .Include(static julgamento => julgamento.Propostas)
            .Include(static julgamento => julgamento.Decisao)
            .AsSingleQuery();

    public Task<int> ContarSemDecisaoNaBancaAsync(
        Guid processoSeletivoId, Guid bancaId, CancellationToken cancellationToken = default) =>
        EncaminhadosABanca(processoSeletivoId, bancaId).CountAsync(static julgamento => julgamento.Decisao == null, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> ContarSemDecisaoPorBancaAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken = default)
    {
        IQueryable<EncaminhamentoDoRecurso> queValem = EncaminhamentosQueValem();
        return await context.JulgamentosDeRecurso.AsNoTracking()
            .Where(julgamento => julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.Decisao == null)
            .SelectMany(julgamento => queValem.Where(encaminhamento => encaminhamento.JulgamentoId == julgamento.Id))
            .Where(encaminhamento => bancas.Contains(encaminhamento.BancaId))
            .GroupBy(static encaminhamento => encaminhamento.BancaId)
            .Select(static grupo => new { BancaId = grupo.Key, Quantidade = grupo.Count() })
            .ToDictionaryAsync(static linha => linha.BancaId, static linha => linha.Quantidade, cancellationToken).ConfigureAwait(false);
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

    public async Task<IReadOnlyList<JulgamentoDeRecurso>> ListarEncaminhadosABancaAsync(
        Guid processoSeletivoId, Guid bancaId, CancellationToken cancellationToken = default) =>
        await EncaminhadosABanca(processoSeletivoId, bancaId).AsNoTracking()
            .Include(static julgamento => julgamento.Recursos)
            .Include(static julgamento => julgamento.Encaminhamentos)
            .Include(static julgamento => julgamento.Decisao)
            .AsSingleQuery()
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<PaginaDeJulgamentos> ListarDaBancaAsync(Guid processoSeletivoId, Guid bancaId, FiltroDaListaDeJulgamentos filtro,
        PaginaPedida pagina, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        ArgumentNullException.ThrowIfNull(pagina);
        DateTimeOffset instante = (ChaveDeContinuacao.InstanteCongelado(pagina.AfterSortKey, colunas: 0)
            ?? filtro.InstanteSeForAPrimeiraPagina).ToUniversalTime();
        IQueryable<JulgamentoDeRecurso> filtrados = NaSituacao(
            SoOsJulgamentos(DaBanca(processoSeletivoId, bancaId), filtro.SoEstes), filtro.Situacao, instante);
        OrderedKeysetPage<JulgamentoDeRecurso> lida = await CursorKeyset.ApplyAsync(filtrados, CondicoesDe(filtro.Situacao, instante),
            pagina.AfterSortKey, pagina.AfterId, pagina.Limit, pagina.Direction, cancellationToken).ConfigureAwait(false);
        int? total = pagina.IncluirTotal ? await filtrados.CountAsync(cancellationToken).ConfigureAwait(false) : null;
        return new(lida.Items, lida.Previous, lida.Next, total, instante);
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

    private static CondicoesDoFiltro CondicoesDe(SituacaoDoJulgamento? situacao, DateTimeOffset instante) =>
        CondicoesDoFiltro.De(ParteDoFiltro.De(situacao?.Codigo())).CongeladasEm(instante);

    private static IQueryable<JulgamentoDeRecurso> SoOsJulgamentos(
        IQueryable<JulgamentoDeRecurso> julgamentos, IReadOnlyCollection<Guid>? soEstes) =>
        soEstes is null ? julgamentos : julgamentos.Where(julgamento => soEstes.Contains(julgamento.Id));

    // As situações que o julgamento calcula, escritas como condição da consulta. O que aguarda o reexame não é listado à banca:
    // quem chama já o deixa fora dos julgamentos informados, e o filtro por essa situação não traz nenhum.
    private IQueryable<JulgamentoDeRecurso> NaSituacao(
        IQueryable<JulgamentoDeRecurso> julgamentos, SituacaoDoJulgamento? situacao, DateTimeOffset instante)
    {
        IQueryable<Guid> comPrazoEmCurso = ComPrazoEmCurso(instante);
        IQueryable<JulgamentoDeRecurso> aindaNaoDecididos = julgamentos
            .Where(julgamento => julgamento.Decisao == null || julgamento.Decisao.DecididaEm > instante);
        return situacao switch
        {
            SituacaoDoJulgamento.Decidido => julgamentos.Where(julgamento => julgamento.Decisao != null && julgamento.Decisao.DecididaEm <= instante),
            SituacaoDoJulgamento.AguardandoFimDoPrazo => aindaNaoDecididos.Where(julgamento => comPrazoEmCurso.Contains(julgamento.Id)),
            SituacaoDoJulgamento.ProntoParaJulgar => aindaNaoDecididos.Where(julgamento => !comPrazoEmCurso.Contains(julgamento.Id)),
            SituacaoDoJulgamento.AguardandoReexame => julgamentos.Where(static julgamento => false),
            _ => julgamentos,
        };
    }

    private IQueryable<Guid> ComPrazoEmCurso(DateTimeOffset instante) =>
        from recurso in context.RecursosDoJulgamento
        join decisao in context.DecisoesRecorridas on recurso.DecisaoRecorridaId equals decisao.Id
        join apresentado in context.RecursosApresentados on decisao.RecursoId equals apresentado.Id
        join prazo in context.PrazosDeRecurso on apresentado.PrazoDeRecursoId equals prazo.Id
        where prazo.FimExclusivo > instante
        select recurso.JulgamentoId;

    // Uma só consulta traz os recursos, os encaminhamentos e as atribuições do mesmo instante.
    private IQueryable<JulgamentoDeRecurso> DaBanca(Guid processoSeletivoId, Guid bancaId) =>
        EncaminhadosABanca(processoSeletivoId, bancaId).AsNoTracking()
            .Include(static julgamento => julgamento.Recursos)
            .Include(static julgamento => julgamento.Encaminhamentos)
            .Include(static julgamento => julgamento.Atribuicoes)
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
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Notas)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Votacao)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Devolucao)
        .Include(static julgamento => julgamento.Atribuicoes)
        .Include(static julgamento => julgamento.Decisao)
        .AsSingleQuery();
}
