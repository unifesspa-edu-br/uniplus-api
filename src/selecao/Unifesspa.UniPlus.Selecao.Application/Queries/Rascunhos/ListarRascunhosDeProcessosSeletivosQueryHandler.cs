namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using Domain.Interfaces;

using DTOs;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;

public static class ListarRascunhosDeProcessosSeletivosQueryHandler
{
    public static async Task<ListarRascunhosDeProcessosSeletivosResult> Handle(
        ListarRascunhosDeProcessosSeletivosQuery query, IRascunhoDeProcessoSeletivoRepository repositorio,
        IConcessoesAtivasDoSujeito concessoes, IVerificadorDeAcesso verificador, IUserContext userContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        Guid[] unidades = await AcessoAoProcesso.UnidadesOndeQuemConsultaConfiguraAsync(verificador, concessoes, userContext, cancellationToken).ConfigureAwait(false);
        (IReadOnlyList<ResumoDoRascunhoDeProcessoSeletivo> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repositorio
            .ListarPaginadoAsync(query.AfterSortKey, query.AfterId, query.Limit, query.Direction, unidades, cancellationToken).ConfigureAwait(false);
        RascunhoDeProcessoSeletivoResumoDto[] resultado = [.. itens.Select(r => new RascunhoDeProcessoSeletivoResumoDto(
            r.Id, r.Nome, r.UnidadeAdministradoraOrigemId, r.Revisao, r.UltimaGravacaoEm))];
        return new(resultado, anterior, proximo);
    }
}
