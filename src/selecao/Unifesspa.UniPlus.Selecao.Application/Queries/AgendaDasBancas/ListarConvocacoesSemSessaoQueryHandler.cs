namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

public static class ListarConvocacoesSemSessaoQueryHandler
{
    [NonTransactional]
    public static async Task<PaginaDaAgenda<ConvocacaoSemSessaoDto>> Handle(
        ListarConvocacoesSemSessaoQuery query, IAgendaDasBancasReader reader, NomesNaAgenda nomes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(nomes);
        PaginaDaAgenda<ConvocacaoSemSessao> pagina = await reader.ListarConvocacoesSemSessaoAsync(
            new(query.Acesso.Ato.Vinculos.BancaId, query.ChamadaId, query.Pagina), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> lidos = await nomes.RegistrarELerAsync(query.Acesso, query.ProcessoSeletivoId,
            [.. pagina.Itens.Select(static convocacao => convocacao.InscricaoId)], cancellationToken).ConfigureAwait(false);
        return new([.. pagina.Itens.Select(convocacao => new ConvocacaoSemSessaoDto(
                convocacao.Id, convocacao.ChamadaId, convocacao.NumeroInscricao, lidos.GetValueOrDefault(convocacao.InscricaoId)))],
            pagina.Anterior, pagina.Proximo);
    }
}
