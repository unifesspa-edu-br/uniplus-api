namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;

using System.Linq.Expressions;

using Contracts;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;

using Persistence;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>Lê as convocações direto do banco (ADR-0056); o filtro de exclusão vale para a convocação e para a chamada.</summary>
public sealed class ConvocacaoReader(UniPlusDbContext contexto, TimeProvider relogio) : IConvocacaoReader
{
    // Só as colunas que a view usa: uma chamada pode ter milhares de convocados.
    private static readonly Expression<Func<Chamada, Convocacao, ConvocacaoLida>> Leitura = (chamada, convocacao) => new ConvocacaoLida(
        convocacao.Id,
        chamada.Id,
        convocacao.InscricaoId,
        chamada.Numero,
        chamada.DataPublicacao,
        chamada.ProcessoSeletivoId,
        chamada.FaseChave,
        chamada.VersaoConfiguracaoId,
        chamada.PeriodoDeEnvio.Inicio,
        chamada.PeriodoDeEnvio.Fim,
        convocacao.GrupoDeVagasDeOrigem.OfertaCursoOrigemId,
        convocacao.GrupoDeVagasDeOrigem.Modalidade.Codigo,
        convocacao.GrupoDeVagasDeOrigem.Modalidade.Nome);

    public Task<IReadOnlyList<ConvocacaoView>> DaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken) =>
        DasInscricoesAsync([inscricaoId], cancellationToken);

    public async Task<IReadOnlyList<ConvocacaoView>> DasInscricoesAsync(IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        if (inscricaoIds.Count == 0) { return []; }
        DateTimeOffset agora = relogio.GetUtcNow();
        List<ConvocacaoLida> lidas = await LerAsync(chamada => chamada.DataPublicacao <= agora, convocacao => inscricaoIds.Contains(convocacao.InscricaoId), cancellationToken)
            .ConfigureAwait(false);

        return [.. lidas.OrderBy(static lida => lida.DataPublicacao).ThenBy(static lida => lida.NumeroDaChamada).Select(ParaView)];
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> OfertasDeCursoAsync(IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken)
    {
        List<ConvocacaoLida> lidas = await LerAsync(static _ => true, convocacao => convocacaoIds.Contains(convocacao.Id), cancellationToken)
            .ConfigureAwait(false);

        return lidas.ToDictionary(static lida => lida.Id, static lida => lida.OfertaCursoOrigemId);
    }

    public async Task<IReadOnlyList<ConvocacaoView>> PorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        List<ConvocacaoLida> lidas = await LerAsync(static _ => true, convocacao => ids.Contains(convocacao.Id), cancellationToken)
            .ConfigureAwait(false);
        return [.. lidas.Select(ParaView)];
    }

    public async Task<IReadOnlyList<ConvocacaoView>> DaChamadaAsync(Guid chamadaId, CancellationToken cancellationToken)
    {
        List<ConvocacaoLida> lidas = await LerAsync(static _ => true, convocacao => convocacao.ChamadaId == chamadaId, cancellationToken)
            .ConfigureAwait(false);

        return [.. lidas.Select(ParaView)];
    }

    public async Task<IReadOnlyList<ConvocacaoView>> DasChamadasAsync(IReadOnlyCollection<Guid> chamadaIds, CancellationToken cancellationToken)
    {
        List<ConvocacaoLida> lidas = await LerAsync(static _ => true, convocacao => chamadaIds.Contains(convocacao.ChamadaId), cancellationToken)
            .ConfigureAwait(false);

        return [.. lidas.Select(ParaView)];
    }

    private Task<List<ConvocacaoLida>> LerAsync(
        Expression<Func<Chamada, bool>> chamadas, Expression<Func<Convocacao, bool>> convocacoes, CancellationToken cancellationToken) =>
        contexto.Chamadas
            .AsNoTracking()
            .Where(chamadas)
            .Join(contexto.Convocacoes.Where(convocacoes), chamada => chamada.Id, convocacao => convocacao.ChamadaId, Leitura)
            .ToListAsync(cancellationToken);

    private static ConvocacaoView ParaView(ConvocacaoLida lida) => new(
        lida.Id,
        lida.ChamadaId,
        lida.InscricaoId,
        lida.NumeroDaChamada,
        lida.ProcessoSeletivoId,
        lida.FaseChave.Valor,
        lida.VersaoConfiguracaoId,
        new PeriodoDeEnvioView(lida.InicioDoEnvio, lida.FimDoEnvio),
        new GrupoDeVagasDeOrigemView(lida.OfertaCursoOrigemId, lida.ModalidadeCodigo, lida.ModalidadeNome));

    private sealed record ConvocacaoLida(
        Guid Id,
        Guid ChamadaId,
        Guid InscricaoId,
        int NumeroDaChamada,
        DateTimeOffset DataPublicacao,
        Guid ProcessoSeletivoId,
        ChaveLocal FaseChave,
        Guid VersaoConfiguracaoId,
        DateTimeOffset InicioDoEnvio,
        DateTimeOffset FimDoEnvio,
        Guid OfertaCursoOrigemId,
        string ModalidadeCodigo,
        string ModalidadeNome);
}
