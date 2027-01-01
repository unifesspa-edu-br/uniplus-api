namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Wolverine.Attributes;

/// <summary>Consulta a lista do resultado da chamada. A permissão de publicar os documentos da fase é decidida pela consulta.</summary>
public static class ObterListaDaChamadaQueryHandler
{
    [NonTransactional]
    public static Task<Result<DocumentoDoResultadoDto>> Handle(
        ObterListaDaChamadaQuery query, ConsultaDaListaDaChamada consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(query, cancellationToken);
    }
}
