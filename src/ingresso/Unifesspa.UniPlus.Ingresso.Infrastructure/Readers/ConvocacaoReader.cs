namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;

using Contracts;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;

using Persistence;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>Lê as convocações direto do banco (ADR-0056); o filtro de exclusão vale para a convocação e para a chamada.</summary>
public sealed class ConvocacaoReader(UniPlusDbContext contexto, TimeProvider relogio) : IConvocacaoReader
{
    public async Task<IReadOnlyList<ConvocacaoView>> DaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        var lidas = await contexto.Chamadas
            .AsNoTracking()
            .Where(chamada => chamada.DataPublicacao <= relogio.GetUtcNow())
            .Join(
                contexto.Convocacoes.Where(convocacao => convocacao.InscricaoId == inscricaoId),
                chamada => chamada.Id,
                convocacao => convocacao.ChamadaId,
                (chamada, convocacao) => new { Chamada = chamada, Convocacao = convocacao })
            .OrderBy(par => par.Chamada.DataPublicacao)
            .ThenBy(par => par.Chamada.Numero)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. lidas.Select(par => ParaView(par.Chamada, par.Convocacao))];
    }

    private static ConvocacaoView ParaView(Chamada chamada, Convocacao convocacao) => new(
        convocacao.Id,
        chamada.Numero,
        chamada.ProcessoSeletivoId,
        chamada.FaseChave.Valor,
        chamada.VersaoConfiguracaoId,
        new PeriodoDeEnvioView(chamada.PeriodoDeEnvio.Inicio, chamada.PeriodoDeEnvio.Fim),
        ParaView(convocacao.GrupoDeVagasDeOrigem));

    private static GrupoDeVagasDeOrigemView ParaView(GrupoDeVagasDeOrigem grupo) =>
        new(grupo.OfertaCursoOrigemId, grupo.Modalidade.Codigo, grupo.Modalidade.Nome);
}
