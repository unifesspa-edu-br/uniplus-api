namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;

public static class ListarDadosCandidatoQueryHandler
{
    public static async Task<ListarDadosCandidatoResult> Handle(
        ListarDadosCandidatoQuery query,
        IDadoCandidatoDoCatalogoReader reader,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(reader);

        IReadOnlyList<DadoDoCatalogoDto> itens = await reader
            .ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ListarDadosCandidatoResult(itens);
    }
}
