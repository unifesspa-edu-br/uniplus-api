namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Um número fixo de consultas por projeção, qualquer que seja o número de pessoas. Elas não precisam da mesma transação: um cálculo
/// registrado nunca muda.
/// </summary>
public sealed class LeitorDasVagasDoCalculo(UniPlusDbContext dbContext) : ILeitorDasVagasDoCalculo
{
    public async Task<VagasDoCalculo?> LerAsync(Guid processoSeletivoId, Guid calculoId, CancellationToken cancellationToken = default)
    {
        var calculo = await dbContext.CalculosDaClassificacao.AsNoTracking()
            .Where(c => c.Id == calculoId && c.ProcessoSeletivoId == processoSeletivoId)
            .Select(static c => new { c.VersaoConfiguracaoId, c.Situacao, c.CalculadoEm })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return calculo is null
            ? null
            : new VagasDoCalculo(calculo.VersaoConfiguracaoId, calculo.Situacao, calculo.CalculadoEm,
                await ClassificadosAsync(calculoId, cancellationToken).ConfigureAwait(false),
                await CursosAsync(calculoId, cancellationToken).ConfigureAwait(false));
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ModalidadesAsync(
        Guid calculoId, Guid ofertaCursoOrigemId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        var participacoes = await dbContext.ParticipacoesNoCalculo.AsNoTracking()
            .Where(p => p.CalculoId == calculoId && p.OfertaCursoOrigemId == ofertaCursoOrigemId && inscricaoIds.Contains(p.InscricaoId))
            .Select(static p => new { p.InscricaoId, p.Modalidades })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return participacoes.ToDictionary(static p => p.InscricaoId, static p => p.Modalidades);
    }

    public async Task<IReadOnlyList<Guid>> InscricoesDoCalculoAsync(
        Guid calculoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);

        return await dbContext.InscricoesNoCalculo.AsNoTracking()
            .Where(i => i.CalculoId == calculoId && inscricaoIds.Contains(i.InscricaoId))
            .Select(static i => i.InscricaoId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    // Quem ocupa vaga tem posição, nota e acréscimo: só faltam a quem foi eliminado.
    private Task<List<ClassificadoNoCalculo>> ClassificadosAsync(Guid calculoId, CancellationToken cancellationToken) =>
        dbContext.ParticipacoesNoCalculo.AsNoTracking()
            .Where(p => p.CalculoId == calculoId && p.Vaga != null)
            .OrderBy(static p => p.OfertaCursoOrigemId).ThenBy(static p => p.Vaga!.OrdemDoPreenchimento)
            .Select(static p => new ClassificadoNoCalculo(
                p.InscricaoId, p.OfertaCursoOrigemId, p.Vaga!.ModalidadeUtilizada, p.Vaga.ModalidadeDaVaga, p.Vaga.OrdemDoPreenchimento,
                p.Posicao!.Value, p.NotaFinal!.Value, p.AcrescimoAplicado!.Value))
            .ToListAsync(cancellationToken);

    private Task<List<VagasDoCursoNoCalculo>> CursosAsync(Guid calculoId, CancellationToken cancellationToken) =>
        dbContext.OfertasDoCalculo.AsNoTracking()
            .Where(o => o.CalculoId == calculoId)
            .OrderBy(static o => o.OfertaCursoOrigemId)
            .Select(static o => new VagasDoCursoNoCalculo(
                o.OfertaCursoOrigemId, o.Vagas.Sum(static v => v.Ofertadas), o.Vagas.Sum(static v => v.SemCandidato)))
            .ToListAsync(cancellationToken);
}
