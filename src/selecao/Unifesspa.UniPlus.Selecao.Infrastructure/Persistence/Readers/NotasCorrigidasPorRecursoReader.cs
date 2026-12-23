namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

internal sealed class NotasCorrigidasPorRecursoReader(UniPlusDbContext context) : INotasCorrigidasPorRecurso
{
    public async Task<IReadOnlyList<NotaCorrigidaPorRecurso>> ListarAsync(
        Guid processoSeletivoId, CancellationToken cancellationToken = default)
    {
        List<NotaDecidida> decididas = await Consultar(processoSeletivoId).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (decididas.Exists(static decidida => decidida.Sentido is null))
        {
            throw new InvalidOperationException("Há decisão de recurso contra a classificação sem o resultado em claro.");
        }

        return MaioresNotas(decididas);
    }

    // Só o recurso contra a classificação tem nota e resultado em claro: os dois filtros vêm antes de se exigir o sentido,
    // porque o processo tem decisões cifradas de outros tipos.
    private IQueryable<NotaDecidida> Consultar(Guid processoSeletivoId) =>
        from julgamento in context.JulgamentosDeRecurso.AsNoTracking()
        where julgamento.ProcessoSeletivoId == processoSeletivoId && julgamento.TipoDeDecisao == TipoMotivoDeDecisao.Classificacao
        join decisao in context.DecisoesDeRecurso on julgamento.Id equals decisao.JulgamentoId
        join nota in context.NotasDaProposta on decisao.PropostaId equals nota.PropostaId
        where decisao.SentidoEmClaro != SentidoDoMotivo.Desfavoravel
        orderby decisao.DecididaEm, decisao.Id
        select new NotaDecidida(julgamento.InscricaoId, decisao.Id, decisao.SentidoEmClaro, nota);

    private static IReadOnlyList<NotaCorrigidaPorRecurso> MaioresNotas(List<NotaDecidida> decididas) =>
    [
        .. decididas.Select(Corrigida)
            .GroupBy(static corrigida => (corrigida.InscricaoId, corrigida.Edicao, corrigida.Area.AreaCodigo))
            .Select(static grupo => grupo.MaxBy(static corrigida => OrdemDaNotaDaArea.De(corrigida.Area))!),
    ];

    private static NotaCorrigidaPorRecurso Corrigida(NotaDecidida decidida) => new(
        decidida.InscricaoId,
        EdicaoDoEnemDaNota.De(decidida.Nota.EdicaoCodigo),
        new(decidida.Nota.AreaCodigo, decidida.Nota.Nota, decidida.Nota.Situacao),
        decidida.DecisaoId);

    private sealed record NotaDecidida(Guid InscricaoId, Guid DecisaoId, SentidoDoMotivo? Sentido, NotaDaProposta Nota);
}
