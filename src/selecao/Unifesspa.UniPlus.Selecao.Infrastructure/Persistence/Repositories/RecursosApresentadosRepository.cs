namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class RecursosApresentadosRepository(
    UniPlusDbContext context, IUniPlusEncryptionService encryption, IUniPlusBlindIndexService blindIndex) : IRecursosApresentados
{
    private readonly ConteudoGuardadoDoRecurso _conteudo = new(encryption, blindIndex);

    public async Task AdicionarAsync(RecursoApresentado recurso, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recurso);
        await _conteudo.GuardarAsync(recurso.VersaoAtual, cancellationToken).ConfigureAwait(false);
        context.RecursosApresentados.Add(recurso);
    }

    // O recurso lido não é rastreado: só entram as linhas novas, e as gravadas nem chegam a ser comparadas.
    public async Task AcrescentarVersaoAsync(RecursoApresentado recurso, VersaoDoRecurso versao, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recurso);
        ArgumentNullException.ThrowIfNull(versao);
        await _conteudo.GuardarAsync(versao, cancellationToken).ConfigureAwait(false);
        context.VersoesDoRecurso.Add(versao);
        context.DecisoesRecorridas.AddRange(recurso.Decisoes.Where(decisao => decisao.VersaoEmQueEntrou == versao.Numero));
    }

    public void AdicionarReenviados(IReadOnlyList<DocumentoReenviadoNoRecurso> documentos) =>
        context.DocumentosReenviadosNoRecurso.AddRange(documentos);

    public async Task<RecursoApresentado?> ObterAsync(Guid inscricaoId, Guid prazoDeRecursoId, CancellationToken cancellationToken = default)
    {
        RecursoApresentado? recurso = await Completos()
            .SingleOrDefaultAsync(recurso => recurso.InscricaoId == inscricaoId && recurso.PrazoDeRecursoId == prazoDeRecursoId, cancellationToken)
            .ConfigureAwait(false);
        if (recurso is not null)
        {
            await RestaurarAsync(recurso, cancellationToken).ConfigureAwait(false);
        }

        return recurso;
    }

    public async Task<IReadOnlyList<RecursoApresentado>> ListarDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default)
    {
        List<RecursoApresentado> recursos = await Completos()
            .Where(recurso => recurso.InscricaoId == inscricaoId)
            .OrderBy(static recurso => recurso.ApresentadoEm).ThenBy(static recurso => recurso.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (RecursoApresentado recurso in recursos)
        {
            await RestaurarAsync(recurso, cancellationToken).ConfigureAwait(false);
        }

        return recursos;
    }

    public async Task<IReadOnlyList<RecursoApresentado>> ListarDasDecisoesAsync(
        Guid inscricaoId, IReadOnlyCollection<Guid> decisaoRecorridaIds, CancellationToken cancellationToken = default)
    {
        List<RecursoApresentado> recursos = await Completos()
            .Where(recurso => recurso.InscricaoId == inscricaoId
                && recurso.Decisoes.Any(decisao => decisaoRecorridaIds.Contains(decisao.Id)))
            .OrderBy(static recurso => recurso.ApresentadoEm).ThenBy(static recurso => recurso.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (RecursoApresentado recurso in recursos)
        {
            await _conteudo.RestaurarAsync(recurso.VersaoAtual, cancellationToken).ConfigureAwait(false);
        }

        return recursos;
    }

    // Uma consulta só: a alteração gravada no meio da leitura não separa a versão nova da decisão que ela passou a contestar.
    private IQueryable<RecursoApresentado> Completos() => context.RecursosApresentados
        .AsNoTracking()
        .Include(static recurso => recurso.Decisoes)
        .Include(static recurso => recurso.Versoes)
        .AsSingleQuery();

    private async Task RestaurarAsync(RecursoApresentado recurso, CancellationToken cancellationToken)
    {
        foreach (VersaoDoRecurso versao in recurso.Versoes)
        {
            await _conteudo.RestaurarAsync(versao, cancellationToken).ConfigureAwait(false);
        }
    }
}
