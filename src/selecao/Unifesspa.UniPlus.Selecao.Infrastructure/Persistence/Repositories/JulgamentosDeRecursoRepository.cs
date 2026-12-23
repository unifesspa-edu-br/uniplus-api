namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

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
    public async Task<JulgamentoDeRecurso?> ObterAsync(Guid processoSeletivoId, Guid julgamentoId, CancellationToken cancellationToken = default)
    {
        JulgamentoDeRecurso? julgamento = await Completos()
            .SingleOrDefaultAsync(julgamento => julgamento.Id == julgamentoId && julgamento.ProcessoSeletivoId == processoSeletivoId, cancellationToken)
            .ConfigureAwait(false);
        if (julgamento is not null)
        {
            await _resultado.RestaurarAsync(julgamento, cancellationToken).ConfigureAwait(false);
        }

        return julgamento;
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

    private IQueryable<JulgamentoDeRecurso> Completos() => context.JulgamentosDeRecurso
        .AsTracking()
        .Include(static julgamento => julgamento.Recursos)
        .Include(static julgamento => julgamento.Encaminhamentos)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Notas)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Votos)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Votacao)
        .Include(static julgamento => julgamento.Propostas).ThenInclude(static proposta => proposta.Devolucao)
        .Include(static julgamento => julgamento.Decisao)
        .AsSplitQuery();
}
