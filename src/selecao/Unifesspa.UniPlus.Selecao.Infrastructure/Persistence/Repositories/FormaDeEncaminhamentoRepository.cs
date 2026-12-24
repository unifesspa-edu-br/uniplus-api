namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class FormaDeEncaminhamentoRepository(UniPlusDbContext contexto, IOptions<TravaDoProcessoOptions> opcoes) : IFormaDeEncaminhamentoRepository
{
    private readonly BloqueioDeLinhaComEsperaLimitada _bloqueio = new(contexto, opcoes.Value);

    public Task TravarAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken) =>
        _bloqueio.AdquirirAsync(InstrucaoDeBloqueio.BancaExclusivaQueAceitaLinhasFilhas, primeiraBancaId, processoId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, FormaEmVigor>> ObterEmVigorAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(primeirasBancas);
        IQueryable<DefinicaoDaFormaDeEncaminhamento> definicoes = Definicoes(processoId);
        Dictionary<Guid, DefinicaoDaFormaDeEncaminhamento> ultimas = await definicoes
            .Where(definicao => primeirasBancas.Contains(definicao.BancaId)
                && !definicoes.Any(outra => outra.BancaId == definicao.BancaId && outra.Numero > definicao.Numero))
            .ToDictionaryAsync(definicao => definicao.BancaId, cancellationToken)
            .ConfigureAwait(false);

        return primeirasBancas.Distinct().ToDictionary(
            static banca => banca, banca => ultimas.GetValueOrDefault(banca)?.ComoFormaEmVigor() ?? FormaEmVigor.SemDefinicao);
    }

    public async Task<IReadOnlyList<DefinicaoDaFormaDeEncaminhamento>> ListarMudancasAsync(
        Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken) =>
        await Definicoes(processoId)
            .Where(definicao => definicao.BancaId == primeiraBancaId)
            .OrderByDescending(definicao => definicao.Numero)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Adicionar(DefinicaoDaFormaDeEncaminhamento definicao)
    {
        ArgumentNullException.ThrowIfNull(definicao);
        contexto.FormasDeEncaminhamento.Add(definicao);
    }

    private IQueryable<DefinicaoDaFormaDeEncaminhamento> Definicoes(Guid processoId) =>
        contexto.FormasDeEncaminhamento.AsNoTracking().Where(definicao => definicao.ProcessoSeletivoId == processoId);
}
