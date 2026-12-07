namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Domain.Entities;

internal static class DocumentosCitadosPorAtos
{
    public static IQueryable<Guid> DocumentosCitados(this IQueryable<AtoDoProcesso> atos) =>
        atos.Select(a => a.DocumentoPrincipalId)
            .Concat(atos.SelectMany(a => a.Anexos).Select(a => a.DocumentoAPublicarId));
}
