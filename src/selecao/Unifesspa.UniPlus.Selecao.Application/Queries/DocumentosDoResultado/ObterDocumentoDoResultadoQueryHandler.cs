namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Wolverine.Attributes;

/// <summary>Lê um documento do resultado do item. A permissão de publicar os documentos da fase já foi decidida por quem chama.</summary>
public static class ObterDocumentoDoResultadoQueryHandler
{
    [NonTransactional]
    public static Task<Result<DocumentoDoResultadoDto>> Handle(
        ObterDocumentoDoResultadoQuery query, ConsultaDoDocumentoDoResultado consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(consulta);
        return consulta.ObterAsync(query, cancellationToken);
    }
}
