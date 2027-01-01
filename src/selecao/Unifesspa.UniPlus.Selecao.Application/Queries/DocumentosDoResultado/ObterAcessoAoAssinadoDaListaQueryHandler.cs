namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Wolverine.Attributes;

/// <summary>
/// Decide as permissões da abertura e registra a leitura de cada inscrição do arquivo antes de emitir o endereço do PDF assinado.
/// </summary>
public static class ObterAcessoAoAssinadoDaListaQueryHandler
{
    [NonTransactional]
    public static Task<Result<AcessoDocumentoAPublicarDto>> Handle(
        ObterAcessoAoAssinadoDaListaQuery query, AberturaDoAssinadoDaLista abertura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(abertura);
        return abertura.AbrirAsync(query, cancellationToken);
    }
}
