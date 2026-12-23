namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Lê as inscrições enviadas do processo numa consulta só, por projeção, sem carregar o índice do CPF nem a conta.</summary>
public sealed class LeitorDasInscricoesParticipantes(UniPlusDbContext dbContext) : ILeitorDasInscricoesParticipantes
{
    public async Task<IReadOnlyList<InscricaoParticipante>> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        IQueryable<ComprovanteInscricao> comprovantes = dbContext.ComprovantesInscricao.DaInscricao();
        List<InscricaoEnviada> enviadas = await Participantes(processoSeletivoId).AsNoTracking()
            .OrderBy(static i => i.Id)
            .Select(i => new InscricaoEnviada(i.Id, i.NumeroInscricao, i.VersaoFormularioId, i.OfertaCursoId, i.OfertaCursoSegundaOpcaoId,
                i.OfertaCursoListaDeEsperaId, comprovantes.Where(c => c.InscricaoId == i.Id).Min(c => (DateTimeOffset?)c.Instante)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. enviadas.Select(static i => new InscricaoParticipante(i.Id, i.NumeroInscricao, i.VersaoFormularioId,
            OpcoesDeCursoDaInscricao.Reidratar(i.PrimeiraOpcao, i.SegundaOpcao, i.ListaDeEspera), i.PrimeiroEnvioEm))];
    }

    public Task<int> ContarAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        Participantes(processoSeletivoId).CountAsync(cancellationToken);

    private IQueryable<InscricaoRecord> Participantes(Guid processoSeletivoId) =>
        dbContext.Inscricoes.Where(i => i.ProcessoSeletivoId == processoSeletivoId && i.Situacao == SituacaoInscricao.Enviada);

    private sealed record InscricaoEnviada(Guid Id, string? NumeroInscricao, Guid VersaoFormularioId,
        Guid? PrimeiraOpcao, Guid? SegundaOpcao, Guid? ListaDeEspera, DateTimeOffset? PrimeiroEnvioEm);
}
