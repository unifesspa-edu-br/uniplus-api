namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class ReexamesDosRecursosRepository(UniPlusDbContext context) : IReexamesDosRecursos
{
    public async Task<ReexameDoRecurso?> ObterAsync(
        Guid bancaId, Guid recursoId, DateTimeOffset agora, CancellationToken cancellationToken = default)
    {
        RecursoApresentado? recurso = await Devidos(bancaId, agora)
            .SingleOrDefaultAsync(devido => devido.Id == recursoId, cancellationToken).ConfigureAwait(false);
        if (recurso is null)
        {
            return null;
        }

        ReexameNaLista reexame = (await ComOsArquivosAsync(bancaId, [recurso], cancellationToken).ConfigureAwait(false)).Single();

        return new(recurso.ProcessoSeletivoId, reexame.FimDoPrazo,
            await CadastroAsync(reexame.Arquivos[0].Documento.ItemDoParecerId, cancellationToken).ConfigureAwait(false),
            reexame.Arquivos)
        { PrazoDeRecursoId = recurso.PrazoDeRecursoId };
    }

    public async Task<PaginaDeReexames> ListarAsync(Guid processoSeletivoId, Guid bancaId, DateTimeOffset agora, PaginaPedida pagina,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pagina);
        IQueryable<RecursoApresentado> devidos = Devidos(bancaId, agora).Where(recurso => recurso.ProcessoSeletivoId == processoSeletivoId);
        int? total = pagina.IncluirTotal ? await devidos.CountAsync(cancellationToken).ConfigureAwait(false) : null;
        OrderedKeysetPage<RecursoApresentado> lida = await CursorKeyset.ApplyAsync(devidos, CondicoesDoFiltro.Nenhuma,
            pagina.AfterSortKey, pagina.AfterId, pagina.Limit, pagina.Direction, cancellationToken).ConfigureAwait(false);

        return new(await ComOsArquivosAsync(bancaId, lida.Items, cancellationToken).ConfigureAwait(false),
            lida.Previous, lida.Next, total);
    }

    public async Task<IReadOnlyList<ReexameDeDocumento>> ListarConclusoesAsync(
        Guid versaoDoRecursoId, Guid bancaId, CancellationToken cancellationToken = default) =>
        await context.ReexamesDeDocumento.AsNoTracking()
            .Where(reexame => reexame.VersaoDoRecursoId == versaoDoRecursoId && reexame.BancaId == bancaId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ItemDoParecer>> ListarRecusasAsync(
        IReadOnlyCollection<Guid> itemDoParecerIds, CancellationToken cancellationToken = default) =>
        await context.ItensDoParecer.AsNoTracking().Where(item => itemDoParecerIds.Contains(item.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public void Adicionar(IReadOnlyList<ReexameDeDocumento> conclusoes) => context.ReexamesDeDocumento.AddRange(conclusoes);

    // O único lugar que diz quais recursos a banca reexamina: prazo encerrado e, na última versão, arquivo dela não recusado.
    private IQueryable<RecursoApresentado> Devidos(Guid bancaId, DateTimeOffset agora)
    {
        IQueryable<PrazoDeRecurso> encerrados = context.PrazosDeRecurso.Where(ReexameDoRecurso.PrazoEncerrado(agora));
        IQueryable<Guid> arquivos = context.ArquivosDaApresentacao.Where(ArquivoReenviado.SemRecusa).Select(static arquivo => arquivo.Id);
        IQueryable<Guid> versoes = context.DocumentosReenviadosNoRecurso
            .Where(documento => documento.BancaId == bancaId && arquivos.Contains(documento.ArquivoId))
            .Select(static documento => documento.VersaoDoRecursoId);
        IQueryable<VersaoDoRecurso> todas = context.VersoesDoRecurso;

        return context.RecursosApresentados.AsNoTracking().Where(recurso =>
            encerrados.Any(prazo => prazo.Id == recurso.PrazoDeRecursoId)
            && todas.Any(versao => versao.RecursoId == recurso.Id && versoes.Contains(versao.Id)
                && !todas.Any(posterior => posterior.RecursoId == recurso.Id && posterior.Numero > versao.Numero)));
    }

    private async Task<IReadOnlyList<ReexameNaLista>> ComOsArquivosAsync(
        Guid bancaId, IReadOnlyList<RecursoApresentado> recursos, CancellationToken cancellationToken)
    {
        Dictionary<Guid, Guid> versoes = await UltimasVersoesAsync(recursos, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, ArquivoReenviado> arquivos = await ArquivosAsync(bancaId, versoes.Values, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, ReexameDeDocumento> conclusoes = await ConclusoesAsync(bancaId, versoes.Values, cancellationToken).ConfigureAwait(false);
        Guid[] prazoIds = [.. recursos.Select(static recurso => recurso.PrazoDeRecursoId).Distinct()];
        Dictionary<Guid, DateTimeOffset> fins = await context.PrazosDeRecurso.AsNoTracking().Where(prazo => prazoIds.Contains(prazo.Id))
            .ToDictionaryAsync(static prazo => prazo.Id, static prazo => prazo.FimExclusivo, cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, EncaminhamentoDaConvocacao> cadastros = await CadastrosPorItemAsync(
            [.. recursos.Select(recurso => ItemDoParecerDe(arquivos[versoes[recurso.Id]]))], cancellationToken).ConfigureAwait(false);

        return [.. recursos.Select(recurso => NaLista(recurso, fins[recurso.PrazoDeRecursoId],
            cadastros[ItemDoParecerDe(arquivos[versoes[recurso.Id]])], arquivos[versoes[recurso.Id]], conclusoes[versoes[recurso.Id]]))];
    }

    private static ReexameNaLista NaLista(RecursoApresentado recurso, DateTimeOffset fimDoPrazo, EncaminhamentoDaConvocacao cadastro,
        IEnumerable<ArquivoReenviado> arquivos, IEnumerable<ReexameDeDocumento> conclusoes) =>
        new(recurso.Id, recurso.InscricaoId, fimDoPrazo, [.. arquivos], [.. conclusoes])
        {
            ChamadaId = cadastro.ChamadaId,
            NumeroDaChamada = cadastro.NumeroDaChamada,
        };

    // A banca tem um só cadastro da inscrição na chamada: qualquer item do parecer dela leva ao mesmo.
    private static Guid ItemDoParecerDe(IEnumerable<ArquivoReenviado> arquivos) => arquivos.First().Documento.ItemDoParecerId;

    private async Task<Dictionary<Guid, EncaminhamentoDaConvocacao>> CadastrosPorItemAsync(
        Guid[] itemDoParecerIds, CancellationToken cancellationToken) =>
        await (
            from item in context.ItensDoParecer.AsNoTracking()
            join parecer in context.PareceresDaBanca on item.ParecerId equals parecer.Id
            join avaliacao in context.AvaliacoesDaConvocacao on parecer.AvaliacaoId equals avaliacao.Id
            join encaminhamento in context.EncaminhamentosDaConvocacao.AsNoTracking() on avaliacao.EncaminhamentoId equals encaminhamento.Id
            where itemDoParecerIds.Contains(item.Id)
            select new { item.Id, encaminhamento })
            .ToDictionaryAsync(static linha => linha.Id, static linha => linha.encaminhamento, cancellationToken).ConfigureAwait(false);

    // Só a última versão do recurso vale.
    private async Task<Dictionary<Guid, Guid>> UltimasVersoesAsync(
        IReadOnlyList<RecursoApresentado> recursos, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. recursos.Select(static recurso => recurso.Id)];
        var versoes = await context.VersoesDoRecurso.AsNoTracking().Where(versao => ids.Contains(versao.RecursoId))
            .Select(static versao => new { versao.Id, versao.RecursoId, versao.Numero })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return versoes.GroupBy(static versao => versao.RecursoId)
            .ToDictionary(static grupo => grupo.Key, static grupo => grupo.MaxBy(static versao => versao.Numero)!.Id);
    }

    private async Task<ILookup<Guid, ArquivoReenviado>> ArquivosAsync(
        Guid bancaId, IReadOnlyCollection<Guid> versaoIds, CancellationToken cancellationToken)
    {
        var linhas = await (
            from documento in context.DocumentosReenviadosNoRecurso.AsNoTracking()
            join arquivo in context.ArquivosDaApresentacao.AsNoTracking() on documento.ArquivoId equals arquivo.Id
            where versaoIds.Contains(documento.VersaoDoRecursoId) && documento.BancaId == bancaId
            orderby documento.Id
            select new { documento, arquivo }).ToListAsync(cancellationToken).ConfigureAwait(false);

        return linhas.ToLookup(static linha => linha.documento.VersaoDoRecursoId,
            static linha => new ArquivoReenviado(linha.documento, linha.arquivo));
    }

    private async Task<ILookup<Guid, ReexameDeDocumento>> ConclusoesAsync(
        Guid bancaId, IReadOnlyCollection<Guid> versaoIds, CancellationToken cancellationToken) =>
        (await context.ReexamesDeDocumento.AsNoTracking()
            .Where(reexame => versaoIds.Contains(reexame.VersaoDoRecursoId) && reexame.BancaId == bancaId)
            .ToListAsync(cancellationToken).ConfigureAwait(false))
        .ToLookup(static reexame => reexame.VersaoDoRecursoId);

    private async Task<CadastroRecebido> CadastroAsync(Guid itemDoParecerId, CancellationToken cancellationToken)
    {
        var cadastro = await (
            from item in context.ItensDoParecer.AsNoTracking()
            join parecer in context.PareceresDaBanca on item.ParecerId equals parecer.Id
            join avaliacao in context.AvaliacoesDaConvocacao on parecer.AvaliacaoId equals avaliacao.Id
            join encaminhamento in context.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
            where item.Id == itemDoParecerId
            select new { avaliacao, encaminhamento }).SingleAsync(cancellationToken).ConfigureAwait(false);

        return new(cadastro.avaliacao, cadastro.encaminhamento);
    }
}
